using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Services;

/// <summary>
/// The controller reports the measurement and the camera reports the photographs, in either
/// order and possibly more than once. The shared event ID joins them into one violation.
/// </summary>
public class ViolationService : IViolationService
{
    private readonly IViolationRepo _violationRepo;
    private readonly ICloudinaryService _cloudinaryService;
    private readonly ILogger<ViolationService> _logger;

    public ViolationService(IViolationRepo violationRepo, ICloudinaryService cloudinaryService,
        ILogger<ViolationService> logger)
    {
        _violationRepo = violationRepo;
        _cloudinaryService = cloudinaryService;
        _logger = logger;
    }

    public async Task<BaseResponse> CreateViolation(CreateViolationDto dto)
    {
        if (string.IsNullOrEmpty(dto.Image))
        {
            await FindOrCreate(dto);
            return BaseResponse.Ok("Violation recorded successfully.");
        }

        var base64 = dto.Image.Substring(dto.Image.IndexOf(',') + 1);  // drops a data: prefix
        var image = new byte[base64.Length];
        if (!Convert.TryFromBase64String(base64, image, out var length))
            return BaseResponse.Fail("The image is not valid base64.");
        Array.Resize(ref image, length);
        return await AddImage(dto, image, 1, null);
    }

    public Task<BaseResponse> AddEvidence(EvidenceDto evidence, byte[] image) =>
        AddImage(evidence, image, evidence.ImageIndex, evidence.CapturedAt);

    private async Task<BaseResponse> AddImage(ViolationReportDto report, byte[] image, int index, DateTime? capturedAt)
    {
        var problem = JpegValidator.FindProblem(image);
        if (problem != null) return BaseResponse.Fail(problem);

        // The event is saved first, so it is kept even if the image service is down.
        var violation = await FindOrCreate(report);
        if (violation.Images.Any(x => x.ImageIndex == index)) return BaseResponse.Ok("Image was already recorded.");

        var url = await _cloudinaryService.UploadImageAsync($"violations/{report.EventId}/{index}", image);
        var (time, fromDevice) = DeviceTime.Resolve(capturedAt);
        var added = await _violationRepo.AddImage(new ViolationImage
        {
            ViolationId = violation.Id,
            ImageIndex = index,
            ImageUrl = url,
            CapturedAt = fromDevice ? time : null
        });
        return BaseResponse.Ok(added ? "Image recorded successfully." : "Image was already recorded.");
    }

    private async Task<Violation> FindOrCreate(ViolationReportDto report)
    {
        var (time, fromDevice) = DeviceTime.Resolve(report.ViolationTime);
        var existing = await _violationRepo.GetByEventId(report.EventId);
        if (existing == null)
        {
            try
            {
                return await _violationRepo.Create(new Violation
                {
                    EventId = report.EventId,
                    LaneId = report.LaneId,
                    Speed = report.Speed,
                    SpeedLimit = report.SpeedLimit,
                    VehicleNumber = CleanVehicleNumber(report.VehicleNumber),
                    ViolationTime = time,
                    ViolationTimeFromDevice = fromDevice
                });
            }
            catch (DbUpdateException)
            {
                // The other device may have created the same event at the same moment.
                existing = await _violationRepo.GetByEventId(report.EventId);
                if (existing == null) throw;
            }
        }

        var timesDiffer = fromDevice && existing.ViolationTimeFromDevice &&
                          (existing.ViolationTime - time).Duration() > DeviceTime.SameEventWindow;
        var speedsDiffer = report.Speed.HasValue && existing.Speed.HasValue &&
                           Math.Abs(report.Speed.Value - existing.Speed.Value) > 0.01;
        if (timesDiffer || speedsDiffer)
        {
            _logger.LogWarning("Event {EventId} was reported again with different details.", report.EventId);
            throw new ConflictException($"Event {report.EventId} already exists with different details.");
        }

        // Fill in only what the first report did not know.
        var vehicleNumber = CleanVehicleNumber(report.VehicleNumber);
        var changed = false;
        if (!existing.Speed.HasValue && report.Speed.HasValue)
        {
            existing.Speed = report.Speed;
            changed = true;
        }
        if (!existing.SpeedLimit.HasValue && report.SpeedLimit.HasValue)
        {
            existing.SpeedLimit = report.SpeedLimit;
            changed = true;
        }
        if (existing.VehicleNumber == null && vehicleNumber != null)
        {
            existing.VehicleNumber = vehicleNumber;
            changed = true;
        }
        if (!existing.ViolationTimeFromDevice && fromDevice)
        {
            existing.ViolationTime = time;
            existing.ViolationTimeFromDevice = true;
            changed = true;
        }
        if (changed)
        {
            existing.LastModifiedOn = DateTime.UtcNow;
            await _violationRepo.Update(existing);
        }
        return existing;
    }

    /// <summary>"UNKNOWN" is what the old firmware sent when it had no number.</summary>
    private static string? CleanVehicleNumber(string? value)
    {
        value = value?.Trim();
        return string.IsNullOrEmpty(value) || value.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;
    }

    public async Task<ViolationsResponse> GetAllViolations(ViolationQuery query)
    {
        var (items, total) = await _violationRepo.GetPage(query);
        return new ViolationsResponse
        {
            Status = true,
            Message = total == 0 ? "No violations found." : "Violations retrieved successfully.",
            Page = query.Page,
            PageSize = query.PageSize,
            Total = total,
            Violations = items.Select(ToDto).ToList()
        };
    }

    private static GetViolationDto ToDto(Violation x)
    {
        var images = x.Images.OrderBy(i => i.ImageIndex).Select(i => new GetViolationImageDto
        {
            ImageIndex = i.ImageIndex,
            ImageUrl = i.ImageUrl,
            CapturedAt = i.CapturedAt
        }).ToList();
        if (images.Count == 0 && !string.IsNullOrEmpty(x.ImageUrl))
            images.Add(new GetViolationImageDto { ImageIndex = 1, ImageUrl = x.ImageUrl });

        return new GetViolationDto
        {
            Id = x.Id,
            EventId = x.EventId,
            LaneId = x.LaneId,
            LaneName = x.Lane?.Name ?? $"Lane {x.LaneId}",
            VehicleNumber = x.VehicleNumber,
            Speed = x.Speed > 0 ? x.Speed : null,
            SpeedLimit = x.SpeedLimit ?? x.Lane?.MaxSpeed ?? TrafficRules.SpeedLimitKmh,
            ViolationTime = x.ViolationTime,
            ViolationTimeFromDevice = x.ViolationTimeFromDevice,
            ReceivedAt = x.CreatedOn,
            Images = images
        };
    }
}
