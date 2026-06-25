using System.Text.Json;
using WeatherAdvisorBot.Models;

namespace WeatherAdvisorBot.Services;

public class GeocodingService(HttpClient http)
{
    public async Task<string?> GetLocationByCoordinatesAsync(double lat, double lon)
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WeatherAdvisorBot/1.0");

        var url = $"https://nominatim.openstreetmap.org/reverse" +
                  $"?lat={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                  $"&lon={lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                  $"&format=json&addressdetails=1";

        var response = await http.GetStringAsync(url);
        var json = JsonSerializer.Deserialize<JsonElement>(response);

        if (!json.TryGetProperty("address", out var address)) return null;

        foreach (var key in new[] { "city", "town", "village", "hamlet", "municipality" })
        {
            if (address.TryGetProperty(key, out var val))
                return val.GetString();
        }

        return null;
    }
    public async Task<GeoLocation?> GetLocationAsync(string cityName)
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WeatherAdvisorBot/1.0");

        var url = $"https://nominatim.openstreetmap.org/search" +
                  $"?q={Uri.EscapeDataString(cityName)}" +
                  $"&format=json&limit=1&featuretype=city&addressdetails=1";

        var response = await http.GetStringAsync(url);
        var results = JsonSerializer.Deserialize<JsonElement[]>(response);

        if (results is null || results.Length == 0) return null;

        var first = results[0];

        var type = first.TryGetProperty("type", out var t) ? t.GetString() : "";
        var validTypes = new[] { "city", "town", "village", "hamlet", "municipality", "administrative" };
        if (!validTypes.Contains(type)) return null;

        var importance = first.TryGetProperty("importance", out var imp) ? imp.GetDouble() : 0;
        if (importance < 0.4) return null;

        return new GeoLocation
        {
            Lat = double.Parse(
                first.GetProperty("lat").GetString()!,
                System.Globalization.CultureInfo.InvariantCulture),
            Lon = double.Parse(
                first.GetProperty("lon").GetString()!,
                System.Globalization.CultureInfo.InvariantCulture),
            DisplayName = first.GetProperty("display_name").GetString() ?? cityName
        };
    }
}