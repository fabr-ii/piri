using Piri.Core;

namespace Piri.Core.Tests;

public class SuggestionEngineTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 21, 0, 0);

    private static MonitorSnapshot Snap(DateTime t, double ramUsed = 8, double ramTotal = 16, double diskUsed = 200,
        double? cpuTemp = null, double? tempGb = null, params ProgramUsage[] programs) =>
        new(t, new SystemStats(10, ramUsed, ramTotal, null, diskUsed, 1000), programs, cpuTemp, null, tempGb);

    [Fact]
    public void Nothing_when_all_is_fine()
    {
        var e = new SuggestionEngine();
        Assert.Null(e.Evaluate(Snap(T0, programs: new ProgramUsage("chrome", 2, 5))));
    }

    [Fact]
    public void Suggests_closing_ram_hog_when_ram_is_full()
    {
        var e = new SuggestionEngine();
        var s = e.Evaluate(Snap(T0, ramUsed: 14, programs: [new("chrome", 5.2, 3), new("discord", 1, 1)]));
        Assert.NotNull(s);
        Assert.Equal(SuggestionAction.CloseProgram, s!.Action);
        Assert.Equal("chrome", s.Target);
        Assert.Contains("5,2 GB", s.Text);
    }

    [Fact]
    public void Never_suggests_protected_programs()
    {
        var e = new SuggestionEngine();
        Assert.Null(e.Evaluate(Snap(T0, ramUsed: 15, programs: new ProgramUsage("explorer", 6, 90))));
    }

    [Fact]
    public void Cpu_hog_needs_one_minute()
    {
        var e = new SuggestionEngine();
        var hog = new ProgramUsage("miner", 0.5, 95);
        Assert.Null(e.Evaluate(Snap(T0, programs: hog)));
        Assert.Null(e.Evaluate(Snap(T0.AddSeconds(30), programs: hog)));
        var s = e.Evaluate(Snap(T0.AddSeconds(61), programs: hog));
        Assert.Equal("cpu:miner", s?.Key);
    }

    [Fact]
    public void Cpu_timer_resets_when_load_drops()
    {
        var e = new SuggestionEngine();
        e.Evaluate(Snap(T0, programs: new ProgramUsage("game", 1, 95)));
        e.Evaluate(Snap(T0.AddSeconds(30), programs: new ProgramUsage("game", 1, 5)));
        Assert.Null(e.Evaluate(Snap(T0.AddSeconds(70), programs: new ProgramUsage("game", 1, 95))));
    }

    [Fact]
    public void No_means_quiet_for_three_hours()
    {
        var e = new SuggestionEngine();
        var s = e.Evaluate(Snap(T0, diskUsed: 950))!;
        Assert.Equal(SuggestionAction.OpenDiskCleanup, s.Action);
        e.MarkDeclined(s, T0);
        Assert.Null(e.Evaluate(Snap(T0.AddHours(2), diskUsed: 950)));
        Assert.NotNull(e.Evaluate(Snap(T0.AddHours(3.1), diskUsed: 950)));
    }

    [Fact]
    public void Shown_means_quiet_for_half_an_hour()
    {
        var e = new SuggestionEngine();
        var s = e.Evaluate(Snap(T0, tempGb: 4))!;
        e.MarkShown(s, T0);
        Assert.Null(e.Evaluate(Snap(T0.AddMinutes(20), tempGb: 4)));
        Assert.NotNull(e.Evaluate(Snap(T0.AddMinutes(31), tempGb: 4)));
    }

    [Fact]
    public void Heat_is_info_only_and_has_priority()
    {
        var e = new SuggestionEngine();
        e.Evaluate(Snap(T0, cpuTemp: 95, diskUsed: 950));
        var s = e.Evaluate(Snap(T0.AddSeconds(31), cpuTemp: 95, diskUsed: 950));
        Assert.Equal(SuggestionAction.InfoOnly, s?.Action);
        Assert.Equal("hot:cpu", s?.Key);
    }
}
