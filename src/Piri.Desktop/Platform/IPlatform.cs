using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Piri.Core;

namespace Piri.Desktop.Platform;

internal sealed record NowPlaying(string Title, string Artist);

/// <summary>Alles, was je nach Betriebssystem anders gemacht werden muss.</summary>
internal interface IPlatform
{
    /// <summary>"macOS" oder "Linux".</summary>
    string Name { get; }

    /// <summary>CPU, RAM, GPU (wenn möglich) und Platte.</summary>
    SystemStats ReadStats();

    /// <summary>CPU- und GPU-Temperatur, soweit das System sie ohne Admin verrät.</summary>
    (double? cpu, double? gpu) ReadTemps();

    /// <summary>Was gerade läuft, oder null.</summary>
    Task<NowPlaying?> ReadMusicAsync();

    /// <summary>Mausposition in Bildschirmpixeln (wie Avalonia sie zählt), oder null.</summary>
    PixelPoint? CursorPixels(double scaling);

    bool AutostartEnabled { get; }
    void SetAutostart(bool on);

    /// <summary>Name des Programms, das bei voller Platte angeboten wird.</summary>
    string StorageToolName { get; }
    void OpenStorageTool();

    /// <summary>Datei oder Ordner mit dem Standardprogramm öffnen.</summary>
    void Open(string path);

    /// <summary>
    /// Nur diese Bereiche (in Fensterpixeln) nehmen Klicks an, alles andere geht zu den Fenstern darunter durch.
    /// </summary>
    void UpdateClickableAreas(Window window, IReadOnlyList<PixelRect> areas);

    /// <summary>Was im Vergleich zur Windows-Version fehlt (für Info-Fenster und README).</summary>
    IReadOnlyList<string> Limitations { get; }
}

internal static class Platforms
{
    public static IPlatform Current { get; } = OperatingSystem.IsMacOS() ? new MacPlatform() : new LinuxPlatform();

    /// <summary>Startet ein Kommandozeilen-Programm und gibt die Ausgabe zurück (null bei Fehler/Timeout).</summary>
    public static async Task<string?> RunAsync(string file, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p == null) return null;
            var output = p.StandardOutput.ReadToEndAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await p.WaitForExitAsync(cts.Token);
            return p.ExitCode == 0 ? await output : null;
        }
        catch
        {
            return null;
        }
    }

    public static void Start(string file, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose();
        }
        catch
        {
            // Programm fehlt – nicht schlimm
        }
    }

    /// <summary>Gibt es dieses Programm im PATH?</summary>
    public static bool HasCommand(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Any(dir => File.Exists(Path.Combine(dir, name)));

    [System.Runtime.InteropServices.DllImport("libc", SetLastError = true)]
    private static extern int kill(int pid, int sig);

    /// <summary>Bittet ein Programm, sich zu beenden (SIGTERM) – es darf noch speichern. Kein Abschießen.</summary>
    public static bool AskToQuit(int pid)
    {
        try { return kill(pid, 15) == 0; }
        catch { return false; }
    }
}
