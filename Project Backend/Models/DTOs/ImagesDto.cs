using System.ComponentModel.DataAnnotations;

namespace TrafficControlSystem.Models.DTOs;

public class CreateImageDto
{
    [Range(1, TrafficRules.LaneCount)]
    public int LaneId { get; set; }
    public IFormFile ImageFile { get; set; } = null!;
}

public class GetImageDto
{
    public int Id { get; set; }
    public int LaneId { get; set; }
    public string ImageUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class ImagesResponse : BaseResponse
{
    public ICollection<GetImageDto> Images { get; set; } = new List<GetImageDto>();
}
