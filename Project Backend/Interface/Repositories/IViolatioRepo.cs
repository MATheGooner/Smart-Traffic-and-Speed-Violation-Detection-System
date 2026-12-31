using TrafficControlSystem.Entities;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Interface.Respositories;

public interface IViolationRepo : IBaseRepo<Violation>
{
    Task<Violation?> GetByEventId(string eventId);
    /// <summary>Returns false if the photo was already recorded.</summary>
    Task<bool> AddImage(ViolationImage image);
    Task<(List<Violation> Items, int Total)> GetPage(ViolationQuery query);
    Task<List<HourlyViolationsDto>> GetHourly(DateTime from, DateTime to);
}
