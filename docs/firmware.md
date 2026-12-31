# Firmware

All seven boards must be updated together, because the message format between them changed.

## The seven sketches

| Folder in `Microcontroller Codes/` | Board setting |
|---|---|
| `Nano_A__Counting_and_Speed_Logic` | Arduino Nano |
| `Nano_B__Counting_and_Speed_Logic` | Arduino Nano |
| `ESP_32_Traffic_Control` | ESP32 Dev Module |
| `ESP32_CAM_Capturing_Lane_1` to `_4` | AI Thinker ESP32-CAM |

Each folder is complete by itself. `lane_sensing.h` is identical in both Nano folders and `trigger_link.h` is identical in the five ESP32 folders: change every copy together.

## Build and upload

1. Install the Arduino IDE with the board packages **esp32 3.2.0** and **Arduino AVR 1.8.6**, and the library **ArduinoJson 7.4.2**.
2. In the ESP32 folder and in each camera folder, copy `secrets.example.h` to `secrets.h` and fill it in. Git ignores `secrets.h`.
   - Every device has its own `DEVICE_KEY`, matching the backend's settings.
   - Set `BACKEND_ROOT_CA` for production. Without it the connection is encrypted, but the board does not check which server it is talking to.
3. Open the `.ino` file in each folder, choose the board and upload. Disconnect the Nano's TX wire or the camera's trigger wire if it disturbs the upload.

## Settings

| Setting | Value | Where |
|---|---|---|
| Sensor distance | 10 cm | `lane_sensing.h` |
| Speed limit | 20 km/h | `lane_sensing.h`; also stated in the ESP32 and camera sketches, the backend (`TrafficRules.cs`) and the website (`lib/types.ts`) |
| Vehicle present / gone | closer than 20 cm / further than 22 cm | `lane_sensing.h` |
| Accepted time between sensors | 3 ms to 2 s | `lane_sensing.h` |
| Slowest possible speed for a violation | 15 km/h | `MAX_VIOLATION_TRANSIT_US` in `lane_sensing.h`. New value: a speed above the limit is dropped if the samples would also allow less than this |
| Green, yellow | 10 s, 3 s | `traffic_logic.h`, from the project report |
| All red between lanes | 1 s | `traffic_logic.h`. New value: the original code had an all-red state but no safe pause between lanes |

## What happens when something fails

| Failure | Behaviour |
|---|---|
| Sensor gives no echo | Not treated as a vehicle. The dashboard shows the sensor as failed |
| Vehicle never reaches sensor B | Counted, with no speed |
| Timing too uncertain for a violation | Counted, not reported as speeding |
| A Nano stops | Its lanes keep their turn with no new counts. The dashboard shows it offline |
| No Wi-Fi | Lights and cameras keep working. The ESP32 holds a limited number of reports in memory; cameras keep photos on the SD card and upload them later |
| No time from the internet | Records are sent without a time, and the backend marks the time of receipt as such |
| SD card fails | The camera uploads directly from memory |
