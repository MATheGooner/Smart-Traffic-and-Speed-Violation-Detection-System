using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Models;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

namespace TrafficControlSystem.Controllers;

[Route("TrafficControlSystem/[controller]")]
[ApiController]
[Authorize(Policy = Policies.Dashboard)]
public class ReportsController : ControllerBase
{
    private const int MaxDays = 92;

    private readonly ITrafficDensityRepo _trafficRepo;
    private readonly IViolationRepo _violationRepo;

    public ReportsController(ITrafficDensityRepo trafficRepo, IViolationRepo violationRepo)
    {
        _trafficRepo = trafficRepo;
        _violationRepo = violationRepo;
    }

    // GET : hourly totals per lane. Hours without records are left out, not reported as zero.
    [HttpGet("Summary")]
    public async Task<IActionResult> Summary([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        from = UtcDateTimeConverter.ToUtc(from);
        to = UtcDateTimeConverter.ToUtc(to);
        if (to <= from || to - from > TimeSpan.FromDays(MaxDays))
            return BadRequest(BaseResponse.Fail($"Choose a period of up to {MaxDays} days."));

        return Ok(new ReportResponse
        {
            Status = true,
            Message = "Report created successfully.",
            From = from,
            To = to,
            Traffic = await _trafficRepo.GetHourlyArrivals(from, to),
            Violations = await _violationRepo.GetHourly(from, to)
        });
    }
}
