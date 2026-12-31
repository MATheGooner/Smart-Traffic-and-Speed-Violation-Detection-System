# Hardware

The pins below come from the firmware. **They have not been compared with the physical wiring**, so check them before powering anything.

## Devices

| Device | Role |
|---|---|
| Arduino Nano A | Counts and measures lanes 1 and 2 |
| Arduino Nano B | Counts and measures lanes 3 and 4 |
| Central ESP32 | Ranks lanes, drives the lights, triggers cameras, reports to the backend |
| ESP32-CAM 1 to 4 | Photographs violations in its own lane |

## Ultrasonic sensors (HC-SR04)

Sensor A counts and starts the timing. Sensor B is 10 cm further along the lane.

| Board | Lane | A trigger | A echo | B trigger | B echo |
|---|---|---|---|---|---|
| Nano A | 1 | D3 | D2 | D5 | D4 |
| Nano A | 2 | D9 | D8 | D11 | D10 |
| Nano B | 3 | D3 | D2 | D5 | D4 |
| Nano B | 4 | D7 | D6 | **D8** | **D9** |

Lane 4's sensor B has trigger and echo the other way round from Nano A. Every earlier version of the firmware does the same, so it was kept.

## Central ESP32

| Lane | Red | Yellow | Green | Camera trigger |
|---|---|---|---|---|
| 1 | 13 | 12 | 14 | 4 |
| 2 | 27 | 26 | 25 | 16 |
| 3 | 33 | 32 | 15 | 17 |
| 4 | 19 | 18 | 5 | 2 |

| Connection | ESP32 pin |
|---|---|
| Nano A TX (D1) | GPIO34 |
| Nano B TX (D1) | GPIO35 |
| Nano resets | GPIO22 and GPIO23 are named in the original design but no firmware has ever used them |

Each camera receives its trigger on GPIO3. All boards need a common ground.

## Check these on the real hardware

- **Voltage.** A Nano sends 5 V, and ESP32 inputs accept 3.3 V. GPIO34 and GPIO35 need a divider or level shifter. The firmware cannot show whether one is fitted.
- **Start-up pins.** GPIO2, 5, 12 and 15 affect how an ESP32 boots. If GPIO12 is pulled high at power-on, the board may not start.
- **Board type.** GPIO16 and 17 are not available on ESP32 modules with PSRAM (WROVER).
- **Camera programming.** GPIO3 is also the camera's serial receive pin. Disconnect the trigger wire while flashing a camera.

## Messages between boards

**Nano to ESP32:** serial, 9600 baud, one way. Each line ends in `*` and a two-digit hexadecimal checksum (the XOR of the characters before the `*`).

| Message | Meaning |
|---|---|
| `COUNT:L1:42` | Vehicles counted in lane 1 since the Nano started. Sent on each change and every 2 s |
| `VIOLATION:L1:27.35:7` | Speed in km/h and a sequence number. Sent twice; the ESP32 ignores the repeat |
| `SENSOR:L1:3` | Which sensors give readings |
| `BOOT:A` | The Nano restarted, so its counts begin again at zero |

Totals are sent instead of single events, so a lost message corrects itself.

**ESP32 to camera:** the existing trigger wire. A rising edge still means "violation". After a 12 ms start pulse, 56 bits follow as short (2 ms) and long (5 ms) pulses: the ESP32's boot number, the event number, the speed and a checksum. If the checksum is wrong the camera still takes the photos, but stores them under its own event ID **without a speed**, so a photo is never matched to the wrong measurement.
