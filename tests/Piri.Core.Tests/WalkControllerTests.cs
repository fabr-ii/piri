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
