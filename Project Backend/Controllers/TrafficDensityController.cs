using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

namespace TrafficControlSystem.Controllers;

[Route("TrafficControlSystem/[controller]")]
[ApiController]
public class TrafficDensityController : ControllerBase
{
    private readonly ITrafficDensityService _trafficDensityService;

    public TrafficDensityController(ITrafficDensityService trafficDensityService)
    {
        _trafficDensityService = trafficDensityService;
    }

    // POST : AddTrafficDensity
    [HttpPost("CreateTrafficDensity")]
    [Authorize(Policy = Policies.Controller)]
    public async Task<IActionResult> CreateTrafficDensity(CreateTrafficDensityDto createTrafficDensityDto)
    {
        return Ok(await _trafficDensityService.CreateTrafficDensity(createTrafficDensityDto));
    }

    // POST : all four lanes at the start of a signal cycle
    [HttpPost("RecordCycle")]
    [Authorize(Policy = Policies.Controller)]
    public async Task<IActionResult> RecordCycle(RecordCycleDto cycle)
    {
        return Ok(await _trafficDensityService.RecordCycle(cycle));
    }

    // GET : newest first
    [HttpGet("GetAllTrafficDensitys")]
    [Authorize(Policy = Policies.Dashboard)]
    public async Task<IActionResult> GetAllTrafficDensitys([FromQuery] PageQuery query)
    {
        return Ok(await _trafficDensityService.GetAllTrafficDensitys(query));
    }
}
