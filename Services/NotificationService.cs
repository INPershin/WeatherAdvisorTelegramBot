using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using WeatherAdvisorBot.Models;

namespace WeatherAdvisorBot.Services;

public class NotificationService(
    ITelegramBotClient bot,
    WeatherService weather,
    AiAdvisorService ai)
{
    private readonly Dictionary<long, (int Hour, double Lat, double Lon, string City)> _subscriptions = new();

    public void Subscribe(long chatId, int hour, double lat, double lon, string city)
    {
        _subscriptions[chatId] = (hour, lat, lon, city);
    }

    public void Unsubscribe(long chatId)
    {
        _subscriptions.Remove(chatId);
    }

    public bool IsSubscribed(long chatId) => _subscriptions.ContainsKey(chatId);

    public async Task StartAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var now = DateTime.Now;
            foreach (var (chatId, sub) in _subscriptions)
            {
                if (now.Hour == sub.Hour && now.Minute == 0)
                {
                    try
                    {
                        var weatherData = await weather.GetWeatherAsync(sub.Lat, sub.Lon);
                        if (weatherData is null) continue;

                        var advice = await ai.GetAdviceAsync(weatherData, sub.City);
                        var precipitation = weatherData.IsSnowing ? "❄️ снег"
                                          : weatherData.IsRaining ? "🌧 дождь"
                                          : "нет";

                        var card = $"""
                            🔔 Cводка для {sub.City}

                            🌡 Температура: {weatherData.Temperature:F1}°C
                            💨 Ветер: {weatherData.WindSpeed:F0} км/ч
                            💧 Влажность: {weatherData.Humidity:F0}%
                            🌂 Осадки: {precipitation}
                            ☁️ Описание погоды: {weatherData.Description}

                            Как одеться:
                            {advice}
                            """;

                        await bot.SendMessage(chatId, card, cancellationToken: ct);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Ошибка уведомления для {chatId}: {ex.Message}");
                    }
                }
            }
            var delay = 60 - DateTime.Now.Second;
            await Task.Delay(TimeSpan.FromSeconds(delay), ct);
        }
    }
}