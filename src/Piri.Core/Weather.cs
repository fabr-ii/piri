using System.Globalization;
using System.Text.Json;

namespace Piri.Core;

public sealed record WeatherNow(double TemperatureC, int Code, string City)
{
    public string Icon => Weather.Icon(Code);
    public string Description => Weather.Describe(Code);
    public string Short => string.Create(CultureInfo.InvariantCulture, $"{TemperatureC:0}° {City}");
}

/// <summary>Wetter von Open-Meteo (kostenlos, ohne Schlüssel).</summary>
public static class Weather
{
    public static string GeocodeUrl(string city) =>
        $"https://geocoding-api.open-meteo.com/v1/search?count=1&language=de&name={Uri.EscapeDataString(city)}";

    public static string ForecastUrl(double lat, double lon) => string.Create(CultureInfo.InvariantCulture,
        $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.####}&longitude={lon:0.####}&current=temperature_2m,weather_code");

    public static (double lat, double lon, string name)? ParseGeocode(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) return null;
        var r = results[0];
        return (r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble(), r.GetProperty("name").GetString() ?? "");
    }

    public static (double tempC, int code) ParseForecast(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var cur = doc.RootElement.GetProperty("current");
        return (cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("weather_code").GetInt32());
    }

    /// <summary>WMO-Wettercodes auf Deutsch.</summary>
    public static string Describe(int code) => code switch
    {
        0 => "klar",
        1 or 2 => "leicht bewölkt",
        3 => "bewölkt",
        45 or 48 => "neblig",
        >= 51 and <= 57 => "Nieselregen",
        >= 61 and <= 67 => "Regen",
        >= 71 and <= 77 => "Schnee",
        >= 80 and <= 82 => "Regenschauer",
        85 or 86 => "Schneeschauer",
        >= 95 => "Gewitter",
        _ => "unbekannt",
    };

    public static string Icon(int code) => code switch
    {
        0 => "☀",
        1 or 2 => "⛅",
        3 or 45 or 48 => "☁",
        >= 51 and <= 67 or >= 80 and <= 82 => "🌧",
        >= 71 and <= 77 or 85 or 86 => "❄",
        >= 95 => "⛈",
        _ => "·",
    };
}
