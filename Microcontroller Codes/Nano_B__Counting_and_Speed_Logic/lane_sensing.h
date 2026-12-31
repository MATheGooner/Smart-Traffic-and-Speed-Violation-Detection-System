// Vehicle counting and two-point speed measurement for one Nano (two lanes).
//
// This file is deliberately free of Arduino calls so that it can be tested on
// a PC (see "Firmware Tests"). Nano A and Nano B each carry their own copy, so
// both sketches build independently. The copies must stay identical; the
// firmware tests check that.
#pragma once

#include <stdint.h>
#include <stdio.h>

namespace lane_sensing {

// ---- Agreed engineering constants ------------------------------------------
const float SENSOR_GAP_M = 0.10f;  // sensor A to sensor B
const float SPEED_LIMIT_KMH = 20.0f;

// ---- Detection tuning --------------------------------------------------------
// Distance = echo time * 0.034 / 2. The 20 cm detection threshold is the one
// the project has always used; 22 cm to clear adds hysteresis.
const uint32_t NEAR_ECHO_US = 1176;  // 20 cm
const uint32_t CLEAR_ECHO_US = 1294;  // 22 cm
const uint32_t MIN_ECHO_US = 100;  // below the HC-SR04's 2 cm range
const uint8_t NEAR_SAMPLES = 2;  // samples to confirm a vehicle
const uint8_t CLEAR_SAMPLES = 3;  // samples to rearm
const uint32_t CONFIRM_WINDOW_US = 100000UL;
// Older "road is empty" samples say too little about when a vehicle arrived.
const uint32_t MAX_SAMPLE_GAP_US = 20000UL;

// Sampling leaves some doubt about each arrival time. A speed above the limit
// is reported only if even the longest transit the samples allow is shorter
// than this. 24 ms is 15 km/h, so a vehicle at 15 km/h or less is not flagged
// because of sampling alone. 18000 would demand certainty, and miss more.
const uint32_t MAX_VIOLATION_TRANSIT_US = 24000UL;

// A transit shorter than this (above 120 km/h) is cross-talk, not a vehicle.
const uint32_t MIN_TRANSIT_US = 3000UL;
// A transit longer than this is a stopped vehicle; its speed is not measured.
const uint32_t MAX_TRANSIT_US = 2000000UL;

// ---- Sampling ----------------------------------------------------------------
// Only one sensor fires at a time. A shorter slot improves timing resolution
// but gives stray echoes less time to die away. Validate on the real model.
const uint32_t SLOT_US = 4000UL;
const uint32_t RISE_TIMEOUT_US = 3000UL;
const uint32_t STUCK_ECHO_US = 500000UL;
const uint8_t FAULT_SAMPLES = 25;

enum Reading { READING_INVALID, READING_NEAR, READING_HOLD, READING_CLEAR };

// echoUs == 0 means "no measurement". It is never a vehicle at 0 cm.
inline Reading classifyEcho(uint32_t echoUs) {
  if (echoUs < MIN_ECHO_US) return READING_INVALID;
  if (echoUs < NEAR_ECHO_US) return READING_NEAR;
  if (echoUs < CLEAR_ECHO_US) return READING_HOLD;
  return READING_CLEAR;
}

// speed_kmh = (0.10 / elapsed_seconds) * 3.6. Returns false if implausible.
inline bool speedFromTransit(uint32_t elapsedUs, float& speedKmh) {
  if (elapsedUs < MIN_TRANSIT_US || elapsedUs > MAX_TRANSIT_US) return false;
  const float elapsedSeconds = elapsedUs / 1000000.0f;
  speedKmh = (SENSOR_GAP_M / elapsedSeconds) * 3.6f;
  return true;
}

inline uint16_t toCentiKmh(float speedKmh) {
  return (uint16_t)(speedKmh * 100.0f + 0.5f);
}

inline bool isViolation(uint16_t centiKmh) {
  return centiKmh > (uint16_t)(SPEED_LIMIT_KMH * 100.0f);
}

// Debounced presence in front of one sensor, with the time of arrival. The
// vehicle arrived somewhere between the last sample without it and the first
// sample with it, so the middle of that gap is the best available timestamp.
class PresenceDetector {
 public:
  // Returns true exactly once per arrival.
  bool update(Reading reading, uint32_t tUs) {
    if (reading == READING_INVALID) return false;  // no information
    if (!present_) {
      if (reading != READING_NEAR) {
        nearCount_ = 0;
        lastEmptyUs_ = tUs;
        sawEmpty_ = true;
        return false;
      }
      if (nearCount_ == 0 || tUs - firstNearUs_ > CONFIRM_WINDOW_US) {
        gapUs_ = sawEmpty_ ? tUs - lastEmptyUs_ : MAX_TRANSIT_US;
        arrivalUs_ = gapUs_ <= MAX_SAMPLE_GAP_US ? tUs - gapUs_ / 2 : tUs;
        firstNearUs_ = tUs;
        nearCount_ = 0;
      }
      if (++nearCount_ < NEAR_SAMPLES) return false;
      present_ = true;
      nearCount_ = 0;
      clearCount_ = 0;
      return true;
    }
    if (reading != READING_CLEAR) {
      clearCount_ = 0;
    } else if (++clearCount_ >= CLEAR_SAMPLES) {
      present_ = false;
      clearCount_ = 0;
      lastEmptyUs_ = tUs;
      sawEmpty_ = true;
    }
    return false;
  }

  bool present() const { return present_; }
  bool candidate() const { return nearCount_ > 0; }
  uint32_t arrivalUs() const { return arrivalUs_; }
  uint32_t firstNearUs() const { return firstNearUs_; }
  // Time between the last sample without the vehicle and the first with it.
  uint32_t gapUs() const { return gapUs_; }

 private:
  bool present_ = false;
  uint8_t nearCount_ = 0;
  uint8_t clearCount_ = 0;
  bool sawEmpty_ = false;
  uint32_t firstNearUs_ = 0;
  uint32_t lastEmptyUs_ = 0;
  uint32_t arrivalUs_ = 0;
  uint32_t gapUs_ = 0;
};

enum TransitResult { TRANSIT_NONE, TRANSIT_SPEED, TRANSIT_UNMEASURED };

// Counts vehicles at sensor A and pairs each A arrival with its B arrival.
// If two vehicles are between the sensors the pairing is ambiguous, so no
// speed is produced for them. They are still counted.
class LaneTracker {
 public:
  bool sampleA(Reading reading, uint32_t tUs) {
    expire(tUs);
    if (!a_.update(reading, tUs)) return false;
    ++count_;
    if (outstanding_ == 0) {
      clean_ = true;
      startUs_ = a_.arrivalUs();
      earliestStartUs_ = a_.firstNearUs() - a_.gapUs();
    } else {
      clean_ = false;
    }
    if (outstanding_ < 255) ++outstanding_;
    lastArrivalUs_ = tUs;
    return true;
  }

  TransitResult sampleB(Reading reading, uint32_t tUs, uint16_t& centiKmh) {
    expire(tUs);
    if (!b_.update(reading, tUs) || outstanding_ == 0) return TRANSIT_NONE;
    const bool usable = clean_ && outstanding_ == 1;
    --outstanding_;
    float speedKmh = 0;
    // An unsigned difference stays correct when micros() wraps. A B arrival
    // before A gives a huge value, which speedFromTransit rejects.
    if (!usable || !speedFromTransit(b_.arrivalUs() - startUs_, speedKmh)) {
      return TRANSIT_UNMEASURED;
    }
    centiKmh = toCentiKmh(speedKmh);
    if (isViolation(centiKmh) && b_.firstNearUs() - earliestStartUs_ > MAX_VIOLATION_TRANSIT_US) {
      return TRANSIT_UNMEASURED;  // too uncertain to accuse anyone
    }
    return TRANSIT_SPEED;
  }

  void expire(uint32_t tUs) {
    if (outstanding_ > 0 && tUs - lastArrivalUs_ > MAX_TRANSIT_US) {
      outstanding_ = 0;
    }
  }

  uint32_t count() const { return count_; }
  bool inTransit() const { return a_.candidate() || outstanding_ > 0; }
  bool presentA() const { return a_.present(); }
  bool presentB() const { return b_.present(); }
  bool confirmingA() const { return a_.candidate(); }
  bool confirmingB() const { return b_.candidate(); }

 private:
  PresenceDetector a_, b_;
  uint32_t count_ = 0;
  uint32_t startUs_ = 0;
  uint32_t earliestStartUs_ = 0;
  uint32_t lastArrivalUs_ = 0;
  uint8_t outstanding_ = 0;
  bool clean_ = false;
};

// Non-blocking driver for four HC-SR04 sensors: lane 0 A/B, then lane 1 A/B.
// Hal provides: uint32_t nowUs(); void trigger(uint8_t); bool echoHigh(uint8_t).
// Sink provides: void onCount(lane, total); void onSpeed(lane, centiKmh).
template <class Hal, class Sink>
class LaneMonitor {
 public:
  LaneMonitor(Hal& hal, Sink& sink) : hal_(hal), sink_(sink) {}

  void update() {
    const uint32_t now = hal_.nowUs();
    switch (state_) {
      case IDLE:
        if (now - slotUs_ >= SLOT_US) fireNext(now);
        break;
      case WAIT_RISE:
        if (hal_.echoHigh(active_)) {
          riseUs_ = now;
          state_ = WAIT_FALL;
        } else if (now - slotUs_ > RISE_TIMEOUT_US) {
          finish(READING_INVALID);  // sensor did not answer
        }
        break;
      case WAIT_FALL:
        if (!hal_.echoHigh(active_)) {
          finish(classifyEcho(now - riseUs_));
        } else if (now - riseUs_ >= CLEAR_ECHO_US) {
          // Nothing within the detection zone. No need to wait up to 38 ms.
          finish(READING_CLEAR);
        }
        break;
    }
  }

  uint32_t count(uint8_t lane) const { return lanes_[lane].count(); }

  // Bit 0: sensor A answering. Bit 1: sensor B answering.
  uint8_t health(uint8_t lane) const {
    return (healthy(lane * 2) ? 1 : 0) | (healthy(lane * 2 + 1) ? 2 : 0);
  }

 private:
  enum State { IDLE, WAIT_RISE, WAIT_FALL };

  bool healthy(uint8_t s) const { return seen_[s] && faults_[s] < FAULT_SAMPLES; }

  // How often each sensor should fire. A lane with a vehicle in transit gets
  // most of the slots, because that is when timing matters.
  uint16_t periodMs(uint8_t s) const {
    const LaneTracker& lane = lanes_[s / 2];
    const bool isB = s & 1;
    // Take the confirming sample at once, before a fast vehicle has gone.
    if (isB ? lane.confirmingB() : lane.confirmingA()) return 1;
    if (lane.inTransit()) {
      if (isB) return lane.presentB() ? 20 : 4;
      return lane.presentA() ? 20 : 10;
    }
    return isB ? (lane.presentB() ? 20 : 400) : 10;
  }

  void fireNext(uint32_t now) {
    int8_t best = -1;
    uint32_t bestScore = 0;
    for (uint8_t s = 0; s < 4; ++s) {
      uint32_t waited = now - lastUs_[s];
      if (waited > 1000000UL) waited = 1000000UL;
      if (hal_.echoHigh(s)) {  // still busy with its previous ping
        if (waited > STUCK_ECHO_US) faults_[s] = FAULT_SAMPLES;
        continue;
      }
      const uint32_t score = waited / periodMs(s);
      if (best < 0 || score > bestScore) {
        best = (int8_t)s;
        bestScore = score;
      }
    }
    if (best < 0) return;
    active_ = (uint8_t)best;
    lastUs_[active_] = now;
    slotUs_ = now;
    hal_.trigger(active_);
    state_ = WAIT_RISE;
  }

  // The sample is timed by its ping (slotUs_), not by when the echo ended.
  void finish(Reading reading) {
    state_ = IDLE;
    if (reading == READING_INVALID) {
      if (faults_[active_] < FAULT_SAMPLES) ++faults_[active_];
    } else {
      faults_[active_] = 0;
      seen_[active_] = true;
    }
    const uint8_t lane = active_ / 2;
    if ((active_ & 1) == 0) {
      if (lanes_[lane].sampleA(reading, slotUs_)) sink_.onCount(lane, lanes_[lane].count());
      return;
    }
    uint16_t centiKmh = 0;
    if (lanes_[lane].sampleB(reading, slotUs_, centiKmh) == TRANSIT_SPEED) {
      sink_.onSpeed(lane, centiKmh);
    }
  }

  Hal& hal_;
  Sink& sink_;
  LaneTracker lanes_[2];
  State state_ = IDLE;
  uint8_t active_ = 0;
  uint32_t slotUs_ = 0;
  uint32_t riseUs_ = 0;
  uint32_t lastUs_[4] = {0, 0, 0, 0};
  uint8_t faults_[4] = {0, 0, 0, 0};
  bool seen_[4] = {false, false, false, false};
};

// ---- Messages to the central ESP32 --------------------------------------------
// Each line ends with *HH, the XOR of every character before the '*'.
const uint8_t MESSAGE_SIZE = 40;

inline void appendChecksum(char* line) {
  uint8_t sum = 0;
  uint8_t n = 0;
  while (line[n]) sum ^= (uint8_t)line[n++];
  if (n + 4 <= MESSAGE_SIZE) snprintf(line + n, 4, "*%02X", sum);
}

inline void formatCount(char* out, uint8_t lane, uint32_t total) {
  snprintf(out, MESSAGE_SIZE, "COUNT:L%u:%lu", lane, (unsigned long)total);
  appendChecksum(out);
}

inline void formatViolation(char* out, uint8_t lane, uint16_t centiKmh, uint16_t seq) {
  snprintf(out, MESSAGE_SIZE, "VIOLATION:L%u:%u.%02u:%u", lane, centiKmh / 100,
           centiKmh % 100, seq);
  appendChecksum(out);
}

inline void formatSensor(char* out, uint8_t lane, uint8_t health) {
  snprintf(out, MESSAGE_SIZE, "SENSOR:L%u:%u", lane, health);
  appendChecksum(out);
}

inline void formatBoot(char* out, char board) {
  snprintf(out, MESSAGE_SIZE, "BOOT:%c", board);
  appendChecksum(out);
}

}  // namespace lane_sensing
