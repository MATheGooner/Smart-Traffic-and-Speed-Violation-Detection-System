using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TrafficControlSystem.Context;

/// <summary>
/// Used only by the "dotnet ef" command line tools. Creating migrations or scripts needs
/// no database; commands that do connect use the same settings as the application.
/// </summary>
public class TrafficControlSystemContextFactory : IDesignTimeDbContextFactory<TrafficControlSystemContext>
{
    public TrafficControlSystemContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var options = new DbContextOptionsBuilder<TrafficControlSystemContext>()
            .UseMySql(DatabaseSettings.GetConnectionString(config) ?? DatabaseSettings.DesignTimeOnly,
                DatabaseSettings.GetServerVersion(config))
            .Options;
        return new TrafficControlSystemContext(options);
    }
}
