using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Piri.Core;

namespace Piri.Desktop.Platform;

/// <summary>
/// macOS: CPU/RAM über die Mach-Schnittstelle (ohne Admin), Musik über AppleScript (Spotify, Apple Music),
/// Klicks gehen durch, indem das Fenster Mausklicks ignoriert, solange die Maus nicht über Piri ist.
/// </summary>
internal sealed class MacPlatform : IPlatform
{
    private readonly CpuUsageCalculator _cpu = new();
    private bool? _ignoring;
    private IntPtr _nsWindow;

    public string Name => "macOS";

    public IReadOnlyList<string> Limitations { get; } = new[]
    {
        "Keine CPU- und GPU-Temperatur (macOS verrät sie nur mit Admin-Rechten).",
        "Keine GPU-Auslastung.",
        "Musik nur von Spotify und Apple Music (macOS fragt beim ersten Mal nach Erlaubnis).",
        "Kein Gaming-Modus (Vollbild-Spiele werden nicht erkannt).",
        "Klettert nicht auf Fenster.",
        "Schnee fällt nicht über den ganzen Bildschirm, nur Brille und Schirm wechseln.",
    };

    // ---------- Werte ----------

    public SystemStats ReadStats()
    {
        double cpu = 0, totalGb = 0, usedGb = 0;
        try
        {
            // HOST_CPU_LOAD_INFO: user, system, idle, nice (Ticks)
            var info = new uint[4];
            var count = 4;
            if (host_statistics(mach_host_self(), HOST_CPU_LOAD_INFO, info, ref count) == 0)
                cpu = _cpu.Next(info[2], info[1] + info[2], info[0] + info[3]);
        }
        catch { /* egal */ }

        try
        {
            totalGb = SysctlLong("hw.memsize") / 1073741824.0;
            var vm = new uint[38];   // vm_statistics64 = 38 × 32 Bit
            var count = vm.Length;
            if (host_statistics64(mach_host_self(), HOST_VM_INFO64, vm, ref count) == 0)
            {
                var page = (double)SysctlLong("hw.pagesize");
                // frei = free + inactive + speculative (so ähnlich rechnet die Aktivitätsanzeige)
                var free = (double)vm[0] + vm[2] + vm[23];
                usedGb = Math.Max(0, totalGb - free * page / 1073741824.0);
            }
        }
        catch { /* egal */ }

        var (diskUsed, diskTotal) = LinuxPlatform.Disk(Directory.Exists("/System/Volumes/Data") ? "/System/Volumes/Data" : "/");
        return new SystemStats(cpu, usedGb, totalGb, null, diskUsed, diskTotal);
    }

    public (double? cpu, double? gpu) ReadTemps() => (null, null);

    private static long SysctlLong(string name)
    {
        long value = 0;
        var size = (IntPtr)8;
        return sysctlbyname(name, ref value, ref size, IntPtr.Zero, IntPtr.Zero) == 0 ? value : 0;
    }

    private const int HOST_CPU_LOAD_INFO = 3, HOST_VM_INFO64 = 4;

    [DllImport("/usr/lib/libSystem.dylib")] private static extern IntPtr mach_host_self();
    [DllImport("/usr/lib/libSystem.dylib")] private static extern int host_statistics(IntPtr host, int flavor, uint[] info, ref int count);
    [DllImport("/usr/lib/libSystem.dylib")] private static extern int host_statistics64(IntPtr host, int flavor, uint[] info, ref int count);
    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern int sysctlbyname(string name, ref long value, ref IntPtr size, IntPtr newp, IntPtr newlen);

    // ---------- Musik ----------

    private const string MusicScript = """
        on probe(appName)
            if application appName is running then
                tell application appName
                    if player state is playing then return (name of current track) & tab & (artist of current track)
                end tell
            end if
            return ""
        end probe
        set r to probe("Spotify")
        if r is "" then set r to probe("Music")
        return r
        """;

    public async Task<NowPlaying?> ReadMusicAsync()
    {
        var output = await Platforms.RunAsync("/usr/bin/osascript", "-e", MusicScript);
        var p = output?.Trim().Split('\t');
        return p is { Length: 2 } && p[0].Length > 0 ? new NowPlaying(p[0], p[1]) : null;
    }

    // ---------- Maus und Klicks ----------

    [StructLayout(LayoutKind.Sequential)]
    private struct CGPoint { public double X, Y; }

    [DllImport("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices")]
    private static extern IntPtr CGEventCreate(IntPtr source);
    [DllImport("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices")]
    private static extern CGPoint CGEventGetLocation(IntPtr evt);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern void CFRelease(IntPtr obj);

    public PixelPoint? CursorPixels(double scaling)
    {
        try
        {
            var evt = CGEventCreate(IntPtr.Zero);
            if (evt == IntPtr.Zero) return null;
            var p = CGEventGetLocation(evt);   // Punkte, oben links = (0,0)
            CFRelease(evt);
            return new PixelPoint((int)Math.Round(p.X * scaling), (int)Math.Round(p.Y * scaling));
        }
        catch
        {
            return null;
        }
    }

    public void UpdateClickableAreas(Window window, IReadOnlyList<PixelRect> areas)
    {
        // macOS kennt keine Klick-Bereiche: Wir lassen das ganze Fenster Klicks ignorieren,
        // solange die Maus nicht über Piri, der Sprechblase oder einem Knopf ist.
        var scaling = window.DesktopScaling;
        if (CursorPixels(scaling) is not { } cursor) return;
        var local = new PixelPoint(cursor.X - window.Position.X, cursor.Y - window.Position.Y);
        var ignore = !areas.Any(a => a.Contains(local));
        if (ignore == _ignoring) return;

        var ns = NsWindow(window);
        if (ns == IntPtr.Zero) return;
        try
        {
            objc_msgSend_bool(ns, sel_registerName("setIgnoresMouseEvents:"), ignore);
            _ignoring = ignore;
        }
        catch
        {
            // dann nimmt das Fenster eben alle Klicks an
        }
    }

    private IntPtr NsWindow(Window window)
    {
        if (_nsWindow != IntPtr.Zero) return _nsWindow;
        var handle = window.TryGetPlatformHandle();
        if (handle == null) return IntPtr.Zero;
        // Avalonia liefert je nach Version das NSWindow direkt oder nur die NSView.
        var prop = handle.GetType().GetProperty("NSWindow", BindingFlags.Public | BindingFlags.Instance);
        if (prop?.GetValue(handle) is IntPtr w && w != IntPtr.Zero) return _nsWindow = w;
        if (handle.HandleDescriptor == "NSWindow") return _nsWindow = handle.Handle;
        if (handle.HandleDescriptor == "NSView") return _nsWindow = objc_msgSend(handle.Handle, sel_registerName("window"));
        return IntPtr.Zero;
    }

    [DllImport("/usr/lib/libobjc.dylib")] private static extern IntPtr sel_registerName(string name);
    [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);
    [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] private static extern void objc_msgSend_bool(IntPtr receiver, IntPtr selector, bool value);

    // ---------- Autostart, Programme ----------

    private static string LaunchAgent =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", "de.piri.companion.plist");

    public bool AutostartEnabled => File.Exists(LaunchAgent);

    public void SetAutostart(bool on)
    {
        if (!on)
        {
            File.Delete(LaunchAgent);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(LaunchAgent)!);
        File.WriteAllText(LaunchAgent, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
              <key>Label</key><string>de.piri.companion</string>
              <key>ProgramArguments</key><array><string>{System.Security.SecurityElement.Escape(Environment.ProcessPath)}</string></array>
              <key>RunAtLoad</key><true/>
            </dict>
            </plist>
            """);
    }

    public string StorageToolName => "die Speicher-Übersicht";

    public void OpenStorageTool() => Platforms.Start("/usr/bin/open", "x-apple.systempreferences:com.apple.settings.Storage");

    public void Open(string path) => Platforms.Start("/usr/bin/open", path);
}
