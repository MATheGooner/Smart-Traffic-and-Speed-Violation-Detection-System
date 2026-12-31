using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

namespace TrafficControlSystem.Controllers;

[Route("TrafficControlSystem/[controller]")]
[ApiController]
public class DeviceController : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] KnownDevices =
        new[] { "controller" }.Concat(Enumerable.Range(1, TrafficRules.LaneCount).Select(x => $"camera-{x}")).ToArray();

    private readonly IDeviceStatusRepo _statusRepo;

    public DeviceController(IDeviceStatusRepo statusRepo)
    {
        _statusRepo = statusRepo;
    }

    [HttpPost("ControllerStatus")]
    [Authorize(Policy = Policies.Controller)]
    public Task<IActionResult> ControllerStatus(ControllerStatusDto status) => Save(status);

    [HttpPost("CameraStatus")]
    [Authorize(Policy = Policies.Camera)]
    public async Task<IActionResult> CameraStatus(CameraStatusDto status)
    {
        return User.MayReportLane(status.LaneId) ? await Save(status) : Forbid();
    }

    private async Task<IActionResult> Save(object status)
    {
        await _statusRepo.Save(User.Identity!.Name!, JsonSerializer.Serialize(status, Json));
        return Ok(BaseResponse.Ok("Status recorded."));
    }

    // GET : every known device, including those that have never reported
    [HttpGet("Status")]
    [Authorize(Policy = Policies.Dashboard)]
    public async Task<IActionResult> Status()
    {
        var reports = (await _statusRepo.GetAll()).ToDictionary(x => x.DeviceId);
        return Ok(new DeviceStatusResponse
        {
            Status = true,
            Message = "Device status retrieved successfully.",
            Devices = KnownDevices.Select(id =>
            {
                reports.TryGetValue(id, out var report);
                return new DeviceStatusDto
                {
                    DeviceId = id,
                    LastSeenAt = report?.LastSeenAt,
                    Report = report == null ? null : JsonSerializer.Deserialize<JsonElement>(report.StatusJson)
                };
            }).ToList()
        });
    }
}
