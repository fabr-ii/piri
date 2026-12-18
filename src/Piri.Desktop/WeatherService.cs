using System;
using System.Net.Http;
using System.Threading.Tasks;
using Piri.Core;

namespace Piri.Desktop;

/// <summary>Holt das aktuelle Wetter von Open-Meteo (kein Konto, kein Schlüssel nötig).</summary>
internal sealed class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private (double lat, double lon, string name)? _place;
    private string? _placeFor;

    public async Task<WeatherNow?> ReadAsync(string city)
    {
        try
        {
            if (_place == null || _placeFor != city)
            {
                _place = Weather.ParseGeocode(await Http.GetStringAsync(Weather.GeocodeUrl(city)));
                _placeFor = city;
            }
            if (_place is not { } p) return null;
            var (temp, code, isDay) = Weather.ParseForecast(await Http.GetStringAsync(Weather.ForecastUrl(p.lat, p.lon)));
            return new WeatherNow(temp, code, p.name, isDay);
        }
        catch
        {
            return null; // offline – dann eben kein Wetter
        }
    }
}
