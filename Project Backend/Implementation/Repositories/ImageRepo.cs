using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Context;
using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;

namespace TrafficControlSystem.Implementation.Respositories;

public class ImageRepo : BaseRepository<Images>, IImageRepo
{
    public ImageRepo(TrafficControlSystemContext context) : base(context)
    {
    }

    public async Task<List<Images>> GetLatestPerLane()
    {
        var latestIds = context.Images.GroupBy(x => x.LaneId).Select(g => g.Max(x => x.Id));
        return await context.Images.AsNoTracking()
            .Where(x => latestIds.Contains(x.Id)).OrderBy(x => x.LaneId).ToListAsync();
    }
}
