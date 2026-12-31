using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using TrafficControlSystem.Context;
using TrafficControlSystem.Implementation.Respositories;
using TrafficControlSystem.Implementation.Services;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models;
using TrafficControlSystem.Models.DTOs;
using TrafficControlSystem.Security;

var builder = WebApplication.CreateBuilder(args);

// Optional, ignored by Git: a place for local settings and secrets.
if (builder.Environment.IsDevelopment()) builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true);

// Hosts such as Railway choose the port and pass it in PORT.
var port = builder.Configuration["PORT"];
if (!string.IsNullOrEmpty(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddScoped<IImageRepo, ImageRepo>();
builder.Services.AddScoped<ILaneRepo, LaneRepo>();
builder.Services.AddScoped<IViolationRepo, ViolationRepo>();
builder.Services.AddScoped<ITrafficDensityRepo, TrafficDensityRepo>();
builder.Services.AddScoped<IDeviceStatusRepo, DeviceStatusRepo>();
builder.Services.AddSingleton<ICloudinaryService, CloudinaryService>();
builder.Services.AddScoped<IImageService, ImageService>();
builder.Services.AddScoped<ILaneService, LaneService>();
builder.Services.AddScoped<IViolationService, ViolationService>();
builder.Services.AddScoped<ITrafficDensityService, TrafficDensityService>();

builder.Services.AddDbContext<TrafficControlSystemContext>((services, options) =>
{
    var config = services.GetRequiredService<IConfiguration>();
    options.UseMySql(DatabaseSettings.GetConnectionString(config) ?? DatabaseSettings.DesignTimeOnly,
        DatabaseSettings.GetServerVersion(config));
});

builder.Services.AddApiKeySecurity();

// The website calls this API from its own server, so browsers need no access by default.
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(x => x.AddDefaultPolicy(c => c.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddControllers()
    .AddJsonOptions(x => x.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Traffic Control System", Version = "v1" });
});

var app = builder.Build();

// Checked here, not above, because the "dotnet ef" tools stop at Build and need no database.
if (DatabaseSettings.GetConnectionString(app.Configuration) == null)
{
    throw new InvalidOperationException("No database is configured. See the backend README.");
}

// "migrate" updates the database, adds any missing lanes and exits.
if (args.Contains("migrate"))
{
    await DatabaseInitializer.MigrateAndSeedAsync(app.Services);
    app.Logger.LogInformation("Database is up to date.");
    return;
}
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await DatabaseInitializer.MigrateAndSeedAsync(app.Services);
}

app.WarnAboutKeys();

app.UseExceptionHandler(errors => errors.Run(async http =>
{
    var error = http.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (code, message) = error switch
    {
        ConflictException e => (StatusCodes.Status409Conflict, e.Message),
        ImageStorageException => (StatusCodes.Status502BadGateway, "The image could not be stored. Try again later."),
        BadHttpRequestException e => (e.StatusCode, "The request could not be read."),
        _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.")
    };
    http.Response.StatusCode = code;
    await http.Response.WriteAsJsonAsync(BaseResponse.Fail(message));
}));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

// Lets the tests start the application.
public partial class Program { }
