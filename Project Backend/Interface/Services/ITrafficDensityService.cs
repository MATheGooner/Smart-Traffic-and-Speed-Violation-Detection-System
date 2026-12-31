using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Interface.Services;

public interface ITrafficDensityService
{
    Task<BaseResponse> CreateTrafficDensity(CreateTrafficDensityDto createTrafficDensityDto);
    Task<BaseResponse> RecordCycle(RecordCycleDto cycle);
    Task<TrafficDensitysResponse> GetAllTrafficDensitys(PageQuery query);
}
