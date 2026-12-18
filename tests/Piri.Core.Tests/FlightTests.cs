using Piri.Core;

namespace Piri.Core.Tests;

public class FlightTests
{
    [Fact]
    public void Takes_off_hovers_and_lands_once()
    {
        var f = new Flight();
        for (var i = 0; i < 100; i++) Assert.False(f.Update(0.02, wantsToFly: true));
        Assert.True(f.Airborne);
        Assert.InRange(f.Height, Flight.CruiseHeight - Flight.Wobble - 1, Flight.CruiseHeight + Flight.Wobble + 1);

        var landings = 0;
        for (var i = 0; i < 100; i++) if (f.Update(0.02, wantsToFly: false)) landings++;
        Assert.Equal(1, landings);
        Assert.Equal(0, f.Height);
        Assert.False(f.Airborne);
    }

    [Fact]
    public void Climbs_gradually_not_in_one_jump()
    {
        var f = new Flight();
        f.Update(0.1, true);
        Assert.InRange(f.Height, 0.1, Flight.ClimbSpeed * 0.1 + 0.01);
    }

    [Fact]
    public void Reset_puts_him_on_the_ground()
    {
        var f = new Flight();
        for (var i = 0; i < 50; i++) f.Update(0.02, true);
        f.Reset();
        Assert.Equal(0, f.Height);
    }

    [Fact]
    public void Funke_skin_flies_and_has_all_cells()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "Piri.sln"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        var funke = Path.Combine(dir!, "src", "Piri", "SkinTemplate", "Funke");
        var config = SkinConfig.Parse(File.ReadAllText(Path.Combine(funke, "skin.json")));
        Assert.True(config.Flying);
        Assert.NotEmpty(config.EyeColors());

        // PNG-Kopf: Breite/Höhe stehen ab Byte 16 (Big Endian)
        var png = File.ReadAllBytes(Path.Combine(funke, "skin.png"));
        int Read(int o) => png[o] << 24 | png[o + 1] << 16 | png[o + 2] << 8 | png[o + 3];
        var (w, h) = (Read(16), Read(20));
        Assert.Equal(40, SkinLayout.CellSize(w, h));
        Assert.Equal(SkinLayout.AllFrames, SkinLayout.FramesIn(h, 40));
    }

    [Fact]
    public void Normal_skins_do_not_fly() => Assert.False(SkinConfig.Parse("{\"scale\":3}").Flying);
}
