using TrafficControlSystem.Contracts;

namespace TrafficControlSystem.Entities;

/// <summary>One speeding event, with all of its photographs.</summary>
public class Violation : AuditableEntity
{
    /// <summary>Created by the devices and shared by every report of the same event.</summary>
    public string? EventId { get; set; }

    public int LaneId { get; set; }
    public Lane? Lane { get; set; }

    /// <summary>
    /// Measured speed in km/h. Null if a photo arrived without an intact measurement.
    /// Records from before event IDs existed hold a placeholder 0.
    /// </summary>
    public double? Speed { get; set; }
    public int? SpeedLimit { get; set; }
    public string? VehicleNumber { get; set; }

    public DateTime ViolationTime { get; set; }
    /// <summary>False when the device clock was not set and ViolationTime is the time of receipt.</summary>
    public bool ViolationTimeFromDevice { get; set; }

    /// <summary>Only used by records from before ViolationImage existed.</summary>
    public string? ImageUrl { get; set; }
    public List<ViolationImage> Images { get; set; } = new();
}
