namespace TrafficControlSystem.Entities;

public class ViolationImage
{
    public int Id { get; set; }
    public int ViolationId { get; set; }
    /// <summary>Position within the event, starting at 1.</summary>
    public int ImageIndex { get; set; }
    public string ImageUrl { get; set; } = "";
    /// <summary>When the camera took the photo, if its clock was set.</summary>
    public DateTime? CapturedAt { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
}
