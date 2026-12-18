using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using Piri.Core;

namespace Piri.Desktop;

/// <summary>
/// Sucht auf GitHub nach einer neuen Piri-Version und installiert sie – nur nach "Updaten".
/// Ablauf wie unter Windows: laden → entpacken → neue Version mit "--install" starten → alte beendet sich →
/// neue kopiert sich an die alte Stelle und startet von dort. Einstellungen bleiben im Piri-Ordner.
/// </summary>
internal static class Updater
{
    // Reihenfolge wichtig: Current vor den HttpClients, die es benutzen.
    public static Version Current { get; } =
        Updates.Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    private static readonly HttpClient Api = CreateClient(TimeSpan.FromSeconds(15));
    private static readonly HttpClient Download = CreateClient(TimeSpan.FromMinutes(10));

    /// <summary>Welche Datei aus dem Release zu diesem System passt.</summary>
    public static string AssetName =>
        OperatingSystem.IsMacOS()
            ? (RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "Piri-osx-arm64.zip" : "Piri-osx-x64.zip")
            : "Piri-linux-x64.tar.gz";

    /// <summary>Ordner (Linux) bzw. Piri.app (Mac), in dem Piri liegt.</summary>
    public static string InstallLocation
    {
        get
        {
            var dir = AppContext.BaseDirectory.TrimEnd('/');
            if (OperatingSystem.IsMacOS() && dir.EndsWith(".app/Contents/MacOS", StringComparison.Ordinal))
                return Path.GetFullPath(Path.Combine(dir, "..", ".."));
            return dir;
        }
    }

    private static string UpdateFolder => Path.Combine(Settings.Folder, "update");

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Piri", Current.ToString()));
        return http;
    }

    public static async Task<ReleaseInfo?> CheckAsync()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Updates.LatestUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await Api.SendAsync(request);
            if (!response.IsSuccessStatusCode) return null;
            var latest = Updates.ParseLatest(await response.Content.ReadAsStringAsync(), AssetName);
            return latest != null && Updates.IsNewer(latest.Version, Current) ? latest : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Lädt das Update und startet den Installer. Null = geklappt, sonst Fehlertext.</summary>
    public static async Task<string?> DownloadAndStartAsync(ReleaseInfo release)
    {
        if (!CanWrite(Path.GetDirectoryName(InstallLocation)!) || !CanWrite(InstallLocation))
            return "Ich darf meinen eigenen Ordner nicht ändern. Leg mich in deinen Benutzerordner, dann klappt's.";
        try
        {
            if (Directory.Exists(UpdateFolder)) Directory.Delete(UpdateFolder, recursive: true);
            Directory.CreateDirectory(UpdateFolder);

            var archive = Path.Combine(UpdateFolder, AssetName);
            await using (var source = await Download.GetStreamAsync(release.ZipUrl))
            await using (var target = File.Create(archive))
                await source.CopyToAsync(target);

            var unpacked = Path.Combine(UpdateFolder, "neu");
            Directory.CreateDirectory(unpacked);
            if (archive.EndsWith(".tar.gz", StringComparison.Ordinal))
            {
                await using var gz = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress);
                await TarFile.ExtractToDirectoryAsync(gz, unpacked, overwriteFiles: true);
            }
            else
            {
                ZipFile.ExtractToDirectory(archive, unpacked);
            }

            var newExe = FindExe(unpacked);
            if (newExe == null) return "Im Update war kein Piri drin. Komisch… ich bleib erstmal so.";
            MakeExecutable(newExe);

            var psi = new ProcessStartInfo(newExe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(newExe)! };
            foreach (var a in new[] { "--install", InstallLocation, "--wait", Environment.ProcessId.ToString() }) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose();
            return null;
        }
        catch (Exception ex)
        {
            return "Das Update hat nicht geklappt: " + ex.Message;
        }
    }

    private static string? FindExe(string folder) =>
        Directory.EnumerateFiles(folder, "Piri", SearchOption.AllDirectories)
            .OrderBy(f => f.Contains(".app/Contents/MacOS/") ? 0 : 1)
            .FirstOrDefault(f => OperatingSystem.IsMacOS() ? f.Contains(".app/Contents/MacOS/") : true);

    private static void MakeExecutable(string file)
    {
        try
        {
            File.SetUnixFileMode(file, File.GetUnixFileMode(file) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        }
        catch
        {
            // dann hoffen wir, dass das Archiv es schon richtig hatte
        }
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

    /// <summary>Läuft in der NEUEN Version: warten, bis das alte Piri zu ist, drüberkopieren, neu starten.</summary>
    public static void RunInstaller(string[] args)
    {
        var target = Arg(args, "--install");
        if (string.IsNullOrEmpty(target)) return;

        if (int.TryParse(Arg(args, "--wait"), out var pid))
        {
            try { Process.GetProcessById(pid).WaitForExit(30_000); }
            catch { /* schon beendet */ }
        }

        var source = InstallLocation;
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
                error = ex.Message;
                Thread.Sleep(1000);
            }
        }
        if (error != null) ErrorLog.Write(new IOException("Update fehlgeschlagen: " + error));

        var exe = OperatingSystem.IsMacOS() ? Path.Combine(target, "Contents", "MacOS", "Piri") : Path.Combine(target, "Piri");
        MakeExecutable(exe);
        try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! })?.Dispose(); }
        catch { /* dann eben von Hand starten */ }
    }

    public static void CleanUpOldUpdate()
    {
        try
        {
            if (Directory.Exists(UpdateFolder) && !InstallLocation.StartsWith(UpdateFolder, StringComparison.Ordinal))
                Directory.Delete(UpdateFolder, recursive: true);
        }
        catch
        {
            // beim nächsten Start
        }
    }

    private static void CopyAll(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var dest = Path.Combine(to, Path.GetRelativePath(from, file));
            File.Copy(file, dest, overwrite: true);
            try { File.SetUnixFileMode(dest, File.GetUnixFileMode(file)); } catch { /* egal */ }
        }
    }

    private static string? Arg(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
