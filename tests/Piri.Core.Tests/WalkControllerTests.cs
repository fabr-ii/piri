using Piri.Core;

namespace Piri.Core.Tests;

public class WalkControllerTests
{
    [Fact]
    public void Stays_within_bounds_over_long_time()
    {
        var walk = new WalkController(0, 500, new Random(1));
        for (var i = 0; i < 100_000; i++)
        {
            walk.Update(1.0 / 60);
            Assert.InRange(walk.X, 0, 500);
        }
    }

    [Fact]
    public void Turns_around_at_right_edge()
    {
        var walk = new WalkController(0, 100, new Random(2)) { Speed = 1000 };
        while (walk.State != WalkState.Walking) walk.Update(0.5);
        var start = walk.Direction;
        walk.Update(1);
        Assert.Equal(start == 1 ? 100 : 0, walk.X);
        Assert.Equal(-start, walk.Direction);
    }

    [Fact]
    public void Does_not_move_when_paused()
    {
        var walk = new WalkController(0, 500, new Random(3)) { Paused = true };
        var x = walk.X;
        walk.Update(10);
        Assert.Equal(x, walk.X);
    }

    [Fact]
    public void SetBounds_clamps_position()
    {
        var walk = new WalkController(0, 1000, new Random(4));
        walk.SetBounds(0, 10);
        Assert.InRange(walk.X, 0, 10);
    }
}

public class NapTests
{
    private static WalkController Napper()
    {
        var walk = new WalkController(0, 500, new Random(5)) { CanNap = true, NapChance = 1 };
        for (var i = 0; i < 2000 && walk.State != WalkState.Napping; i++) walk.Update(0.1);
        return walk;
    }

    [Fact]
    public void Naps_when_allowed_and_wakes_up_by_itself()
    {
        var walk = Napper();
        Assert.Equal(WalkState.Napping, walk.State);
        var x = walk.X;
        walk.Update(30);
        Assert.Equal(x, walk.X);                       // schläft = bewegt sich nicht
        for (var i = 0; i < 300 && walk.State == WalkState.Napping; i++) walk.Update(1);
        Assert.NotEqual(WalkState.Napping, walk.State);
        Assert.True(walk.ConsumeWokeUp());
        Assert.False(walk.ConsumeWokeUp());
    }

    [Fact]
    public void Never_naps_when_not_allowed()
    {
        var walk = new WalkController(0, 500, new Random(6)) { CanNap = false, NapChance = 1 };
        for (var i = 0; i < 20000; i++)
        {
            walk.Update(0.1);
            Assert.NotEqual(WalkState.Napping, walk.State);
        }
    }

    [Fact]
    public void Music_wakes_napping_piri()
    {
        var walk = Napper();
        walk.CanNap = false;
        walk.Update(0.1);
        Assert.Equal(WalkState.Idle, walk.State);
        Assert.False(walk.ConsumeWokeUp());
    }
}

public class CoreTempTests
{
    [Fact]
    public void Reads_hottest_core()
    {
        var data = CoreTempData.BuildForTest([45.5f, 62f, 50f, 48f], coreCnt: 4, cpuCnt: 1, tjMax: 100);
        Assert.Equal(62, CoreTempData.HottestCoreC(data)!.Value, 3);
    }

    [Fact]
    public void Handles_delta_to_tjmax()
    {
        var data = CoreTempData.BuildForTest([40f, 30f], coreCnt: 2, cpuCnt: 1, tjMax: 100, delta: true);
        Assert.Equal(70, CoreTempData.HottestCoreC(data)!.Value, 3);
    }

    [Fact]
    public void Handles_fahrenheit()
    {
        var data = CoreTempData.BuildForTest([140f], coreCnt: 1, cpuCnt: 1, tjMax: 100, fahrenheit: true);
        Assert.Equal(60, CoreTempData.HottestCoreC(data)!.Value, 3);
    }

    [Fact]
    public void Garbage_gives_null()
    {
        Assert.Null(CoreTempData.HottestCoreC(new byte[10]));
        Assert.Null(CoreTempData.HottestCoreC(new byte[CoreTempData.MinSize]));
    }
}
