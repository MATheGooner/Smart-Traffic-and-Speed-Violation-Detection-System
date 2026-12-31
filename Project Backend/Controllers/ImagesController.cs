using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

namespace TrafficControlSystem.Controllers;

[Route("TrafficControlSystem/[controller]")]
[ApiController]
public class ImagesController : ControllerBase
{
    private readonly IImageService _imagesService;

    public ImagesController(IImageService imagesService)
    {
        _imagesService = imagesService;
    }

    // POST : AddImages
    [HttpPost("CreateImages")]
    [Authorize(Policy = Policies.Camera)]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> CreateImages([FromForm] CreateImageDto createImagesDto)
    {
        if (!User.MayReportLane(createImagesDto.LaneId)) return Forbid();
        var images = await _imagesService.CreateImage(createImagesDto);
        return images.Status ? Ok(images) : BadRequest(images);
    }

    // GET : GetRecentImages
    [HttpGet("GetRecentImages")]
    [Authorize(Policy = Policies.Dashboard)]
    public async Task<IActionResult> GetRecentImages()
    {
        return Ok(await _imagesService.GetRecentImages());
    }
}
