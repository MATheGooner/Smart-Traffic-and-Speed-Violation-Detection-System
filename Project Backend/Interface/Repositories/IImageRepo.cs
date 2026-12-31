using TrafficControlSystem.Entities;

namespace TrafficControlSystem.Interface.Respositories;

public interface IImageRepo : IBaseRepo<Images>
{
    Task<List<Images>> GetLatestPerLane();
}
