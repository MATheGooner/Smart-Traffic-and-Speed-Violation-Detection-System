using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Services;

public class LaneService : ILaneService
{
    private const string FixedSpeedLimit =
        "The speed limit is set in the Nano firmware and cannot be changed here.";

    private readonly ILaneRepo _laneRepo;

    public LaneService(ILaneRepo laneRepo)
    {
        _laneRepo = laneRepo;
    }

    public async Task<BaseResponse> CreateLane(CreateLaneDto createLaneDto)
    {
        if (createLaneDto.MaxSpeed != TrafficRules.SpeedLimitKmh) return BaseResponse.Fail(FixedSpeedLimit);
        var used = (await _laneRepo.GetAll()).Select(x => x.Id).ToHashSet();
        var free = Enumerable.Range(1, TrafficRules.LaneCount).FirstOrDefault(id => !used.Contains(id));
        if (free == 0) return BaseResponse.Fail($"All {TrafficRules.LaneCount} lanes already exist.");

        await _laneRepo.Create(new Lane
        {
            Id = free,
            Name = createLaneDto.Name.Trim(),
            MaxSpeed = createLaneDto.MaxSpeed,
            Density = createLaneDto.Density
        });
        return BaseResponse.Ok("Lane created successfully.");
    }

    public async Task<BaseResponse> UpdateLane(UpdateLaneDto updateLaneDto)
    {
        if (updateLaneDto.MaxSpeed != TrafficRules.SpeedLimitKmh) return BaseResponse.Fail(FixedSpeedLimit);
        var lane = await _laneRepo.Get(x => x.Id == updateLaneDto.Id);
        if (lane == null) return BaseResponse.Fail("Lane not found.");

        lane.Name = updateLaneDto.Name.Trim();
        lane.MaxSpeed = updateLaneDto.MaxSpeed;
        lane.Density = updateLaneDto.Density;
        lane.LastModifiedOn = DateTime.UtcNow;
        await _laneRepo.Update(lane);
        return BaseResponse.Ok("Lane updated successfully.");
    }

    public async Task<LanesResponse> GetAllLanes()
    {
        var lanes = await _laneRepo.GetAll();
        return new LanesResponse
        {
            Status = true,
            Message = lanes.Count == 0 ? "No lanes found." : "Lanes retrieved successfully.",
            Lanes = lanes.OrderBy(x => x.Id).Select(x => new GetLaneDto
            {
                Id = x.Id,
                Name = x.Name,
                MaxSpeed = x.MaxSpeed,
                Density = x.Density
            }).ToList()
        };
    }
}
