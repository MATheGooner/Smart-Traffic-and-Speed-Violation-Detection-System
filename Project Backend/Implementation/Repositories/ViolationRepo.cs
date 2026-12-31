using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Context;
using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Respositories;

public class ViolationRepo : BaseRepository<Violation>, IViolationRepo
{
    public ViolationRepo(TrafficControlSystemContext context) : base(context)
    {
    }

    public async Task<Violation?> GetByEventId(string eventId)
    {
        // A failed insert must not linger and be saved again.
        context.ChangeTracker.Clear();
        return await context.Violations.Include(x => x.Images).FirstOrDefaultAsync(x => x.EventId == eventId);
    }

    public async Task<bool> AddImage(ViolationImage image)
    {
        context.ViolationImages.Add(image);
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (await context.ViolationImages.AnyAsync(x =>
                    x.ViolationId == image.ViolationId && x.ImageIndex == image.ImageIndex)) return false;
            throw;
        }
    }

    public async Task<(List<Violation> Items, int Total)> GetPage(ViolationQuery query)
    {
        var rows = context.Violations.AsNoTracking();
        if (query.LaneId.HasValue) rows = rows.Where(x => x.LaneId == query.LaneId);
        if (query.From.HasValue) rows = rows.Where(x => x.ViolationTime >= query.From);
        if (query.To.HasValue) rows = rows.Where(x => x.ViolationTime < query.To);
        if (query.MinSpeed.HasValue) rows = rows.Where(x => x.Speed >= query.MinSpeed);
        if (query.MaxSpeed.HasValue) rows = rows.Where(x => x.Speed < query.MaxSpeed);

        var total = await rows.CountAsync();
        var ordered = (query.Sort, query.Ascending) switch
        {
            ("speed", true) => rows.OrderBy(x => x.Speed),
            ("speed", false) => rows.OrderByDescending(x => x.Speed),
            (_, true) => rows.OrderBy(x => x.ViolationTime),
            _ => rows.OrderByDescending(x => x.ViolationTime)
        };
        var items = await ordered.ThenByDescending(x => x.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Include(x => x.Lane).Include(x => x.Images).ToListAsync();
        return (items, total);
    }

    public async Task<List<HourlyViolationsDto>> GetHourly(DateTime from, DateTime to)
    {
        var groups = await context.Violations
            .Where(x => x.ViolationTime >= from && x.ViolationTime < to)
            // Records from before event IDs hold a placeholder speed of 0.
            .Select(x => new { x.ViolationTime, x.LaneId, Speed = x.Speed > 0 ? x.Speed : null })
            .GroupBy(x => new
            {
                x.ViolationTime.Year, x.ViolationTime.Month, x.ViolationTime.Day, x.ViolationTime.Hour, x.LaneId
            })
            .Select(g => new
            {
                g.Key,
                Count = g.Count(),
                Measured = g.Sum(x => x.Speed != null ? 1 : 0),
                Average = g.Average(x => x.Speed),
                Highest = g.Max(x => x.Speed)
            })
            .ToListAsync();
        return groups.Select(g => new HourlyViolationsDto
        {
            HourUtc = new DateTime(g.Key.Year, g.Key.Month, g.Key.Day, g.Key.Hour, 0, 0, DateTimeKind.Utc),
            LaneId = g.Key.LaneId,
            Violations = g.Count,
            Measured = g.Measured,
            AverageSpeed = g.Average,
            HighestSpeed = g.Highest
        }).OrderBy(x => x.HourUtc).ThenBy(x => x.LaneId).ToList();
    }
}
