using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace TrafficControlSystem.Security;

public static class Policies
{
    /// <summary>The central ESP32.</summary>
    public const string Controller = "Controller";
    /// <summary>One of the four ESP32-CAMs.</summary>
    public const string Camera = "Camera";
    /// <summary>Any device.</summary>
    public const string Device = "Device";
    /// <summary>The website's server. The key never reaches a browser.</summary>
    public const string Dashboard = "Dashboard";
}

/// <summary>
/// Devices send X-Device-Key and the website's server sends X-Api-Key. Each device has its
/// own key, so a camera can only submit evidence for its own lane. A key that is not
/// configured cannot be used at all.
/// </summary>
public class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiKey";
    public const string LaneClaim = "lane";
    public const int MinimumKeyLength = 24;

    private readonly IConfiguration _config;

    public ApiKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, ISystemClock clock, IConfiguration config) : base(options, logger, encoder, clock)
    {
        _config = config;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new List<Claim>();
        if (Request.Headers.TryGetValue("X-Device-Key", out var deviceKey))
        {
            if (Matches(deviceKey, "DeviceKeys:Controller"))
            {
                AddIdentity(claims, "controller", Policies.Controller);
            }
            for (var lane = 1; claims.Count == 0 && lane <= TrafficRules.LaneCount; lane++)
            {
                if (!Matches(deviceKey, $"DeviceKeys:Camera{lane}")) continue;
                AddIdentity(claims, $"camera-{lane}", Policies.Camera);
                claims.Add(new Claim(LaneClaim, lane.ToString()));
            }
        }
        else if (Request.Headers.TryGetValue("X-Api-Key", out var apiKey))
        {
            if (Matches(apiKey, "ApiKeys:Dashboard")) AddIdentity(claims, "dashboard", Policies.Dashboard);
        }
        else
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (claims.Count == 0) return Task.FromResult(AuthenticateResult.Fail("Unknown key."));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    private static void AddIdentity(List<Claim> claims, string name, string role)
    {
        claims.Add(new Claim(ClaimTypes.Name, name));
        claims.Add(new Claim(ClaimTypes.Role, role));
    }

    private bool Matches(string? supplied, string setting)
    {
        var expected = _config[setting];
        if (string.IsNullOrEmpty(supplied) || expected == null || expected.Length < MinimumKeyLength) return false;
        // Comparing hashes in constant time does not reveal how much of a guess was right.
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(supplied)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
    }
}

public static class ApiKeyExtensions
{
    private static readonly string[] KeySettings =
    {
        "DeviceKeys:Controller", "DeviceKeys:Camera1", "DeviceKeys:Camera2", "DeviceKeys:Camera3",
        "DeviceKeys:Camera4", "ApiKeys:Dashboard"
    };

    public static void AddApiKeySecurity(this IServiceCollection services)
    {
        services.AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
                ApiKeyAuthenticationHandler.SchemeName, null);
        services.AddAuthorization(options =>
        {
            options.AddPolicy(Policies.Controller, p => p.RequireRole(Policies.Controller));
            options.AddPolicy(Policies.Camera, p => p.RequireRole(Policies.Camera));
            options.AddPolicy(Policies.Device, p => p.RequireRole(Policies.Controller, Policies.Camera));
            options.AddPolicy(Policies.Dashboard, p => p.RequireRole(Policies.Dashboard));
            // An endpoint without an explicit policy is still not public.
            options.FallbackPolicy = options.GetPolicy(Policies.Dashboard);
        });
    }

    /// <summary>Names unusable or shared keys at startup, without printing their values.</summary>
    public static void WarnAboutKeys(this WebApplication app)
    {
        foreach (var setting in KeySettings)
        {
            if ((app.Configuration[setting]?.Length ?? 0) < ApiKeyAuthenticationHandler.MinimumKeyLength)
            {
                app.Logger.LogWarning("{Setting} is missing or shorter than {Length} characters, so it is disabled.",
                    setting, ApiKeyAuthenticationHandler.MinimumKeyLength);
            }
        }
        var keys = KeySettings.Select(x => app.Configuration[x]).Where(x => !string.IsNullOrEmpty(x)).ToList();
        if (keys.Distinct().Count() != keys.Count)
        {
            app.Logger.LogWarning("Two or more API keys are the same. Each device needs its own key.");
        }
    }

    /// <summary>True unless a camera is reporting for a lane other than its own.</summary>
    public static bool MayReportLane(this ClaimsPrincipal user, int laneId)
    {
        var lane = user.FindFirst(ApiKeyAuthenticationHandler.LaneClaim)?.Value;
        return lane == null || lane == laneId.ToString();
    }
}
