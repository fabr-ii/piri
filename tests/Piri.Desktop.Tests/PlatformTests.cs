using Piri.Core;
using Piri.Desktop;
using Piri.Desktop.Platform;

namespace Piri.Desktop.Tests;

/// <summary>
/// Läuft in der Pipeline auf echten Mac- und Linux-Rechnern: prüft, dass Piri dort CPU, RAM und Platte lesen kann.
/// </summary>
public class PlatformTests
{
    [Fact]
    public void ReadsRealStatsOnThisSystem()
    {
        if (OperatingSystem.IsWindows()) return;   // Windows nutzt die WPF-Version
        var os = Platforms.Current;
        os.ReadStats();
        Thread.Sleep(300);
        var stats = os.ReadStats();   // CPU braucht zwei Messungen
        Assert.InRange(stats.CpuPercent, 0, 100);
        Assert.True(stats.RamTotalGb > 0.5, $"RAM gesamt: {stats.RamTotalGb}");
        Assert.InRange(stats.RamUsedGb, 0.01, stats.RamTotalGb);
        Assert.True(stats.DiskTotalGb > 1, $"Platte: {stats.DiskTotalGb}");
        Assert.InRange(stats.DiskUsedGb, 0, stats.DiskTotalGb);
    }

    [Fact]
    public async Task OptionalReadersNeverThrow()
    {
        if (OperatingSystem.IsWindows()) return;
        var os = Platforms.Current;
        var (cpu, gpu) = os.ReadTemps();
        if (cpu is { } c) Assert.InRange(c, 1, 130);
        if (gpu is { } g) Assert.InRange(g, 1, 130);
        await os.ReadMusicAsync();             // in der Pipeline läuft keine Musik → null, aber kein Fehler
        Assert.NotEmpty(os.Limitations);
        Assert.False(string.IsNullOrEmpty(os.StorageToolName));
    }

    [Fact]
    public void PicksPlatformByOs()
    {
        if (OperatingSystem.IsMacOS()) Assert.Equal("macOS", Platforms.Current.Name);
        else Assert.Equal("Linux", Platforms.Current.Name);
    }

    [Fact]
    public void ProcessSamplerSeesThisProcess()
    {
        var sampler = new ProcessSampler();
        sampler.Sample();
        var programs = sampler.Sample();
        Assert.NotEmpty(programs);
        Assert.All(programs, p => Assert.InRange(p.CpuPercent, 0, 100));
    }
}

public class UpdaterTests
{
    [Fact]
    public void ChoosesDownloadForThisSystem()
    {
        var name = Updater.AssetName;
        if (OperatingSystem.IsMacOS()) Assert.StartsWith("Piri-osx-", name);
        else Assert.Equal("Piri-linux-x64.tar.gz", name);
    }

    [Fact]
    public void FindsPlatformAssetInRelease()
    {
        const string json = """
        {"tag_name":"v0.2.40","assets":[
          {"name":"Piri-win-x64.zip","browser_download_url":"https://x/win.zip"},
          {"name":"Piri-linux-x64.tar.gz","browser_download_url":"https://x/linux.tar.gz"},
          {"name":"Piri-osx-arm64.zip","browser_download_url":"https://x/mac.zip"}]}
        """;
        Assert.Equal("https://x/linux.tar.gz", Updates.ParseLatest(json, "Piri-linux-x64.tar.gz")!.ZipUrl);
        Assert.Equal("https://x/mac.zip", Updates.ParseLatest(json, "Piri-osx-arm64.zip")!.ZipUrl);
        Assert.Equal("https://x/win.zip", Updates.ParseLatest(json)!.ZipUrl);
        Assert.Null(Updates.ParseLatest(json, "Piri-osx-x64.zip"));
    }
}

public class FrameTests
{
    [Fact]
    public void CropsOneCell()
    {
        // 4x4 Bild, Wert = Pixelnummer
        var px = new byte[4 * 4 * 4];
        for (var i = 0; i < 16; i++) px[i * 4] = (byte)i;
        var crop = Frame.Crop(px, 4, 2, 2, 2);
        Assert.Equal(new byte[] { 10, 11, 14, 15 }, Enumerable.Range(0, 4).Select(i => crop[i * 4]).ToArray());
    }

    [Fact]
    public void SettingsFolderIsAbsolute()
    {
        Assert.True(Path.IsPathRooted(Settings.Folder), Settings.Folder);
        Assert.EndsWith("Piri", Settings.Folder);
    }
}
