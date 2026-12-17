namespace Piri.Core;

/// <summary>Worüber die Frage geht. Alles Unbekannte ist "schwierig" und darf (nach Nachfrage) an Claude.</summary>
public enum AskTopic
{
    Time,
    Weather,
    Pc,
    Music,
    Drink,
    Greeting,
    Hard,
}

/// <summary>Entscheidet, ob Piri eine Frage selbst beantworten kann.</summary>
public static class AskRouter
{
    public static AskTopic Classify(string question)
    {
        var q = question.Trim().ToLowerInvariant();
        if (q.Length == 0) return AskTopic.Greeting;

        // Lange oder erklärende Fragen sind fast immer "schwierig".
        var wantsExplanation = q.Contains("warum") || q.Contains("wieso") || q.Contains("wie kann") || q.Contains("erklär")
                               || q.Contains("was ist") && q.Length > 30 || q.Split(' ').Length > 12;
        if (wantsExplanation) return AskTopic.Hard;

        if (Has(q, "uhr", "zeit", "spät", "datum")) return AskTopic.Time;
        if (Has(q, "wetter", "regen", "kalt", "warm draußen", "temperatur draußen")) return AskTopic.Weather;
        if (Has(q, "cpu", "ram", "gpu", "speicher", "ssd", "festplatte", "auslastung", "pc", "rechner", "heiß", "temperatur")) return AskTopic.Pc;
        if (Has(q, "lied", "song", "musik", "spotify", "läuft gerade")) return AskTopic.Music;
        if (Has(q, "trinken", "durst", "wasser")) return AskTopic.Drink;
        if (Has(q, "hallo", "hi", "hey", "moin", "servus", "wie geht")) return AskTopic.Greeting;
        return AskTopic.Hard;
    }

    private static bool Has(string q, params string[] words) => words.Any(w => q.Contains(w));
}
