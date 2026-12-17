namespace Piri.Core;

/// <summary>Alle paar Stunden wird Piri durstig – Erinnerung, dass du selbst auch trinken solltest.</summary>
public sealed class ThirstTracker
{
    private DateTime _lastDrink;
    private DateTime _countDay;

    public ThirstTracker(DateTime now, TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero) throw new ArgumentException("Intervall muss positiv sein.", nameof(interval));
        Interval = interval;
        _lastDrink = now;
        _countDay = now.Date;
    }

    public TimeSpan Interval { get; }

    public bool IsThirsty(DateTime now) => now - _lastDrink >= Interval;

    /// <summary>Gläser, die Piri heute bekommen hat.</summary>
    public int DrinksToday(DateTime now) => now.Date == _countDay ? Count : 0;

    private int Count { get; set; }

    /// <summary>Stellt den Zähler nach einem Neustart wieder her.</summary>
    public void Restore(DateTime day, int count)
    {
        if (day.Date != _countDay) return;
        Count = Math.Max(0, count);
    }

    public void Drink(DateTime now)
    {
        if (now.Date != _countDay)
        {
            _countDay = now.Date;
            Count = 0;
        }
        Count++;
        _lastDrink = now;
    }
}
