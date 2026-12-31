using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Context;
using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Respositories;

public class TrafficDensityRepo : BaseRepository<TrafficDensity>, ITrafficDensityRepo
{
    public TrafficDensityRepo(TrafficControlSystemContext context) : base(context)
    {
    }

    public async Task<TrafficDensity?> GetFirstOfCycle(string cycleId)
    {
        return await context.TrafficDensity.AsNoTracking().FirstOrDefaultAsync(x => x.CycleId == cycleId);
    }

    public async Task<bool> AddCycle(IEnumerable<TrafficDensity> rows)
    {
        var list = rows.ToList();
        context.TrafficDensity.AddRange(list);
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            // The unique index refuses a cycle that arrived twice at the same moment.
            context.ChangeTracker.Clear();
            var cycleId = list[0].CycleId;
            if (await context.TrafficDensity.AnyAsync(x => x.CycleId == cycleId)) return false;
            throw;
        }
    }

    public async Task<(List<TrafficDensity> Items, int Total)> GetPage(PageQuery query)
    {
        var rows = context.TrafficDensity.AsNoTracking();
        if (query.LaneId.HasValue) rows = rows.Where(x => x.LaneId == query.LaneId);
        if (query.From.HasValue) rows = rows.Where(x => x.Date >= query.From);
        if (query.To.HasValue) rows = rows.Where(x => x.Date < query.To);

        var total = await rows.CountAsync();
        var items = await rows.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync();
        return (items, total);
    }

    public async Task<List<HourlyTrafficDto>> GetHourlyArrivals(DateTime from, DateTime to)
    {
        // Old records only hold a running total, so they cannot be shown per hour.
        var groups = await context.TrafficDensity
            .Where(x => x.Date >= from && x.Date < to && x.Arrivals != null)
            .GroupBy(x => new { x.Date.Year, x.Date.Month, x.Date.Day, x.Date.Hour, x.LaneId })
            .Select(g => new { g.Key, Arrivals = g.Sum(x => (long)x.Arrivals!) })
            .ToListAsync();
        return groups.Select(g => new HourlyTrafficDto
        {
            HourUtc = new DateTime(g.Key.Year, g.Key.Month, g.Key.Day, g.Key.Hour, 0, 0, DateTimeKind.Utc),
            LaneId = g.Key.LaneId,
            Arrivals = g.Arrivals
        }).OrderBy(x => x.HourUtc).ThenBy(x => x.LaneId).ToList();
    }
}
