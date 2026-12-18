using System;
using System.Linq;
using System.Text.Json;

namespace Piri.Core;

/// <summary>Eine veröffentlichte Piri-Version auf GitHub.</summary>
public sealed record ReleaseInfo(Version Version, string Tag, string ZipUrl, string Notes);

/// <summary>Liest die GitHub-Antwort zu "releases/latest" und vergleicht Versionen.</summary>
public static class Updates
{
    public const string Repo = "fabr-ii/piri";
    public const string LatestUrl = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public const string AssetName = "Piri-win-x64.zip";

    /// <summary>"v0.2.17" → 0.2.17. Null, wenn der Tag keine Version ist.</summary>
    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var text = tag.Trim().TrimStart('v', 'V');
        return Version.TryParse(text, out var v) ? Normalize(v) : null;
    }

    /// <summary>Immer drei Stellen, damit 0.2.5 und 0.2.5.0 gleich sind.</summary>
    public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    public static bool IsNewer(Version latest, Version current) => Normalize(latest) > Normalize(current);

    public static ReleaseInfo? ParseLatest(string json) => ParseLatest(json, AssetName);

    /// <param name="assetName">Welche Datei aus dem Release gebraucht wird (je Betriebssystem eine andere).</param>
    public static ReleaseInfo? ParseLatest(string json, string assetName)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) return null;
        if (root.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True) return null;

        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        var version = ParseTag(tag);
        if (version == null || !root.TryGetProperty("assets", out var assets)) return null;

        var zip = assets.EnumerateArray()
            .Where(a => string.Equals(a.GetProperty("name").GetString(), assetName, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.GetProperty("browser_download_url").GetString())
            .FirstOrDefault();
        if (string.IsNullOrEmpty(zip)) return null;

        var body = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        return new ReleaseInfo(version, tag!, zip, ShortNotes(body));
    }

    /// <summary>Erste sinnvolle Zeile der Release-Beschreibung, gekürzt für die Sprechblase.</summary>
    public static string ShortNotes(string body, int max = 110)
    {
        var line = body.Replace("\r", "").Split('\n')
            .Select(l => l.Trim().TrimStart('-', '*', '#', ' '))
            .FirstOrDefault(l => l.Length > 0) ?? "";
        return line.Length <= max ? line : line[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>Text für Piris Frage.</summary>
    public static string QuestionText(ReleaseInfo r)
    {
        var text = $"Es gibt eine neue Version von mir ({r.Version})!";
        if (r.Notes.Length > 0) text += $" Neu: {r.Notes}";
        return text + " Soll ich mich updaten? Ich starte danach kurz neu.";
    }
}
