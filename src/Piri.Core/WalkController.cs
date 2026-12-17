namespace Piri.Core;

/// <summary>Was Piri gerade tut.</summary>
public enum WalkState
{
    Walking,
    Idle,
}

/// <summary>
/// Reine Logik für das Hin-und-her-Laufen. Kennt keine Fenster und keine Pixel-Grafik,
/// damit sie ohne Windows getestet werden kann.
/// </summary>
public sealed class WalkController
{
    private readonly Random _random;
    private double _stateTimeLeft;

    public WalkController(double minX, double maxX, Random? random = null)
    {
        if (maxX < minX) throw new ArgumentException("maxX muss >= minX sein.");
        MinX = minX;
        MaxX = maxX;
        _random = random ?? new Random();
        X = minX + (maxX - minX) / 2;
        StartWalking();
    }

    public double MinX { get; private set; }
    public double MaxX { get; private set; }

    /// <summary>Linke Kante von Piri in Pixeln.</summary>
    public double X { get; private set; }

    /// <summary>+1 = nach rechts, -1 = nach links.</summary>
    public int Direction { get; private set; } = 1;

    public WalkState State { get; private set; }

    /// <summary>Laufgeschwindigkeit in Pixeln pro Sekunde.</summary>
    public double Speed { get; set; } = 60;

    /// <summary>Solange true, bleibt Piri stehen (z. B. während er etwas sagt).</summary>
    public bool Paused { get; set; }

    public void SetBounds(double minX, double maxX)
    {
        if (maxX < minX) throw new ArgumentException("maxX muss >= minX sein.");
        MinX = minX;
        MaxX = maxX;
        X = Math.Clamp(X, MinX, MaxX);
    }

    /// <summary>Bewegt Piri um <paramref name="seconds"/> Sekunden weiter.</summary>
    public void Update(double seconds)
    {
        if (seconds <= 0 || Paused) return;

        _stateTimeLeft -= seconds;

        if (State == WalkState.Walking)
        {
            X += Direction * Speed * seconds;
            if (X >= MaxX) { X = MaxX; Direction = -1; }
            else if (X <= MinX) { X = MinX; Direction = 1; }

            if (_stateTimeLeft <= 0) StartIdle();
        }
        else if (_stateTimeLeft <= 0)
        {
            StartWalking();
        }
    }

    private void StartWalking()
    {
        State = WalkState.Walking;
        _stateTimeLeft = 4 + _random.NextDouble() * 8;   // 4–12 s laufen
        if (_random.NextDouble() < 0.3) Direction = -Direction;
    }

    private void StartIdle()
    {
        State = WalkState.Idle;
        _stateTimeLeft = 2 + _random.NextDouble() * 5;   // 2–7 s stehen bleiben
    }
}
