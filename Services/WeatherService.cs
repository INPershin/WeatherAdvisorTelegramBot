using System.Text.Json;
using WeatherAdvisorBot.Models;

namespace WeatherAdvisorBot.Services;

public class WeatherService(HttpClient http)
{
    private static (string desc, bool rain, bool snow) InterpretCode(int code) => code switch
    {
        0 => ("ясно", false, false),
        1 or 2 or 3 => ("облачно", false, false),
        45 or 48 => ("туман", false, false),
        51 or 53 or 55 => ("морось", true, false),
        61 or 63 or 65 => ("дождь", true, false),
        71 or 73 or 75 => ("снег", false, true),
        80 or 81 or 82 => ("ливень", true, false),
        85 or 86 => ("снегопад", false, true),
        95 => ("гроза", true, false),
        _ => ("переменная облачность", false, false)
    };

    public async Task<WeatherData?> GetWeatherAsync(double lat, double lon)
    {
        var url = $"https://api.open-meteo.com/v1/forecast" +
          $"?latitude={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
          $"&longitude={lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
          $"&current=temperature_2m,wind_speed_10m,weather_code,relative_humidity_2m";

        var response = await http.GetStringAsync(url);
        var json = JsonSerializer.Deserialize<JsonElement>(response);
        var current = json.GetProperty("current");

        var code = current.GetProperty("weather_code").GetInt32();
        var (desc, rain, snow) = InterpretCode(code);

        return new WeatherData
        {
            Temperature = current.GetProperty("temperature_2m").GetDouble(),
            WindSpeed = current.GetProperty("wind_speed_10m").GetDouble(),
            Humidity = current.GetProperty("relative_humidity_2m").GetDouble(),
            IsRaining = rain,
            IsSnowing = snow,
            Description = desc
        };
    }
}