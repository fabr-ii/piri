using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Piri.Core;

namespace Piri;

/// <summary>
/// Führt einen Vorschlag aus. Wird NUR aufgerufen, nachdem du in der Sprechblase "Ja" geklickt hast.
/// Jede Aktion wird in %LOCALAPPDATA%\Piri\aktionen.log protokolliert.
/// </summary>
internal static class PiriActions
{
    public static string LogPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Piri", "aktionen.log");

    public static string Run(Suggestion s)
    {
        string result;
        try
        {
            result = s.Action switch
            {
                SuggestionAction.CloseProgram => CloseProgram(s.Target!),
                SuggestionAction.CleanTempFolder => CleanTemp(),
                SuggestionAction.OpenDiskCleanup => OpenDiskCleanup(),
                _ => "Okay!",
            };
        }
        catch (Exception ex)
        {
            result = "Hm, das hat nicht geklappt: " + ex.Message;
        }
        Log($"{s.Key} | {s.Action} {s.Target} | {result}");
        return result;
    }

    /// <summary>Schließt sanft (wie Klick aufs X), damit das Programm noch speichern kann. Kein Abschießen.</summary>
    private static string CloseProgram(string name)
    {
        if (SuggestionEngine.Protected.Contains(name)) return $"{name} lasse ich lieber in Ruhe.";

        var closed = 0;
        foreach (var p in Process.GetProcessesByName(name))
        {
            using (p)
            {
                try
                {
                    if (p.MainWindowHandle != IntPtr.Zero && p.CloseMainWindow()) closed++;
                }
                catch
                {
                    // kein Zugriff – überspringen
                }
            }
        }
        return closed > 0
            ? $"Ich habe {name} gebeten, sich zu schließen."
            : $"{name} hat kein Fenster, das ich schließen kann. Mach das lieber im Task-Manager.";
    }

    public static double TempFolderSizeGb()
    {
        long total = 0;
        foreach (var f in SafeFiles(Path.GetTempPath()))
        {
            try { total += f.Length; } catch { /* egal */ }
        }
        return total / 1073741824.0;
    }

    private static string CleanTemp()
    {
        var cutoff = DateTime.Now.AddDays(-2);
        long freed = 0;
        var count = 0;
        foreach (var f in SafeFiles(Path.GetTempPath()).Where(f => f.LastWriteTime < cutoff))
        {
            try
            {
                var size = f.Length;
                f.Delete();
                freed += size;
                count++;
            }
            catch
            {
                // Datei ist gerade in Benutzung – bleibt liegen.
            }
        }
        return $"Fertig! {count} alte Dateien weg, {freed / 1073741824.0:0.0} GB frei.";
    }

    private static string OpenDiskCleanup()
    {
        Process.Start(new ProcessStartInfo("cleanmgr.exe") { UseShellExecute = true });
        return "Ich habe die Datenträgerbereinigung geöffnet. Hak an, was weg darf.";
    }

    private static System.Collections.Generic.IEnumerable<FileInfo> SafeFiles(string dir)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try
        {
            return new DirectoryInfo(dir).EnumerateFiles("*", options);
        }
        catch
        {
            return Array.Empty<FileInfo>();
        }
    }

    private static void Log(string line)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {line}{Environment.NewLine}");
        }
        catch
        {
            // Log ist nice-to-have.
        }
    }
}
