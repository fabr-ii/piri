namespace Piri.Core;

/// <summary>
/// Für fliegende Skins (skin.json: "flying": true): Statt zu laufen hebt die Figur ab, schwebt leicht
/// auf und ab und landet wieder, sobald sie stehen bleibt. Höhe in Bildschirm-Einheiten (DIP) über dem Boden.
/// </summary>
public sealed class Flight
{
    /// <summary>Flughöhe. Bewusst klein, damit die PC-Anzeige darüber immer ins Fenster passt.</summary>
    public const double CruiseHeight = 42;
    public const double Wobble = 5;
    public const double ClimbSpeed = 90;    // DIP pro Sekunde
    public const double SinkSpeed = 70;

    private double _time;

    public double Height { get; private set; }

    /// <summary>Noch in der Luft (auch beim Landeanflug) → Flügel schlagen lassen.</summary>
    public bool Airborne => Height > 0.5;

    /// <summary>Sofort auf den Boden (z. B. wenn du ihn hochhebst).</summary>
    public void Reset() => Height = 0;

    /// <summary>Bewegt die Höhe weiter. Gibt true zurück, wenn er genau jetzt aufgesetzt hat.</summary>
    public bool Update(double dt, bool wantsToFly)
    {
        if (dt <= 0) return false;
        _time += dt;
        var wasUp = Airborne;
        var target = wantsToFly ? CruiseHeight + Math.Sin(_time * 2.4) * Wobble : 0;
        Height = target > Height
            ? Math.Min(target, Height + ClimbSpeed * dt)
            : Math.Max(target, Height - (wantsToFly ? ClimbSpeed : SinkSpeed) * dt);
        if (!wantsToFly && Height < 0.5) Height = 0;
        return wasUp && !Airborne;
    }
}
