namespace TrafficControlSystem.Models.DTOs;

public class HourlyTrafficDto
{
    public DateTime HourUtc { get; set; }
    public int LaneId { get; set; }
    public long Arrivals { get; set; }
}

public class HourlyViolationsDto
{
    public DateTime HourUtc { get; set; }
    public int LaneId { get; set; }
    public int Violations { get; set; }
    /// <summary>How many of those have a measured speed.</summary>
    public int Measured { get; set; }
    public double? AverageSpeed { get; set; }
    public double? HighestSpeed { get; set; }
}

public class ReportResponse : BaseResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public ICollection<HourlyTrafficDto> Traffic { get; set; } = new List<HourlyTrafficDto>();
    public ICollection<HourlyViolationsDto> Violations { get; set; } = new List<HourlyViolationsDto>();
}
