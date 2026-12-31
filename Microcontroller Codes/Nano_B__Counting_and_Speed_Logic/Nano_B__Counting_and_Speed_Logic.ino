// Arduino Nano B: vehicle counting and speed detection for Lanes 3 and 4.
//
// Sensor A of each lane counts vehicles and starts the timer. Sensor B, 10 cm
// further on, stops it. Speeds above 20 km/h are sent to the central ESP32.
// TX goes to ESP32 GPIO35 at 9600 baud. Nothing in loop() blocks, so both
// lanes are watched all the time.
#include <Arduino.h>
#include "lane_sensing.h"

using namespace lane_sensing;

const char BOARD = 'B';
const uint8_t LANE_IDS[2] = {3, 4};

// === Pins for Ultrasonic Sensors (Count = sensor A, Speed = sensor B) ===
// Lane 3
const uint8_t L3_Count_TRIG = 3;
const uint8_t L3_Count_ECHO = 2;
const uint8_t L3_Speed_TRIG = 5;
const uint8_t L3_Speed_ECHO = 4;

// Lane 4
const uint8_t L4_Count_TRIG = 7;
const uint8_t L4_Count_ECHO = 6;
const uint8_t L4_Speed_TRIG = 8;  // TRIG/ECHO run 8/9 here, the reverse of Nano A
const uint8_t L4_Speed_ECHO = 9;

const uint8_t TRIG_PINS[4] = {L3_Count_TRIG, L3_Speed_TRIG, L4_Count_TRIG, L4_Speed_TRIG};
const uint8_t ECHO_PINS[4] = {L3_Count_ECHO, L3_Speed_ECHO, L4_Count_ECHO, L4_Speed_ECHO};

const unsigned long HEARTBEAT_MS = 2000;

// Lines wait here until the serial buffer has room, so printing never blocks.
const uint8_t QUEUE_SIZE = 8;
char lineQueue[QUEUE_SIZE][MESSAGE_SIZE];
uint8_t queueHead = 0;
uint8_t queueLength = 0;

bool enqueue(const char* line) {
  if (queueLength == QUEUE_SIZE) return false;
  strcpy(lineQueue[(queueHead + queueLength) % QUEUE_SIZE], line);
  ++queueLength;
  return true;
}

void flushQueue() {
  if (queueLength == 0) return;
  const char* line = lineQueue[queueHead];
  if (Serial.availableForWrite() < (int)strlen(line) + 2) return;
  Serial.println(line);
  queueHead = (queueHead + 1) % QUEUE_SIZE;
  --queueLength;
}

struct NanoHal {
  uint32_t nowUs() { return micros(); }
  void trigger(uint8_t s) {
    digitalWrite(TRIG_PINS[s], HIGH);
    delayMicroseconds(10);
    digitalWrite(TRIG_PINS[s], LOW);
  }
  bool echoHigh(uint8_t s) { return digitalRead(ECHO_PINS[s]) == HIGH; }
};

struct SerialSink {
  uint16_t violationSeq = 0;

  void onCount(uint8_t lane, uint32_t total) {
    char line[MESSAGE_SIZE];
    formatCount(line, LANE_IDS[lane], total);
    enqueue(line);  // if the queue is full, the heartbeat resends the total
  }

  void onSpeed(uint8_t lane, uint16_t centiKmh) {
    if (!isViolation(centiKmh)) return;
    char line[MESSAGE_SIZE];
    formatViolation(line, LANE_IDS[lane], centiKmh, ++violationSeq);
    // The link is one-way, so send twice. The ESP32 drops the repeat.
    enqueue(line);
    enqueue(line);
  }
};

NanoHal hal;
SerialSink sink;
LaneMonitor<NanoHal, SerialSink> monitor(hal, sink);

void sendHeartbeat() {
  char line[MESSAGE_SIZE];
  for (uint8_t lane = 0; lane < 2; ++lane) {
    formatCount(line, LANE_IDS[lane], monitor.count(lane));
    enqueue(line);
    formatSensor(line, LANE_IDS[lane], monitor.health(lane));
    enqueue(line);
  }
}

void setup() {
  Serial.begin(9600);
  for (uint8_t s = 0; s < 4; ++s) {
    pinMode(TRIG_PINS[s], OUTPUT);
    digitalWrite(TRIG_PINS[s], LOW);
    pinMode(ECHO_PINS[s], INPUT);
  }
  char line[MESSAGE_SIZE];
  formatBoot(line, BOARD);
  enqueue(line);
}

void loop() {
  static unsigned long lastHeartbeat = 0;

  monitor.update();
  flushQueue();

  // Start a heartbeat only when it leaves room for counts and violations.
  if (millis() - lastHeartbeat >= HEARTBEAT_MS && queueLength == 0) {
    lastHeartbeat = millis();
    sendHeartbeat();
  }
}
