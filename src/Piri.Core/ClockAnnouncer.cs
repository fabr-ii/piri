using System.Globalization;

namespace Piri.Core;

/// <summary>Bestimmt, wann Piri die Uhrzeit ansagt (jede volle und halbe Stunde).</summary>
public sealed class ClockAnnouncer
{
    private DateTime _lastAnnounced;

    public ClockAnnouncer(DateTime now, int intervalMinutes = 30)
    {
        if (intervalMinutes <= 0 || 60 % intervalMinutes != 0)
            throw new ArgumentException("Intervall muss ein Teiler von 60 sein.", nameof(intervalMinutes));
        IntervalMinutes = intervalMinutes;
        _lastAnnounced = Floor(now);
    }

    public int IntervalMinutes { get; }

    /// <summary>Nächster Zeitpunkt, zu dem angesagt wird.</summary>
    public DateTime NextAnnouncement => _lastAnnounced.AddMinutes(IntervalMinutes);

    /// <summary>
    /// Liefert den Ansage-Text, wenn seit der letzten Ansage eine neue volle/halbe Stunde
    /// erreicht wurde, sonst null. Verpasste Termine (z. B. nach Standby) ergeben nur eine Ansage.
    /// </summary>
    public string? Check(DateTime now)
    {
        var slot = Floor(now);
        if (slot <= _lastAnnounced) return null;
        _lastAnnounced = slot;
        return Format(slot);
    }

    public static string Format(DateTime time) =>
        time.Minute == 0
            ? $"Es ist {time.Hour} Uhr!"
            : $"Es ist {time.ToString("HH:mm", CultureInfo.InvariantCulture)} Uhr.";

    private DateTime Floor(DateTime t)
    {
        var minute = t.Minute - t.Minute % IntervalMinutes;
        return new DateTime(t.Year, t.Month, t.Day, t.Hour, minute, 0, t.Kind);
    }
}
