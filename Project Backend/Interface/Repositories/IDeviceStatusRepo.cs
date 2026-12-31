using TrafficControlSystem.Entities;

namespace TrafficControlSystem.Interface.Respositories;

public interface IDeviceStatusRepo : IBaseRepo<DeviceStatus>
{
    Task Save(string deviceId, string statusJson);
}
