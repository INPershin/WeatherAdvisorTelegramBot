using System.Text;
using System.Text.Json;
using WeatherAdvisorBot.Models;

namespace WeatherAdvisorBot.Services;

public class AiAdvisorService(HttpClient http, string apiKey)
{
    private const string ApiUrl = "https://openrouter.ai/api/v1/chat/completions";

    public async Task<string> GetAdviceAsync(WeatherData w, string cityName)
    {
        var prompt = $"""
            Ты — погодный советник. Пользователь находится в городе {cityName}.

            Текущая погода:
            - Температура: {w.Temperature:F1}°C
            - Ветер: {w.WindSpeed:F0} км/ч
            - Влажность: {w.Humidity:F0}%
            - Осадки: {(w.IsSnowing ? "снег" : w.IsRaining ? "дождь" : "нет")}
            - Описание: {w.Description}

            Дай короткий совет по одежде (3-5 предложений, без лишних вступлений).
            Используй эмодзи. Упомяни конкретные вещи которые стоит надеть или взять с собой.
            Если есть риск для здоровья — предупреди.
            Лучше всего по структуре: одежда для вверха (куртки, футболки и прочее), одежда для низа, аксессуары.
            Не пытайся форматировать текстым (сделать жирным, подчеркнуть).
            """;

        var body = new
        {
            model = "google/gemma-4-31b-it:free",
            messages = new[]
            {
                new { role = "user", content = prompt }
            }
        };

        var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl);
        request.Headers.Add("Authorization", $"Bearer {apiKey}");
        request.Headers.Add("HTTP-Referer", "https://weatheradvisorbot");
        request.Content = new StringContent(
            JsonSerializer.Serialize(body),
            Encoding.UTF8,
            "application/json"
        );

        var response = await http.SendAsync(request);
        var json = await response.Content.ReadAsStringAsync();

        var parsed = JsonSerializer.Deserialize<JsonElement>(json);

        if (!parsed.TryGetProperty("choices", out var choices))
        {
            return $"Ошибка";
        }
        return choices[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? "Не удалось получить рекомендацию.";
    }
}