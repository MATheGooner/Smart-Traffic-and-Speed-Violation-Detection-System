// ESP32-CAM for Lane 4: violation photography.
//
// The central ESP32 signals a violation on GPIO3 (see trigger_link.h). The
// camera takes two photos, saves them to the SD card and only then uploads them.
// Uploads run in a separate task, and trigger edges are recorded by an
// interrupt, so a violation is not missed while an upload is in progress.
//
// Without Wi-Fi, photos stay on the SD card and are uploaded later, including
// after a restart.
//
// Copy secrets.example.h to secrets.h and fill it in before flashing.
#include <Arduino.h>
#include <HTTPClient.h>
#include <Preferences.h>
#include <WiFi.h>
#include <WiFiClientSecure.h>
#include <sys/time.h>

#include "FS.h"
#include "SD_MMC.h"
#include "esp_camera.h"
#include "trigger_link.h"

#if __has_include("secrets.h")
#include "secrets.h"
#else
#warning "secrets.h not found: building with placeholder settings from secrets.example.h"
#include "secrets.example.h"
#endif

#define TRIGGER_PIN 3
#define LANE_ID 4

const int SPEED_LIMIT_KMH = 20;
const uint8_t PHOTOS_PER_EVENT = 2;
const uint32_t PHOTO_GAP_MS = 150;
const uint32_t DATA_WAIT_MS = 600;  // a full trigger frame lasts about 0.4 s
const uint32_t RETRY_DELAY_MS = 15000;
const uint32_t HARDWARE_RETRY_MS = 30000;
const uint32_t HEARTBEAT_MS = 60000;
const time_t EARLIEST_VALID_TIME = 1700000000;  // earlier means NTP has not synced

const char* const PHOTO_DIR = "/violations";
const char* const PENDING_DIR = "/pending";  // one file per photo still to upload
const char* const UPLOAD_PATH = "/TrafficControlSystem/Violation/UploadEvidence";
const char* const HEARTBEAT_PATH = "/TrafficControlSystem/Device/CameraStatus";

// ---- Trigger edges, recorded by an interrupt --------------------------------------------
struct Edge {
  uint32_t atUs;
  bool high;
};
const uint16_t EDGE_BUFFER = 512;  // room for four complete trigger frames
volatile Edge edges[EDGE_BUFFER];
volatile uint16_t edgeHead = 0;
volatile uint16_t edgeTail = 0;

void IRAM_ATTR onTriggerEdge() {
  const uint16_t next = (edgeHead + 1) % EDGE_BUFFER;
  if (next == edgeTail) return;
  edges[edgeHead].atUs = micros();
  edges[edgeHead].high = digitalRead(TRIGGER_PIN);
  edgeHead = next;
}

// ---- Events and photos --------------------------------------------------------------------
struct Moment {
  int64_t epochMs;    // 0 if the clock had not synced yet
  uint32_t uptimeMs;  // lets the time be worked out after a later sync
};

struct Event {
  bool hasData = false;   // speed and event number arrived intact
  bool complete = false;  // no more data will arrive
  trigger_link::EventData data;
  Moment triggeredAt = {0, 0};
};

struct Photo {
  uint8_t* bytes = nullptr;
  size_t length = 0;
  Moment takenAt = {0, 0};
};

// A photo that could not be saved, sent straight from memory instead.
struct DirectUpload {
  char query[320];
  uint8_t* bytes;
  size_t length;
};

const uint8_t EVENT_QUEUE = 8;
Event eventQueue[EVENT_QUEUE];
uint8_t eventHead = 0;
uint8_t eventCount = 0;

trigger_link::Receiver receiver;
QueueHandle_t directQueue;
uint16_t bootId = 0;
uint16_t localSeq = 0;
volatile bool cameraReady = false;
volatile bool sdReady = false;
volatile bool uploadsWaiting = true;  // look for photos left from before a restart
volatile uint32_t pendingUploads = 0;

// ---- Time ------------------------------------------------------------------------------------
int64_t epochNowMs() {
  struct timeval tv;
  gettimeofday(&tv, nullptr);
  if (tv.tv_sec < EARLIEST_VALID_TIME) return 0;
  return (int64_t)tv.tv_sec * 1000 + tv.tv_usec / 1000;
}

Moment momentNow() {
  return {epochNowMs(), millis()};
}

String isoTime(int64_t ms) {
  const time_t seconds = ms / 1000;
  struct tm t;
  gmtime_r(&seconds, &t);
  char text[32];
  const size_t n = strftime(text, sizeof(text), "%Y-%m-%dT%H:%M:%S", &t);
  snprintf(text + n, sizeof(text) - n, ".%03dZ", (int)(ms % 1000));
  return String(text);
}

// ---- Camera ------------------------------------------------------------------------------------
bool startCamera() {
  camera_config_t config = {};  // zero every field, including ones not set below
  config.ledc_channel = LEDC_CHANNEL_0;
  config.ledc_timer = LEDC_TIMER_0;
  config.pin_d0 = 5;
  config.pin_d1 = 18;
  config.pin_d2 = 19;
  config.pin_d3 = 21;
  config.pin_d4 = 36;
  config.pin_d5 = 39;
  config.pin_d6 = 34;
  config.pin_d7 = 35;
  config.pin_xclk = 0;
  config.pin_pclk = 22;
  config.pin_vsync = 25;
  config.pin_href = 23;
  config.pin_sccb_sda = 26;
  config.pin_sccb_scl = 27;
  config.pin_pwdn = 32;
  config.pin_reset = -1;
  config.xclk_freq_hz = 20000000;
  config.pixel_format = PIXFORMAT_JPEG;

  if (psramFound()) {
    config.frame_size = FRAMESIZE_VGA;
    config.jpeg_quality = 10;
    config.fb_count = 2;
    config.fb_location = CAMERA_FB_IN_PSRAM;
    config.grab_mode = CAMERA_GRAB_LATEST;  // never an old, buffered frame
  } else {
    config.frame_size = FRAMESIZE_QVGA;
    config.jpeg_quality = 12;
    config.fb_count = 1;
    config.fb_location = CAMERA_FB_IN_DRAM;
    config.grab_mode = CAMERA_GRAB_WHEN_EMPTY;
  }
  const esp_err_t result = esp_camera_init(&config);
  if (result != ESP_OK) Serial.printf("Camera init failed: 0x%x\n", result);
  return result == ESP_OK;
}

// Copies the frame out so that the driver gets its buffer back straight away.
Photo takePhoto() {
  Photo photo;
  camera_fb_t* frame = esp_camera_fb_get();
  if (!frame) {
    Serial.println("Camera capture failed");
    return photo;
  }
  photo.takenAt = momentNow();
  photo.bytes = (uint8_t*)(psramFound() ? ps_malloc(frame->len) : malloc(frame->len));
  if (photo.bytes) {
    memcpy(photo.bytes, frame->buf, frame->len);
    photo.length = frame->len;
  } else {
    Serial.println("Not enough memory for photo");
  }
  esp_camera_fb_return(frame);
  return photo;
}

// ---- SD card --------------------------------------------------------------------------------------
bool startSdCard() {
  if (!SD_MMC.begin() || SD_MMC.cardType() == CARD_NONE) {
    Serial.println("SD card not available");
    SD_MMC.end();
    return false;
  }
  if (!SD_MMC.exists(PHOTO_DIR)) SD_MMC.mkdir(PHOTO_DIR);
  if (!SD_MMC.exists(PENDING_DIR)) SD_MMC.mkdir(PENDING_DIR);
  return true;
}

bool writeFile(const String& path, const uint8_t* bytes, size_t length) {
  File file = SD_MMC.open(path, FILE_WRITE);
  if (!file) return false;
  const size_t written = file.write(bytes, length);
  file.close();
  return written == length;
}

// ---- Trigger handling --------------------------------------------------------------------------------
Event* newestEvent() {
  return eventCount == 0 ? nullptr : &eventQueue[(eventHead + eventCount - 1) % EVENT_QUEUE];
}

void onReceiverEvent(trigger_link::ReceiverEvent what) {
  if (what == trigger_link::RX_NONE) return;
  if (what == trigger_link::RX_START) {
    if (eventCount == EVENT_QUEUE) {
      Serial.println("Event queue full, trigger skipped");
      return;
    }
    Event event;
    event.triggeredAt = momentNow();
    eventQueue[(eventHead + eventCount) % EVENT_QUEUE] = event;
    ++eventCount;
    return;
  }
  Event* event = newestEvent();
  if (!event || event->complete) return;
  event->complete = true;
  if (what == trigger_link::RX_DATA) {
    event->hasData = true;
    event->data = receiver.data();
  }
}

void readTrigger() {
  while (edgeTail != edgeHead) {
    const uint32_t atUs = edges[edgeTail].atUs;
    const bool high = edges[edgeTail].high;
    edgeTail = (edgeTail + 1) % EDGE_BUFFER;
    onReceiverEvent(receiver.edge(high, atUs));
    onReceiverEvent(receiver.poll(atUs));
  }
  // Interrupts stay off so that no newer edge can slip in before poll().
  noInterrupts();
  const bool idle = edgeTail == edgeHead;
  const uint32_t nowUs = micros();
  interrupts();
  if (idle) onReceiverEvent(receiver.poll(nowUs));
}

// Waits while still decoding whatever arrives on the trigger wire.
void waitReadingTrigger(uint32_t ms) {
  const uint32_t start = millis();
  while (millis() - start < ms) {
    readTrigger();
    delay(1);
  }
}

// ---- Saving --------------------------------------------------------------------------------------------
String momentFields(const char* name, const Moment& m) {
  if (m.epochMs != 0) return String("&") + name + "=" + isoTime(m.epochMs);
  return String("&~") + name + "=" + String(m.uptimeMs);  // resolved in finalQuery()
}

void savePhoto(const Event& event, const String& eventId, uint8_t index, Photo& photo) {
  String query = "eventId=" + eventId + "&laneId=" + String(LANE_ID) +
                 "&imageIndex=" + String(index);
  if (event.hasData) {
    char speed[12];
    snprintf(speed, sizeof(speed), "%u.%02u", event.data.centiKmh / 100,
             event.data.centiKmh % 100);
    query += String("&speed=") + speed + "&speedLimit=" + String(SPEED_LIMIT_KMH);
  }
  query += momentFields("violationTime", event.triggeredAt);
  query += momentFields("capturedAt", photo.takenAt);

  const String name = eventId + "_" + String(index);
  // The first line records the boot, because uptimes only make sense within it.
  const String note = String(bootId) + "\n" + query + "\n";
  const String temporary = String(PHOTO_DIR) + "/" + name + ".tmp";
  const String pending = String(PENDING_DIR) + "/" + name + ".txt";
  // The photo is complete on the card before its upload note appears.
  if (sdReady && writeFile(String(PHOTO_DIR) + "/" + name + ".jpg", photo.bytes, photo.length) &&
      writeFile(temporary, (const uint8_t*)note.c_str(), note.length()) &&
      SD_MMC.rename(temporary, pending)) {
    free(photo.bytes);
    uploadsWaiting = true;
    Serial.printf("Saved %s\n", name.c_str());
    return;
  }

  if (sdReady) {
    Serial.println("SD write failed");
    sdReady = false;  // loop() will try to remount it
  }
  DirectUpload upload;
  strlcpy(upload.query, query.c_str(), sizeof(upload.query));
  upload.bytes = photo.bytes;
  upload.length = photo.length;
  if (xQueueSend(directQueue, &upload, 0) != pdTRUE) {
    Serial.println("No SD card and upload queue full, photo lost");
    free(photo.bytes);
  }
}

void handleNextEvent() {
  Photo photos[PHOTOS_PER_EVENT];
  for (uint8_t i = 0; i < PHOTOS_PER_EVENT; ++i) {
    if (i > 0) waitReadingTrigger(PHOTO_GAP_MS);
    if (cameraReady) photos[i] = takePhoto();
  }
  const uint32_t start = millis();
  while (!eventQueue[eventHead].complete && millis() - start < DATA_WAIT_MS) {
    waitReadingTrigger(5);
  }
  const Event event = eventQueue[eventHead];
  eventHead = (eventHead + 1) % EVENT_QUEUE;
  --eventCount;

  char id[trigger_link::EVENT_ID_SIZE];
  if (event.hasData) {
    trigger_link::formatEventId(id, LANE_ID, event.data);
  } else {
    // Without intact data the photo gets its own ID ("K") and no speed, so it
    // can never be mistaken for evidence of a particular measurement.
    snprintf(id, sizeof(id), "L%u-K%05u-%05u", LANE_ID, bootId, ++localSeq);
  }
  for (uint8_t i = 0; i < PHOTOS_PER_EVENT; ++i) {
    if (photos[i].bytes) savePhoto(event, id, i + 1, photos[i]);
  }
}

// ---- Uploading (separate task) ----------------------------------------------------------------------------
enum UploadResult { UPLOAD_OK, UPLOAD_RETRY, UPLOAD_REJECTED };

// Turns "&~name=uptime" into a real time if that is possible, or removes it.
String finalQuery(String query, uint16_t savedInBoot) {
  int at;
  while ((at = query.indexOf("&~")) >= 0) {
    const int equals = query.indexOf('=', at);
    int end = query.indexOf('&', at + 1);
    if (end < 0) end = query.length();
    String field;
    const int64_t now = epochNowMs();
    if (savedInBoot == bootId && now != 0) {
      const uint32_t uptime = strtoul(query.substring(equals + 1, end).c_str(), nullptr, 10);
      field = "&" + query.substring(at + 2, equals + 1) +
              isoTime(now - (uint32_t)(millis() - uptime));
    }
    query = query.substring(0, at) + field + query.substring(end);
  }
  return query;
}

UploadResult resultFor(int code) {
  if (code >= 200 && code < 300) return UPLOAD_OK;
  Serial.printf("Upload failed: %d\n", code);
  // These mean the data itself is wrong, so sending it again cannot help.
  if (code == 400 || code == 409 || code == 413 || code == 415 || code == 422) {
    return UPLOAD_REJECTED;
  }
  return UPLOAD_RETRY;
}

bool beginRequest(HTTPClient& http, const String& pathAndQuery) {
  static WiFiClientSecure secureClient;
  static WiFiClient plainClient;
  static bool configured = false;
  if (!configured) {
    configured = true;
    if (strlen(BACKEND_ROOT_CA) > 0) secureClient.setCACert(BACKEND_ROOT_CA);
    else secureClient.setInsecure();  // encrypted, but the server is not verified
  }
  const String url = String(BACKEND_BASE_URL) + pathAndQuery;
  http.setConnectTimeout(8000);
  http.setTimeout(15000);
  if (!(url.startsWith("https://") ? http.begin(secureClient, url)
                                   : http.begin(plainClient, url))) {
    return false;
  }
  http.addHeader("X-Device-Key", DEVICE_KEY);
  return true;
}

UploadResult uploadPending(const String& notePath) {
  File note = SD_MMC.open(notePath);
  if (!note) return UPLOAD_RETRY;
  const uint16_t savedInBoot = (uint16_t)note.readStringUntil('\n').toInt();
  const String query = finalQuery(note.readStringUntil('\n'), savedInBoot);
  note.close();

  String name = notePath.substring(notePath.lastIndexOf('/') + 1);
  name.replace(".txt", ".jpg");
  File photo = SD_MMC.open(String(PHOTO_DIR) + "/" + name);
  if (!photo || photo.size() == 0) {
    if (photo) photo.close();
    return UPLOAD_REJECTED;
  }
  HTTPClient http;
  UploadResult result = UPLOAD_RETRY;
  if (beginRequest(http, String(UPLOAD_PATH) + "?" + query)) {
    http.addHeader("Content-Type", "image/jpeg");
    // Streamed from the card, so the whole photo is never held in memory.
    result = resultFor(http.sendRequest("POST", &photo, photo.size()));
    http.end();
  }
  photo.close();
  return result;
}

UploadResult uploadDirect(const DirectUpload& upload) {
  HTTPClient http;
  if (!beginRequest(http, String(UPLOAD_PATH) + "?" + finalQuery(upload.query, bootId))) {
    return UPLOAD_RETRY;
  }
  http.addHeader("Content-Type", "image/jpeg");
  const UploadResult result = resultFor(http.POST(upload.bytes, upload.length));
  http.end();
  return result;
}

// Uploads one waiting photo. Returns false if the caller should pause.
bool uploadNextFromCard() {
  File dir = SD_MMC.open(PENDING_DIR);
  if (!dir) return true;
  String path;
  uint32_t waiting = 0;
  for (File file = dir.openNextFile(); file; file = dir.openNextFile()) {
    if (!file.isDirectory()) {
      if (waiting++ == 0) path = file.path();
    }
    file.close();
  }
  dir.close();
  pendingUploads = waiting;
  if (waiting == 0) return true;

  uploadsWaiting = true;
  const UploadResult result = uploadPending(path);
  if (result == UPLOAD_RETRY) return false;
  // The photo itself always stays on the card. The note is kept beside it, with
  // an extension that shows what happened.
  String kept = String(PHOTO_DIR) + path.substring(path.lastIndexOf('/'));
  kept.replace(".txt", result == UPLOAD_OK ? ".sent" : ".rejected");
  if (SD_MMC.exists(kept)) SD_MMC.remove(kept);
  if (!SD_MMC.rename(path, kept)) return false;
  pendingUploads = waiting - 1;
  return true;
}

void sendHeartbeat() {
  HTTPClient http;
  if (!beginRequest(http, HEARTBEAT_PATH)) return;
  http.addHeader("Content-Type", "application/json");
  char body[200];
  snprintf(body, sizeof(body),
           "{\"laneId\":%d,\"cameraReady\":%s,\"sdReady\":%s,\"clockSynced\":%s,"
           "\"pendingUploads\":%lu,\"wifiRssi\":%d,\"uptimeSeconds\":%lu}",
           LANE_ID, cameraReady ? "true" : "false", sdReady ? "true" : "false",
           epochNowMs() != 0 ? "true" : "false", (unsigned long)pendingUploads, WiFi.RSSI(),
           (unsigned long)(millis() / 1000));
  const int code = http.POST(String(body));
  if (code < 200 || code >= 300) Serial.printf("Heartbeat failed: %d\n", code);
  http.end();
}

void uploadTask(void*) {
  uint32_t lastHeartbeat = 0;
  bool heartbeatSent = false;
  for (;;) {
    vTaskDelay(pdMS_TO_TICKS(200));
    if (WiFi.status() != WL_CONNECTED) continue;

    if (!heartbeatSent || millis() - lastHeartbeat >= HEARTBEAT_MS) {
      heartbeatSent = true;
      lastHeartbeat = millis();
      sendHeartbeat();
    }

    DirectUpload upload;
    if (xQueuePeek(directQueue, &upload, 0) == pdTRUE) {
      if (uploadDirect(upload) == UPLOAD_RETRY) {
        vTaskDelay(pdMS_TO_TICKS(RETRY_DELAY_MS));
      } else {
        xQueueReceive(directQueue, &upload, 0);
        free(upload.bytes);
      }
      continue;
    }

    if (!sdReady || !uploadsWaiting) continue;
    uploadsWaiting = false;  // set again if photos remain or a new one arrives
    if (!uploadNextFromCard()) {
      uploadsWaiting = true;
      vTaskDelay(pdMS_TO_TICKS(RETRY_DELAY_MS));
    }
  }
}

// ---- Setup and loop -----------------------------------------------------------------------------------------
uint16_t nextBootId() {
  Preferences prefs;
  prefs.begin("camera", false);
  const uint16_t id = prefs.getUShort("boot", 0) + 1;
  prefs.putUShort("boot", id);
  prefs.end();
  return id;
}

void setup() {
  // Transmit only. GPIO3 is normally the serial receive pin, but on this board
  // it is the trigger input.
  Serial.begin(115200, SERIAL_8N1, -1, 1);
  bootId = nextBootId();
  Serial.printf("ESP32-CAM Lane %d, boot %u\n", LANE_ID, bootId);

  cameraReady = startCamera();
  sdReady = startSdCard();
  directQueue = xQueueCreate(4, sizeof(DirectUpload));

  WiFi.mode(WIFI_STA);
  WiFi.setAutoReconnect(true);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);  // connects in the background
  configTime(0, 0, "pool.ntp.org");

  // The pull-down keeps the input LOW if the controller is off or unplugged.
  pinMode(TRIGGER_PIN, INPUT_PULLDOWN);
  attachInterrupt(digitalPinToInterrupt(TRIGGER_PIN), onTriggerEdge, CHANGE);

  xTaskCreatePinnedToCore(uploadTask, "upload", 12288, nullptr, 1, nullptr, 0);
  Serial.println("Ready");
}

void loop() {
  static uint32_t lastHardwareCheck = 0;

  readTrigger();
  if (eventCount > 0) {
    handleNextEvent();
    return;
  }

  // Keep trying to recover a failed camera or SD card instead of halting.
  if ((!cameraReady || !sdReady) && millis() - lastHardwareCheck >= HARDWARE_RETRY_MS) {
    lastHardwareCheck = millis();
    if (!cameraReady) cameraReady = startCamera();
    if (!sdReady) {
      sdReady = startSdCard();
      if (sdReady) uploadsWaiting = true;
    }
  }
  delay(1);
}
