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

    public DateTime LastDrink => _lastDrink;

    /// <summary>Stellt Zähler und letztes Glas nach einem Neustart wieder her.</summary>
    public void Restore(DateTime day, int count, DateTime? lastDrink = null)
    {
        if (lastDrink is { } last && last <= DateTime.MaxValue) _lastDrink = last;
        if (day.Date != _countDay) return;
        Count = Math.Max(0, count);
    }

    /// <summary>Darf Piri schon wieder was trinken? (Mindestabstand zwischen zwei Gläsern)</summary>
    public bool CanDrink(DateTime now, TimeSpan cooldown) => IsThirsty(now) || now - _lastDrink >= cooldown;

    /// <summary>Wie lange noch, bis Piri wieder trinken darf.</summary>
    public TimeSpan WaitUntilCanDrink(DateTime now, TimeSpan cooldown) =>
        CanDrink(now, cooldown) ? TimeSpan.Zero : cooldown - (now - _lastDrink);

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
