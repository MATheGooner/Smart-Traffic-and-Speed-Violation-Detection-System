using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrafficControlSystem.Implementation.Services;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

namespace TrafficControlSystem.Controllers;

[Route("TrafficControlSystem/[controller]")]
[ApiController]
public class ViolationController : ControllerBase
{
    private readonly IViolationService _violationService;

    public ViolationController(IViolationService violationService)
    {
        _violationService = violationService;
    }

    // POST : AddViolation
    [HttpPost("CreateViolation")]
    [Authorize(Policy = Policies.Device)]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> CreateViolation(CreateViolationDto createViolationDto)
    {
        if (!User.MayReportLane(createViolationDto.LaneId)) return Forbid();
        var violation = await _violationService.CreateViolation(createViolationDto);
        return violation.Status ? Ok(violation) : BadRequest(violation);
    }

    // POST : one photograph as a raw JPEG body, with its details in the query
    [HttpPost("UploadEvidence")]
    [Authorize(Policy = Policies.Camera)]
    [RequestSizeLimit(JpegValidator.MaxBytes)]
    public async Task<IActionResult> UploadEvidence([FromQuery] EvidenceDto evidence)
    {
        if (!User.MayReportLane(evidence.LaneId)) return Forbid();
        // [Consumes] would answer 403 here, because its error endpoint has no camera policy.
        if (!string.Equals(Request.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, BaseResponse.Fail("Send the photo as image/jpeg."));
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body);
        var result = await _violationService.AddEvidence(evidence, body.ToArray());
        return result.Status ? Ok(result) : BadRequest(result);
    }

    // GET : a page of violations, newest first by default
    [HttpGet("GetAllViolations")]
    [Authorize(Policy = Policies.Dashboard)]
    public async Task<IActionResult> GetAllViolations([FromQuery] ViolationQuery query)
    {
        return Ok(await _violationService.GetAllViolations(query));
    }
}
