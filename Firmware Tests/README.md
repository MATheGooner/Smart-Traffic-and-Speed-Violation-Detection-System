# Firmware tests

These run the real decision logic from the sketches on a PC: speed, vehicle detection, counting, messages, lane ranking, light sequence and the camera trigger signal. They do not test sensors, wiring or timing on real boards.

With any C++17 compiler, from this folder:

```
g++ -std=c++17 -O2 -Wall -Wextra -o firmware-tests test_firmware.cpp
./firmware-tests
```

The program ends with an error code if a check fails. For tests on the real hardware, see [docs/testing.md](../docs/testing.md).
