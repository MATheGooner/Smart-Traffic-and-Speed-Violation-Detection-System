using Microsoft.EntityFrameworkCore;

namespace TrafficControlSystem.Context;

public static class DatabaseSettings
{
    /// <summary>Lets the "dotnet ef" tools read the model. Nothing connects to it.</summary>
    public const string DesignTimeOnly = "Server=localhost;Database=design_time_only";

    /// <summary>
    /// Uses ConnectionStrings:TrafficControlSystemContext if it is set, otherwise the
    /// MYSQL* variables that Railway provides. The result must never be logged.
    /// </summary>
    public static string? GetConnectionString(IConfiguration config)
    {
        var configured = config.GetConnectionString("TrafficControlSystemContext");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;

        var host = config["MYSQLHOST"];
        if (string.IsNullOrWhiteSpace(host)) return null;
        return $"Server={host};Port={config["MYSQLPORT"] ?? "3306"};Database={config["MYSQLDATABASE"]};" +
               $"User={config["MYSQLUSER"]};Password={config["MYSQLPASSWORD"]};";
    }

    /// <summary>
    /// A fixed version. Detecting it would open an extra connection for every request.
    /// </summary>
    public static ServerVersion GetServerVersion(IConfiguration config) =>
        ServerVersion.Parse(config["Database:ServerVersion"] ?? "8.0.36-mysql");
}
