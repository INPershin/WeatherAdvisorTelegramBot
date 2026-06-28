using System.Text;
using System.Text.Json;
using WeatherAdvisorBot.Models;

namespace WeatherAdvisorBot.Services;

public class AiAdvisorService(HttpClient http, string apiKey)
{
    private const string ApiUrl = "https://openrouter.ai/api/v1/chat/completions";

    public async Task<string> GetAdviceAsync(WeatherData w, string cityName, string? wardrobe = null)
    {
        var wardrobeSection = wardrobe is not null
        ? $"\nДоступные вещи в гардеробе пользователя: {wardrobe}\nСоветуй ТОЛЬКО из этих вещей. " +
        $"Другие вещи рассматривай только в рекомендательном характере. То есть ты можешь посоветовать купить их."
        : "";
        var prompt = $"""
            Ты — погодный советник. Пользователь находится в городе {cityName}.

            Текущая погода:
            - Температура: {w.Temperature:F1}°C
            - Ветер: {w.WindSpeed:F1} м/с
            - Влажность: {w.Humidity:F0}%
            - Давление: {w.Pressure} мм рт. ст
            - Осадки: {(w.IsSnowing ? "снег" : w.IsRaining ? "дождь" : "нет")}
            - Описание: {w.Description}

            {wardrobeSection}
            Дай  совет по одежде (минимум воды, по делу только). Без вступлений и характеризации погоды.
            Используй эмодзи. Упомяни конкретные вещи которые стоит надеть или взять с собой.
            Если есть риск для здоровья — предупреди.
            Лучше всего по структуре: одежда для вверха (куртки, футболки и прочее), одежда для низа, аксессуары (зонты, шарфы и прочее).
            Не пытайся форматировать текстым (сделать жирным, подчеркнуть).
            """;

        var body = new
        {
            model = "google/gemma-4-26b-a4b-it:free",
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
        Console.WriteLine($"OpenRouter response: {json}");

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