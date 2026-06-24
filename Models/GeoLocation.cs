using System;
using System.Collections.Generic;
using System.Text;

namespace WeatherAdvisorBot.Models;

public class GeoLocation
{
    public double Lat { get; set; }
    public double Lon { get; set; }
    public string DisplayName { get; set; } = "";
}
