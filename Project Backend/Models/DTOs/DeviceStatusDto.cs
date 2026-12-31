using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace TrafficControlSystem.Models.DTOs;

public class ControllerStatusDto
{
    [Range(0, 65535)]
    public int BootId { get; set; }
    public long Cycle { get; set; }
    [Required, RegularExpression("^(green|yellow|all_red)$")]
    public string Phase { get; set; } = "";
    [Range(0, 600000)]
    public int PhaseDurationMs { get; set; }
    /// <summary>The lane showing green or yellow. Null while every lane is red.</summary>
    [Range(1, TrafficRules.LaneCount)]
    public int? ActiveLaneId { get; set; }
    public bool NanoAOnline { get; set; }
    public bool NanoBOnline { get; set; }
    public long RejectedMessages { get; set; }
    public int WifiRssi { get; set; }
    public long UptimeSeconds { get; set; }
    public bool ClockSynced { get; set; }
    [Required, MinLength(TrafficRules.LaneCount), MaxLength(TrafficRules.LaneCount)]
    public List<ControllerLaneDto> Lanes { get; set; } = new();
}

public class ControllerLaneDto
{
    [Range(1, TrafficRules.LaneCount)]
    public int LaneId { get; set; }
    [Range(1, TrafficRules.LaneCount)]
    public int PriorityRank { get; set; }
    /// <summary>Vehicles that decided this cycle's ranking.</summary>
    [Range(0, uint.MaxValue)]
    public long CycleCount { get; set; }
    /// <summary>Vehicles waiting to count towards the next ranking.</summary>
    [Range(0, uint.MaxValue)]
    public long PendingCount { get; set; }
    public bool SensorAOk { get; set; }
    public bool SensorBOk { get; set; }
}

public class CameraStatusDto
{
    [Range(1, TrafficRules.LaneCount)]
    public int LaneId { get; set; }
    public bool CameraReady { get; set; }
    public bool SdReady { get; set; }
    public bool ClockSynced { get; set; }
    public long PendingUploads { get; set; }
    public int WifiRssi { get; set; }
    public long UptimeSeconds { get; set; }
}

public class DeviceStatusDto
{
    public string DeviceId { get; set; } = "";
    /// <summary>Null if the device has never reported.</summary>
    public DateTime? LastSeenAt { get; set; }
    public JsonElement? Report { get; set; }
}

public class DeviceStatusResponse : BaseResponse
{
    /// <summary>Lets a client judge how old each report is without trusting its own clock.</summary>
    public DateTime ServerTime { get; set; } = DateTime.UtcNow;
    public ICollection<DeviceStatusDto> Devices { get; set; } = new List<DeviceStatusDto>();
}
