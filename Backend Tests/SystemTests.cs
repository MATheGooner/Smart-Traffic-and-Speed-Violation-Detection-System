using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Context;
using TrafficControlSystem.Entities;
using Xunit;

namespace Backend.Tests;

public class SystemTests
{
    private static object Cycle(string id, DateTime? date = null, int[]? lanes = null, int[]? ranks = null) => new
    {
        cycleId = id,
        intervalSeconds = 56.0,
        date,
        lanes = Enumerable.Range(0, 4).Select(i => new
        {
            laneId = (lanes ?? new[] { 1, 2, 3, 4 })[i],
            arrivals = 10 - i,
            totalCount = 100 + i,
            priorityRank = (ranks ?? new[] { 1, 2, 3, 4 })[i]
        }).ToArray()
    };

    private static object ControllerStatus(string phase = "green") => new
    {
        bootId = 7, cycle = 12, phase, phaseDurationMs = 10000, activeLaneId = 3, nanoAOnline = true,
        nanoBOnline = false, rejectedMessages = 0, wifiRssi = -60, uptimeSeconds = 900, clockSynced = true,
        lanes = Enumerable.Range(1, 4).Select(i => new
        {
            laneId = i, priorityRank = i, cycleCount = 5, pendingCount = 2, sensorAOk = true, sensorBOk = i != 4
        }).ToArray()
    };

    [Fact]
    public async Task FreshDatabaseHasFourLanesAndSeedingIsRepeatable()
    {
        using var app = await new TestApp().Start();
        var lanes = await app.WithDb(async db =>
        {
            (await db.Lanes.SingleAsync(x => x.Id == 2)).Name = "Market Road";
            db.Lanes.Remove(await db.Lanes.SingleAsync(x => x.Id == 4));
            await db.SaveChangesAsync();
            await DatabaseInitializer.SeedLanesAsync(db);
            return await db.Lanes.OrderBy(x => x.Id).ToListAsync();
        });
        Assert.Equal(new[] { 1, 2, 3, 4 }, lanes.Select(x => x.Id));
        Assert.Equal("Market Road", lanes[1].Name);
        Assert.All(lanes, x => Assert.Equal(20, x.MaxSpeed));
    }

    [Fact]
    public async Task AViolationNeedsAnExistingLane()
    {
        using var app = await new TestApp().Start();
        await Assert.ThrowsAsync<DbUpdateException>(() => app.WithDb(async db =>
        {
            db.Violations.Add(new Violation { LaneId = 77, ViolationTime = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task LaneNamesArePersistedButTheSpeedLimitIsFixed()
    {
        using var app = await new TestApp().Start();
        var client = app.Dashboard();
        const string path = "/TrafficControlSystem/Lane/UpdateLane";
        (await client.PutAsJsonAsync(path, new { id = 2, name = " North ", maxSpeed = 20, density = 1 })).EnsureSuccessStatusCode();
        Assert.Equal("North", (await app.Get("Lane/GetAllLanes")).GetProperty("lanes")[1].GetProperty("name").GetString());
        foreach (var bad in new object[]
                 {
                     new { id = 2, name = "North", maxSpeed = 50, density = 1 },
                     new { id = 9, name = "North", maxSpeed = 20, density = 1 },
                     new { id = 2, name = "", maxSpeed = 20, density = 1 }
                 })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, bad)).StatusCode);
    }

    [Fact]
    public async Task CycleKeepsEveryFieldAndIsRecordedOnce()
    {
        using var app = await new TestApp().Start();
        var date = new DateTime(2026, 5, 1, 10, 30, 0, DateTimeKind.Utc);
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.OK, (await app.Post("controller", "TrafficDensity/RecordCycle", Cycle("C00001-5", date))).StatusCode);

        var body = await app.Get("TrafficDensity/GetAllTrafficDensitys?laneId=2");
        Assert.Equal(1, body.GetProperty("total").GetInt32());
        var row = body.GetProperty("trafficDensitys")[0];
        Assert.Equal(9, row.GetProperty("arrivals").GetInt32());
        Assert.Equal(101, row.GetProperty("density").GetInt32());
        Assert.Equal(2, row.GetProperty("priorityRank").GetInt32());
        Assert.Equal(56, row.GetProperty("intervalSeconds").GetDouble());
        Assert.Equal("2026-05-01T10:30:00Z", row.GetProperty("date").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("density_percentage").ValueKind);
        Assert.Equal(4, await app.WithDb(db => db.TrafficDensity.CountAsync()));
    }

    [Fact]
    public async Task InvalidCyclesAreRefused()
    {
        using var app = await new TestApp().Start();
        foreach (var bad in new[]
                 {
                     Cycle("wrong"), Cycle("C00001-5", lanes: new[] { 1, 2, 3, 3 }), Cycle("C00001-5", ranks: new[] { 1, 1, 2, 3 })
                 })
            Assert.Equal(HttpStatusCode.BadRequest, (await app.Post("controller", "TrafficDensity/RecordCycle", bad)).StatusCode);
        Assert.Equal(0, await app.WithDb(db => db.TrafficDensity.CountAsync()));
    }

    [Fact]
    public async Task OriginalDensityEndpointKeepsTheSubmittedFields()
    {
        using var app = await new TestApp().Start();
        (await app.Post("controller", "TrafficDensity/CreateTrafficDensity",
            new { laneId = 1, density = 42, traffic_status = "High", density_percentage = 80 })).EnsureSuccessStatusCode();
        var row = (await app.Get("TrafficDensity/GetAllTrafficDensitys")).GetProperty("trafficDensitys")[0];
        Assert.Equal(42, row.GetProperty("density").GetInt32());
        Assert.Equal("High", row.GetProperty("traffic_status").GetString());
        Assert.Equal(80, row.GetProperty("density_percentage").GetInt32());
        Assert.False(row.GetProperty("dateFromDevice").GetBoolean());
    }

    [Fact]
    public async Task ReportGroupsByHourAndDayAndLane()
    {
        using var app = await new TestApp().Start();
        var day = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
        await app.Post("controller", "TrafficDensity/RecordCycle", Cycle("C00001-1", day.AddMinutes(1)));
        await app.Post("controller", "TrafficDensity/RecordCycle", Cycle("C00001-2", day.AddMinutes(50)));
        await app.Post("controller", "TrafficDensity/RecordCycle", Cycle("C00001-3", day.AddDays(1)));
        await app.WithDb(async db =>
        {
            db.Violations.Add(new Violation { LaneId = 1, Speed = 24, ViolationTime = day });
            db.Violations.Add(new Violation { LaneId = 1, Speed = 30, ViolationTime = day.AddMinutes(5) });
            db.Violations.Add(new Violation { LaneId = 1, Speed = 0, ViolationTime = day.AddMinutes(6) });
            db.TrafficDensity.Add(new TrafficDensity { LaneId = 1, Density = 999999, Date = day });
            return await db.SaveChangesAsync();
        });

        var report = await app.Get("Reports/Summary?from=2026-05-01T00:00:00Z&to=2026-05-03T00:00:00Z");
        var lane1 = report.GetProperty("traffic").EnumerateArray().Where(x => x.GetProperty("laneId").GetInt32() == 1).ToList();
        Assert.Equal(2, lane1.Count);  // the same hour on two days stays separate
        Assert.Equal(20, lane1[0].GetProperty("arrivals").GetInt32());
        Assert.Equal("2026-05-01T10:00:00Z", lane1[0].GetProperty("hourUtc").GetString());
        var v = Assert.Single(report.GetProperty("violations").EnumerateArray());
        Assert.Equal(3, v.GetProperty("violations").GetInt32());
        Assert.Equal(2, v.GetProperty("measured").GetInt32());
        Assert.Equal(27, v.GetProperty("averageSpeed").GetDouble(), 3);
        Assert.Equal(30, v.GetProperty("highestSpeed").GetDouble(), 3);

        Assert.Equal(HttpStatusCode.BadRequest, (await app.Dashboard().GetAsync(
            "/TrafficControlSystem/Reports/Summary?from=2020-01-01&to=2026-01-01")).StatusCode);
    }

    [Fact]
    public async Task DeviceStatusShowsRealReportsOnly()
    {
        using var app = await new TestApp().Start();
        var before = await app.Get("Device/Status");
        Assert.Equal(5, before.GetProperty("devices").GetArrayLength());
        Assert.All(before.GetProperty("devices").EnumerateArray(),
            x => Assert.Equal(JsonValueKind.Null, x.GetProperty("lastSeenAt").ValueKind));

        (await app.Post("controller", "Device/ControllerStatus", ControllerStatus())).EnsureSuccessStatusCode();
        (await app.Post("camera2", "Device/CameraStatus", new { laneId = 2, cameraReady = true, sdReady = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await app.Post("controller", "Device/ControllerStatus", ControllerStatus("purple"))).StatusCode);

        var devices = (await app.Get("Device/Status")).GetProperty("devices").EnumerateArray()
            .ToDictionary(x => x.GetProperty("deviceId").GetString()!);
        var report = devices["controller"].GetProperty("report");
        Assert.Equal("green", report.GetProperty("phase").GetString());
        Assert.False(report.GetProperty("nanoBOnline").GetBoolean());
        Assert.False(report.GetProperty("lanes")[3].GetProperty("sensorBOk").GetBoolean());
        Assert.False(devices["camera-2"].GetProperty("report").GetProperty("sdReady").GetBoolean());
        Assert.Equal(JsonValueKind.Null, devices["camera-1"].GetProperty("report").ValueKind);
    }

    [Fact]
    public async Task EndpointsNeedTheRightKey()
    {
        using var app = await new TestApp().Start();
        const string root = "/TrafficControlSystem/";
        var anonymous = app.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/health")).StatusCode);
        foreach (var path in new[]
                 {
                     "Violation/GetAllViolations", "Lane/GetAllLanes", "Device/Status", "TrafficDensity/GetAllTrafficDensitys",
                     "Images/GetRecentImages", "Reports/Summary?from=2026-01-01&to=2026-01-02"
                 })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(root + path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await app.Device("camera1").GetAsync(root + path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await app.Dashboard().GetAsync(root + path)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Device("stranger").GetAsync(root + "Lane/GetAllLanes")).StatusCode);

        // A camera speaks only for its own lane, and only a device can report.
        const string q = "eventId=L1-C00001-00001&laneId=1&imageIndex=1";
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Upload("camera2", q)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Upload("controller", q)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await app.Post("camera1", "TrafficDensity/RecordCycle", Cycle("C00001-1"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await app.Dashboard().PostAsJsonAsync(root + "Device/ControllerStatus", ControllerStatus())).StatusCode);

        // A configured key that is too short is disabled.
        var weak = app.CreateClient();
        weak.DefaultRequestHeaders.Add("X-Device-Key", "short");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await weak.PostAsJsonAsync(root + "Device/CameraStatus", new { laneId = 4 })).StatusCode);
    }

    [Fact]
    public async Task LaneImageEndpointStoresUniqueImages()
    {
        using var app = await new TestApp().Start();
        for (var i = 0; i < 2; i++)
        {
            var form = new MultipartFormDataContent { { new StringContent("1"), "LaneId" }, { new ByteArrayContent(TestApp.Jpeg()), "ImageFile", "a.jpg" } };
            (await app.Device("camera1").PostAsync("/TrafficControlSystem/Images/CreateImages", form)).EnsureSuccessStatusCode();
        }
        Assert.Equal(2, app.Store.Images.Count);
        Assert.Equal(1, (await app.Get("Images/GetRecentImages")).GetProperty("images").GetArrayLength());
    }
}
