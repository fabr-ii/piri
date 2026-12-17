using Piri.Core;

namespace Piri.Core.Tests;

public class ThirstTrackerTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 18, 0, 0);

    [Fact]
    public void Gets_thirsty_after_interval()
    {
        var t = new ThirstTracker(T0, TimeSpan.FromHours(2));
        Assert.False(t.IsThirsty(T0.AddMinutes(119)));
        Assert.True(t.IsThirsty(T0.AddHours(2)));
    }

    [Fact]
    public void Drinking_resets_and_counts()
    {
        var t = new ThirstTracker(T0, TimeSpan.FromHours(2));
        t.Drink(T0.AddHours(2));
        t.Drink(T0.AddHours(4));
        Assert.False(t.IsThirsty(T0.AddHours(5)));
        Assert.Equal(2, t.DrinksToday(T0.AddHours(5)));
        Assert.Equal(0, t.DrinksToday(T0.AddDays(1)));
        t.Drink(T0.AddDays(1));
        Assert.Equal(1, t.DrinksToday(T0.AddDays(1)));
    }
}

public class WeatherTests
{
    [Fact]
    public void Parses_open_meteo_answers()
    {
        var geo = Weather.ParseGeocode("""{"results":[{"name":"Berlin","latitude":52.52,"longitude":13.41}]}""");
        Assert.Equal(("Berlin"), geo!.Value.name);
        var (temp, code, _) = Weather.ParseForecast("""{"current":{"temperature_2m":3.4,"weather_code":61}}""");
        Assert.Equal(3.4, temp);
        Assert.Equal("Regen", Weather.Describe(code));
        Assert.Equal("3° Berlin", new WeatherNow(temp, code, "Berlin").Short);
    }

    [Fact]
    public void Unknown_city_gives_null()
    {
        Assert.Null(Weather.ParseGeocode("""{"generationtime_ms":0.5}"""));
    }

    [Fact]
    public void Forecast_url_uses_dot_decimals()
    {
        Assert.Contains("latitude=52.52&longitude=13.41", Weather.ForecastUrl(52.52, 13.41));
    }
}

public class AskRouterTests
{
    [Theory]
    [InlineData("Wie spät ist es?", AskTopic.Time)]
    [InlineData("wie ist das wetter", AskTopic.Weather)]
    [InlineData("wie voll ist mein ram", AskTopic.Pc)]
    [InlineData("welches lied läuft", AskTopic.Music)]
    [InlineData("hallo piri", AskTopic.Greeting)]
    [InlineData("Warum ist mein PC beim Starten so langsam?", AskTopic.Hard)]
    [InlineData("Schreib mir ein Gedicht über Katzen", AskTopic.Hard)]
    public void Classifies(string q, AskTopic expected) => Assert.Equal(expected, AskRouter.Classify(q));
}

public class DrinkCooldownTests
{
    private static readonly DateTime T0 = new(2026, 12, 17, 18, 0, 0);

    [Fact]
    public void Cannot_drink_again_before_cooldown()
    {
        var t = new ThirstTracker(T0, TimeSpan.FromHours(2));
        var cd = TimeSpan.FromMinutes(30);
        t.Drink(T0);
        Assert.False(t.CanDrink(T0.AddMinutes(10), cd));
        Assert.Equal(TimeSpan.FromMinutes(20), t.WaitUntilCanDrink(T0.AddMinutes(10), cd));
        Assert.True(t.CanDrink(T0.AddMinutes(30), cd));
    }

    [Fact]
    public void Restart_keeps_last_drink()
    {
        var t = new ThirstTracker(T0.AddMinutes(5), TimeSpan.FromHours(2));
        t.Restore(T0, 3, lastDrink: T0);
        Assert.False(t.CanDrink(T0.AddMinutes(20), TimeSpan.FromMinutes(30)));
        Assert.Equal(3, t.DrinksToday(T0.AddMinutes(20)));
    }

    [Fact]
    public void Thirsty_always_allowed()
    {
        var t = new ThirstTracker(T0, TimeSpan.FromMinutes(20));
        Assert.True(t.CanDrink(T0.AddMinutes(21), TimeSpan.FromMinutes(30)));
    }
}
