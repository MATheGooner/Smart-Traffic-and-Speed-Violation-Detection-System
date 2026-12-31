// Decision logic for the central ESP32: Nano message parsing, lane counts,
// priority ranking and the traffic-light state machine.
//
// Free of Arduino calls so that it can be tested on a PC ("Firmware Tests").
#pragma once

#include <stdint.h>
#include <string.h>

namespace traffic {

const uint8_t LANES = 4;

// ---- Signal timing -------------------------------------------------------------
// Every lane gets the same green time. Priority only decides the order.
const uint32_t GREEN_MS = 10000;
const uint32_t YELLOW_MS = 3000;
// All-red clearance. The original firmware already had an all-red state between
// cycles. One second between lanes lets a vehicle that entered on yellow leave.
const uint32_t ALL_RED_MS = 1000;

// ---- Messages from the Nanos ------------------------------------------------------
enum MessageType { MSG_INVALID, MSG_COUNT, MSG_VIOLATION, MSG_SENSOR, MSG_BOOT };

struct Message {
  MessageType type = MSG_INVALID;
  uint8_t lane = 0;       // 0-based
  uint32_t value = 0;     // total count, or sensor health bits
  uint16_t centiKmh = 0;
  uint16_t seq = 0;
  char board = 0;
};

namespace detail {

// Reads digits only. Rejects empty fields and values above max.
inline bool readNumber(const char*& p, uint32_t max, uint32_t& out) {
  if (*p < '0' || *p > '9') return false;
  uint64_t v = 0;
  while (*p >= '0' && *p <= '9') {
    v = v * 10 + (uint32_t)(*p++ - '0');
    if (v > max) return false;
  }
  out = (uint32_t)v;
  return true;
}

inline int hexDigit(char c) {
  if (c >= '0' && c <= '9') return c - '0';
  if (c >= 'A' && c <= 'F') return c - 'A' + 10;
  return -1;
}

inline bool startsWith(const char*& p, const char* prefix) {
  const size_t n = strlen(prefix);
  if (strncmp(p, prefix, n) != 0) return false;
  p += n;
  return true;
}

}  // namespace detail

// Parses one complete line, without its newline. Anything malformed is rejected.
inline Message parseMessage(const char* line) {
  using namespace detail;
  Message bad;
  const char* star = strrchr(line, '*');
  if (!star || strlen(star) != 3) return bad;
  const int hi = hexDigit(star[1]);
  const int lo = hexDigit(star[2]);
  if (hi < 0 || lo < 0) return bad;
  uint8_t sum = 0;
  for (const char* c = line; c < star; ++c) sum ^= (uint8_t)*c;
  if (sum != (uint8_t)(hi * 16 + lo)) return bad;

  Message m;
  const char* p = line;
  if (startsWith(p, "BOOT:")) {
    if ((*p != 'A' && *p != 'B') || p + 1 != star) return bad;
    m.board = *p;
    m.type = MSG_BOOT;
    return m;
  }
  MessageType type;
  if (startsWith(p, "COUNT:L")) type = MSG_COUNT;
  else if (startsWith(p, "VIOLATION:L")) type = MSG_VIOLATION;
  else if (startsWith(p, "SENSOR:L")) type = MSG_SENSOR;
  else return bad;

  uint32_t v = 0;
  if (!readNumber(p, LANES, v) || v == 0 || *p++ != ':') return bad;
  m.lane = (uint8_t)(v - 1);

  if (type == MSG_VIOLATION) {
    uint32_t whole = 0, hundredths = 0, seq = 0;
    if (!readNumber(p, 654, whole) || *p++ != '.') return bad;
    const char* fraction = p;
    if (!readNumber(p, 99, hundredths) || p - fraction != 2 || *p++ != ':') return bad;
    if (!readNumber(p, 65535, seq) || p != star) return bad;
    m.centiKmh = (uint16_t)(whole * 100 + hundredths);
    m.seq = (uint16_t)seq;
  } else {
    if (!readNumber(p, type == MSG_SENSOR ? 3 : 0xFFFFFFFFUL, m.value) || p != star) return bad;
  }
  m.type = type;
  return m;
}

// Collects serial bytes into lines without ever waiting for more input.
class LineReader {
 public:
  // Returns true when a complete line is available from line().
  bool push(char c) {
    if (c == '\n' || c == '\r') {
      const bool ready = length_ > 0 && !overflow_;
      buffer_[length_] = 0;
      length_ = 0;
      overflow_ = false;
      return ready;
    }
    if (length_ < sizeof(buffer_) - 1) buffer_[length_++] = c;
    else overflow_ = true;
    return false;
  }
  const char* line() const { return buffer_; }

 private:
  char buffer_[48] = {0};
  uint8_t length_ = 0;
  bool overflow_ = false;
};

// ---- Lane counts --------------------------------------------------------------------
// The Nanos send running totals, so a lost message corrects itself. Arrivals
// collect in `pending` until a cycle starts. A Nano restart sets its total back
// to zero, which must not erase arrivals already received.
class LaneCounts {
 public:
  void onTotal(uint8_t lane, uint32_t total) {
    if (lane >= LANES) return;
    const uint32_t added = total >= last_[lane] ? total - last_[lane] : total;
    last_[lane] = total;
    pending_[lane] += added;
    lifetime_[lane] += added;
  }

  void onNanoBoot(char board) {
    const uint8_t first = board == 'A' ? 0 : 2;
    last_[first] = 0;
    last_[first + 1] = 0;
  }

  // Moves pending arrivals into a snapshot for the cycle that is starting.
  void takeSnapshot(uint32_t (&out)[LANES]) {
    for (uint8_t i = 0; i < LANES; ++i) {
      out[i] = pending_[i];
      pending_[i] = 0;
    }
  }

  uint32_t pending(uint8_t lane) const { return pending_[lane]; }
  uint32_t lifetime(uint8_t lane) const { return lifetime_[lane]; }

 private:
  uint32_t last_[LANES] = {0, 0, 0, 0};
  uint32_t pending_[LANES] = {0, 0, 0, 0};
  uint32_t lifetime_[LANES] = {0, 0, 0, 0};
};

// Busiest first. Equal counts keep lane-number order.
inline void rankLanes(const uint32_t (&counts)[LANES], uint8_t (&order)[LANES]) {
  for (uint8_t i = 0; i < LANES; ++i) order[i] = i;
  for (uint8_t i = 1; i < LANES; ++i) {
    const uint8_t lane = order[i];
    uint8_t j = i;
    while (j > 0 && counts[order[j - 1]] < counts[lane]) {
      order[j] = order[j - 1];
      --j;
    }
    order[j] = lane;
  }
}

// ---- Traffic lights --------------------------------------------------------------------
enum Phase { PHASE_ALL_RED, PHASE_GREEN, PHASE_YELLOW };
enum Light { LIGHT_RED, LIGHT_YELLOW, LIGHT_GREEN };
enum SignalEvent { SIGNAL_NONE, SIGNAL_CHANGED, SIGNAL_CYCLE_STARTED };

// Each cycle: snapshot the counts, rank once, then serve all four lanes in
// that order. Counts that arrive meanwhile wait for the next cycle, so no lane
// is ever served later than fourth.
class SignalController {
 public:
  void begin(uint32_t nowMs) {
    phase_ = PHASE_ALL_RED;
    phaseStartMs_ = nowMs;
    position_ = LANES;  // the first all-red leads into a new cycle
    cycle_ = 0;
  }

  SignalEvent update(uint32_t nowMs, LaneCounts& counts) {
    if (nowMs - phaseStartMs_ < phaseDuration()) return SIGNAL_NONE;
    phaseStartMs_ = nowMs;
    if (phase_ == PHASE_GREEN) {
      phase_ = PHASE_YELLOW;
      return SIGNAL_CHANGED;
    }
    if (phase_ == PHASE_YELLOW) {
      phase_ = PHASE_ALL_RED;
      ++position_;
      return SIGNAL_CHANGED;
    }
    phase_ = PHASE_GREEN;
    if (position_ < LANES) return SIGNAL_CHANGED;
    position_ = 0;
    ++cycle_;
    counts.takeSnapshot(snapshot_);
    rankLanes(snapshot_, order_);
    return SIGNAL_CYCLE_STARTED;
  }

  Light light(uint8_t lane) const {
    if (phase_ == PHASE_ALL_RED || order_[position_] != lane) return LIGHT_RED;
    return phase_ == PHASE_GREEN ? LIGHT_GREEN : LIGHT_YELLOW;
  }

  Phase phase() const { return phase_; }
  int8_t activeLane() const { return phase_ == PHASE_ALL_RED ? -1 : (int8_t)order_[position_]; }
  uint32_t cycle() const { return cycle_; }
  const uint8_t (&order() const)[LANES] { return order_; }
  const uint32_t (&snapshot() const)[LANES] { return snapshot_; }

  uint32_t phaseDuration() const {
    if (phase_ == PHASE_GREEN) return GREEN_MS;
    return phase_ == PHASE_YELLOW ? YELLOW_MS : ALL_RED_MS;
  }

 private:
  Phase phase_ = PHASE_ALL_RED;
  uint32_t phaseStartMs_ = 0;
  uint8_t position_ = LANES;
  uint32_t cycle_ = 0;
  uint8_t order_[LANES] = {0, 1, 2, 3};
  uint32_t snapshot_[LANES] = {0, 0, 0, 0};
};

// ---- Violations --------------------------------------------------------------------------
// The Nanos send every violation twice. This accepts only the first copy.
class ViolationFilter {
 public:
  bool accept(const Message& m, uint32_t nowMs) {
    if (m.type != MSG_VIOLATION || m.lane >= LANES) return false;
    Last& last = last_[m.lane];
    const bool repeat = last.valid && last.seq == m.seq && last.centiKmh == m.centiKmh &&
                        nowMs - last.atMs < REPEAT_WINDOW_MS;
    last.valid = true;
    last.seq = m.seq;
    last.centiKmh = m.centiKmh;
    last.atMs = nowMs;
    return !repeat;
  }

 private:
  static const uint32_t REPEAT_WINDOW_MS = 2000;
  struct Last {
    bool valid = false;
    uint16_t seq = 0;
    uint16_t centiKmh = 0;
    uint32_t atMs = 0;
  };
  Last last_[LANES];
};

}  // namespace traffic
