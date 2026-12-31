using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Interface.Services;

public interface IViolationService
{
    Task<BaseResponse> CreateViolation(CreateViolationDto createViolationDto);
    Task<BaseResponse> AddEvidence(EvidenceDto evidence, byte[] image);
    Task<ViolationsResponse> GetAllViolations(ViolationQuery query);
}
