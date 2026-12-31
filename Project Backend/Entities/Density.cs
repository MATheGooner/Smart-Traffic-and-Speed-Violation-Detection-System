using TrafficControlSystem.Contracts;

namespace TrafficControlSystem.Entities;

/// <summary>Traffic counted in one lane over one signal cycle.</summary>
public class TrafficDensity : AuditableEntity
{
    public int LaneId { get; set; }

    /// <summary>Running vehicle total reported by the device. Not a percentage.</summary>
    public int Density { get; set; }

    /// <summary>Vehicles that arrived since the previous cycle. Null on old records.</summary>
    public int? Arrivals { get; set; }
    public double? IntervalSeconds { get; set; }
    /// <summary>1 = busiest lane, served first.</summary>
    public int? PriorityRank { get; set; }
    /// <summary>Identifies the cycle, so that a repeated upload is recognised.</summary>
    public string? CycleId { get; set; }

    public DateTime Date { get; set; }
    /// <summary>False when the device clock was not set and Date is the time of receipt.</summary>
    public bool DateFromDevice { get; set; }

    public string? traffic_status { get; set; }
    public int? density_percentage { get; set; }
}
