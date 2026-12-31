using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Entities;
using TrafficControlSystem.Models.Emums;

namespace TrafficControlSystem.Context;

public static class DatabaseInitializer
{
    public static async Task MigrateAndSeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TrafficControlSystemContext>();
        await context.Database.MigrateAsync();
        await SeedLanesAsync(context);
    }

    /// <summary>
    /// Makes sure lanes 1 to 4 exist, because violations refer to them. Safe to repeat:
    /// existing lanes keep their names, and no lane is ever removed.
    /// </summary>
    public static async Task SeedLanesAsync(TrafficControlSystemContext context)
    {
        var existing = await context.Lanes.ToDictionaryAsync(x => x.Id);
        for (var id = 1; id <= TrafficRules.LaneCount; id++)
        {
            if (existing.TryGetValue(id, out var lane))
            {
                lane.MaxSpeed = TrafficRules.SpeedLimitKmh;
                continue;
            }
            context.Lanes.Add(new Lane
            {
                Id = id,
                Name = $"Lane {id}",
                MaxSpeed = TrafficRules.SpeedLimitKmh,
                Density = LaneDensity.Low
            });
        }
        await context.SaveChangesAsync();
    }
}
