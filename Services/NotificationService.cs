using Telegram.Bot;
using WeatherAdvisorBot.Services;

public class NotificationService(
    ITelegramBotClient bot,
    WeatherService weather,
    AiAdvisorService ai,
    StorageService storage)
{
    public void Subscribe(long chatId, int hour, double lat, double lon, string city)
    {
        storage.SetNotification(chatId, hour, lat, lon, city);
    }

    public void Unsubscribe(long chatId)
    {
        storage.RemoveNotification(chatId);
    }

    public bool IsSubscribed(long chatId) => storage.GetNotification(chatId) is not null;

    public async Task StartAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var now = DateTime.Now;
            foreach (var (chatId, sub) in storage.GetAllNotifications())
            {
                if (now.Hour == sub.Hour && now.Minute == 0)
                {
                    try
                    {
                        var weatherData = await weather.GetWeatherAsync(sub.Lat, sub.Lon);
                        if (weatherData is null) continue;

                        var wardrobe = storage.GetWardrobe(chatId);
                        var advice = await ai.GetAdviceAsync(weatherData, sub.City, wardrobe);
                        var precipitation = weatherData.IsSnowing ? "❄️ снег"
                                          : weatherData.IsRaining ? "🌧 дождь"
                                          : "✅ нет";

                        var card = $"""
                            🔔 Cводка для {sub.City}

                            🌡 Температура: {weatherData.Temperature:F1}°C
                            💨 Ветер: {weatherData.WindSpeed:F0} м/с
                            💧 Влажность: {weatherData.Humidity:F0}%
                            🌂 Осадки: {precipitation}
                            🔵 Давление: {weatherData.Pressure} мм рт. ст.
                            ☁️ Описание: {weatherData.Description}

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