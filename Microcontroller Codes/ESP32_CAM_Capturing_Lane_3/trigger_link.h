// Trigger-wire protocol between the central ESP32 and each ESP32-CAM.
//
// The original firmware raised the camera's trigger wire for 500 ms. This keeps
// the same wire, the same idle-LOW level and the same "rising edge = violation"
// meaning, and adds the event data as short pulses straight afterwards:
//
//   start pulse  HIGH 12 ms           -> the camera takes its photo
//   56 bits      LOW 2 ms, HIGH 2 ms (0) or HIGH 5 ms (1)
//
// The bits are controller boot number, event number, speed (0.01 km/h) and a
// CRC-8. Both ends build the same event ID from them, which is what reliably
// ties a photograph to its measured speed. If the CRC fails, the photograph is
// kept but no speed is attached to it.
//
// Every sketch that uses this has its own copy. The copies must stay identical;
// the firmware tests check that. No Arduino calls, so it can be tested on a PC.
#pragma once

#include <stdint.h>
#include <stdio.h>

namespace trigger_link {

const uint32_t START_US = 12000;
const uint32_t GAP_US = 2000;
const uint32_t ZERO_US = 2000;
const uint32_t ONE_US = 5000;
const uint32_t REST_US = 40000;  // quiet time after a frame

const uint32_t MIN_PULSE_US = 1000;      // shorter pulses are noise
const uint32_t ONE_THRESHOLD_US = 3500;
const uint32_t START_THRESHOLD_US = 9000;
const uint32_t FRAME_TIMEOUT_US = 25000;  // silence that ends a frame

const uint8_t FRAME_BYTES = 7;
const uint8_t FRAME_BITS = FRAME_BYTES * 8;

struct EventData {
  uint16_t boot = 0;
  uint16_t seq = 0;
  uint16_t centiKmh = 0;
};

inline uint8_t crc8(const uint8_t* data, uint8_t length) {
  uint8_t crc = 0;
  while (length--) {
    crc ^= *data++;
    for (uint8_t i = 0; i < 8; ++i) crc = (uint8_t)((crc & 0x80) ? (crc << 1) ^ 0x07 : crc << 1);
  }
  return crc;
}

inline void encode(const EventData& e, uint8_t (&out)[FRAME_BYTES]) {
  out[0] = (uint8_t)(e.boot >> 8);
  out[1] = (uint8_t)e.boot;
  out[2] = (uint8_t)(e.seq >> 8);
  out[3] = (uint8_t)e.seq;
  out[4] = (uint8_t)(e.centiKmh >> 8);
  out[5] = (uint8_t)e.centiKmh;
  out[6] = crc8(out, 6);
}

inline bool decode(const uint8_t (&in)[FRAME_BYTES], EventData& e) {
  if (crc8(in, 6) != in[6]) return false;
  e.boot = (uint16_t)(in[0] << 8 | in[1]);
  e.seq = (uint16_t)(in[2] << 8 | in[3]);
  e.centiKmh = (uint16_t)(in[4] << 8 | in[5]);
  return true;
}

// The shared event ID, for example "L3-C00012-00045".
const uint8_t EVENT_ID_SIZE = 24;
inline void formatEventId(char* out, uint8_t laneId, const EventData& e) {
  snprintf(out, EVENT_ID_SIZE, "L%u-C%05u-%05u", (unsigned)laneId, (unsigned)e.boot,
           (unsigned)e.seq);
}

// Sender for one trigger wire. Call update() often and write level() to the pin.
class Transmitter {
 public:
  bool busy() const { return step_ != DONE; }
  bool level() const { return high_; }

  void start(const EventData& e, uint32_t nowUs) {
    encode(e, frame_);
    step_ = 0;
    high_ = true;
    stepUs_ = nowUs;
    durationUs_ = START_US;
  }

  void update(uint32_t nowUs) {
    if (step_ == DONE || nowUs - stepUs_ < durationUs_) return;
    stepUs_ = nowUs;
    if (high_) {
      high_ = false;
      durationUs_ = step_ == FRAME_BITS ? REST_US : GAP_US;
      return;
    }
    if (step_ == FRAME_BITS) {
      step_ = DONE;
      return;
    }
    const bool one = frame_[step_ / 8] & (0x80 >> (step_ % 8));
    ++step_;
    high_ = true;
    durationUs_ = one ? ONE_US : ZERO_US;
  }

 private:
  static const uint8_t DONE = 255;
  uint8_t frame_[FRAME_BYTES] = {0};
  uint8_t step_ = DONE;
  bool high_ = false;
  uint32_t stepUs_ = 0;
  uint32_t durationUs_ = 0;
};

enum ReceiverEvent { RX_NONE, RX_START, RX_DATA, RX_NO_DATA };

// Receiver, fed with timestamped edges. After every RX_START exactly one
// RX_DATA (speed known) or RX_NO_DATA (photo only) follows.
class Receiver {
 public:
  ReceiverEvent edge(bool high, uint32_t tUs) {
    if (high == high_) return RX_NONE;
    const uint32_t width = tUs - edgeUs_;
    high_ = high;
    edgeUs_ = tUs;
    if (high) return RX_NONE;

    if (startSeen_) {  // poll() already reported this start pulse
      startSeen_ = false;
      return RX_NONE;
    }
    if (width >= START_THRESHOLD_US) {
      if (!receiving_) return beginFrame();
      restart_ = true;  // a new start pulse cut the last frame short
      receiving_ = false;
      return RX_NO_DATA;
    }
    if (!receiving_ || width < MIN_PULSE_US) return RX_NONE;
    if (width >= ONE_THRESHOLD_US) frame_[bits_ / 8] |= (uint8_t)(0x80 >> (bits_ % 8));
    if (++bits_ < FRAME_BITS) return RX_NONE;
    receiving_ = false;
    return decode(frame_, data_) ? RX_DATA : RX_NO_DATA;
  }

  // Call after every edge() with that edge's time, and regularly with the
  // current time once no edges are waiting.
  ReceiverEvent poll(uint32_t nowUs) {
    if (restart_) {
      restart_ = false;
      return beginFrame();
    }
    const uint32_t width = nowUs - edgeUs_;
    if (high_ && !startSeen_ && width >= START_THRESHOLD_US) {
      if (receiving_) {
        receiving_ = false;
        return RX_NO_DATA;
      }
      startSeen_ = true;
      return beginFrame();
    }
    if (receiving_ && !high_ && width > FRAME_TIMEOUT_US) {
      receiving_ = false;
      return RX_NO_DATA;
    }
    return RX_NONE;
  }

  const EventData& data() const { return data_; }

 private:
  ReceiverEvent beginFrame() {
    receiving_ = true;
    bits_ = 0;
    for (uint8_t i = 0; i < FRAME_BYTES; ++i) frame_[i] = 0;
    return RX_START;
  }

  bool high_ = false;
  bool startSeen_ = false;
  bool receiving_ = false;
  bool restart_ = false;
  uint32_t edgeUs_ = 0;
  uint8_t bits_ = 0;
  uint8_t frame_[FRAME_BYTES] = {0};
  EventData data_;
};

}  // namespace trigger_link
