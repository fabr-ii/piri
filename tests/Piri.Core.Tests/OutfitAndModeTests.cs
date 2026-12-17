using Piri.Core;

namespace Piri.Core.Tests;

public class OutfitTests
{
    [Fact]
    public void Unlocks_by_stars()
    {
        Assert.Single(Outfits.Unlocked(0));
        Assert.Equal(["cap", "santa"], Outfits.Unlocked(3).Select(o => o.Id));
        Assert.Equal(5, Outfits.Unlocked(99).Count());
    }

    [Fact]
    public void Detects_new_unlock_exactly_once()
    {
        Assert.Null(Outfits.NewlyUnlocked(1, 2));
        Assert.Equal("santa", Outfits.NewlyUnlocked(2, 3)?.Id);
        Assert.Null(Outfits.NewlyUnlocked(3, 4));
        Assert.Equal("headphones", Outfits.Next(3)?.Id);
        Assert.Null(Outfits.Next(15));
    }

    [Fact]
    public void Unknown_id_falls_back_to_cap() => Assert.Equal("cap", Outfits.ById("bogus").Id);
}

public class NightModeTests
{
    private static DateTime At(int h, int m) => new(2026, 12, 18, h, m, 0);

    [Fact]
    public void Night_is_one_to_five() 
    {
        Assert.False(NightMode.IsNight(At(0, 59)));
        Assert.True(NightMode.IsNight(At(1, 0)));
        Assert.True(NightMode.IsNight(At(4, 59)));
        Assert.False(NightMode.IsNight(At(5, 0)));
    }

    [Fact]
    public void Nags_at_most_every_half_hour()
    {
        Assert.True(NightMode.ShouldNag(At(1, 5), null));
        Assert.False(NightMode.ShouldNag(At(1, 20), At(1, 5)));
        Assert.True(NightMode.ShouldNag(At(1, 35), At(1, 5)));
        Assert.False(NightMode.ShouldNag(At(22, 0), null));
    }
}

public class GameModeTests
{
    private static readonly GameModeDetector.Rect Screen = new(0, 0, 2560, 1440);

    [Fact]
    public void Borderless_fullscreen_counts() =>
        Assert.True(GameModeDetector.IsFullscreen(new(0, 0, 2560, 1440), Screen, "UnrealWindow", false));

    [Fact]
    public void Normal_window_does_not_count() =>
        Assert.False(GameModeDetector.IsFullscreen(new(100, 100, 1800, 1200), Screen, "Chrome_WidgetWin_1", false));

    [Fact]
    public void Desktop_does_not_count() =>
        Assert.False(GameModeDetector.IsFullscreen(new(0, 0, 2560, 1440), Screen, "WorkerW", false));

    [Fact]
    public void Exclusive_fullscreen_counts() =>
        Assert.True(GameModeDetector.IsFullscreen(new(0, 0, 0, 0), Screen, "", true));
}

public class GameModeFalsePositiveTests
{
    private static readonly GameModeDetector.Rect Screen = new(0, 0, 2560, 1440);

    [Fact]
    public void Maximized_browser_is_not_a_game() =>
        // maximierte Fenster ragen wegen unsichtbarer Ränder 8 px über den Bildschirm
        Assert.False(GameModeDetector.IsFullscreen(new(-8, -8, 2568, 1448), Screen, "Chrome_WidgetWin_1", false, isMaximized: true, hasCaption: true));

    [Fact]
    public void Window_with_title_bar_is_not_a_game() =>
        Assert.False(GameModeDetector.IsFullscreen(new(0, 0, 2560, 1440), Screen, "Notepad", false, hasCaption: true));

    [Fact]
    public void Debouncer_needs_streak()
    {
        var d = new Debouncer(3);
        Assert.False(d.Feed(true));
        Assert.False(d.Feed(true));
        Assert.True(d.Feed(true));
        Assert.True(d.Feed(false));    // ein kurzer Ausreißer schaltet nicht zurück
        Assert.True(d.Feed(true));
        Assert.True(d.Feed(false));
        Assert.True(d.Feed(false));
        Assert.False(d.Feed(false));
    }
}

public class IgnoredProgramTests
{
    [Fact]
    public void Browsers_are_ignored_case_insensitive()
    {
        Assert.True(GameModeDetector.IsIgnored("Chrome", GameModeDetector.DefaultIgnoredPrograms));
        Assert.True(GameModeDetector.IsIgnored("msedge", GameModeDetector.DefaultIgnoredPrograms));
        Assert.False(GameModeDetector.IsIgnored("VALORANT-Win64-Shipping", GameModeDetector.DefaultIgnoredPrograms));
        Assert.False(GameModeDetector.IsIgnored(null, GameModeDetector.DefaultIgnoredPrograms));
    }
}
