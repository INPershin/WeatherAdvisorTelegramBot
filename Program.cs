using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using WeatherAdvisorBot.Services;

DotNetEnv.Env.Load();
var tgToken = Environment.GetEnvironmentVariable("TG_TOKEN")
    ?? throw new Exception("Укажите TG_TOKEN");

var openRouterKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")
    ?? throw new Exception("Укажите OPENROUTER_API_KEY");

var yandexKey = Environment.GetEnvironmentVariable("YANDEX_WEATHER_KEY")
    ?? throw new Exception("Укажите YANDEX_WEATHER_KEY");

var bot = new TelegramBotClient(tgToken);

await bot.SetMyCommands(new[]
{
    new BotCommand { Command = "start", Description = "Запустить бота" },
    new BotCommand { Command = "wardrobe", Description = "Указать свой гардероб" },
    new BotCommand { Command = "mywardrobe", Description = "Посмотреть текущий гардероб" },
    new BotCommand { Command = "notify", Description = "Настроить уведомления" },
    new BotCommand { Command = "stopnotify", Description = "Отключить уведомления" },
});
var http = new HttpClient();
var geo = new GeocodingService(http);
var weather = new WeatherService(http, yandexKey);
var ai = new AiAdvisorService(http, openRouterKey);
var storage = new StorageService();
var notifications = new NotificationService(bot, weather, ai, storage);
var _lastLocation = new Dictionary<long, (double Lat, double Lon, string City)>();
var _awaitingWardrobe = new HashSet<long>();
var cts = new CancellationTokenSource();
_ = notifications.StartAsync(cts.Token);

Console.WriteLine("Бот запущен...");

await bot.ReceiveAsync(
    updateHandler: HandleUpdateAsync,
    errorHandler: (_, ex, _) => { Console.WriteLine(ex); return Task.CompletedTask; },
    receiverOptions: new ReceiverOptions { AllowedUpdates = [UpdateType.Message] },
    cancellationToken: cts.Token
);

async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct)
{
    if (update.Message?.Location is { } location)
    {
        var chatId = update.Message.Chat.Id;
        await botClient.SendChatAction(chatId, ChatAction.Typing, cancellationToken: ct);

        var weatherData = await weather.GetWeatherAsync(location.Latitude, location.Longitude);
        if (weatherData is null)
        {
            await botClient.SendMessage(chatId, "❌ Не удалось получить погоду.", cancellationToken: ct);
            return;
        }

        var geoResult = await geo.GetLocationByCoordinatesAsync(location.Latitude, location.Longitude);
        var cityName = geoResult ?? $"{location.Latitude:F2}, {location.Longitude:F2}";
        await SendWeatherCard(botClient, chatId, weatherData, cityName, ct);
        return;
    }

    if (update.Message?.Text is not { } text) return;

    var id = update.Message.Chat.Id;

    if (text == "/start")
    {
        var keyboard = new ReplyKeyboardMarkup(new[]
        {
            new[] { KeyboardButton.WithRequestLocation("📍 Определить моё местоположение") },
        })
        { ResizeKeyboard = true };

        await botClient.SendMessage(id,
            "👋 Привет! Я погодный советник на базе ИИ.\n\nВведи название города или нажми кнопку ниже.",
            replyMarkup: keyboard,
            cancellationToken: ct);
        return;
    }

    if (text == "/wardrobe")
    {
        _awaitingWardrobe.Add(id);
        await botClient.SendMessage(id,
            "👔 Перечисли вещи из своего гардероба через запятую.\n\nНапример: куртка, свитер, зонт, кроссовки, шапка, перчатки",
            cancellationToken: ct);
        return;
    }

    if (_awaitingWardrobe.Contains(id))
    {
        storage.SetWardrobe(id, text);
        _awaitingWardrobe.Remove(id);
        await botClient.SendMessage(id,
            $"✅ Гардероб сохранён! Теперь буду советовать только из твоих вещей.\n\n👗 Твои вещи: {text}",
            cancellationToken: ct);
        return;
    }

    if (text == "/mywardrobe")
    {
        var current = storage.GetWardrobe(id);
        if (current is not null)
        {
            await botClient.SendMessage(id,
                $"👔 Твой текущий гардероб:\n{current}\n\nЧтобы обновить — напиши /wardrobe",
                cancellationToken: ct);
        }
        else
        {
            await botClient.SendMessage(id,
                "👔 Гардероб не задан. Напиши /wardrobe чтобы указать вещи.",
                cancellationToken: ct);
        }
        return;
    }

    if (text == "/notify")
    {
        await botClient.SendMessage(id,
            "🔔 В какое время присылать сводку? Введи час от 0 до 23 (например: 7)",
            cancellationToken: ct);
        return;
    }

    if (text == "/stopnotify")
    {
        notifications.Unsubscribe(id);
        await botClient.SendMessage(id, "🔕 Уведомления отключены.", cancellationToken: ct);
        return;
    }

    if (int.TryParse(text, out var hour) && hour is >= 0 and <= 23)
    {
        if (!_lastLocation.TryGetValue(id, out var loc))
        {
            await botClient.SendMessage(id,
                "⚠️ Сначала запроси погоду для какого-нибудь города, потом настрой уведомления.",
                cancellationToken: ct);
            return;
        }

        notifications.Subscribe(id, hour, loc.Lat, loc.Lon, loc.City);
        await botClient.SendMessage(id,
            $"✅ Буду присылать сводку в {hour:D2}:00 для {loc.City}.\nОтключить: /stopnotify",
            cancellationToken: ct);
        return;
    }

    await botClient.SendChatAction(id, ChatAction.Typing, cancellationToken: ct);

    var geoLocation = await geo.GetLocationAsync(text);
    if (geoLocation is null)
    {
        await botClient.SendMessage(id, "❌ Город не найден. Попробуй ещё раз.", cancellationToken: ct);
        return;
    }

    var wd = await weather.GetWeatherAsync(geoLocation.Lat, geoLocation.Lon);
    if (wd is null)
    {
        await botClient.SendMessage(id, "❌ Не удалось получить погоду. Попробуй позже.", cancellationToken: ct);
        return;
    }

    _lastLocation[id] = (geoLocation.Lat, geoLocation.Lon, geoLocation.DisplayName);

    await SendWeatherCard(botClient, id, wd, geoLocation.DisplayName, ct);
}

async Task SendWeatherCard(ITelegramBotClient botClient, long chatId,
    WeatherAdvisorBot.Models.WeatherData w, string cityName, CancellationToken ct)
{
    var wardrobe = storage.GetWardrobe(chatId);
    var advice = await ai.GetAdviceAsync(w, cityName, wardrobe);
    var precipitation = w.IsSnowing ? "❄️ снег"
                      : w.IsRaining ? "🌧 дождь"
                      : "нет";

    var card = $"""
        📍 {cityName}

        🌡 Температура: {w.Temperature:F1}°C
        💨 Ветер: {w.WindSpeed:F0} м/с
        💧 Влажность: {w.Humidity:F0}%
        🌂 Осадки: {precipitation}
        🔵 Давление: {w.Pressure} мм рт. ст.
        ☁️ Описание: {w.Description}

        Как одеться:
        {advice}

        🔔 Настроить уведомления для этого города: /notify
        """;

    await botClient.SendMessage(chatId, card, cancellationToken: ct);
}