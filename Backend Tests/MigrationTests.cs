using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using TrafficControlSystem.Context;
using Xunit;

namespace Backend.Tests;

public class MigrationTests
{
    [MySqlFact]
    public async Task AnOldDatabaseIsUpgradedWithoutLosingData()
    {
        using var app = new TestApp();
        await app.WithDb(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("20250731144614_XMigration");
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Lanes (Id, Name, MaxSpeed, Density, CreatedBy, CreatedOn, LastModifiedBy, DeletedBy, IsDeleted) " +
                "VALUES (2, 'Old lane', 50, 1, 0, NOW(), 0, 0, 0);" +
                "INSERT INTO Violations (LaneId, Speed, ImageUrl, ViolationTime, CreatedBy, CreatedOn, LastModifiedBy, DeletedBy, IsDeleted) " +
                "VALUES (2, 37, 'https://old.test/a.jpg', '2025-08-01 10:00:00', 0, NOW(), 0, 0, 0);" +
                "INSERT INTO TrafficDensity (LaneId, Density, Date, traffic_status, density_percentage, CreatedBy, CreatedOn, LastModifiedBy, DeletedBy, IsDeleted) " +
                "VALUES (2, 412, '2025-08-01 10:00:00', 'High', 80, 0, NOW(), 0, 0, 0), " +
                "(2, 413, '2025-08-01 10:05:00', 'High', 81, 0, NOW(), 0, 0, 0);");
            return 0;
        });

        await DatabaseInitializer.MigrateAndSeedAsync(app.Services);
        await DatabaseInitializer.MigrateAndSeedAsync(app.Services);  // repeating it is harmless

        var violation = await app.WithDb(db => db.Violations.Include(x => x.Lane).SingleAsync());
        Assert.Equal(37, violation.Speed);
        Assert.Equal("https://old.test/a.jpg", violation.ImageUrl);
        Assert.Equal("Old lane", violation.Lane!.Name);
        var density = await app.WithDb(db => db.TrafficDensity.OrderBy(x => x.Id).ToListAsync());
        Assert.Equal(new[] { 412, 413 }, density.Select(x => x.Density));
        Assert.Equal(new int?[] { 80, 81 }, density.Select(x => x.density_percentage));
        Assert.Equal(4, await app.WithDb(db => db.Lanes.CountAsync()));
    }

    [MySqlFact]
    public async Task MigrationsMatchTheModel()
    {
        using var app = new TestApp();
        var differences = await app.WithDb(db =>
        {
            var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
            snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(((IMutableModel)snapshot).FinalizeModel());
            return Task.FromResult(db.GetService<IMigrationsModelDiffer>().HasDifferences(
                snapshot.GetRelationalModel(), db.GetService<IDesignTimeModel>().Model.GetRelationalModel()));
        });
        Assert.False(differences);
    }
}