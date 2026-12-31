using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Entities;

namespace TrafficControlSystem.Context;

public class TrafficControlSystemContext : DbContext
{
    public TrafficControlSystemContext(DbContextOptions<TrafficControlSystemContext> options) : base(options)
    {
    }

    public DbSet<Violation> Violations => Set<Violation>();
    public DbSet<ViolationImage> ViolationImages => Set<ViolationImage>();
    public DbSet<Lane> Lanes => Set<Lane>();
    public DbSet<Images> Images => Set<Images>();
    public DbSet<TrafficDensity> TrafficDensity => Set<TrafficDensity>();
    public DbSet<DeviceStatus> DeviceStatuses => Set<DeviceStatus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Violation>(e =>
        {
            e.Property(x => x.EventId).HasMaxLength(40);
            e.Property(x => x.VehicleNumber).HasMaxLength(20);
            e.HasIndex(x => x.EventId).IsUnique();
            e.HasIndex(x => x.ViolationTime);
            e.HasMany(x => x.Images).WithOne().HasForeignKey(x => x.ViolationId);
        });

        modelBuilder.Entity<ViolationImage>(e =>
        {
            e.Property(x => x.ImageUrl).HasMaxLength(500);
            e.HasIndex(x => new { x.ViolationId, x.ImageIndex }).IsUnique();
        });

        modelBuilder.Entity<TrafficDensity>(e =>
        {
            e.Property(x => x.CycleId).HasMaxLength(40);
            e.HasIndex(x => new { x.CycleId, x.LaneId }).IsUnique();
            e.HasIndex(x => x.Date);
        });

        modelBuilder.Entity<DeviceStatus>(e =>
        {
            e.HasKey(x => x.DeviceId);
            e.Property(x => x.DeviceId).HasMaxLength(32);
        });
    }
}
