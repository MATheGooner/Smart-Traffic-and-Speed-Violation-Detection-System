using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Entities;
using Xunit;

namespace Backend.Tests;

public class ViolationTests
{
    private const string Event = "L1-C00007-00003";
    private static string Time(int minutesAgo = 1) =>
        DateTime.UtcNow.AddMinutes(-minutesAgo).ToString("yyyy-MM-ddTHH:mm:ssZ");

    private static object Report(string id = Event, int lane = 1, double speed = 27.35, string? time = null) =>
        new { eventId = id, laneId = lane, speed, speedLimit = 20, violationTime = time ?? Time() };

    [Fact]
    public async Task EmptyListIsASuccessfulEmptyResponse()
    {
        using var app = await new TestApp().Start();
        var body = await app.Get("Violation/GetAllViolations");
        Assert.True(body.GetProperty("status").GetBoolean());
        Assert.Equal(0, body.GetProperty("total").GetInt32());
        Assert.Equal(0, body.GetProperty("violations").GetArrayLength());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ControllerAndCameraReportsBecomeOneViolation(bool controllerFirst)
    {
        using var app = await new TestApp().Start();
        var time = Time(3);
        async Task Controller() => (await app.Post("controller", "Violation/CreateViolation", Report(time: time))).EnsureSuccessStatusCode();
        async Task Camera()
        {
            foreach (var i in new[] { 1, 2 })
                (await app.Upload("camera1", $"eventId={Event}&laneId=1&imageIndex={i}&speed=27.35&speedLimit=20&violationTime={time}&capturedAt={time}")).EnsureSuccessStatusCode();
        }
        if (controllerFirst) { await Controller(); await Camera(); } else { await Camera(); await Controller(); }

        var body = await app.Get("Violation/GetAllViolations");
        Assert.Equal(1, body.GetProperty("total").GetInt32());
        var v = body.GetProperty("violations")[0];
        Assert.Equal(27.35, v.GetProperty("speed").GetDouble(), 2);
        Assert.Equal(20, v.GetProperty("speedLimit").GetInt32());
        Assert.Equal("Lane 1", v.GetProperty("laneName").GetString());
        Assert.Equal(time, v.GetProperty("violationTime").GetString());
        Assert.True(v.GetProperty("violationTimeFromDevice").GetBoolean());
        Assert.Equal(JsonValueKind.Null, v.GetProperty("vehicleNumber").ValueKind);
        var images = v.GetProperty("images");
        Assert.Equal(2, images.GetArrayLength());
        Assert.NotEqual(images[0].GetProperty("imageUrl").GetString(), images[1].GetProperty("imageUrl").GetString());
    }

    [Fact]
    public async Task RepeatedUploadsSucceedWithoutDuplicates()
    {
        using var app = await new TestApp().Start();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await app.Post("controller", "Violation/CreateViolation", Report())).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await app.Upload("camera1", $"eventId={Event}&laneId=1&imageIndex=1")).StatusCode);
        }
        Assert.Equal(1, await app.WithDb(db => db.Violations.CountAsync()));
        Assert.Equal(1, await app.WithDb(db => db.ViolationImages.CountAsync()));
    }

    [Fact]
    public async Task SimultaneousReportsBecomeOneViolation()
    {
        using var app = await new TestApp().Start();
        var time = Time();
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => i % 2 == 0
            ? app.Post("controller", "Violation/CreateViolation", Report(time: time))
            : app.Upload("camera1", $"eventId={Event}&laneId=1&imageIndex=1&speed=27.35&violationTime={time}")));
        // SQLite may refuse a simultaneous write; a device would retry that. MySQL must not.
        if (TestApp.UsesMySql) Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await app.WithDb(db => db.Violations.CountAsync()));
        Assert.True(await app.WithDb(db => db.ViolationImages.CountAsync()) <= 1);
    }

    [Fact]
    public async Task ReusedEventIdForADifferentEventIsRefused()
    {
        using var app = await new TestApp().Start();
        (await app.Post("controller", "Violation/CreateViolation", Report())).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Post("controller", "Violation/CreateViolation", Report(speed: 40))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Post("controller", "Violation/CreateViolation", Report(time: Time(60)))).StatusCode);
        Assert.Equal(27.35, await app.WithDb(db => db.Violations.Select(x => x.Speed!.Value).SingleAsync()), 2);
    }

    [Fact]
    public async Task ReportWithoutDeviceTimeIsMarkedAndLaterCorrected()
    {
        using var app = await new TestApp().Start();
        (await app.Upload("camera1", $"eventId={Event}&laneId=1&imageIndex=1")).EnsureSuccessStatusCode();
        var v = (await app.Get("Violation/GetAllViolations")).GetProperty("violations")[0];
        Assert.False(v.GetProperty("violationTimeFromDevice").GetBoolean());
        Assert.Equal(JsonValueKind.Null, v.GetProperty("speed").ValueKind);

        var time = Time(5);
        (await app.Post("controller", "Violation/CreateViolation", Report(time: time))).EnsureSuccessStatusCode();
        v = (await app.Get("Violation/GetAllViolations")).GetProperty("violations")[0];
        Assert.True(v.GetProperty("violationTimeFromDevice").GetBoolean());
        Assert.Equal(time, v.GetProperty("violationTime").GetString());
        Assert.NotEqual(v.GetProperty("violationTime").GetString(), v.GetProperty("receivedAt").GetString());
        Assert.Equal(27.35, v.GetProperty("speed").GetDouble(), 2);
    }

    public static IEnumerable<object[]> InvalidReports()
    {
        yield return new object[] { new { laneId = 1, speed = 25 } };
        yield return new object[] { new { eventId = "nonsense", laneId = 1, speed = 25 } };
        yield return new object[] { new { eventId = Event, laneId = 2, speed = 25 } };
        yield return new object[] { new { eventId = "L5-C00007-00003", laneId = 5, speed = 25 } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = -3 } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = 0 } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = 20 } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = 900 } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = "fast" } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = 25, speedLimit = 50 } };
        yield return new object[] { new { eventId = Event, laneId = 1, speed = 25, image = "not base64!" } };
    }

    [Theory]
    [MemberData(nameof(InvalidReports))]
    public async Task InvalidReportsAreRefused(object report)
    {
        using var app = await new TestApp().Start();
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Post("controller", "Violation/CreateViolation", report)).StatusCode);
        Assert.Equal(0, await app.WithDb(db => db.Violations.CountAsync()));
    }

    [Fact]
    public async Task InvalidImagesAreRefused()
    {
        using var app = await new TestApp().Start();
        var q = $"eventId={Event}&laneId=1&imageIndex=1";
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Upload("camera1", q, new byte[500])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Upload("camera1", q, Array.Empty<byte>())).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await app.Upload("camera1", q, type: "text/plain")).StatusCode);
        Assert.Contains((await app.Upload("camera1", q, TestApp.Jpeg(3_000_000))).StatusCode,
            new[] { HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge });
        Assert.Empty(app.Store.Images);
        Assert.Equal(0, await app.WithDb(db => db.Violations.CountAsync()));
    }

    [Fact]
    public async Task Base64ImageIsStillAccepted()
    {
        using var app = await new TestApp().Start();
        var body = new { eventId = Event, laneId = 1, speed = 25, image = "data:image/jpeg;base64," + Convert.ToBase64String(TestApp.Jpeg()) };
        (await app.Post("camera1", "Violation/CreateViolation", body)).EnsureSuccessStatusCode();
        Assert.Equal(500, Assert.Single(app.Store.Images).Value.Length);
    }

    [Fact]
    public async Task ImageStoreFailureKeepsTheEventAndAsksForARetry()
    {
        using var app = await new TestApp().Start();
        app.Store.Fail = true;
        var q = $"eventId={Event}&laneId=1&imageIndex=1&speed=25";
        Assert.Equal(HttpStatusCode.BadGateway, (await app.Upload("camera1", q)).StatusCode);
        Assert.Equal(1, await app.WithDb(db => db.Violations.CountAsync()));
        app.Store.Fail = false;
        Assert.Equal(HttpStatusCode.OK, (await app.Upload("camera1", q)).StatusCode);
        Assert.Equal(1, await app.WithDb(db => db.ViolationImages.CountAsync()));
    }

    [Fact]
    public async Task ListIsPagedFilteredAndSorted()
    {
        using var app = await new TestApp().Start();
        await app.WithDb(async db =>
        {
            for (var i = 1; i <= 25; i++)
                db.Violations.Add(new Violation
                {
                    EventId = $"L{i % 4 + 1}-C00001-{i:00000}", LaneId = i % 4 + 1, Speed = 20 + i,
                    ViolationTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(i)
                });
            return await db.SaveChangesAsync();
        });

        var page = await app.Get("Violation/GetAllViolations?page=3&pageSize=10");
        Assert.Equal(25, page.GetProperty("total").GetInt32());
        Assert.Equal(5, page.GetProperty("violations").GetArrayLength());

        var lane = await app.Get("Violation/GetAllViolations?laneId=2");
        Assert.All(lane.GetProperty("violations").EnumerateArray(), v => Assert.Equal(2, v.GetProperty("laneId").GetInt32()));

        var range = await app.Get("Violation/GetAllViolations?minSpeed=25&maxSpeed=30&sort=speed&ascending=true");
        Assert.Equal(new[] { 25.0, 26, 27, 28, 29 },
            range.GetProperty("violations").EnumerateArray().Select(v => v.GetProperty("speed").GetDouble()));

        var dates = await app.Get("Violation/GetAllViolations?from=2026-01-01T05:00:00Z&to=2026-01-01T08:00:00Z");
        Assert.Equal(3, dates.GetProperty("total").GetInt32());

        foreach (var bad in new[] { "page=0", "pageSize=5000", "laneId=9", "sort=colour" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await app.Dashboard().GetAsync("/TrafficControlSystem/Violation/GetAllViolations?" + bad)).StatusCode);
    }

    [Fact]
    public async Task OldRecordsRemainReadable()
    {
        using var app = await new TestApp().Start();
        await app.WithDb(async db =>
        {
            db.Violations.Add(new Violation { LaneId = 3, Speed = 0, ImageUrl = "https://old.test/a.jpg", ViolationTime = DateTime.UtcNow });
            db.Violations.Add(new Violation { LaneId = 3, Speed = 0, ImageUrl = "https://old.test/b.jpg", ViolationTime = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });
        var body = await app.Get("Violation/GetAllViolations");
        Assert.Equal(2, body.GetProperty("total").GetInt32());
        var v = body.GetProperty("violations")[0];
        Assert.Equal(JsonValueKind.Null, v.GetProperty("speed").ValueKind);
        Assert.Equal(1, v.GetProperty("images").GetArrayLength());
    }
}
