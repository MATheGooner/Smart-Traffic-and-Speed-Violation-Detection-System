using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Services;

public class TrafficDensityService : ITrafficDensityService
{
    private readonly ITrafficDensityRepo _trafficDensityRepo;

    public TrafficDensityService(ITrafficDensityRepo trafficDensityRepo)
    {
        _trafficDensityRepo = trafficDensityRepo;
    }

    public async Task<BaseResponse> CreateTrafficDensity(CreateTrafficDensityDto dto)
    {
        var (date, fromDevice) = DeviceTime.Resolve(dto.Date);
        await _trafficDensityRepo.Create(new TrafficDensity
        {
            LaneId = dto.LaneId,
            Density = dto.Density,
            density_percentage = dto.density_percentage,
            traffic_status = dto.traffic_status,
            Date = date,
            DateFromDevice = fromDevice
        });
        return BaseResponse.Ok("TrafficDensity created successfully.");
    }

    public async Task<BaseResponse> RecordCycle(RecordCycleDto cycle)
    {
        var (date, fromDevice) = DeviceTime.Resolve(cycle.Date);
        var existing = await _trafficDensityRepo.GetFirstOfCycle(cycle.CycleId);
        if (existing != null)
        {
            if (existing.DateFromDevice && fromDevice &&
                (existing.Date - date).Duration() > DeviceTime.SameEventWindow)
                throw new ConflictException($"Cycle {cycle.CycleId} was already used at another time.");
            return BaseResponse.Ok("Cycle was already recorded.");
        }

        var added = await _trafficDensityRepo.AddCycle(cycle.Lanes.Select(x => new TrafficDensity
        {
            LaneId = x.LaneId,
            Density = x.TotalCount,
            Arrivals = x.Arrivals,
            IntervalSeconds = cycle.IntervalSeconds,
            PriorityRank = x.PriorityRank,
            CycleId = cycle.CycleId,
            Date = date,
            DateFromDevice = fromDevice
        }));
        return BaseResponse.Ok(added ? "Cycle recorded successfully." : "Cycle was already recorded.");
    }

    public async Task<TrafficDensitysResponse> GetAllTrafficDensitys(PageQuery query)
    {
        var (items, total) = await _trafficDensityRepo.GetPage(query);
        return new TrafficDensitysResponse
        {
            Status = true,
            Message = total == 0 ? "No trafficDensitys found." : "TrafficDensitys retrieved successfully.",
            Page = query.Page,
            PageSize = query.PageSize,
            Total = total,
            TrafficDensitys = items.Select(x => new GetTrafficDensityDto
            {
                Id = x.Id,
                LaneId = x.LaneId,
                Density = x.Density,
                Arrivals = x.Arrivals,
                IntervalSeconds = x.IntervalSeconds,
                PriorityRank = x.PriorityRank,
                CycleId = x.CycleId,
                Date = x.Date,
                DateFromDevice = x.DateFromDevice,
                traffic_status = x.traffic_status,
                density_percentage = x.density_percentage
            }).ToList()
        };
    }
}
