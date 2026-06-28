using System.Text;
using System.Text.Json;
using WeatherAdvisorBot.Models;

namespace WeatherAdvisorBot.Services;

public class WeatherService(HttpClient http, string apiKey)
{
    private const string ApiUrl = "https://api.weather.yandex.ru/graphql/query";

    private static (string desc, bool rain, bool snow) InterpretCondition(string condition) => condition switch
    {
        "CLEAR" => ("ясно", false, false),
        "PARTLY_CLOUDY" => ("малооблачно", false, false),
        "CLOUDY" => ("облачно", false, false),
        "OVERCAST" => ("пасмурно", false, false),
        "LIGHT_RAIN" => ("небольшой дождь", true, false),
        "RAIN" => ("дождь", true, false),
        "HEAVY_RAIN" => ("сильный дождь", true, false),
        "SHOWERS" => ("ливень", true, false),
        "LIGHT_SNOW" => ("небольшой снег", false, true),
        "SNOW" => ("снег", false, true),
        "SNOWFALL" => ("снегопад", false, true),
        "SLEET" => ("дождь со снегом", true, true),
        "HAIL" => ("град", true, false),
        "THUNDERSTORM" => ("гроза", true, false),
        "THUNDERSTORM_WITH_RAIN" => ("гроза с дождём", true, false),
        "THUNDERSTORM_WITH_HAIL" => ("гроза с градом", true, false),
        _ => ("переменная облачность", false, false)
    };

    public async Task<WeatherData?> GetWeatherAsync(double lat, double lon)
    {
        var query = $$"""
            {
              weatherByPoint(request: { lat: {{lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, lon: {{lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }) {
                now {
                  temperature
                  humidity
                  windSpeed
                  condition
                  pressure
                }
              }
            }
            """;

        var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl);
        request.Headers.Add("X-Yandex-Weather-Key", apiKey);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { query }),
            Encoding.UTF8,
            "application/json"
        );

        var response = await http.SendAsync(request);
        var json = await response.Content.ReadAsStringAsync();

        Console.WriteLine($"Yandex Weather: {json}");

        var parsed = JsonSerializer.Deserialize<JsonElement>(json);

        if (!parsed.TryGetProperty("data", out var data)) return null;

        var now = data
            .GetProperty("weatherByPoint")
            .GetProperty("now");

        var condition = now.GetProperty("condition").GetString() ?? "CLEAR";
        var (desc, rain, snow) = InterpretCondition(condition);

        return new WeatherData
        {
            Temperature = now.GetProperty("temperature").GetDouble(),
            WindSpeed = now.GetProperty("windSpeed").GetDouble(),
            Humidity = now.GetProperty("humidity").GetDouble(),
            Pressure = now.GetProperty("pressure").GetInt32(),
            IsRaining = rain,
            IsSnowing = snow,
            Description = desc
        };
    }
}