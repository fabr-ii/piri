using Piri.Core;

namespace Piri.Core.Tests;

public class SpriteSheetTests
{
    [Fact]
    public void Piri_sprite_loads_with_all_frames()
    {
        var sheet = SpriteSheet.LoadPiri();
        Assert.Equal(24, sheet.Width);
        Assert.Equal(28, sheet.Height);
        foreach (var name in new[] { "idle", "walk1", "walk2", "blink", "sleep" })
            Assert.Contains(name, sheet.FrameNames);
    }

    [Fact]
    public void Transparent_pixels_have_zero_alpha()
    {
        var sheet = SpriteSheet.Parse("[palette]\n. transparent\nK #102030\n[a]\n.K\n");
        var px = sheet.ToBgra32("a");
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0x30, 0x20, 0x10, 0xFF }, px);
    }

    [Fact]
    public void Unknown_color_is_rejected()
    {
        Assert.Throws<FormatException>(() => SpriteSheet.Parse("[palette]\n. transparent\n[a]\n.X\n"));
    }
}

public class StatsTests
{
    [Fact]
    public void Cpu_usage_from_two_samples()
    {
        var calc = new CpuUsageCalculator();
        Assert.Equal(0, calc.Next(100, 200, 100));
        // 100 Ticks vergangen (kernel 60 + user 40), davon 25 Leerlauf => 75 %
        Assert.Equal(75, calc.Next(125, 260, 140), 3);
    }

    [Fact]
    public void Stats_texts()
    {
        var s = new SystemStats(12.4, 7.25, 16, null, 400, 1000);
        Assert.Equal("12%", s.CpuText);
        Assert.Equal("7,3/16 GB", s.RamText);
        Assert.Equal("–", s.GpuText);
        Assert.Equal("600 GB frei", s.DiskText);
        Assert.Equal(40, s.DiskPercent, 3);
    }
}
