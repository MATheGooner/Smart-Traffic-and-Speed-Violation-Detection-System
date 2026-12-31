# Smart Traffic and Speed Violation Detection System

A four-lane traffic system that counts vehicles, gives the busiest lane the first green, measures speed and photographs vehicles above 20 km/h.

```
8 x HC-SR04 -> 2 x Arduino Nano -> central ESP32 -> 4 x ESP32-CAM -> SD card
                                        |                 |
                                        +---- HTTPS ------+-> ASP.NET Core + MySQL + Cloudinary -> Next.js dashboard
```

| Folder | Contents |
|---|---|
| `Microcontroller Codes/` | Seven independent sketches, one folder per device |
| `Firmware Tests/` | Tests of the firmware logic that run on a PC |
| `Project Backend/` | ASP.NET Core API, Entity Framework Core, MySQL |
| `Backend Tests/` | API and database tests |
| `Project Frontend/` | Next.js dashboard |
| `docs/` | Hardware, firmware, deployment, testing and security guides |

## How it behaves

- **Counting and speed.** Each lane has sensor A and, 10 cm further on, sensor B. Sensor A counts the vehicle. The time between the two sensors gives the speed: `km/h = (0.10 / seconds) * 3.6`. If the vehicle does not reach sensor B correctly, no speed is reported.
- **Priority.** At the start of a cycle the ESP32 ranks the lanes by the vehicles that arrived since the last ranking. All four lanes are then served once, busiest first, with the same 10 s green, 3 s yellow and 1 s all-red. Vehicles arriving during a cycle count towards the next one, so a lane never waits beyond fourth place.
- **Violations.** The ESP32 sends the event ID and measured speed to that lane's camera over the existing trigger wire. The camera takes two photos, saves them to its SD card and then uploads them. The backend joins the ESP32's report and the photos into one record by event ID.

## Start here

1. Replace the exposed credentials: [docs/security.md](docs/security.md)
2. Set up the backend: [Project Backend/README.md](Project%20Backend/README.md)
3. Set up the website: [Project Frontend/README.md](Project%20Frontend/README.md)
4. Flash the boards: [docs/firmware.md](docs/firmware.md)
5. Test the hardware: [docs/testing.md](docs/testing.md)

See also [docs/hardware.md](docs/hardware.md), [docs/deployment.md](docs/deployment.md) and the [implementation log](docs/implementation-log.md).
