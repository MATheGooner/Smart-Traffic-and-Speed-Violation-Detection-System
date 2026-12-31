using System.ComponentModel.DataAnnotations;

namespace TrafficControlSystem.Models.DTOs;

/// <summary>A single lane reading. The controller now uses RecordCycleDto instead.</summary>
public class CreateTrafficDensityDto
{
    [Range(1, TrafficRules.LaneCount)]
    public int LaneId { get; set; }
    [Range(0, int.MaxValue)]
    public int Density { get; set; }
    [StringLength(30)]
    public string? traffic_status { get; set; }
    [Range(0, 100)]
    public int? density_percentage { get; set; }
    public DateTime? Date { get; set; }
}

/// <summary>All four lanes at the start of one signal cycle.</summary>
public class RecordCycleDto : IValidatableObject
{
    [Required, RegularExpression(@"^C\d{5}-\d{1,10}$")]
    public string CycleId { get; set; } = "";
    [Range(0, 86400)]
    public double IntervalSeconds { get; set; }
    public DateTime? Date { get; set; }
    [Required]
    public List<CycleLaneDto> Lanes { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var expected = Enumerable.Range(1, TrafficRules.LaneCount).ToList();
        if (!Lanes.Select(x => x.LaneId).OrderBy(x => x).SequenceEqual(expected))
            yield return new ValidationResult("Each lane must appear exactly once.", new[] { nameof(Lanes) });
        if (!Lanes.Select(x => x.PriorityRank).OrderBy(x => x).SequenceEqual(expected))
            yield return new ValidationResult("Each priority rank must appear exactly once.", new[] { nameof(Lanes) });
    }
}

public class CycleLaneDto
{
    public int LaneId { get; set; }
    [Range(0, 1_000_000)]
    public int Arrivals { get; set; }
    [Range(0, int.MaxValue)]
    public int TotalCount { get; set; }
    public int PriorityRank { get; set; }
}

public class GetTrafficDensityDto
{
    public int Id { get; set; }
    public int LaneId { get; set; }
    /// <summary>Running vehicle total. Not a percentage.</summary>
    public int Density { get; set; }
    public int? Arrivals { get; set; }
    public double? IntervalSeconds { get; set; }
    public int? PriorityRank { get; set; }
    public string? CycleId { get; set; }
    public DateTime Date { get; set; }
    public bool DateFromDevice { get; set; }
    public string? traffic_status { get; set; }
    public int? density_percentage { get; set; }
}

public class TrafficDensitysResponse : PagedResponse
{
    public ICollection<GetTrafficDensityDto> TrafficDensitys { get; set; } = new List<GetTrafficDensityDto>();
}

public class PageQuery
{
    [Range(1, 1_000_000)]
    public int Page { get; set; } = 1;
    [Range(1, 200)]
    public int PageSize { get; set; } = 50;
    [Range(1, TrafficRules.LaneCount)]
    public int? LaneId { get; set; }
    public DateTime? From { get; set; }
    /// <summary>Exclusive.</summary>
    public DateTime? To { get; set; }
}
