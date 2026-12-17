using Piri.Core;

namespace Piri.Core.Tests;

public class ClockAnnouncerTests
{
    private static DateTime At(int h, int m, int s = 0) => new(2026, 12, 17, h, m, s);

    [Fact]
    public void No_announcement_right_after_start()
    {
        var c = new ClockAnnouncer(At(20, 43));
        Assert.Null(c.Check(At(20, 59, 59)));
    }

    [Fact]
    public void Announces_full_hour_once()
    {
        var c = new ClockAnnouncer(At(20, 43));
        Assert.Equal("Es ist 21 Uhr!", c.Check(At(21, 0, 1)));
        Assert.Null(c.Check(At(21, 5)));
    }

    [Fact]
    public void Announces_half_hour()
    {
        var c = new ClockAnnouncer(At(21, 10));
        Assert.Equal("Es ist 21:30 Uhr.", c.Check(At(21, 30)));
    }

    [Fact]
    public void Missed_slots_give_single_announcement()
    {
        var c = new ClockAnnouncer(At(8, 0));
        Assert.Equal("Es ist 11:30 Uhr.", c.Check(At(11, 45)));
        Assert.Null(c.Check(At(11, 50)));
    }

    [Fact]
    public void Next_announcement_is_next_slot()
    {
        var c = new ClockAnnouncer(At(20, 43));
        Assert.Equal(At(21, 0), c.NextAnnouncement);
    }
}
