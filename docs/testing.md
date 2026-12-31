# Testing

There are three separate levels. Passing one says nothing about the next.

1. **Software tests** check calculations and decisions on a PC.
2. **Compilation** shows that a sketch is valid for its board.
3. **Hardware validation** shows that the built system measures correctly. **It has not been done.**

## Software tests

| Part | How to run |
|---|---|
| Firmware logic | See [Firmware Tests/README.md](../Firmware%20Tests/README.md) |
| Backend, with SQLite | In `Backend Tests/`: `dotnet test` |
| Backend, with MySQL | The same, after setting `TEST_MYSQL` to a connection string without a database, such as `Server=127.0.0.1;Port=3306;User=root;Password=...` |
| Website | In `Project Frontend/`: `npm run typecheck`, `npm run lint`, `npm test`, `npm run build` |

The MySQL run also checks the migrations, including the upgrade of an old database. Each test creates its own `traffic_test_...` database and drops it afterwards. SQLite skips those two tests.

GitHub runs all of this, and compiles the seven sketches, through `.github/workflows/ci.yml`.

## Hardware validation

Do these in order, and write down the results.

| # | Test | Pass when |
|---|---|---|
| 1 | Measure the Nano TX voltage at GPIO34 and GPIO35 | It never exceeds 3.3 V |
| 2 | Compare the wiring with [hardware.md](hardware.md) | Every pin matches |
| 3 | Power on the ESP32 ten times with everything connected | It starts every time |
| 4 | Watch two full light cycles | Every lane gets one green, two lanes are never green together, and yellow follows green |
| 5 | Check that each sensor faces a surface 25 to 50 cm away, then leave the lanes empty for 10 minutes | No counts and no violations |
| 6 | Pass one object through each lane 20 times | Each lane counts exactly 20 |
| 7 | Pass objects through neighbouring lanes together | No extra counts (sensor cross-talk) |
| 8 | **Speed accuracy**, below | Within the error you decide to accept |
| 9 | Trigger each lane in turn | Only that lane's camera takes photos, and the record shows the right lane and speed |
| 10 | Turn off Wi-Fi, cause a violation, restart the camera, turn Wi-Fi on | The photos arrive once, in one record |

### Speed accuracy

Compare with an independent measurement, such as a phone filming at 240 frames per second past two marks 10 cm apart. Make at least 20 passes each at about 5, 10, 15, 20 and 25 km/h.

**Expect the largest errors near the limit.** At 20 km/h a vehicle covers 10 cm in 18 ms. Four sensors share a Nano and take turns, one ping every 4 ms, so only a few samples fall in that time. In simulation with ideal sensors, 1% of vehicles at 18 km/h, 22% at 20 km/h and 95% at 30 km/h were reported as violations. The firmware tests print the full table.

**Put a surface about 50 cm or less behind each lane, facing the sensors.** Without one, a sensor waits up to 38 ms for an echo. In simulation many vehicles faster than 10 km/h were then missed, and no speed could be measured at 18 km/h or above. It must be more than 22 cm away, or it will be taken for a vehicle.
The sensor's usual guidance is also to wait about 60 ms between pings, which would be too slow here. Test 7 shows whether the faster rate causes false readings in your model.

Until test 8 passes, treat measured speeds as indicative. Do not use them as evidence against anyone.
