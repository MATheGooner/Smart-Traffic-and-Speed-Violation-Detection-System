using System.ComponentModel.DataAnnotations;

namespace TrafficControlSystem.Models.DTOs;

/// <summary>What the controller and the cameras both report about one event.</summary>
public class ViolationReportDto : IValidatableObject
{
    /// <summary>For example L3-C00012-00045. See trigger_link.h in the firmware.</summary>
    [Required, RegularExpression(@"^L[1-4]-[CK]\d{5}-\d{5}$")]
    public string EventId { get; set; } = "";
    [Range(1, TrafficRules.LaneCount)]
    public int LaneId { get; set; }
    /// <summary>km/h. Left out when it was not measured, never guessed.</summary>
    [Range(0.01, TrafficRules.MaxPlausibleSpeedKmh)]
    public double? Speed { get; set; }
    [Range(1, 200)]
    public int? SpeedLimit { get; set; }
    /// <summary>Left out when the device clock is not set.</summary>
    public DateTime? ViolationTime { get; set; }
    [StringLength(20)]
    public string? VehicleNumber { get; set; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (EventId.Length > 1 && EventId[1] - '0' != LaneId)
            yield return new ValidationResult("The event ID belongs to a different lane.", new[] { nameof(EventId) });
        if (SpeedLimit.HasValue && SpeedLimit != TrafficRules.SpeedLimitKmh)
            yield return new ValidationResult($"The speed limit is {TrafficRules.SpeedLimitKmh} km/h.",
                new[] { nameof(SpeedLimit) });
        if (Speed <= TrafficRules.SpeedLimitKmh)
            yield return new ValidationResult("The speed does not exceed the limit.", new[] { nameof(Speed) });
    }
}

public class CreateViolationDto : ViolationReportDto
{
    /// <summary>Optional base64 JPEG. The cameras use UploadEvidence instead.</summary>
    public string? Image { get; set; }
}

/// <summary>Query values of UploadEvidence. The request body is the JPEG itself.</summary>
public class EvidenceDto : ViolationReportDto
{
    [Range(1, 10)]
    public int ImageIndex { get; set; } = 1;
    public DateTime? CapturedAt { get; set; }
}

public class ViolationQuery : PageQuery
{
    [Range(0, TrafficRules.MaxPlausibleSpeedKmh)]
    public double? MinSpeed { get; set; }
    /// <summary>Exclusive, so that neighbouring ranges never overlap.</summary>
    [Range(0, 1000)]
    public double? MaxSpeed { get; set; }
    /// <summary>"time" or "speed".</summary>
    [RegularExpression("^(time|speed)$")]
    public string Sort { get; set; } = "time";
    public bool Ascending { get; set; }
}

public class GetViolationImageDto
{
    public int ImageIndex { get; set; }
    public string ImageUrl { get; set; } = "";
    public DateTime? CapturedAt { get; set; }
}

public class GetViolationDto
{
    public int Id { get; set; }
    public string? EventId { get; set; }
    public int LaneId { get; set; }
    public string LaneName { get; set; } = "";
    public string? VehicleNumber { get; set; }
    /// <summary>km/h, or null if it was not measured.</summary>
    public double? Speed { get; set; }
    public int SpeedLimit { get; set; }
    public DateTime ViolationTime { get; set; }
    public bool ViolationTimeFromDevice { get; set; }
    public DateTime ReceivedAt { get; set; }
    public ICollection<GetViolationImageDto> Images { get; set; } = new List<GetViolationImageDto>();
}

public class ViolationsResponse : PagedResponse
{
    public ICollection<GetViolationDto> Violations { get; set; } = new List<GetViolationDto>();
}
