using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

namespace TrafficControlSystem.Controllers;

[Route("TrafficControlSystem/[controller]")]
[ApiController]
[Authorize(Policy = Policies.Dashboard)]
public class LaneController : ControllerBase
{
    private readonly ILaneService _laneService;

    public LaneController(ILaneService laneService)
    {
        _laneService = laneService;
    }

    // POST : AddLane
    [HttpPost("CreateLane")]
    public async Task<IActionResult> CreateLane(CreateLaneDto createLaneDto)
    {
        var lane = await _laneService.CreateLane(createLaneDto);
        return lane.Status ? Ok(lane) : BadRequest(lane);
    }

    // PUT : UpdateLane
    [HttpPut("UpdateLane")]
    public async Task<IActionResult> UpdateLane(UpdateLaneDto updateLaneDto)
    {
        var lane = await _laneService.UpdateLane(updateLaneDto);
        return lane.Status ? Ok(lane) : BadRequest(lane);
    }

    // GET : GetAllLanes
    [HttpGet("GetAllLanes")]
    public async Task<IActionResult> GetAllLanes()
    {
        return Ok(await _laneService.GetAllLanes());
    }
}
