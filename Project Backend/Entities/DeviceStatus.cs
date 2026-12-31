namespace TrafficControlSystem.Entities;

/// <summary>The latest status report from one device.</summary>
public class DeviceStatus
{
    public string DeviceId { get; set; } = "";
    public DateTime LastSeenAt { get; set; }
    public string StatusJson { get; set; } = "{}";
}
