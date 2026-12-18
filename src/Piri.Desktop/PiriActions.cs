using System.Diagnostics;
using Piri.Core;
using Piri.Desktop.Platform;

namespace Piri.Desktop;

/// <summary>
/// Führt einen Vorschlag aus. Wird NUR aufgerufen, nachdem du in der Sprechblase "Ja" geklickt hast.
/// Jede Aktion steht in aktionen.log im Piri-Ordner.
/// </summary>
internal static class PiriActions
{
    public static string LogPath { get; } = Path.Combine(Settings.Folder, "aktionen.log");

    public static string Run(Suggestion s)
    {
        string result;
        try
        {
            result = s.Action switch
            {
                SuggestionAction.CloseProgram => CloseProgram(s.Target!),
                SuggestionAction.CleanTempFolder => CleanTemp(),
                SuggestionAction.OpenDiskCleanup => OpenStorage(),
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

    /// <summary>Bittet das Programm, sich zu beenden (wie „Beenden“ im Menü). Kein Abschießen.</summary>
    private static string CloseProgram(string name)
    {
        if (SuggestionEngine.Protected.Contains(name)) return $"{name} lasse ich lieber in Ruhe.";
        var asked = 0;
        foreach (var p in Process.GetProcessesByName(name))
            using (p)
                if (p.Id != Environment.ProcessId && Platforms.AskToQuit(p.Id)) asked++;
        return asked > 0 ? $"Ich hab {name} gebeten, sich zu beenden." : $"{name} wollte nicht. Mach es lieber selbst zu.";
    }

    /// <summary>Löscht im Temp-Ordner nur Dateien, die älter als 2 Tage sind.</summary>
    private static string CleanTemp()
    {
        var limit = DateTime.Now.AddDays(-2);
        long freed = 0;
        foreach (var file in SafeFiles(Path.GetTempPath()))
        {
            try
            {
                var info = new FileInfo(file);
                if (info.LastWriteTime > limit) continue;
                var size = info.Length;
                info.Delete();
                freed += size;
            }
            catch
            {
                // in Benutzung oder nicht unsere – überspringen
            }
        }
        return $"Fertig! {freed / 1048576.0:0} MB alte Temp-Dateien weg.";
    }

    private static IEnumerable<string> SafeFiles(string root)
    {
        try { return Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }); }
        catch { return Array.Empty<string>(); }
    }

    /// <summary>Größe des Temp-Ordners in GB (für den Vorschlag).</summary>
    public static double TempFolderGb()
    {
        long sum = 0;
        foreach (var f in SafeFiles(Path.GetTempPath()))
            try { sum += new FileInfo(f).Length; } catch { /* weg */ }
        return sum / 1073741824.0;
    }

    private static string OpenStorage()
    {
        Platforms.Current.OpenStorageTool();
        return $"Ich hab {Platforms.Current.StorageToolName} geöffnet. Schau mal, was weg kann.";
    }

    private static void Log(string line)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {line}\n");
        }
        catch
        {
            // nicht schlimm
        }
    }
}
