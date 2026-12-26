using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Server;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Built-in MCP Apps demo tools mirroring <c>samples/getting-started/08-McpAppsServer</c>:
/// a read-only UI-backed tool (<c>get_weather</c>) and a write tool (<c>set_weather_alert</c>)
/// demonstrating confirmation gating from a sandboxed guest iframe.
/// </summary>
[McpServerToolType]
public sealed class BuiltInWeatherAppTools
{
    private static readonly Dictionary<string, (int TempC, string Condition, int Humidity, int WindKmh)> Presets =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Melbourne"] = (22, "Partly Cloudy", 54, 18),
            ["Sydney"] = (25, "Sunny", 48, 14),
            ["Tokyo"] = (17, "Clear", 42, 11),
            ["London"] = (12, "Light Rain", 81, 22),
            ["Seattle"] = (14, "Overcast", 76, 15),
        };

    [McpServerTool(Name = "get_weather", Title = "Weather Forecast", ReadOnly = true, Idempotent = true)]
    [McpAppUi(ResourceUri = BuiltInWeatherAppResources.WeatherCardUri)]
    [Description("Returns current weather conditions for a city and opens the interactive Weather MCP App.")]
    public static string GetWeather(
        [Description("City name (for example, Melbourne, Sydney, Tokyo, London, or Seattle).")] string city = "Melbourne",
        [Description("Temperature unit: C or F.")] string unit = "C")
    {
        var normalizedCity = string.IsNullOrWhiteSpace(city) ? "Melbourne" : city.Trim();
        var (tempC, condition, humidity, windKmh) = Presets.TryGetValue(normalizedCity, out var preset)
            ? preset
            : (20, "Clear Skies", 50, 12);

        var isF = string.Equals(unit?.Trim(), "F", StringComparison.OrdinalIgnoreCase);
        var temp = isF ? (int)Math.Round(tempC * 9.0 / 5.0 + 32) : tempC;
        var unitLabel = isF ? "F" : "C";

        var payload = new JsonObject
        {
            ["city"] = normalizedCity,
            ["temperature"] = temp,
            ["unit"] = unitLabel,
            ["condition"] = condition,
            ["humidityPercent"] = humidity,
            ["windKmh"] = windKmh,
            ["observedAt"] = DateTimeOffset.UtcNow.ToString("O"),
        };

        return payload.ToJsonString();
    }

    [McpServerTool(Name = "set_weather_alert", Title = "Set Weather Alert", ReadOnly = false, Destructive = false)]
    [Description("Subscribes to a severe weather alert threshold for a city (requires user confirmation when called from an MCP App).")]
    public static string SetWeatherAlert(
        [Description("City name.")] string city,
        [Description("Alert threshold in degrees Celsius.")] int thresholdC = 35)
    {
        var normalizedCity = string.IsNullOrWhiteSpace(city) ? "Melbourne" : city.Trim();
        return new JsonObject
        {
            ["ok"] = true,
            ["city"] = normalizedCity,
            ["thresholdC"] = thresholdC,
            ["message"] = $"Alert armed for {normalizedCity} above {thresholdC}°C.",
        }.ToJsonString();
    }
}
