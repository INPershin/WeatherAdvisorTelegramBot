namespace WeatherAdvisorBot.Models;

public class WeatherData
{
    public double Temperature { get; set; }
    public double WindSpeed { get; set; }
    public bool IsRaining { get; set; }
    public bool IsSnowing { get; set; }
    public string Description { get; set; } = "";
    public double Humidity { get; set; }
    public int Pressure { get; set; }
}