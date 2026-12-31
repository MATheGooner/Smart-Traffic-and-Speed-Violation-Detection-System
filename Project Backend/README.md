# Backend

ASP.NET Core 6 API with Entity Framework Core and MySQL. It receives reports from the devices and serves the website.

## Run it locally

You need the .NET 6 SDK and MySQL 8.

1. Copy `appsettings.Local.example.json` to `appsettings.Local.json` and fill it in. Git ignores it.
2. Create or update the database, including the four lanes:
   ```
   dotnet run -- migrate
   ```
3. Start it:
   ```
   dotnet run
   ```
   Swagger is at `http://localhost:5073/swagger`, in development only.

`migrate` can be repeated safely. It keeps existing records and lane names. Back up a database that matters first.

## Settings

Use environment variables in production.

| Variable | Purpose |
|---|---|
| `ConnectionStrings__TrafficControlSystemContext` | MySQL connection. Alternatively `MYSQLHOST`, `MYSQLPORT`, `MYSQLDATABASE`, `MYSQLUSER`, `MYSQLPASSWORD` |
| `Database__ServerVersion` | Default `8.0.36-mysql` |
| `Database__MigrateOnStartup` | Default `false`. Use only with a single instance |
| `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` | Photo storage |
| `DeviceKeys__Controller`, `DeviceKeys__Camera1` to `DeviceKeys__Camera4` | One key per device |
| `ApiKeys__Dashboard` | The website's key |
| `Cors__AllowedOrigins__0` | Only if a browser must call the API directly. Not needed for this website |
| `PORT` | Set by hosts such as Railway. The container uses 8080 otherwise |

## API

All paths start with `/TrafficControlSystem`. Devices send `X-Device-Key`; the website sends `X-Api-Key`.

| Request | Caller |
|---|---|
| `POST /Violation/CreateViolation` | ESP32 or camera |
| `POST /Violation/UploadEvidence` (JPEG body) | Camera |
| `POST /TrafficDensity/RecordCycle` | ESP32 |
| `POST /TrafficDensity/CreateTrafficDensity` | ESP32 (original endpoint, kept) |
| `POST /Images/CreateImages` | Camera (original endpoint, kept) |
| `POST /Device/ControllerStatus`, `POST /Device/CameraStatus` | ESP32, camera |
| `GET /Violation/GetAllViolations` | Website. `page`, `pageSize`, `laneId`, `from`, `to`, `minSpeed`, `maxSpeed`, `sort`, `ascending` |
| `GET /TrafficDensity/GetAllTrafficDensitys` | Website. `page`, `pageSize`, `laneId`, `from`, `to` |
| `GET /Reports/Summary?from=&to=` | Website. Hourly totals, up to 92 days |
| `GET /Device/Status`, `GET /Images/GetRecentImages` | Website |
| `GET /Lane/GetAllLanes`, `POST /Lane/CreateLane`, `PUT /Lane/UpdateLane` | Website |
| `GET /health` (no prefix, no key) | Anyone |

Devices may repeat any report. A repeated event, photo or cycle returns success and is stored once. An event ID reused with a different speed or time returns 409.

All times are UTC. `violationTimeFromDevice` tells whether the time came from the device or is only the time of receipt. `density` is a running vehicle total, not a percentage.

## Change the database

```
dotnet tool restore
dotnet ef migrations add NameOfTheChange
```

Tests: see [docs/testing.md](../docs/testing.md).
