using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Piri.Core;

namespace Piri;

/// <summary>
/// Sucht auf GitHub nach einer neuen Piri-Version und installiert sie – aber nur, wenn Fabi "Ja" klickt.
/// Ablauf: Zip laden → nach %LOCALAPPDATA%\Piri\update entpacken → die NEUE Piri.exe mit
/// "--install" starten → altes Piri beendet sich → neues Piri kopiert sich in den alten Ordner
/// und startet von dort. Einstellungen, Sterne und Skins bleiben, die liegen in %LOCALAPPDATA%.
/// </summary>
internal static class Updater
{
    // Reihenfolge wichtig: Current muss VOR den HttpClients stehen, die es benutzen
    // (statische Felder werden von oben nach unten angelegt).
    public static Version Current { get; } =
        Updates.Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    private static readonly HttpClient Api = CreateClient(TimeSpan.FromSeconds(15));
    private static readonly HttpClient Download = CreateClient(TimeSpan.FromMinutes(10));

    public static string InstallFolder => AppContext.BaseDirectory.TrimEnd('\\', '/');

    private static string UpdateFolder => Path.Combine(Settings.Folder, "update");

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Piri", Current.ToString()));
        return http;
    }

    /// <summary>Neuere Version oder null (auch wenn offline).</summary>
    public static async Task<ReleaseInfo?> CheckAsync()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Updates.LatestUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await Api.SendAsync(request);
            if (!response.IsSuccessStatusCode) return null;
            var latest = Updates.ParseLatest(await response.Content.ReadAsStringAsync());
            return latest != null && Updates.IsNewer(latest.Version, Current) ? latest : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Lädt das Update und startet den Installer. Gibt bei Erfolg null zurück, sonst einen Fehlertext.</summary>
    public static async Task<string?> DownloadAndStartAsync(ReleaseInfo release)
    {
        if (!CanWrite(InstallFolder))
            return "Ich darf meinen eigenen Ordner nicht ändern. Leg mich z. B. nach C:\\Tools\\Piri statt nach C:\\Programme.";
        try
        {
            if (Directory.Exists(UpdateFolder)) Directory.Delete(UpdateFolder, recursive: true);
            Directory.CreateDirectory(UpdateFolder);

            var zip = Path.Combine(UpdateFolder, Updates.AssetName);
            await using (var source = await Download.GetStreamAsync(release.ZipUrl))
            await using (var target = File.Create(zip))
                await source.CopyToAsync(target);

            var unpacked = Path.Combine(UpdateFolder, "neu");
            ZipFile.ExtractToDirectory(zip, unpacked);
            var newExe = FindExe(unpacked);
            if (newExe == null) return "Im Update war keine Piri.exe drin. Komisch… ich bleib erstmal so.";

            Process.Start(new ProcessStartInfo(newExe)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(newExe)!,
                ArgumentList = { "--install", InstallFolder, "--wait", Environment.ProcessId.ToString() },
            });
            return null;
        }
        catch (Exception ex)
        {
            return "Das Update hat nicht geklappt: " + ex.Message;
        }
    }

    private static string? FindExe(string folder)
    {
        var direct = Path.Combine(folder, "Piri.exe");
        if (File.Exists(direct)) return direct;
        return Directory.GetDirectories(folder)
            .Select(d => Path.Combine(d, "Piri.exe"))
            .FirstOrDefault(File.Exists);
    }

    private static bool CanWrite(string folder)
    {
        try
        {
            var probe = Path.Combine(folder, ".piri-schreibtest");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Läuft in der NEUEN Piri.exe (aus dem update-Ordner): wartet, bis das alte Piri zu ist,
    /// kopiert sich in den Zielordner und startet Piri von dort.
    /// </summary>
    public static void RunInstaller(string[] args)
    {
        var target = Arg(args, "--install");
        if (string.IsNullOrEmpty(target)) return;

        if (int.TryParse(Arg(args, "--wait"), out var pid))
        {
            try { Process.GetProcessById(pid).WaitForExit(30_000); }
            catch { /* schon beendet */ }
        }

        var source = InstallFolder;
        string? error = null;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                CopyAll(source, target);
                error = null;
                break;
            }
            catch (Exception ex)
            {
                error = ex.Message;   // z. B. Datei noch kurz gesperrt
                Thread.Sleep(1000);
            }
        }

        if (error != null)
            System.Windows.MessageBox.Show("Piri konnte sich nicht updaten:\n" + error, "Piri");

        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(target, "Piri.exe"))
                { UseShellExecute = true, WorkingDirectory = target });
        }
        catch
        {
            // Dann muss Fabi Piri selbst starten.
        }
    }

    /// <summary>Räumt Reste vom letzten Update weg (nur wenn wir nicht selbst daraus laufen).</summary>
    public static void CleanUpOldUpdate()
    {
        try
        {
            if (!Directory.Exists(UpdateFolder)) return;
            if (InstallFolder.StartsWith(UpdateFolder, StringComparison.OrdinalIgnoreCase)) return;
            Directory.Delete(UpdateFolder, recursive: true);
        }
        catch
        {
            // Installer läuft evtl. noch kurz – beim nächsten Start klappt's.
        }
    }

    private static void CopyAll(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }

    private static string? Arg(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
