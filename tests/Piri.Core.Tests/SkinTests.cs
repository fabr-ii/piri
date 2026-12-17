using Piri.Core;

namespace Piri.Core.Tests;

public class SkinTests
{
    [Fact]
    public void Layout_has_all_frames_once() =>
        Assert.Equal(SkinLayout.Columns * SkinLayout.Rows, SkinLayout.Frames.Distinct().Count());

    [Fact]
    public void Skin_frames_exist_in_builtin_sprite()
    {
        var sheet = SpriteSheet.LoadPiri();
        foreach (var f in SkinLayout.Frames) Assert.Contains($"cap/{f}", sheet.FrameNames);
    }

    [Theory]
    [InlineData(160, 160, 40)]
    [InlineData(256, 256, 64)]
    [InlineData(160, 120, null)]
    [InlineData(150, 150, null)]
    [InlineData(16, 16, null)]
    public void Cell_size_from_image(int w, int h, int? expected) => Assert.Equal(expected, SkinLayout.CellSize(w, h));

    [Fact]
    public void Cell_origin_row_major()
    {
        Assert.Equal((0, 0), SkinLayout.CellOrigin("idle", 40));
        Assert.Equal((120, 0), SkinLayout.CellOrigin("walk2", 40));
        Assert.Equal((0, 40), SkinLayout.CellOrigin("blink", 40));
        Assert.Equal((120, 120), SkinLayout.CellOrigin("sleep2", 40));
    }

    [Fact]
    public void Config_defaults_and_parsing()
    {
        var d = SkinConfig.Parse(null);
        Assert.Equal(3, d.EffectiveScale(40));
        Assert.Equal(2, d.EffectiveScale(64));
        Assert.Equal((20, 32), d.EffectiveClock(40));

        var c = SkinConfig.Parse("""{ "scale": 4, "showClock": false, "clockX": 10, "clockY": 12 }""");
        Assert.Equal(4, c.EffectiveScale(40));
        Assert.False(c.ShowClock);
        Assert.Equal((10, 12), c.EffectiveClock(40));

        Assert.Equal(new SkinConfig(), SkinConfig.Parse("{ kaputt"));
    }
}
