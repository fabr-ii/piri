using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Piri.Core;

namespace Piri.Desktop.Platform;

/// <summary>
/// Linux: Werte aus /proc und /sys (ohne Root), Musik über playerctl (MPRIS), Fenster-Tricks über X11.
/// Unter Wayland läuft Piri über XWayland.
/// </summary>
internal sealed class LinuxPlatform : IPlatform
{
    private readonly CpuUsageCalculator _cpu = new();
    private DateTime _nvidiaAt;
    private (double? util, double? temp) _nvidia;
    private bool? _hasNvidia, _hasPlayerctl;
    private IntPtr _display;

    public string Name => "Linux";

    public IReadOnlyList<string> Limitations { get; } = new[]
    {
        "Kein Gaming-Modus (Vollbild-Spiele werden nicht erkannt).",
        "Klettert nicht auf Fenster.",
        "Schnee fällt nicht über den ganzen Bildschirm, nur Brille und Schirm wechseln.",
        "Musik nur mit installiertem playerctl.",
        "GPU-Auslastung nur bei AMD/Intel (sysfs) oder NVIDIA mit nvidia-smi.",
        "Unter Wayland läuft Piri über XWayland – bei GNOME bleibt er evtl. nicht immer im Vordergrund.",
        "Tray-Symbol unter GNOME nur mit der Erweiterung „AppIndicator“.",
    };

    public SystemStats ReadStats()
    {
        // CPU: /proc/stat → user nice system idle iowait irq softirq steal
        double cpu = 0;
        try
        {
            var parts = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)
                .Select(ulong.Parse).ToArray();
            ulong Get(int i) => i < parts.Length ? parts[i] : 0;
            var idle = Get(3) + Get(4);
            var user = Get(0) + Get(1);
            var kernel = Get(2) + Get(5) + Get(6) + Get(7) + idle;   // wie Windows: Kernelzeit inkl. Leerlauf
            cpu = _cpu.Next(idle, kernel, user);
        }
        catch { /* egal */ }

        // RAM: /proc/meminfo (kB)
        double totalGb = 0, usedGb = 0;
        try
        {
            var info = File.ReadLines("/proc/meminfo").Select(l => l.Split(':', 2))
                .Where(p => p.Length == 2).ToDictionary(p => p[0], p => double.Parse(p[1].Trim().Split(' ')[0], CultureInfo.InvariantCulture));
            totalGb = info["MemTotal"] / 1048576.0;
            usedGb = totalGb - info.GetValueOrDefault("MemAvailable", info["MemTotal"]) / 1048576.0;
        }
        catch { /* egal */ }

        var (diskUsed, diskTotal) = Disk("/");
        return new SystemStats(cpu, usedGb, totalGb, GpuPercent(), diskUsed, diskTotal);
    }

    internal static (double used, double total) Disk(string path)
    {
        try
        {
            var d = new DriveInfo(path);
            return ((d.TotalSize - d.AvailableFreeSpace) / 1073741824.0, d.TotalSize / 1073741824.0);
        }
        catch
        {
            return (0, 0);
        }
    }

    private double? GpuPercent()
    {
        // Eine NVIDIA-Karte ist fast immer die "richtige" (dediziert) – vor dem Grafikchip im Prozessor
        if (Nvidia().util is { } nvidia) return nvidia;
        // AMD (und manche Intel-Karten) melden die Auslastung direkt in sysfs; bei mehreren den höchsten Wert
        double? busiest = null;
        try
        {
            // Nur card*/device/gpu_busy_percent lesen: sysfs hat Symlink-Schleifen, rekursiv suchen hängt sich auf
            foreach (var card in Directory.GetDirectories("/sys/class/drm", "card*"))
                if (double.TryParse(ReadText(Path.Combine(card, "device", "gpu_busy_percent")), CultureInfo.InvariantCulture, out var v))
                    busiest = Math.Max(busiest ?? 0, v);
        }
        catch { /* kein sysfs-Wert */ }
        return busiest;
    }

    private (double? util, double? temp) Nvidia()
    {
        _hasNvidia ??= Platforms.HasCommand("nvidia-smi");
        if (_hasNvidia != true) return (null, null);
        if (DateTime.Now - _nvidiaAt > TimeSpan.FromSeconds(5))
        {
            _nvidiaAt = DateTime.Now;
            _ = Task.Run(async () =>
            {
                var output = await Platforms.RunAsync("nvidia-smi", "--query-gpu=utilization.gpu,temperature.gpu", "--format=csv,noheader,nounits");
                var p = output?.Split('\n')[0].Split(',');
                if (p is { Length: 2 } && double.TryParse(p[0].Trim(), CultureInfo.InvariantCulture, out var u)
                    && double.TryParse(p[1].Trim(), CultureInfo.InvariantCulture, out var t))
                    _nvidia = (u, t);
            });
        }
        return _nvidia;
    }

    public (double? cpu, double? gpu) ReadTemps()
    {
        double? cpu = null, gpu = null;
        try
        {
            foreach (var dir in Directory.GetDirectories("/sys/class/hwmon"))
            {
                var name = ReadText(Path.Combine(dir, "name"));
                if (name is "k10temp" or "coretemp" or "zenpower" or "cpu_thermal" && cpu == null)
                    cpu = PreferredTemp(dir, "Package id 0", "Tctl", "Tdie");
                else if (name is "amdgpu" or "nouveau" or "radeon" && gpu == null)
                    gpu = PreferredTemp(dir, "edge");
            }
            cpu ??= ThermalZone("x86_pkg_temp") ?? ThermalZone("acpitz");
        }
        catch { /* keine Sensoren */ }
        return (cpu, Nvidia().temp ?? gpu);   // NVIDIA-Karte vor dem Grafikchip im Prozessor
    }

    private static double? PreferredTemp(string dir, params string[] labels)
    {
        var inputs = Directory.GetFiles(dir, "temp*_input").OrderBy(f => f).ToList();
        foreach (var label in labels)
            foreach (var input in inputs)
                if (ReadText(input.Replace("_input", "_label")) == label) return MilliDegrees(input);
        return inputs.Count > 0 ? MilliDegrees(inputs[0]) : null;
    }

    private static double? ThermalZone(string type)
    {
        foreach (var dir in Directory.Exists("/sys/class/thermal") ? Directory.GetDirectories("/sys/class/thermal", "thermal_zone*") : Array.Empty<string>())
            if (ReadText(Path.Combine(dir, "type")) == type) return MilliDegrees(Path.Combine(dir, "temp"));
        return null;
    }

    private static double? MilliDegrees(string file) =>
        double.TryParse(ReadText(file), CultureInfo.InvariantCulture, out var v) && v > 0 ? v / 1000.0 : null;

    private static string? ReadText(string file)
    {
        try { return File.Exists(file) ? File.ReadAllText(file).Trim() : null; }
        catch { return null; }
    }

    public async Task<NowPlaying?> ReadMusicAsync()
    {
        _hasPlayerctl ??= Platforms.HasCommand("playerctl");
        if (_hasPlayerctl != true) return null;
        var output = await Platforms.RunAsync("playerctl", "metadata", "--format", "{{status}}\t{{artist}}\t{{title}}");
        var p = output?.Trim().Split('\t');
        return p is { Length: 3 } && p[0] == "Playing" && p[2].Length > 0 ? new NowPlaying(p[2], p[1]) : null;
    }

    // ---------- X11 ----------

    private IntPtr Display
    {
        get
        {
            if (_display == IntPtr.Zero)
            {
                try { _display = XOpenDisplay(IntPtr.Zero); }
                catch { _display = new IntPtr(-1); }   // kein X11
            }
            return _display == new IntPtr(-1) ? IntPtr.Zero : _display;
        }
    }

    public PixelPoint? CursorPixels(double scaling)
    {
        var d = Display;
        if (d == IntPtr.Zero) return null;
        try
        {
            return XQueryPointer(d, XDefaultRootWindow(d), out _, out _, out var x, out var y, out _, out _, out _)
                ? new PixelPoint(x, y) : null;
        }
        catch
        {
            return null;
        }
    }

    public void UpdateClickableAreas(Window window, IReadOnlyList<PixelRect> areas)
    {
        var d = Display;
        var handle = window.TryGetPlatformHandle();
        if (d == IntPtr.Zero || handle == null || handle.HandleDescriptor != "XID") return;
        try
        {
            var rects = areas.Select(a => new XRectangle
            {
                x = (short)a.X, y = (short)a.Y,
                width = (ushort)Math.Max(0, a.Width), height = (ushort)Math.Max(0, a.Height),
            }).ToArray();
            XShapeCombineRectangles(d, handle.Handle, ShapeInput, 0, 0, rects, rects.Length, ShapeSet, Unsorted);
            XFlush(d);
        }
        catch
        {
            // ohne XShape nimmt eben das ganze Fenster Klicks an
        }
    }

    private const int ShapeInput = 2, ShapeSet = 0, Unsorted = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct XRectangle { public short x, y; public ushort width, height; }

    [DllImport("libX11.so.6")] private static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport("libX11.so.6")] private static extern IntPtr XDefaultRootWindow(IntPtr display);
    [DllImport("libX11.so.6")] private static extern int XFlush(IntPtr display);
    [DllImport("libX11.so.6")]
    private static extern bool XQueryPointer(IntPtr display, IntPtr window, out IntPtr root, out IntPtr child,
        out int rootX, out int rootY, out int winX, out int winY, out uint mask);
    [DllImport("libXext.so.6")]
    private static extern void XShapeCombineRectangles(IntPtr display, IntPtr window, int kind, int x, int y,
        XRectangle[] rects, int count, int op, int ordering);

    // ---------- Autostart, Programme ----------

    private static string AutostartFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "autostart", "piri.desktop");

    public bool AutostartEnabled => File.Exists(AutostartFile);

    public void SetAutostart(bool on)
    {
        if (!on)
        {
            File.Delete(AutostartFile);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(AutostartFile)!);
        File.WriteAllText(AutostartFile,
            "[Desktop Entry]\nType=Application\nName=Piri\nComment=Dein kleiner PC-Begleiter\n" +
            $"Exec=\"{Environment.ProcessPath}\"\nX-GNOME-Autostart-enabled=true\n");
    }

    public string StorageToolName => Platforms.HasCommand("baobab") ? "Festplattenbelegungsanalyse" : "deinen Home-Ordner";

    public void OpenStorageTool()
    {
        if (Platforms.HasCommand("baobab")) Platforms.Start("baobab");
        else Open(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    public void Open(string path) => Platforms.Start("xdg-open", path);
}
