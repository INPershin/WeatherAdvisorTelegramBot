using System.Text.Json;

namespace WeatherAdvisorBot.Services;

public class UserData
{
    public string? Wardrobe { get; set; }
    public NotificationSub? Notification { get; set; }
}

public class NotificationSub
{
    public int Hour { get; set; }
    public double Lat { get; set; }
    public double Lon { get; set; }
    public string City { get; set; } = "";
}

public class StorageService
{
    private readonly string _path = "userdata.json";
    private Dictionary<long, UserData> _data = new();

    public StorageService()
    {
        Load();
    }

    private void Load()
    {
        if (!File.Exists(_path)) return;
        var json = File.ReadAllText(_path);
        _data = JsonSerializer.Deserialize<Dictionary<long, UserData>>(json) ?? new();
    }

    private void Save()
    {
        File.WriteAllText(_path, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }));
    }

    public string? GetWardrobe(long chatId)
    {
        _data.TryGetValue(chatId, out var user);
        return user?.Wardrobe;
    }

    public void SetWardrobe(long chatId, string wardrobe)
    {
        if (!_data.ContainsKey(chatId)) _data[chatId] = new();
        _data[chatId].Wardrobe = wardrobe;
        Save();
    }

    public NotificationSub? GetNotification(long chatId)
    {
        _data.TryGetValue(chatId, out var user);
        return user?.Notification;
    }

    public void SetNotification(long chatId, int hour, double lat, double lon, string city)
    {
        if (!_data.ContainsKey(chatId)) _data[chatId] = new();
        _data[chatId].Notification = new NotificationSub { Hour = hour, Lat = lat, Lon = lon, City = city };
        Save();
    }

    public void RemoveNotification(long chatId)
    {
        if (!_data.ContainsKey(chatId)) return;
        _data[chatId].Notification = null;
        Save();
    }

    public IEnumerable<(long ChatId, NotificationSub Sub)> GetAllNotifications()
    {
        return _data
            .Where(x => x.Value.Notification != null)
            .Select(x => (x.Key, x.Value.Notification!));
    }
}