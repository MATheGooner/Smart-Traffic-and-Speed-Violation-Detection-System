using TrafficControlSystem.Entities;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Interface.Respositories;

public interface ITrafficDensityRepo : IBaseRepo<TrafficDensity>
{
    Task<TrafficDensity?> GetFirstOfCycle(string cycleId);
    /// <summary>Saves all rows together. Returns false if the cycle was already recorded.</summary>
    Task<bool> AddCycle(IEnumerable<TrafficDensity> rows);
    Task<(List<TrafficDensity> Items, int Total)> GetPage(PageQuery query);
    Task<List<HourlyTrafficDto>> GetHourlyArrivals(DateTime from, DateTime to);
}
