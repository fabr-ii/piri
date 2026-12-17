namespace Piri.Core;

/// <summary>Kleine Sprüche, die Piri beim Anklicken sagt.</summary>
public static class Phrases
{
    public static readonly IReadOnlyList<string> Poke =
    [
        "Hihi, das kitzelt!",
        "Zzz… oh! Ich war wach, ehrlich.",
        "Ich pass auf deinen PC auf.",
        "Alles ruhig hier unten.",
        "Hast du heute schon was getrunken?",
        "*gähn*",
    ];

    public static readonly IReadOnlyList<string> WakeUp =
    [
        "*streck* Gut geschlafen!",
        "*gähn* Wo war ich?",
        "Mmmh, Power-Nap beendet.",
        "Ich hab von Kühlpaste geträumt.",
    ];

    public static readonly IReadOnlyList<string> Landed =
    [
        "Huiii! Gelandet.",
        "Nochmal! Nochmal!",
        "Uff. Weiche Landung.",
        "*wackel* Alles heil!",
    ];

    public static string Random(IReadOnlyList<string> list, Random? random = null) =>
        list[(random ?? System.Random.Shared).Next(list.Count)];
}
