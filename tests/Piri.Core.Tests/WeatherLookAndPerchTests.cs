using System;
using System.Linq;
using Piri.Core;

namespace Piri.Core.Tests;

public class WeatherLookAndPerchTests
{
    [Theory]
    [InlineData(0, true, WeatherLook.Sun)]
    [InlineData(0, false, WeatherLook.None)]
    [InlineData(3, true, WeatherLook.None)]
    [InlineData(61, true, WeatherLook.Rain)]
    [InlineData(95, false, WeatherLook.Rain)]
    [InlineData(73, true, WeatherLook.Snow)]
    [InlineData(86, true, WeatherLook.Snow)]
    public void PicksLook(int code, bool day, WeatherLook look) => Assert.Equal(look, Weather.LookFor(code, day));

    [Fact]
    public void ParsesIsDay()
    {
        var (_, _, day) = Weather.ParseForecast("""{"current":{"temperature_2m":1,"weather_code":0,"is_day":0}}""");
        Assert.False(day);
        Assert.Contains("is_day", Weather.ForecastUrl(1, 2));
    }

    [Fact]
    public void SunglassesCoverBothEyes()
    {
        // 12x6, zwei 2x2-Augen (weiß) auf grauem Kopf
        int w = 12, h = 6;
        var px = new byte[w * h * 4];
        for (var i = 0; i < px.Length; i += 4) { px[i] = px[i + 1] = px[i + 2] = 0x40; px[i + 3] = 255; }
        foreach (var (x, y) in new[] { (2, 2), (3, 2), (2, 3), (3, 3), (8, 2), (9, 2), (8, 3), (9, 3) })
        {
            var i = (y * w + x) * 4; px[i] = px[i + 1] = px[i + 2] = 0xFF;
        }
        var result = Sunglasses.Apply(px, w, h, Sunglasses.ParseColors(new[] { "#FFFFFF" }))!;
        int Rgb(int x, int y) { var i = (y * w + x) * 4; return result[i + 2] << 16 | result[i + 1] << 8 | result[i]; }
        Assert.Equal(0xF49AC1, Rgb(6, 0));                     // Steg zwischen den Gläsern
        Assert.NotEqual(0xFFFFFF, Rgb(3, 3));                  // Auge ist jetzt Glas
        Assert.Null(Sunglasses.Apply(px, w, h, Sunglasses.ParseColors(new[] { "#123456" })));   // keine Augen → keine Brille
    }

    [Fact]
    public void SnowPilesUpAndMelts()
    {
        var p = new Precipitation(50, 40, new Random(1)) { Kind = WeatherLook.Snow, Intensity = 1 };
        for (var i = 0; i < 2000; i++) p.Update(0.05);
        Assert.True(p.Pile.Sum() > 1);
        Assert.All(p.Pile, h => Assert.InRange(h, 0, Precipitation.MaxPile));
        p.Draw(new byte[50 * 40 * 4]);

        p.Kind = WeatherLook.None;
        for (var i = 0; i < 4000; i++) p.Update(0.05);
        Assert.False(p.IsActive);
    }

    private static readonly (int, int, int, int) Screen = (0, 0, 1920, 1080);

    [Fact]
    public void FindsFreeWindowTop()
    {
        var wins = new[]
        {
            new WindowBox(1, 100, 500, 900, 1000, false, true),
        };
        var spot = PerchFinder.Find(wins, Screen, 300, 150)!;
        Assert.Equal(500, spot.Top);
        Assert.Equal((100, 900), (spot.Left, spot.Right));
    }

    [Fact]
    public void SkipsMaximizedHighOrCoveredWindows()
    {
        Assert.Null(PerchFinder.Find(new[] { new WindowBox(1, 0, 0, 1920, 1040, true, true) }, Screen, 300, 150));
        Assert.Null(PerchFinder.Find(new[] { new WindowBox(1, 100, 100, 900, 800, false, true) }, Screen, 300, 150));   // kein Platz für die Anzeige

        // Ein Fenster weiter oben verdeckt den linken Teil der Kante
        var wins = new[]
        {
            new WindowBox(2, 0, 300, 600, 900, false, true),
            new WindowBox(1, 100, 500, 900, 1000, false, true),
        };
        var spot = PerchFinder.Find(wins, Screen, 200, 150, only: 1)!;
        Assert.Equal((600, 900), (spot.Left, spot.Right));
    }
}
