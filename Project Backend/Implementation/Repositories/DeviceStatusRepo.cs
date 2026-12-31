using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Context;
using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;

namespace TrafficControlSystem.Implementation.Respositories;

public class DeviceStatusRepo : BaseRepository<DeviceStatus>, IDeviceStatusRepo
{
    public DeviceStatusRepo(TrafficControlSystemContext context) : base(context)
    {
    }

    public async Task Save(string deviceId, string statusJson)
    {
        var status = await context.DeviceStatuses.FindAsync(deviceId);
        if (status == null)
        {
            status = new DeviceStatus { DeviceId = deviceId };
            context.DeviceStatuses.Add(status);
        }
        status.LastSeenAt = DateTime.UtcNow;
        status.StatusJson = statusJson;
        await context.SaveChangesAsync();
    }
}
