# Implementation log

Record of the rehabilitation work, last updated 31 December 2026. How each part works now is described in the other files in `docs/`.

## Status

| Area | Written | Checked on a PC | Checked on hardware or in production |
|---|---|---|---|
| Seven firmware sketches | Yes | All compile. Logic tests pass | **No** |
| Backend | Yes | Builds. Tests pass on SQLite and MySQL 8.0.36 | **No** |
| Website | Yes | Typecheck, lint, tests and production build pass | **No** |
| Backend and website together | Yes | Yes, with simulated devices | **No** |
| Cloudinary upload | Yes | No, only against a stand-in | **No** |
| Docker image, GitHub workflow | Yes | No | **No** |

## Defects fixed

### Nano A and Nano B

- A failed reading counted as a vehicle at 0 cm. It is now ignored and reported as a sensor fault.
- Speed used one sensor and long delays. It now uses the time between sensors A and B, 10 cm apart, without blocking.
- One vehicle could be counted more than once. A lane now rearms only after the vehicle has left.
- Two vehicles between the sensors could be mixed up. They are counted, but get no speed.
- Messages had no error check. Each line now has a checksum, and totals are repeated so that a lost line loses no vehicles.

### Central ESP32

- The sketch did not compile (`setup()` was missing, and it called a function that did not exist).
- The lights blocked everything else, with about 48 seconds of all-red waiting. They now run beside message handling and networking.
- Lanes are ranked once per cycle from a snapshot. Each gets one 10 s green, 3 s yellow and 1 s all-red. New counts wait for the next ranking.
- Violations are sent to the camera at once, not after the light cycle.

### Four cameras

- Lane 3 did not compile and called itself Lane 2.
- Photos are saved to the SD card first and uploaded later. File names stay unique after a restart, and failed uploads are retried.
- Missing Wi-Fi or time no longer stops the camera.
- The existing trigger wire now also carries the event number and speed. If that data arrives damaged, the photo is stored without a speed.

### Backend

- The source did not compile.
- One event is now one violation with several photos. Sending it again creates no duplicate.
- Device time and time of receipt are kept apart. Photo names no longer overwrite each other.
- The four lanes are created automatically. Lists have pages, an empty list is a success, and input is validated.
- Every endpoint except `/health` needs a key. A camera key works only for its own lane.

### Website

- Invented lane readings, violations, statistics and status lights are gone. Errors, empty results and old data are shown as such.
- New responsive pages for Overview, Lanes, Violations, Reports and Settings, with sign-in and working sign-out.
- Settings report success only after the backend has saved the change.
- Static export, ignored build errors and the empty lockfile are gone, so it can build on Vercel.

## Speed measurement near the limit

The first complete run of the firmware tests, on 31 December 2026, exposed faults in the new Nano code:

- With nothing opposite the sensors to reflect a ping, 38% of simulated vehicles at 10 km/h were reported as speeding.
- With a surface 50 cm away, 29% of simulated vehicles at 18 km/h were.
- Some vehicles at 30 km/h were not counted.

Three changes followed:

1. An arrival is timed halfway between the last sample without the vehicle and the first with it.
2. The second, confirming sample is taken at once.
3. A violation is reported only if the slowest speed the samples allow is at least 15 km/h (`MAX_VIOLATION_TRANSIT_US`).

Simulated result, with ideal sensors, a 15 cm vehicle and a surface 50 cm away:

| True speed | Reported as a violation |
|---|---|
| 15 km/h or less | 0% |
| 18 km/h | 1% |
| 20 km/h | 22% |
| 22 km/h | 40% |
| 25 km/h | 66% |
| 30 km/h | 95% |
| 40 km/h | 65%, because short, fast vehicles can pass between samples |

This is the practical limit of four sensors taking turns on one Nano, 10 cm apart. Real sensors will do worse.

## Decisions

| Decision | Reason |
|---|---|
| 1 s all-red between lanes | The original had an all-red state but no safe pause |
| All seven boards must be updated together | The messages between them changed |
| .NET 6 kept | Installed SDK and packages match it. It has had no security updates since November 2024, so plan an upgrade to a supported version |
| Next.js 14.2.16 to 14.2.35 | Fixes within the same minor version |
| One operator account | Enough for one owner. Roles would need user storage |
| Speed limit is read-only on the website | It is fixed in the Nano firmware, so changing it only in the database would be misleading |

## Removed

| Item | Reason |
|---|---|
| Loose `.ino` files | Moved into one folder per sketch, as the Arduino IDE requires |
| Backend `bin`, `obj`, `.vs` and `Backend Server Codes` | Build output, some of it containing credentials |
| `WeatherForecastController`, empty repository and background service | Template code that did nothing |
| 68 website files | Unused components, invented data, and an ESP32 page that never reached a device |
| Notification settings | Nothing in the system sends notifications |
| GitHub Pages workflow | The website now needs a server |

## Outstanding

- [ ] Rotate every credential in [security.md](security.md)
- [ ] Decide whether to remove `Project Backend/Images/DSC00179.JPG`, which shows an identifiable person, from the Git history. It is no longer tracked
- [ ] Do the hardware tests in [testing.md](testing.md)
- [ ] Deploy the backend and website, and test one real Cloudinary upload
- [ ] Confirm that the GitHub workflow passes
- [ ] Upgrade from .NET 6
- [ ] Compare with the project report, which was not in the workspace
