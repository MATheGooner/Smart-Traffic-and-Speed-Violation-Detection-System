using TrafficControlSystem.Models;

namespace TrafficControlSystem.Implementation.Services;

/// <summary>Decides whether a time sent by a device can be believed.</summary>
public static class DeviceTime
{
    private static readonly DateTime Earliest = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Records this far apart cannot belong to the same event.</summary>
    public static readonly TimeSpan SameEventWindow = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Returns the device's time if it is plausible. Otherwise returns the current time and
    /// false, so that the time of receipt is never mistaken for the time of the event.
    /// </summary>
    public static (DateTime Time, bool FromDevice) Resolve(DateTime? reported)
    {
        var now = DateTime.UtcNow;
        if (reported.HasValue)
        {
            var utc = UtcDateTimeConverter.ToUtc(reported.Value);
            if (utc >= Earliest && utc <= now.AddMinutes(10)) return (utc, true);
        }
        return (now, false);
    }
}
