namespace TrafficControlSystem;

/// <summary>Fixed facts about the physical system. They must match the firmware.</summary>
public static class TrafficRules
{
    public const int LaneCount = 4;

    /// <summary>Set in the Nano firmware (lane_sensing.h). The backend cannot change it.</summary>
    public const int SpeedLimitKmh = 20;

    /// <summary>The largest speed the devices can report.</summary>
    public const double MaxPlausibleSpeedKmh = 200;
}
