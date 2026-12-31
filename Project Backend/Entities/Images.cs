using TrafficControlSystem.Contracts;

namespace TrafficControlSystem.Entities;

/// <summary>A general lane image. Violation evidence is stored in ViolationImage.</summary>
public class Images : AuditableEntity
{
    public int LaneId { get; set; }
    public string ImageUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
