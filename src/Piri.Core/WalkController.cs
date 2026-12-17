namespace Piri.Core;

/// <summary>Was Piri gerade tut.</summary>
public enum WalkState
{
    Walking,
    Idle,
    /// <summary>Kleines Nickerchen auf dem Kissen, wacht von selbst wieder auf.</summary>
    Napping,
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

    /// <summary>Darf Piri gerade ein Nickerchen machen? (z. B. nicht, wenn Musik läuft)</summary>
    public bool CanNap { get; set; }

    /// <summary>Wahrscheinlichkeit, dass Piri nach dem Laufen ein Nickerchen macht statt nur zu stehen.</summary>
    public double NapChance { get; set; } = 0.2;

    /// <summary>Wird true, wenn Piri gerade von selbst aufgewacht ist. Mit <see cref="ConsumeWokeUp"/> abholen.</summary>
    public bool WokeUp { get; private set; }

    public bool ConsumeWokeUp()
    {
        var w = WokeUp;
        WokeUp = false;
        return w;
    }

    /// <summary>Weckt Piri sofort auf (z. B. durch Klick oder wenn Musik startet).</summary>
    public void WakeUp()
    {
        if (State != WalkState.Napping) return;
        State = WalkState.Idle;
        _stateTimeLeft = 2;
    }

    /// <summary>Setzt Piri direkt an eine Stelle (z. B. wenn du ihn mit der Maus trägst).</summary>
    public void Teleport(double x) => X = Math.Clamp(x, MinX, MaxX);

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

        if (State == WalkState.Napping)
        {
            if (!CanNap) WakeUp();
            else if (_stateTimeLeft <= 0)
            {
                WakeUp();
                WokeUp = true;
            }
            return;
        }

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
        if (CanNap && _random.NextDouble() < NapChance)
        {
            State = WalkState.Napping;
            _stateTimeLeft = 60 + _random.NextDouble() * 180;   // 1–4 Minuten Nickerchen
            return;
        }
        State = WalkState.Idle;
        _stateTimeLeft = 3 + _random.NextDouble() * 12;   // 3–15 s einfach rumstehen
    }
}
