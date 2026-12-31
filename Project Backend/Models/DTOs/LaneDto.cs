using System.ComponentModel.DataAnnotations;
using TrafficControlSystem.Models.Emums;

namespace TrafficControlSystem.Models.DTOs;

public class CreateLaneDto
{
    [Required, StringLength(60, MinimumLength = 1)]
    public string Name { get; set; } = "";
    public int MaxSpeed { get; set; } = TrafficRules.SpeedLimitKmh;
    [EnumDataType(typeof(LaneDensity))]
    public LaneDensity Density { get; set; } = LaneDensity.Low;
}

public class UpdateLaneDto : CreateLaneDto
{
    public int Id { get; set; }
}

public class GetLaneDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int MaxSpeed { get; set; }
    public LaneDensity Density { get; set; }
}

public class LanesResponse : BaseResponse
{
    public ICollection<GetLaneDto> Lanes { get; set; } = new List<GetLaneDto>();
}
