using Piri.Core;

namespace Piri.Core.Tests;

public class AnimatorTests
{
    private static List<AnimFrame> Run(Animator a, AnimInput input, double seconds, double dt = 0.02)
    {
        var frames = new List<AnimFrame>();
        for (var t = 0.0; t < seconds; t += dt) frames.Add(a.Update(dt, input));
        return frames;
    }

    [Fact]
    public void Walking_uses_four_frames_and_bobs_on_the_passing_ones()
    {
        var frames = Run(new Animator(new Random(1)), new AnimInput(Walking: true), 2);
        var names = frames.Select(f => f.Frame).Distinct().ToList();
        Assert.Equal(new[] { "walk1", "walk2", "walk3", "walk4" }, names.OrderBy(n => n));
        Assert.All(frames.Where(f => f.Frame is "walk2" or "walk4"), f => Assert.Equal(1, f.Bob));
        Assert.All(frames.Where(f => f.Frame is "walk1" or "walk3"), f => Assert.Equal(0, f.Bob));
    }

    [Fact]
    public void Falling_asleep_yawns_and_rubs_eyes_before_sleeping()
    {
        var a = new Animator(new Random(1));
        Run(a, new AnimInput(), 0.1);
        var first = a.Update(0.02, new AnimInput(Sleeping: true));
        Assert.Equal("sleepy", first.Frame);
        Assert.True(a.Busy);
        Assert.True(a.FallingAsleep);

        var frames = Run(a, new AnimInput(Sleeping: true), 5);
        var order = frames.Select(f => f.Frame).ToList();
        Assert.True(order.IndexOf("yawn") < order.IndexOf("rub"));
        Assert.True(order.IndexOf("rub") < order.IndexOf("sleep"));
        Assert.False(a.Busy);
        Assert.StartsWith("sleep", frames[^1].Frame);
    }

    [Fact]
    public void Waking_up_stretches_tall_then_yawns()
    {
        var a = new Animator(new Random(1));
        Run(a, new AnimInput(Sleeping: true), 6);
        var frames = Run(a, new AnimInput(), 4);
        var order = frames.Select(f => f.Frame).ToList();
        Assert.Contains(frames, f => f.Frame == "stretch2" && f.Squash == Squash.Tall);
        Assert.True(order.IndexOf("stretch2") < order.IndexOf("yawn"));
        Assert.False(a.Busy);
    }

    [Fact]
    public void Picking_him_up_interrupts_everything()
    {
        var a = new Animator(new Random(1));
        Run(a, new AnimInput(Sleeping: true), 6);
        Run(a, new AnimInput(), 0.3);   // wacht gerade auf
        Assert.True(a.Busy);
        var f = a.Update(0.02, new AnimInput(Held: true));
        Assert.StartsWith("held", f.Frame);
        Assert.False(a.Busy);
    }

    [Fact]
    public void Standing_around_leads_to_a_fidget_which_stops_when_he_walks()
    {
        var a = new Animator(new Random(3));
        var frames = Run(a, new AnimInput(), 13);
        var fidgetFrames = new[] { "scratch1", "scratch2", "look_back", "lantern1", "lantern2", "yawn" };
        Assert.Contains(frames, f => fidgetFrames.Contains(f.Frame));

        // mitten in einer Bewegung losgehen → sofort Laufen
        var b = new Animator(new Random(3));
        foreach (var _ in Enumerable.Range(0, 2000))
        {
            b.Update(0.02, new AnimInput());
            if (b.Busy) break;
        }
        Assert.True(b.Busy);
        Assert.StartsWith("walk", b.Update(0.02, new AnimInput(Walking: true)).Frame);
        Assert.False(b.Busy);
    }

    [Fact]
    public void No_fidgets_while_music_plays_or_mouse_is_near()
    {
        var music = Run(new Animator(new Random(3)), new AnimInput(Vibing: true), 30);
        Assert.All(music, f => Assert.StartsWith("vibe", f.Frame));
        var mouse = Run(new Animator(new Random(3)), new AnimInput(Look: 2), 30);
        Assert.All(mouse, f => Assert.Equal("look_up", f.Frame));
    }

    [Fact]
    public void Landing_squashes_then_springs_back()
    {
        var a = new Animator(new Random(1));
        a.Land(1);
        var frames = Run(a, new AnimInput(), 0.5, 0.01);
        var squashes = frames.Select(f => f.Squash).ToList();
        Assert.Equal(Squash.Flat, squashes[0]);
        Assert.True(squashes.IndexOf(Squash.Soft) < squashes.IndexOf(Squash.Tall));
        Assert.Equal(Squash.None, squashes[^1]);
        Assert.Contains(frames, f => f.Bob == 1);

        var soft = new Animator(new Random(1));
        soft.Land(0.3);
        Assert.Equal(Squash.Soft, soft.Update(0.01, new AnimInput()).Squash);
    }

    [Fact]
    public void Lantern_flickers_within_its_levels()
    {
        var levels = Run(new Animator(new Random(5)), new AnimInput(), 10).Select(f => f.Lantern).ToList();
        Assert.All(levels, l => Assert.InRange(l, 0, 3));
        Assert.True(levels.Distinct().Count() >= 2);
    }
}

public class SpriteEffectsTests
{
    private static readonly SpriteSheet Sheet = SpriteSheet.LoadPiri();

    private static int TopRow(byte[] px, int w, int h)
    {
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (px[(y * w + x) * 4 + 3] != 0) return y;
        return h;
    }

    private static int BottomRow(byte[] px, int w, int h)
    {
        for (var y = h - 1; y >= 0; y--)
            for (var x = 0; x < w; x++)
                if (px[(y * w + x) * 4 + 3] != 0) return y;
        return -1;
    }

    [Fact]
    public void Flat_squash_keeps_feet_on_the_ground_and_lowers_the_head()
    {
        var idle = Sheet.ToBgra32("cap/idle");
        var (sx, sy) = SpriteEffects.Factors(Squash.Flat);
        var flat = SpriteEffects.Stretch(idle, Sheet.Width, Sheet.Height, sx, sy);
        Assert.Equal(BottomRow(idle, 40, 40), BottomRow(flat, 40, 40));
        Assert.True(TopRow(flat, 40, 40) > TopRow(idle, 40, 40) + 3);
    }

    [Fact]
    public void No_squash_is_an_exact_copy()
    {
        var idle = Sheet.ToBgra32("cap/walk2");
        Assert.Equal(idle, SpriteEffects.Stretch(idle, 40, 40, 1, 1));
    }

    [Fact]
    public void Lantern_glow_changes_and_is_brighter_in_the_evening()
    {
        var idle = Sheet.ToBgra32("cap/idle");
        var day0 = SpriteEffects.LanternGlow(idle, 0, false)!;
        var night3 = SpriteEffects.LanternGlow(idle, 3, true)!;
        int Alpha(byte[] px) => px.Where((_, i) => i % 4 == 3).Sum(a => a);
        Assert.True(Alpha(night3) > Alpha(idle));
        Assert.True(Alpha(day0) < Alpha(idle));
    }

    [Fact]
    public void Frames_without_glow_are_left_alone()
    {
        Assert.Null(SpriteEffects.LanternGlow(Sheet.ToBgra32("cap/drink"), 3, true));
    }
}

public class SkinExtraFramesTests
{
    [Theory]
    [InlineData(160, 280, 40)]
    [InlineData(160, 160, 40)]
    public void Accepts_4x4_and_4x7_sheets(int w, int h, int cell) => Assert.Equal(cell, SkinLayout.CellSize(w, h));

    [Fact]
    public void Rejects_other_heights() => Assert.Null(SkinLayout.CellSize(160, 200));

    [Fact]
    public void Extra_cells_follow_the_first_sixteen()
    {
        Assert.Equal((0, 160), SkinLayout.CellOrigin("walk3", 40));
        Assert.Equal((120, 240), SkinLayout.CellOrigin("sleepy", 40));
        Assert.Equal(SkinLayout.Frames, SkinLayout.FramesIn(160, 40));
        Assert.Equal(SkinLayout.AllFrames, SkinLayout.FramesIn(280, 40));
    }

    [Fact]
    public void Old_skins_get_similar_frames_for_new_moves()
    {
        var has = new HashSet<string>(SkinLayout.Frames);
        Assert.Equal("walk1", SkinLayout.Resolve("walk3", has.Contains));
        Assert.Equal("blink", SkinLayout.Resolve("yawn", has.Contains));
        Assert.Equal("look_up", SkinLayout.Resolve("stretch2", has.Contains));
        Assert.Equal("idle", SkinLayout.Resolve("scratch1", new HashSet<string> { "idle" }.Contains));
        Assert.Equal("sleep", SkinLayout.Resolve("sleep2", new HashSet<string> { "idle", "sleep" }.Contains));
        Assert.Equal("idle", SkinLayout.Resolve("sleepy", new HashSet<string> { "idle", "sleep" }.Contains));
    }

    [Fact]
    public void Every_outfit_has_every_frame()
    {
        var sheet = SpriteSheet.LoadPiri();
        foreach (var outfit in new[] { "cap", "santa", "headphones", "crown", "party" })
            foreach (var f in SkinLayout.AllFrames)
                Assert.Contains($"{outfit}/{f}", sheet.FrameNames);
    }
}
