# Smart Traffic and Speed Violation Detection System

An embedded four-lane traffic monitoring and control prototype that uses ultrasonic sensors, distributed microcontrollers and camera modules to count vehicles, prioritise traffic flow and record potential speed violations.

## System Architecture

```text
8 × HC-SR04 Ultrasonic Sensors
             |
     2 × Arduino Nano
             |
      Central ESP32
       /          \
Traffic Lights   4 × ESP32-CAM
                      |
                 SD Card
                      |
               HTTPS Upload
                      |
          ASP.NET Core API + MySQL
                      |
                   Cloudinary
                      |
              Next.js Dashboard
```

## Hardware and Software

| Component        | Purpose                                               |
| ---------------- | ----------------------------------------------------- |
| 2 × Arduino Nano | Process vehicle detection and counting for four lanes |
| 1 × ESP32        | Coordinate traffic signals and lane prioritisation    |
| 4 × ESP32-CAM    | Capture and upload lane-specific vehicle images       |
| 8 × HC-SR04      | Detect vehicles using two sensors per lane            |
| ASP.NET Core     | Backend API and application logic                     |
| MySQL            | Store vehicle, traffic and violation records          |
| Cloudinary       | Store uploaded vehicle images                         |
| Next.js          | Web-based monitoring dashboard                        |

## Key Features

**Vehicle detection and counting**

Each lane uses two ultrasonic sensors to detect vehicle movement. The Nano controllers process sensor readings and transmit lane counts to the central ESP32.

**Demand-based traffic prioritisation**

At the beginning of each traffic cycle, the ESP32 ranks all four lanes by accumulated vehicle demand. Each lane receives one turn, with busier lanes served first. Green, yellow and all-red durations are fixed at 10, 3 and 1 seconds respectively. New arrivals are considered in the next cycle, preventing a lane from being indefinitely skipped.

**Speed measurement**

Vehicle speed is estimated from the elapsed time between two sensors positioned 10 cm apart:

\[
\text{Speed (km/h)} = \frac{0.10}{\text{Elapsed time (s)}} \times 3.6
\]

The configured violation threshold is 20 km/h. Speed detection remains experimental and requires physical calibration and validation; it should not be treated as an enforcement-grade measurement.

**Image capture and violation records**

When a potential violation is detected, the ESP32 sends an event identifier and speed reading to the corresponding ESP32-CAM. The camera captures images, saves them to its SD card and uploads them. The backend associates the images and event data using the shared event identifier.

## Repository Structure

| Directory                | Description                                                                             |
| ------------------------ | --------------------------------------------------------------------------------------- |
| `Microcontroller Codes/` | Seven independent firmware sketches for the Nano boards, central ESP32 and four cameras |
| `Firmware Tests/`        | PC-based firmware logic tests                                                           |
| `Project Backend/`       | ASP.NET Core API and database integration                                               |
| `Backend Tests/`         | Backend and database tests                                                              |
| `Project Frontend/`      | Next.js monitoring dashboard                                                            |
| `docs/`                  | Hardware, firmware, testing, deployment and security documentation                      |

## Getting Started

- [Hardware architecture](docs/hardware.md)
- [Firmware setup and flashing](docs/firmware.md)
- [Testing guide](docs/testing.md)
- [Security and credential configuration](docs/security.md)
- [Deployment guide](docs/deployment.md)
- [Implementation log](docs/implementation-log.md)

For backend setup, see `Project Backend/README.md`. For dashboard setup, see `Project Frontend/README.md`.

## Project Status

The firmware, backend and dashboard have undergone local development and software-level testing. Integration has also been tested using simulated devices.

**Physical hardware validation and deployment have not yet been completed.** Sensor accuracy, speed measurement, electrical compatibility and end-to-end device communication must be verified on the actual hardware before operational use.

This project is an academic embedded-systems prototype exploring distributed microcontroller communication, sensor-based vehicle monitoring, traffic signal control and web-based data visualisation.
