// Central ESP32: traffic lights, lane priority, camera triggers and reporting.
//
// loop() (core 1) reads both Nanos, runs the lights and drives the camera
// trigger wires. It never waits for anything. networkTask (core 0) does all the
// HTTPS work, so a slow or missing internet connection cannot delay traffic
// control or a violation photo.
//
// Copy secrets.example.h to secrets.h and fill it in before flashing.
#include <Arduino.h>
#include <ArduinoJson.h>
#include <HTTPClient.h>
#include <Preferences.h>
#include <WiFi.h>
#include <WiFiClientSecure.h>
#include <sys/time.h>

#include "traffic_logic.h"
#include "trigger_link.h"

#if __has_include("secrets.h")
#include "secrets.h"
#else
#warning "secrets.h not found: building with placeholder settings from secrets.example.h"
#include "secrets.example.h"
#endif

using namespace traffic;

// === Traffic Light Pins ===
#define L1_RED 13
#define L1_YELLOW 12
#define L1_GREEN 14

#define L2_RED 27
#define L2_YELLOW 26
#define L2_GREEN 25

#define L3_RED 33
#define L3_YELLOW 32
#define L3_GREEN 15

#define L4_RED 19
#define L4_YELLOW 18
#define L4_GREEN 5

// === Violation Trigger Output Pins (connected to ESP32-CAM input pins) ===
#define L1_VIOLATION_PIN 4
#define L2_VIOLATION_PIN 16
#define L3_VIOLATION_PIN 17
#define L4_VIOLATION_PIN 2

// === Nano Serial Pins ===
#define NANO_A_RX 34
#define NANO_B_RX 35
// Assigned in the original design but never driven by any version of the
// firmware. They stay as inputs so that a wired reset line is not disturbed.
#define NANO_A_RESET 22
#define NANO_B_RESET 23

const uint8_t RED_PINS[LANES] = {L1_RED, L2_RED, L3_RED, L4_RED};
const uint8_t YELLOW_PINS[LANES] = {L1_YELLOW, L2_YELLOW, L3_YELLOW, L4_YELLOW};
const uint8_t GREEN_PINS[LANES] = {L1_GREEN, L2_GREEN, L3_GREEN, L4_GREEN};
const uint8_t TRIGGER_PINS[LANES] = {L1_VIOLATION_PIN, L2_VIOLATION_PIN, L3_VIOLATION_PIN,
                                     L4_VIOLATION_PIN};

const char* const VIOLATION_PATH = "/TrafficControlSystem/Violation/CreateViolation";
const char* const CYCLE_PATH = "/TrafficControlSystem/TrafficDensity/RecordCycle";
const char* const STATUS_PATH = "/TrafficControlSystem/Device/ControllerStatus";

const int SPEED_LIMIT_KMH = 20;              // matches lane_sensing.h on the Nanos
const uint32_t NANO_TIMEOUT_MS = 6000;       // three missed heartbeats
const uint32_t RETRY_DELAY_MS = 5000;
const time_t EARLIEST_VALID_TIME = 1700000000;  // earlier means NTP has not synced

HardwareSerial nanoA(1);
HardwareSerial nanoB(2);

// ---- State owned by loop() ----------------------------------------------------------
struct NanoLink {
  LineReader reader;
  uint32_t lastMessageMs = 0;
  bool heard = false;
};

NanoLink linkA, linkB;
LaneCounts counts;
SignalController signals;
ViolationFilter violationFilter;
uint8_t sensorHealth[LANES] = {0, 0, 0, 0};
uint32_t rejectedMessages = 0;
uint16_t bootId = 0;
uint16_t eventSeq = 0;
uint32_t lastCycleMs = 0;

const uint8_t TRIGGER_QUEUE = 8;
struct TriggerLine {
  trigger_link::Transmitter tx;
  trigger_link::EventData waiting[TRIGGER_QUEUE];
  uint8_t head = 0;
  uint8_t length = 0;
};
TriggerLine triggerLines[LANES];

// ---- Records handed to networkTask -----------------------------------------------------
struct Moment {
  int64_t epochMs;    // 0 if the clock had not synced yet
  uint32_t uptimeMs;  // lets the time be worked out after a later sync
};

struct ViolationRecord {
  uint8_t lane;
  trigger_link::EventData event;
  Moment at;
};

struct CycleRecord {
  uint32_t cycle;
  uint32_t intervalMs;
  uint32_t arrivals[LANES];
  uint32_t totals[LANES];
  uint8_t order[LANES];
  Moment at;
};

struct StatusRecord {
  uint32_t cycle;
  Phase phase;
  uint32_t phaseMs;
  int8_t activeLane;
  uint8_t order[LANES];
  uint32_t snapshot[LANES];
  uint32_t pending[LANES];
  uint8_t health[LANES];
  bool nanoA;
  bool nanoB;
  uint32_t rejected;
};

QueueHandle_t violationQueue;
QueueHandle_t cycleQueue;
QueueHandle_t statusQueue;

// ---- Time --------------------------------------------------------------------------------
int64_t epochNowMs() {
  struct timeval tv;
  gettimeofday(&tv, nullptr);
  if (tv.tv_sec < EARLIEST_VALID_TIME) return 0;
  return (int64_t)tv.tv_sec * 1000 + tv.tv_usec / 1000;
}

Moment momentNow() {
  return {epochNowMs(), millis()};
}

// Adds an ISO 8601 UTC time, or leaves the field out if the time is unknown.
void addTime(JsonDocument& doc, const char* key, const Moment& m) {
  int64_t ms = m.epochMs;
  if (ms == 0) {
    const int64_t now = epochNowMs();
    if (now == 0) return;
    ms = now - (uint32_t)(millis() - m.uptimeMs);
  }
  const time_t seconds = ms / 1000;
  struct tm t;
  gmtime_r(&seconds, &t);
  char text[32];
  const size_t n = strftime(text, sizeof(text), "%Y-%m-%dT%H:%M:%S", &t);
  snprintf(text + n, sizeof(text) - n, ".%03dZ", (int)(ms % 1000));
  doc[key] = text;
}

// ---- Lights --------------------------------------------------------------------------------
void applyLights() {
  // Everything that must go off is switched off before anything goes on, so two
  // lanes can never show green together.
  for (uint8_t i = 0; i < LANES; ++i) {
    const Light light = signals.light(i);
    if (light != LIGHT_GREEN) digitalWrite(GREEN_PINS[i], LOW);
    if (light != LIGHT_YELLOW) digitalWrite(YELLOW_PINS[i], LOW);
    if (light == LIGHT_RED) digitalWrite(RED_PINS[i], HIGH);
  }
  for (uint8_t i = 0; i < LANES; ++i) {
    const Light light = signals.light(i);
    if (light == LIGHT_RED) continue;
    digitalWrite(RED_PINS[i], LOW);
    digitalWrite(light == LIGHT_GREEN ? GREEN_PINS[i] : YELLOW_PINS[i], HIGH);
  }
}

// ---- Camera triggers -------------------------------------------------------------------------
void queueTrigger(uint8_t lane, const trigger_link::EventData& event) {
  TriggerLine& line = triggerLines[lane];
  if (line.length == TRIGGER_QUEUE) {
    Serial.printf("Lane %u camera queue full, photo skipped\n", lane + 1);
    return;
  }
  line.waiting[(line.head + line.length) % TRIGGER_QUEUE] = event;
  ++line.length;
}

void updateTriggers() {
  for (uint8_t i = 0; i < LANES; ++i) {
    TriggerLine& line = triggerLines[i];
    if (!line.tx.busy() && line.length > 0) {
      line.tx.start(line.waiting[line.head], micros());
      line.head = (line.head + 1) % TRIGGER_QUEUE;
      --line.length;
    } else {
      line.tx.update(micros());
    }
    digitalWrite(TRIGGER_PINS[i], line.tx.level() ? HIGH : LOW);
  }
}

// ---- Nano messages ------------------------------------------------------------------------------
void handleViolation(const Message& m) {
  if (!violationFilter.accept(m, millis())) return;
  ViolationRecord record;
  record.lane = m.lane;
  record.event.boot = bootId;
  record.event.seq = ++eventSeq;
  record.event.centiKmh = m.centiKmh;
  record.at = momentNow();
  queueTrigger(m.lane, record.event);  // photo first
  if (xQueueSend(violationQueue, &record, 0) != pdTRUE) {
    Serial.println("Violation upload queue full, record dropped");
  }
  Serial.printf("Violation: lane %u, %u.%02u km/h\n", m.lane + 1, m.centiKmh / 100,
                m.centiKmh % 100);
}

void handleLine(NanoLink& link, char board, const char* line) {
  const Message m = parseMessage(line);
  // Each Nano may only speak for its own two lanes.
  const bool ownLane = m.type == MSG_BOOT ? m.board == board
                                          : (board == 'A' ? m.lane < 2 : m.lane >= 2);
  if (m.type == MSG_INVALID || !ownLane) {
    ++rejectedMessages;
    return;
  }
  link.lastMessageMs = millis();
  link.heard = true;
  switch (m.type) {
    case MSG_COUNT: counts.onTotal(m.lane, m.value); break;
    case MSG_VIOLATION: handleViolation(m); break;
    case MSG_SENSOR: sensorHealth[m.lane] = (uint8_t)m.value; break;
    case MSG_BOOT: counts.onNanoBoot(m.board); break;
    default: break;
  }
}

void readNano(HardwareSerial& port, NanoLink& link, char board) {
  while (port.available()) {
    if (link.reader.push((char)port.read())) handleLine(link, board, link.reader.line());
  }
}

bool online(const NanoLink& link) {
  return link.heard && millis() - link.lastMessageMs < NANO_TIMEOUT_MS;
}

// ---- Reporting ---------------------------------------------------------------------------------------
void publishStatus() {
  StatusRecord s;
  s.cycle = signals.cycle();
  s.phase = signals.phase();
  s.phaseMs = signals.phaseDuration();
  s.activeLane = signals.activeLane();
  for (uint8_t i = 0; i < LANES; ++i) {
    s.order[i] = signals.order()[i];
    s.snapshot[i] = signals.snapshot()[i];
    s.pending[i] = counts.pending(i);
    s.health[i] = sensorHealth[i];
  }
  s.nanoA = online(linkA);
  s.nanoB = online(linkB);
  s.rejected = rejectedMessages;
  xQueueOverwrite(statusQueue, &s);  // only the newest state matters
}

void publishCycle() {
  CycleRecord c;
  c.cycle = signals.cycle();
  c.intervalMs = millis() - lastCycleMs;
  lastCycleMs = millis();
  for (uint8_t i = 0; i < LANES; ++i) {
    c.arrivals[i] = signals.snapshot()[i];
    c.totals[i] = counts.lifetime(i);
    c.order[i] = signals.order()[i];
  }
  c.at = momentNow();
  if (xQueueSend(cycleQueue, &c, 0) != pdTRUE) {  // keep the newest cycles
    CycleRecord oldest;
    xQueueReceive(cycleQueue, &oldest, 0);
    xQueueSend(cycleQueue, &c, 0);
  }
  Serial.printf("Cycle %lu order: %u %u %u %u\n", (unsigned long)c.cycle, c.order[0] + 1,
                c.order[1] + 1, c.order[2] + 1, c.order[3] + 1);
}

enum PostResult { POST_OK, POST_RETRY, POST_REJECTED };

PostResult postJson(const char* path, const JsonDocument& doc) {
  static WiFiClientSecure secureClient;
  static WiFiClient plainClient;
  static bool configured = false;
  if (!configured) {
    configured = true;
    if (strlen(BACKEND_ROOT_CA) > 0) secureClient.setCACert(BACKEND_ROOT_CA);
    else secureClient.setInsecure();  // encrypted, but the server is not verified
  }

  const String url = String(BACKEND_BASE_URL) + path;
  HTTPClient http;
  http.setConnectTimeout(8000);
  http.setTimeout(8000);
  const bool begun = url.startsWith("https://") ? http.begin(secureClient, url)
                                                : http.begin(plainClient, url);
  if (!begun) return POST_RETRY;
  http.addHeader("Content-Type", "application/json");
  http.addHeader("X-Device-Key", DEVICE_KEY);
  String body;
  serializeJson(doc, body);
  const int code = http.POST(body);
  http.end();

  if (code >= 200 && code < 300) return POST_OK;
  Serial.printf("POST %s failed: %d\n", path, code);
  // These mean the data itself is wrong, so sending it again cannot help.
  if (code == 400 || code == 409 || code == 413 || code == 422) return POST_REJECTED;
  return POST_RETRY;
}

PostResult sendViolation(const ViolationRecord& r) {
  char id[trigger_link::EVENT_ID_SIZE];
  trigger_link::formatEventId(id, r.lane + 1, r.event);
  JsonDocument doc;
  doc["eventId"] = id;
  doc["laneId"] = r.lane + 1;
  doc["speed"] = r.event.centiKmh / 100.0;
  doc["speedLimit"] = SPEED_LIMIT_KMH;
  addTime(doc, "violationTime", r.at);
  return postJson(VIOLATION_PATH, doc);
}

PostResult sendCycle(const CycleRecord& c) {
  char id[24];
  snprintf(id, sizeof(id), "C%05u-%lu", bootId, (unsigned long)c.cycle);
  JsonDocument doc;
  doc["cycleId"] = id;
  doc["intervalSeconds"] = c.intervalMs / 1000.0;
  addTime(doc, "date", c.at);
  JsonArray lanes = doc["lanes"].to<JsonArray>();
  for (uint8_t position = 0; position < LANES; ++position) {
    const uint8_t lane = c.order[position];
    JsonObject o = lanes.add<JsonObject>();
    o["laneId"] = lane + 1;
    o["arrivals"] = c.arrivals[lane];
    o["totalCount"] = c.totals[lane];
    o["priorityRank"] = position + 1;
  }
  return postJson(CYCLE_PATH, doc);
}

void sendStatus(const StatusRecord& s) {
  JsonDocument doc;
  doc["bootId"] = bootId;
  doc["cycle"] = s.cycle;
  doc["phase"] = s.phase == PHASE_GREEN ? "green" : s.phase == PHASE_YELLOW ? "yellow" : "all_red";
  doc["phaseDurationMs"] = s.phaseMs;
  if (s.activeLane >= 0) doc["activeLaneId"] = s.activeLane + 1;
  doc["nanoAOnline"] = s.nanoA;
  doc["nanoBOnline"] = s.nanoB;
  doc["rejectedMessages"] = s.rejected;
  doc["wifiRssi"] = WiFi.RSSI();
  doc["uptimeSeconds"] = millis() / 1000;
  doc["clockSynced"] = epochNowMs() != 0;
  JsonArray lanes = doc["lanes"].to<JsonArray>();
  for (uint8_t position = 0; position < LANES; ++position) {
    const uint8_t lane = s.order[position];
    JsonObject o = lanes.add<JsonObject>();
    o["laneId"] = lane + 1;
    o["priorityRank"] = position + 1;
    o["cycleCount"] = s.snapshot[lane];
    o["pendingCount"] = s.pending[lane];
    o["sensorAOk"] = (s.health[lane] & 1) != 0;
    o["sensorBOk"] = (s.health[lane] & 2) != 0;
  }
  postJson(STATUS_PATH, doc);
}

void networkTask(void*) {
  for (;;) {
    if (WiFi.status() != WL_CONNECTED) {
      vTaskDelay(pdMS_TO_TICKS(500));
      continue;
    }
    // A record leaves its queue only once the server has accepted or refused it.
    ViolationRecord violation;
    if (xQueuePeek(violationQueue, &violation, 0) == pdTRUE) {
      if (sendViolation(violation) == POST_RETRY) {
        vTaskDelay(pdMS_TO_TICKS(RETRY_DELAY_MS));
      } else {
        xQueueReceive(violationQueue, &violation, 0);
      }
      continue;
    }
    StatusRecord status;
    if (xQueueReceive(statusQueue, &status, 0) == pdTRUE) sendStatus(status);

    CycleRecord cycle;
    if (xQueueReceive(cycleQueue, &cycle, 0) == pdTRUE) {
      if (sendCycle(cycle) == POST_RETRY) {
        xQueueSendToFront(cycleQueue, &cycle, 0);
        vTaskDelay(pdMS_TO_TICKS(RETRY_DELAY_MS));
      }
    }
    vTaskDelay(pdMS_TO_TICKS(20));
  }
}

// ---- Setup and loop ---------------------------------------------------------------------------------------
uint16_t nextBootId() {
  Preferences prefs;
  prefs.begin("traffic", false);
  const uint16_t id = prefs.getUShort("boot", 0) + 1;
  prefs.putUShort("boot", id);
  prefs.end();
  return id;
}

void setup() {
  // Lights first, so the junction is all-red while everything else starts.
  for (uint8_t i = 0; i < LANES; ++i) {
    pinMode(RED_PINS[i], OUTPUT);
    pinMode(YELLOW_PINS[i], OUTPUT);
    pinMode(GREEN_PINS[i], OUTPUT);
    pinMode(TRIGGER_PINS[i], OUTPUT);
    digitalWrite(TRIGGER_PINS[i], LOW);
  }
  signals.begin(millis());
  applyLights();

  Serial.setTxBufferSize(1024);  // debug output must not stall loop()
  Serial.begin(115200);
  bootId = nextBootId();
  Serial.printf("ESP32 traffic controller, boot %u\n", bootId);

  // RX only: GPIO34 and GPIO35 are inputs, and nothing is sent to the Nanos.
  nanoA.setRxBufferSize(512);
  nanoB.setRxBufferSize(512);
  nanoA.begin(9600, SERIAL_8N1, NANO_A_RX, -1);
  nanoB.begin(9600, SERIAL_8N1, NANO_B_RX, -1);

  violationQueue = xQueueCreate(32, sizeof(ViolationRecord));
  cycleQueue = xQueueCreate(32, sizeof(CycleRecord));
  statusQueue = xQueueCreate(1, sizeof(StatusRecord));

  WiFi.mode(WIFI_STA);
  WiFi.setAutoReconnect(true);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);  // connects in the background
  configTime(0, 0, "pool.ntp.org");

  xTaskCreatePinnedToCore(networkTask, "network", 12288, nullptr, 1, nullptr, 0);
  signals.begin(millis());
  lastCycleMs = millis();
}

void loop() {
  readNano(nanoA, linkA, 'A');
  readNano(nanoB, linkB, 'B');

  const SignalEvent event = signals.update(millis(), counts);
  if (event != SIGNAL_NONE) {
    applyLights();
    if (event == SIGNAL_CYCLE_STARTED) publishCycle();
    publishStatus();
  }

  updateTriggers();
}
