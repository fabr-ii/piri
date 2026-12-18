namespace Piri.Core;

/// <summary>Was Piri gerade tut – das Fenster meldet es jedes Bild an den <see cref="Animator"/>.</summary>
/// <param name="Look">0 = schaut nicht zur Maus, 1 = zur Seite, 2 = nach oben.</param>
public readonly record struct AnimInput(
    bool Sleeping = false, bool Held = false, bool Drinking = false, bool Thirsty = false, bool Vibing = false,
    bool Walking = false, bool Blinking = false, int Look = 0);

/// <summary>Plattdrücken/Strecken beim Landen und Strecken (in ganzen Sprite-Pixeln, siehe <see cref="SpriteEffects"/>).</summary>
public enum Squash { None, Flat, Soft, Tall }

/// <param name="Frame">Name des Bildes (z. B. "walk3").</param>
/// <param name="Bob">Wie viele Sprite-Pixel Piri nach oben hüpft.</param>
/// <param name="Lantern">Helligkeit des Laternenlichts 0–3 (flackert).</param>
public readonly record struct AnimFrame(string Frame, Squash Squash, int Bob, int Lantern);

/// <summary>
/// Sucht das passende Bild aus und spielt kleine Abläufe: Einschlafen (müde, gähnen, Augen reiben),
/// Aufwachen (strecken, gähnen), Langeweile (Kopf kratzen, umschauen, mit der Laterne spielen),
/// Federn beim Landen und das Flackern der Laterne. Rechnet nur – zeichnet nichts.
/// </summary>
public sealed class Animator
{
    private readonly record struct Step(string Frame, double Seconds, Squash Squash = Squash.None);

    private static readonly Step[] FallAsleepSteps =
    [
        new("sleepy", 0.6), new("yawn", 0.9), new("sleepy", 0.25), new("rub", 0.25), new("sleepy", 0.2),
        new("rub", 0.25), new("sleepy", 0.5),
    ];

    private static readonly Step[] WakeUpSteps =
    [
        new("sleepy", 0.35), new("stretch", 0.4), new("stretch2", 0.7, Squash.Tall), new("stretch", 0.25),
        new("yawn", 0.7), new("rub", 0.25), new("blink", 0.15),
    ];

    private static readonly Step[][] Fidgets =
    [
        // Kopf kratzen
        [new("scratch1", 0.16), new("scratch2", 0.16), new("scratch1", 0.16), new("scratch2", 0.16),
         new("scratch1", 0.16), new("scratch2", 0.16), new("idle", 0.3)],
        // sich umschauen
        [new("look_side", 0.7), new("look_back", 0.9), new("idle", 0.2), new("look_side", 0.5)],
        // mit der Laterne spielen
        [new("lantern1", 0.3), new("lantern2", 0.3), new("lantern1", 0.3), new("lantern2", 0.3),
         new("lantern1", 0.4), new("idle", 0.2)],
        // gähnen
        [new("sleepy", 0.4), new("yawn", 0.8), new("sleepy", 0.4)],
    ];

    public const double WalkFrameSeconds = 0.13;

    private readonly Random _random;
    private Step[]? _steps;
    private int _stepIndex;
    private double _stepTime;
    private bool _fidgeting;
    private bool? _wasSleeping;
    private double _time, _walkTime, _standing, _nextFidget;
    private double _landTime = 99, _landStrength;
    private double _flickerIn;
    private int _lantern = 2;

    public Animator(Random? random = null)
    {
        _random = random ?? new Random();
        _nextFidget = NextFidgetDelay();
    }

    /// <summary>Spielt gerade Einschlafen, Aufwachen oder eine Langeweile-Bewegung → Piri soll so lange nicht loslaufen.</summary>
    public bool Busy => _steps != null;

    /// <summary>Spielt gerade das Einschlafen (dann noch keine Zzz zeigen).</summary>
    public bool FallingAsleep => _steps == FallAsleepSteps;

    /// <summary>Piri kommt auf dem Boden (oder einem Fenster) auf. strength 0–1 je nach Fallhöhe.</summary>
    public void Land(double strength = 1)
    {
        _landTime = 0;
        _landStrength = Math.Clamp(strength, 0, 1);
    }

    public AnimFrame Update(double dt, AnimInput input)
    {
        _time += dt;
        UpdateLantern(dt);
        var squash = LandingSquash(dt, out var bob);

        // Einschlafen / Aufwachen erkennen
        if (_wasSleeping is { } was && was != input.Sleeping)
        {
            if (input.Held) Stop();
            else Play(input.Sleeping ? FallAsleepSteps : WakeUpSteps, fidget: false);
        }
        _wasSleeping = input.Sleeping;

        if (input.Held)
        {
            Stop();
            _standing = 0;
            return new((int)(_time / 0.15) % 2 == 0 ? "held" : "held2", Squash.None, 0, _lantern);
        }

        var standing = !input.Sleeping && !input.Drinking && !input.Thirsty && !input.Vibing && !input.Walking && input.Look == 0;
        if (_fidgeting && !standing) Stop();   // Langeweile hört sofort auf, wenn etwas passiert

        if (_steps != null)
        {
            var step = Advance(dt);
            if (step is { } s)
                return new(s.Frame, s.Squash != Squash.None ? s.Squash : squash, bob, _lantern);
        }

        if (input.Sleeping)
        {
            _standing = 0;
            return new((int)(_time / 1.6) % 2 == 0 ? "sleep" : "sleep2", Squash.None, 0, _lantern);   // ruhiges Atmen
        }
        if (input.Drinking) return new("drink", squash, bob, _lantern);
        if (input.Thirsty) return new((int)(_time / 0.6) % 2 == 0 ? "thirsty" : "thirsty2", squash, bob, _lantern);
        if (input.Vibing && !input.Walking)
            return new((int)(_time / 0.5) % 2 == 0 ? "vibe1" : "vibe2", squash, bob, _lantern);   // wippt im Takt
        if (input.Look != 0 && !input.Walking) return new(input.Look == 2 ? "look_up" : "look_side", squash, bob, _lantern);

        if (input.Walking)
        {
            _standing = 0;
            _walkTime += dt;
            var i = (int)(_walkTime / WalkFrameSeconds) % 4;
            // 1 und 3: Fuß setzt auf, 2 und 4: Bein schwingt durch, Körper ist oben
            var frame = input.Blinking && i % 2 == 0 ? "blink" : $"walk{i + 1}";
            return new(frame, squash, bob + (i % 2 == 1 ? 1 : 0), _lantern);
        }

        if (standing)
        {
            _standing += dt;
            if (_standing >= _nextFidget)
            {
                _nextFidget = _standing + NextFidgetDelay();
                Play(Fidgets[_random.Next(Fidgets.Length)], fidget: true);
                if (Advance(0) is { } f) return new(f.Frame, squash, bob, _lantern);
            }
        }
        if (input.Blinking) return new("blink", squash, bob, _lantern);
        return new((int)(_time / 0.8) % 2 == 0 ? "idle" : "idle2", squash, bob, _lantern);   // Schwanz wippt
    }

    private double NextFidgetDelay() => 4 + _random.NextDouble() * 8;

    private void Play(Step[] steps, bool fidget)
    {
        _steps = steps;
        _stepIndex = 0;
        _stepTime = 0;
        _fidgeting = fidget;
    }

    private void Stop()
    {
        _steps = null;
        _fidgeting = false;
    }

    private Step? Advance(double dt)
    {
        if (_steps == null) return null;
        _stepTime += dt;
        while (_stepIndex < _steps.Length && _stepTime >= _steps[_stepIndex].Seconds)
        {
            _stepTime -= _steps[_stepIndex].Seconds;
            _stepIndex++;
        }
        if (_stepIndex >= _steps.Length)
        {
            Stop();
            return null;
        }
        return _steps[_stepIndex];
    }

    /// <summary>Beim Aufkommen: kurz platt, etwas breit, dann federt er hoch und ist wieder normal.</summary>
    private Squash LandingSquash(double dt, out int bob)
    {
        bob = 0;
        _landTime += dt;
        if (_landStrength <= 0) return Squash.None;
        var strong = _landStrength >= 0.5;
        if (_landTime < 0.08) return strong ? Squash.Flat : Squash.Soft;
        if (_landTime < 0.16) return Squash.Soft;
        if (_landTime < 0.26) { bob = strong ? 1 : 0; return Squash.Tall; }
        if (_landTime < 0.34) { bob = strong ? 1 : 0; return Squash.None; }
        return Squash.None;
    }

    /// <summary>Laternenlicht wandert zufällig zwischen den Stufen hin und her (meist 1–2, selten 0 oder 3).</summary>
    private void UpdateLantern(double dt)
    {
        _flickerIn -= dt;
        if (_flickerIn > 0) return;
        _flickerIn = 0.08 + _random.NextDouble() * 0.17;
        var step = _random.Next(3) - 1;   // -1, 0, +1
        _lantern = Math.Clamp(_lantern + step, 0, 3);
        if (_lantern is 0 or 3 && _random.NextDouble() < 0.5) _lantern = _lantern == 0 ? 1 : 2;
    }
}
