using System.Collections.Concurrent;
using System.Data.Common;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TrafficControlSystem.Context;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;

namespace Backend.Tests;

/// <summary>Stands in for Cloudinary, which the tests must never contact.</summary>
public class FakeImageStore : ICloudinaryService
{
    public ConcurrentDictionary<string, byte[]> Images { get; } = new();
    public bool Fail { get; set; }

    public Task<string> UploadImageAsync(string publicId, byte[] image)
    {
        if (Fail) throw new ImageStorageException("Test failure.");
        Images.TryAdd(publicId, image);
        return Task.FromResult($"https://images.test/{publicId}.jpg");
    }
}

/// <summary>A test that needs real MySQL. See TestApp.</summary>
public class MySqlFactAttribute : Xunit.FactAttribute
{
    public MySqlFactAttribute()
    {
        if (!TestApp.UsesMySql) Skip = "Set TEST_MYSQL to run this test.";
    }
}

/// <summary>
/// The real application with a private database. SQLite is used unless TEST_MYSQL holds a
/// connection string without a database name; then each instance creates, migrates and
/// drops its own MySQL database.
/// </summary>
public class TestApp : WebApplicationFactory<Program>
{
    private static readonly string? MySql = Environment.GetEnvironmentVariable("TEST_MYSQL");
    public static bool UsesMySql => !string.IsNullOrEmpty(MySql);

    private readonly DbConnection? _sqlite;
    private readonly string _database = "traffic_test_" + Guid.NewGuid().ToString("N");

    private bool _disposed;

    public FakeImageStore Store { get; } = new();

    public static string Key(string name) => $"test-key-for-{name}-0123456789";

    public TestApp()
    {
        if (!UsesMySql)
        {
            _sqlite = new SqliteConnection($"Data Source={_database};Mode=Memory;Cache=Shared");
            _sqlite.Open();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ConnectionStrings:TrafficControlSystemContext"] = $"{MySql};Database={_database}",
            ["Logging:LogLevel:Default"] = "Error",
            ["Logging:LogLevel:Microsoft.AspNetCore"] = "Error",
            ["DeviceKeys:Controller"] = Key("controller"),
            ["DeviceKeys:Camera1"] = Key("camera1"),
            ["DeviceKeys:Camera2"] = Key("camera2"),
            ["DeviceKeys:Camera3"] = Key("camera3"),
            ["DeviceKeys:Camera4"] = "short",
            ["ApiKeys:Dashboard"] = Key("dashboard")
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICloudinaryService>();
            services.AddSingleton<ICloudinaryService>(Store);
            if (UsesMySql) return;
            services.RemoveAll<DbContextOptions<TrafficControlSystemContext>>();
            services.AddDbContext<TrafficControlSystemContext>(o => o.UseSqlite(_sqlite!.ConnectionString));
        });
    }

    public async Task<TestApp> Start()
    {
        if (UsesMySql)
        {
            await DatabaseInitializer.MigrateAndSeedAsync(Services);
        }
        else
        {
            await WithDb(async db =>
            {
                await db.Database.EnsureCreatedAsync();
                await DatabaseInitializer.SeedLanesAsync(db);
                return 0;
            });
        }
        return this;
    }

    public async Task<T> WithDb<T>(Func<TrafficControlSystemContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TrafficControlSystemContext>());
    }

    public HttpClient Device(string name) => WithHeader("X-Device-Key", Key(name));
    public HttpClient Dashboard() => WithHeader("X-Api-Key", Key("dashboard"));

    private HttpClient WithHeader(string header, string value)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(header, value);
        return client;
    }

    public async Task<JsonElement> Get(string path)
    {
        var response = await Dashboard().GetAsync("/TrafficControlSystem/" + path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public Task<HttpResponseMessage> Post(string device, string path, object body) =>
        Device(device).PostAsJsonAsync("/TrafficControlSystem/" + path, body);

    public Task<HttpResponseMessage> Upload(string device, string query, byte[]? image = null, string type = "image/jpeg")
    {
        var content = new ByteArrayContent(image ?? Jpeg());
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return Device(device).PostAsync("/TrafficControlSystem/Violation/UploadEvidence?" + query, content);
    }

    public static byte[] Jpeg(int size = 500)
    {
        var bytes = new byte[size];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        return bytes;
    }

    protected override void Dispose(bool disposing)
    {
        // The base class calls this method a second time.
        if (_disposed) return;
        _disposed = true;
        if (disposing && UsesMySql) WithDb(db => db.Database.EnsureDeletedAsync()).GetAwaiter().GetResult();
        base.Dispose(disposing);
        if (disposing) _sqlite?.Dispose();
    }
}
