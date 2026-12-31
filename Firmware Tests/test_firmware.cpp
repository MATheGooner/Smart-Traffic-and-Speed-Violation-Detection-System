// PC tests for the firmware logic. See README.md in this folder.
// These check the logic only. They say nothing about real sensors or wiring.
#include <math.h>
#include <stdio.h>
#include <stdlib.h>

#include <algorithm>
#include <functional>
#include <string>
#include <vector>

#include "../Microcontroller Codes/ESP_32_Traffic_Control/traffic_logic.h"
#include "../Microcontroller Codes/ESP_32_Traffic_Control/trigger_link.h"
#include "../Microcontroller Codes/Nano_A__Counting_and_Speed_Logic/lane_sensing.h"

static int failures = 0;
static int checks = 0;
#define CHECK(condition)                                         \
  do {                                                           \
    ++checks;                                                    \
    if (!(condition)) {                                          \
      ++failures;                                                \
      printf("  FAILED line %d: %s\n", __LINE__, #condition);    \
    }                                                            \
  } while (0)

using namespace lane_sensing;

// ---- Speed formula --------------------------------------------------------------------
static void speedFormula() {
  float v = 0;
  CHECK(speedFromTransit(18000, v) && fabs(v - 20.0f) < 0.01f);  // 10 cm in 18 ms
  CHECK(speedFromTransit(36000, v) && fabs(v - 10.0f) < 0.01f);
  CHECK(speedFromTransit(9000, v) && fabs(v - 40.0f) < 0.01f);
  CHECK(speedFromTransit(360000, v) && fabs(v - 1.0f) < 0.01f);
  CHECK(!speedFromTransit(0, v));
  CHECK(!speedFromTransit(MIN_TRANSIT_US - 1, v));
  CHECK(!speedFromTransit(MAX_TRANSIT_US + 1, v));
  CHECK(!isViolation(2000));  // exactly 20 km/h is allowed
  CHECK(isViolation(2001));
}

static void invalidReadings() {
  CHECK(classifyEcho(0) == READING_INVALID);  // the old code saw this as 0 cm
  CHECK(classifyEcho(50) == READING_INVALID);
  CHECK(classifyEcho(600) == READING_NEAR);
  CHECK(classifyEcho(1200) == READING_HOLD);
  CHECK(classifyEcho(38000) == READING_CLEAR);
  LaneTracker lane;
  for (uint32_t t = 0; t < 5000000; t += 10000) lane.sampleA(READING_INVALID, t);
  CHECK(lane.count() == 0);
}

// ---- Presence and pairing ------------------------------------------------------------------
static void duplicatePrevention() {
  LaneTracker lane;
  uint32_t t = 0;
  auto a = [&](Reading r, int n) { while (n--) lane.sampleA(r, t += 10000); };
  a(READING_NEAR, 1);
  a(READING_CLEAR, 1);
  CHECK(lane.count() == 0);  // a single noisy sample is not a vehicle
  a(READING_NEAR, 200);
  CHECK(lane.count() == 1);  // a stationary vehicle counts once
  a(READING_CLEAR, 1);
  a(READING_NEAR, 5);
  a(READING_INVALID, 10);
  a(READING_NEAR, 5);
  CHECK(lane.count() == 1);  // dropouts do not count it again
  a(READING_CLEAR, 3);
  a(READING_NEAR, 2);
  CHECK(lane.count() == 2);  // rearmed for the next vehicle
}

static void sameVehiclePairing() {
  uint16_t speed = 0;
  auto arriveA = [](LaneTracker& l, uint32_t t) {
    l.sampleA(READING_NEAR, t);
    l.sampleA(READING_NEAR, t + 1000);
  };
  auto arriveB = [&](LaneTracker& l, uint32_t t) {
    l.sampleB(READING_NEAR, t, speed);
    return l.sampleB(READING_NEAR, t + 1000, speed);
  };
  auto clearA = [](LaneTracker& l, uint32_t t) {
    for (int i = 0; i < 3; ++i) l.sampleA(READING_CLEAR, t + i);
  };
  auto clearB = [&](LaneTracker& l, uint32_t t) {
    for (int i = 0; i < 3; ++i) l.sampleB(READING_CLEAR, t + i, speed);
  };
  {
    LaneTracker l;
    arriveA(l, 100000);
    CHECK(arriveB(l, 118000) == TRANSIT_SPEED && speed == 2000);
  }
  {  // B without A: nothing to pair it with
    LaneTracker l;
    CHECK(arriveB(l, 100000) == TRANSIT_NONE);
  }
  {  // two vehicles between the sensors: both counted, neither given a speed
    LaneTracker l;
    arriveA(l, 100000);
    clearA(l, 110000);
    arriveA(l, 120000);
    CHECK(l.count() == 2);
    CHECK(arriveB(l, 130000) == TRANSIT_UNMEASURED);
    clearB(l, 140000);
    CHECK(arriveB(l, 150000) == TRANSIT_UNMEASURED);
    clearA(l, 160000);
    clearB(l, 170000);
    arriveA(l, 300000);  // the next vehicle is measured normally again
    CHECK(arriveB(l, 336000) == TRANSIT_SPEED && speed == 1000);
  }
  {  // the vehicle never reaches B, so a later B arrival must not use it
    LaneTracker l;
    arriveA(l, 100000);
    CHECK(arriveB(l, 100000 + MAX_TRANSIT_US + 50000) == TRANSIT_NONE);
  }
  {  // micros() wraps about every 71 minutes
    LaneTracker l;
    arriveA(l, 0xFFFFFFFFu - 5000);
    CHECK(arriveB(l, 0xFFFFFFFFu - 5000 + 18000) == TRANSIT_SPEED && speed == 2000);
  }
}

// ---- Simulated HC-SR04 sensors --------------------------------------------------------------
// Models trigger, echo delay and echo width. It does not model beam width,
// angled surfaces or cross-talk, so real sensors will do worse than this.
struct Vehicle {
  int lane;
  double startUs, metresPerSecond, lengthM;
};

struct SimHal {
  uint32_t offset = 0;
  double t = 0;
  double riseAt[4] = {0, 0, 0, 0};
  double fallAt[4] = {0, 0, 0, 0};
  bool dead[4] = {false, false, false, false};
  double backgroundUs = 2900;  // surface about 50 cm away
  std::vector<Vehicle> vehicles;

  uint32_t nowUs() { return offset + (uint32_t)t; }
  bool blocked(int s, double at) const {
    for (const Vehicle& v : vehicles) {
      if (v.lane != s / 2) continue;
      const double front = v.metresPerSecond * (at - v.startUs) / 1e6;
      const double sensor = (s & 1) ? 0.10 : 0.0;
      if (front >= sensor && front - v.lengthM <= sensor) return true;
    }
    return false;
  }
  void trigger(uint8_t s) {
    if (dead[s]) return;
    riseAt[s] = t + 450;
    fallAt[s] = riseAt[s] + (blocked(s, t) ? 600 : backgroundUs);
  }
  bool echoHigh(uint8_t s) { return t >= riseAt[s] && t < fallAt[s]; }
};

struct SimSink {
  uint32_t total[2] = {0, 0};
  std::vector<double> speeds[2];
  void onCount(uint8_t lane, uint32_t n) { total[lane] = n; }
  void onSpeed(uint8_t lane, uint16_t centi) { speeds[lane].push_back(centi / 100.0); }
};

static void run(SimHal& hal, LaneMonitor<SimHal, SimSink>& monitor, double us) {
  for (const double end = hal.t + us; hal.t < end; hal.t += 20) monitor.update();
}

static void simulatedSensors() {
  {  // empty road, including the "no echo at all" case that used to count
    for (double background : {2900.0, 38000.0}) {
      SimHal hal;
      SimSink sink;
      hal.backgroundUs = background;
      LaneMonitor<SimHal, SimSink> monitor(hal, sink);
      run(hal, monitor, 3e6);
      CHECK(sink.total[0] == 0 && sink.total[1] == 0);
      CHECK(monitor.health(0) == 3 && monitor.health(1) == 3);
    }
  }
  {  // one dead sensor: no false count, the fault is reported, others still work
    SimHal hal;
    SimSink sink;
    hal.dead[0] = true;
    hal.vehicles.push_back({1, 1e6, 1.0, 0.15});
    LaneMonitor<SimHal, SimSink> monitor(hal, sink);
    run(hal, monitor, 3e6);
    CHECK(sink.total[0] == 0);
    CHECK(monitor.health(0) == 2 && monitor.health(1) == 3);
    CHECK(sink.total[1] == 1);
  }
  {  // vehicles in both lanes at the same moment
    SimHal hal;
    SimSink sink;
    hal.vehicles.push_back({0, 5e5, 1.0, 0.15});
    hal.vehicles.push_back({1, 5e5, 1.0, 0.15});
    LaneMonitor<SimHal, SimSink> monitor(hal, sink);
    run(hal, monitor, 2e6);
    CHECK(sink.total[0] == 1 && sink.total[1] == 1);
    CHECK(sink.speeds[0].size() == 1 && sink.speeds[1].size() == 1);
  }
}

// Shows how closely the sampling can time a vehicle, even with ideal sensors.
struct Spread {
  int counted = 0, flagged = 0;
  std::vector<double> speeds;
};

static Spread passes(double kmh, double backgroundUs) {
  Spread r;
  for (int i = 0; i < 200; ++i) {
    SimHal hal;
    SimSink sink;
    hal.offset = (uint32_t)(i * 7919);
    hal.backgroundUs = backgroundUs;
    hal.vehicles.push_back({i % 2, 3e5 + i * 137.0, kmh / 3.6, 0.15});
    LaneMonitor<SimHal, SimSink> monitor(hal, sink);
    run(hal, monitor, 9e5);
    CHECK(sink.total[i % 2] <= 1);  // never counted twice
    r.counted += sink.total[i % 2];
    for (double s : sink.speeds[i % 2]) {
      r.speeds.push_back(s);
      if (s > 20.0) ++r.flagged;
    }
  }
  std::sort(r.speeds.begin(), r.speeds.end());
  return r;
}

static void timingResolution() {
  printf("  Simulated, ideal sensors, 200 passes of a 15 cm vehicle, surface 50 cm away:\n");
  printf("  true km/h  counted  measured   lowest   median  highest  flagged\n");
  for (double kmh : {2.0, 5.0, 10.0, 15.0, 18.0, 20.0, 22.0, 25.0, 30.0, 40.0}) {
    const Spread r = passes(kmh, 2900);
    CHECK(!r.speeds.empty());
    if (r.speeds.empty()) continue;
    const double median = r.speeds[r.speeds.size() / 2];
    printf("  %9.1f  %7d  %8d  %7.1f  %7.1f  %7.1f  %6d%%\n", kmh, r.counted,
           (int)r.speeds.size(), r.speeds.front(), median, r.speeds.back(), r.flagged / 2);
    if (kmh <= 25.0) CHECK(r.counted == 200);
    if (kmh <= 5.0) CHECK(fabs(median - kmh) < kmh * 0.15);
    if (kmh <= 15.0) CHECK(r.flagged == 0);
    if (kmh == 18.0) CHECK(r.flagged <= 2);  // rare, but the samples allow it
    if (kmh == 30.0) CHECK(r.flagged >= 180);
  }
  // With nothing to reflect the ping, a sensor stays busy for 38 ms. Speeds are
  // then too uncertain, and must be dropped instead of becoming violations.
  printf("  Same, with nothing opposite the sensors:\n");
  for (double kmh : {5.0, 10.0, 15.0, 18.0, 30.0}) {
    const Spread r = passes(kmh, 38000);
    printf("  %9.1f  %7d  %8d  %31d%%\n", kmh, r.counted, (int)r.speeds.size(), r.flagged / 2);
    if (kmh <= 18.0) CHECK(r.flagged == 0);
  }
}

// ---- Messages ----------------------------------------------------------------------------------
static traffic::Message parse(const std::string& s) { return traffic::parseMessage(s.c_str()); }

static void messages() {
  char line[MESSAGE_SIZE];
  formatCount(line, 3, 4294967295UL);
  traffic::Message m = parse(line);
  CHECK(m.type == traffic::MSG_COUNT && m.lane == 2 && m.value == 4294967295UL);
  formatViolation(line, 1, 2305, 65535);
  m = parse(line);
  CHECK(m.type == traffic::MSG_VIOLATION && m.lane == 0 && m.centiKmh == 2305 && m.seq == 65535);
  formatSensor(line, 4, 2);
  m = parse(line);
  CHECK(m.type == traffic::MSG_SENSOR && m.lane == 3 && m.value == 2);
  formatBoot(line, 'B');
  m = parse(line);
  CHECK(m.type == traffic::MSG_BOOT && m.board == 'B');

  // Every possible single-character corruption must be rejected.
  formatCount(line, 2, 157);
  const std::string good = line;
  for (size_t i = 0; i < good.size(); ++i) {
    for (int c = 33; c < 127; ++c) {
      if ((char)c == good[i]) continue;
      std::string broken = good;
      broken[i] = (char)c;
      if (parse(broken).type != traffic::MSG_INVALID) {
        CHECK(!"corrupted message accepted");
      }
    }
  }
  auto sealed = [](std::string s) {
    char buffer[MESSAGE_SIZE];
    snprintf(buffer, sizeof(buffer), "%s", s.c_str());
    appendChecksum(buffer);
    return std::string(buffer);
  };
  for (const char* bad : {"COUNT:L0:5", "COUNT:L5:5", "COUNT:L1:", "COUNT:L1:-1", "COUNT:L1:5x",
                          "COUNT:L1:4294967296", "VIOLATION:L1", "VIOLATION:L1:23:1",
                          "VIOLATION:L1:23.4:1", "BOOT:C", "HELLO", ""}) {
    CHECK(parse(sealed(bad)).type == traffic::MSG_INVALID);
  }
  CHECK(parse("COUNT:L1:5").type == traffic::MSG_INVALID);  // no checksum
  CHECK(parse("").type == traffic::MSG_INVALID);

  traffic::LineReader reader;
  int lines = 0;
  const std::string stream = "\r\n" + std::string(200, 'x') + "\r\n" + good + "\r\n";
  for (char c : stream) {
    if (reader.push(c)) {
      ++lines;
      CHECK(reader.line() == good);
    }
  }
  CHECK(lines == 1);  // the blank and the over-long line are dropped
}

// ---- Counts, ranking and lights ---------------------------------------------------------------------
static void countsSurviveRestarts() {
  traffic::LaneCounts c;
  uint32_t snapshot[4];
  c.onTotal(0, 5);
  c.onTotal(0, 5);  // a heartbeat repeat adds nothing
  c.onTotal(0, 9);  // the messages for 6 to 8 were lost
  CHECK(c.pending(0) == 9);
  c.onNanoBoot('A');
  c.onTotal(0, 2);
  CHECK(c.pending(0) == 11);
  c.onTotal(0, 1);  // restarted again, and its boot message was lost
  CHECK(c.pending(0) == 12);
  c.takeSnapshot(snapshot);
  CHECK(snapshot[0] == 12 && c.pending(0) == 0 && c.lifetime(0) == 12);
}

static void ranking() {
  uint8_t order[4];
  const uint32_t a[4] = {3, 9, 1, 5};
  traffic::rankLanes(a, order);
  CHECK(order[0] == 1 && order[1] == 3 && order[2] == 0 && order[3] == 2);
  const uint32_t tie[4] = {2, 2, 7, 2};
  traffic::rankLanes(tie, order);
  CHECK(order[0] == 2 && order[1] == 0 && order[2] == 1 && order[3] == 3);
}

static void signalCycle() {
  traffic::LaneCounts counts;
  traffic::SignalController s;
  s.begin(1000);
  for (int i = 0; i < 4; ++i) CHECK(s.light(i) == traffic::LIGHT_RED);
  counts.onTotal(0, 1);
  counts.onTotal(1, 8);
  counts.onTotal(2, 3);
  counts.onTotal(3, 5);

  uint32_t greenMs[4] = {0, 0, 0, 0};
  uint32_t yellowMs[4] = {0, 0, 0, 0};
  std::vector<int> greens;
  traffic::Light previous[4] = {traffic::LIGHT_RED, traffic::LIGHT_RED, traffic::LIGHT_RED,
                                traffic::LIGHT_RED};
  uint32_t lane1Total = 1;
  bool conflict = false, badTransition = false;
  const uint32_t cycleMs = 4 * (traffic::GREEN_MS + traffic::YELLOW_MS + traffic::ALL_RED_MS);
  for (uint32_t t = 1000; t < 1000 + traffic::ALL_RED_MS + 2 * cycleMs; ++t) {
    // Lane 1 floods with vehicles during cycle 1. The order must not change
    // until cycle 2.
    if (s.cycle() == 1 && t % 500 == 0) counts.onTotal(0, ++lane1Total);
    s.update(t, counts);
    int lit = 0;
    for (int i = 0; i < 4; ++i) {
      const traffic::Light now = s.light(i);
      if (now != traffic::LIGHT_RED) ++lit;
      if (s.cycle() == 1 && now == traffic::LIGHT_GREEN) ++greenMs[i];
      if (s.cycle() == 1 && now == traffic::LIGHT_YELLOW) ++yellowMs[i];
      if (now == traffic::LIGHT_GREEN && previous[i] != now) greens.push_back(i);
      if (previous[i] == traffic::LIGHT_GREEN && now == traffic::LIGHT_RED) badTransition = true;
      if (previous[i] == traffic::LIGHT_YELLOW && now == traffic::LIGHT_GREEN) badTransition = true;
      if (previous[i] == traffic::LIGHT_RED && now == traffic::LIGHT_YELLOW) badTransition = true;
      previous[i] = now;
    }
    if (lit > 1) conflict = true;
  }
  CHECK(!conflict);
  CHECK(!badTransition);
  CHECK((greens == std::vector<int>{1, 3, 2, 0, 0, 1, 2, 3}));
  for (int i = 0; i < 4; ++i) CHECK(greenMs[i] == 10000 && yellowMs[i] == 3000);
}

static void boundedWaiting() {
  // Lane 4 never has traffic while the others are always busy, for 500 cycles.
  traffic::LaneCounts counts;
  traffic::SignalController s;
  s.begin(0);
  uint32_t totals[4] = {0, 0, 0, 0};
  int servedThisCycle[4] = {0, 0, 0, 0};
  bool ok = true;
  traffic::Phase last = traffic::PHASE_ALL_RED;
  srand(1);
  for (uint32_t t = 0; s.cycle() <= 500; t += 100) {
    const int lane = rand() % 3;
    counts.onTotal(lane, ++totals[lane]);
    if (s.update(t, counts) == traffic::SIGNAL_CYCLE_STARTED && s.cycle() > 1) {
      for (int i = 0; i < 4; ++i) {
        if (servedThisCycle[i] != 1) ok = false;
        servedThisCycle[i] = 0;
      }
    }
    if (s.phase() == traffic::PHASE_GREEN && last != traffic::PHASE_GREEN) {
      ++servedThisCycle[s.activeLane()];
    }
    last = s.phase();
  }
  CHECK(ok);  // every lane is served exactly once in every cycle
}

static void violationRepeats() {
  traffic::ViolationFilter filter;
  traffic::Message m;
  m.type = traffic::MSG_VIOLATION;
  m.lane = 1;
  m.seq = 7;
  m.centiKmh = 2500;
  CHECK(filter.accept(m, 1000));
  CHECK(!filter.accept(m, 1030));
  m.seq = 8;
  CHECK(filter.accept(m, 1060));
  m.lane = 0;
  CHECK(filter.accept(m, 1070));
}

// ---- Trigger wire --------------------------------------------------------------------------------------
struct WireResult {
  int starts = 0, data = 0, noData = 0;
  trigger_link::EventData last;
};

static void note(WireResult& r, trigger_link::Receiver& rx, trigger_link::ReceiverEvent e) {
  if (e == trigger_link::RX_START) ++r.starts;
  if (e == trigger_link::RX_NO_DATA) ++r.noData;
  if (e == trigger_link::RX_DATA) {
    ++r.data;
    r.last = rx.data();
  }
}

// Sends events over a simulated wire. wire() may distort the level.
static WireResult sendEvents(const std::vector<trigger_link::EventData>& events, uint32_t stepUs,
                             uint32_t t0, std::function<bool(bool, uint32_t)> wire) {
  trigger_link::Transmitter tx;
  trigger_link::Receiver rx;
  WireResult r;
  bool previous = false;
  size_t next = 0;
  rx.edge(true, t0 - 10);  // settle the receiver's clock near t0
  rx.edge(false, t0 - 5);
  for (uint32_t i = 0; i < 700000 * (uint32_t)events.size(); i += stepUs) {
    const uint32_t t = t0 + i;
    if (!tx.busy() && next < events.size()) tx.start(events[next++], t);
    else tx.update(t);
    const bool level = wire(tx.level(), i);
    if (level != previous) {
      previous = level;
      note(r, rx, rx.edge(level, t));
    }
    note(r, rx, rx.poll(t));
  }
  return r;
}

static void triggerWire() {
  using namespace trigger_link;
  auto clean = [](bool level, uint32_t) { return level; };
  auto make = [](uint16_t boot, uint16_t seq, uint16_t speed) {
    EventData e;
    e.boot = boot;
    e.seq = seq;
    e.centiKmh = speed;
    return e;
  };
  for (uint32_t step : {50u, 700u}) {  // 700 us stands for a slow sender loop
    for (uint32_t t0 : {1000u, 0xFFFFFFFFu - 100000u}) {  // includes a clock wrap
      const WireResult r = sendEvents({make(12, 45, 2345), make(65535, 1, 65535)}, step, t0, clean);
      CHECK(r.starts == 2 && r.data == 2 && r.noData == 0);
      CHECK(r.last.boot == 65535 && r.last.seq == 1 && r.last.centiKmh == 65535);
    }
  }
  {  // the wire drops out during the data: photo yes, speed no
    const WireResult r = sendEvents({make(12, 45, 2345)}, 50, 1000,
                                    [](bool level, uint32_t i) { return i > 100000 ? false : level; });
    CHECK(r.starts == 1 && r.data == 0 && r.noData == 1);
  }
  {  // interference lengthens pulses: the CRC must reject the data
    const WireResult r = sendEvents({make(0, 0, 2100)}, 50, 1000, [](bool level, uint32_t i) {
      return level || (i > 60000 && i < 64000);
    });
    CHECK(r.starts == 1 && r.data == 0 && r.noData >= 1);
  }
  {  // the original firmware's plain 500 ms pulse still triggers a photo
    Receiver rx;
    WireResult r;
    note(r, rx, rx.edge(true, 1000));
    for (uint32_t t = 1000; t < 501000; t += 1000) note(r, rx, rx.poll(t));
    note(r, rx, rx.edge(false, 501000));
    for (uint32_t t = 501000; t < 900000; t += 1000) note(r, rx, rx.poll(t));
    CHECK(r.starts == 1 && r.data == 0 && r.noData == 1);
  }
  {  // short glitches do nothing
    Receiver rx;
    WireResult r;
    for (uint32_t t = 1000; t < 100000; t += 3000) {
      note(r, rx, rx.edge(true, t));
      note(r, rx, rx.edge(false, t + 400));
      note(r, rx, rx.poll(t + 400));
    }
    CHECK(r.starts == 0 && r.data == 0);
  }
  {  // edges decoded late, as after a busy camera loop, still give the same answer
    Transmitter tx;
    std::vector<std::pair<bool, uint32_t>> recorded;
    bool previous = false;
    for (uint32_t t = 1000; t < 600000; t += 50) {
      if (t == 1000) tx.start(make(3, 4, 2222), t);
      else tx.update(t);
      if (tx.level() != previous) recorded.push_back({previous = tx.level(), t});
    }
    Receiver rx;
    WireResult r;
    for (auto& e : recorded) {
      note(r, rx, rx.edge(e.first, e.second));
      note(r, rx, rx.poll(e.second));
    }
    CHECK(r.starts == 1 && r.data == 1 && r.last.centiKmh == 2222);
  }
  char id[EVENT_ID_SIZE];
  formatEventId(id, 3, make(12, 45, 0));
  CHECK(std::string(id) == "L3-C00012-00045");
}

// ---- Sketch identity ---------------------------------------------------------------------------------------
static std::string readFile(const std::string& path) {
  std::string out;
  if (FILE* f = fopen(path.c_str(), "rb")) {
    char buffer[4096];
    size_t n;
    while ((n = fread(buffer, 1, sizeof(buffer), f)) > 0) out.append(buffer, n);
    fclose(f);
  }
  return out;
}

static void sketchIdentity() {
  const std::string root = "../Microcontroller Codes/";
  const std::string nanoA = root + "Nano_A__Counting_and_Speed_Logic/";
  const std::string nanoB = root + "Nano_B__Counting_and_Speed_Logic/";
  const std::string sensing = readFile(nanoA + "lane_sensing.h");
  CHECK(!sensing.empty());
  CHECK(sensing == readFile(nanoB + "lane_sensing.h"));
  CHECK(readFile(nanoA + "Nano_A__Counting_and_Speed_Logic.ino").find("LANE_IDS[2] = {1, 2}") !=
        std::string::npos);
  CHECK(readFile(nanoB + "Nano_B__Counting_and_Speed_Logic.ino").find("LANE_IDS[2] = {3, 4}") !=
        std::string::npos);

  const std::string link = readFile(root + "ESP_32_Traffic_Control/trigger_link.h");
  CHECK(!link.empty());
  for (int lane = 1; lane <= 4; ++lane) {
    const std::string name = "ESP32_CAM_Capturing_Lane_" + std::to_string(lane);
    CHECK(readFile(root + name + "/trigger_link.h") == link);
    const std::string sketch = readFile(root + name + "/" + name + ".ino");
    CHECK(sketch.find("#define LANE_ID " + std::to_string(lane) + "\n") != std::string::npos ||
          sketch.find("#define LANE_ID " + std::to_string(lane) + "\r\n") != std::string::npos);
  }
}

int main() {
  const struct {
    const char* name;
    void (*run)();
  } tests[] = {
      {"speed formula", speedFormula},
      {"invalid sensor readings", invalidReadings},
      {"duplicate vehicle prevention", duplicatePrevention},
      {"same-vehicle pairing", sameVehiclePairing},
      {"simulated sensors", simulatedSensors},
      {"timing resolution", timingResolution},
      {"serial messages", messages},
      {"counts survive losses and restarts", countsSurviveRestarts},
      {"lane ranking", ranking},
      {"signal cycle", signalCycle},
      {"bounded waiting over 500 cycles", boundedWaiting},
      {"violation repeats", violationRepeats},
      {"camera trigger wire", triggerWire},
      {"sketch identity", sketchIdentity},
  };
  for (const auto& test : tests) {
    const int before = failures;
    printf("%s\n", test.name);
    test.run();
    if (failures == before) printf("  ok\n");
  }
  printf("\n%d checks, %d failed\n", checks, failures);
  return failures ? 1 : 0;
}
