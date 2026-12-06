#ifndef LUNA_SIL_H
#define LUNA_SIL_H

#include <stdint.h>
#include "luna_telemetry.h"

typedef enum {
    LUNA_SIL_NORMAL = 0,
    LUNA_SIL_PACKET_LOSS = 1,
    LUNA_SIL_CRC_FAULT = 2,
    LUNA_SIL_SENSOR_FAULT = 3,
    LUNA_SIL_BATTERY_LOW = 4,
    LUNA_SIL_COMBINED = 5
} LunaSilScenario;

/**
 * Computes a deterministic STM32 Software-in-the-Loop (SIL) flight frame
 * for time step `second` out of `duration_s` total mission seconds.
 */
void luna_sil_build_frame(
    uint32_t second,
    uint32_t duration_s,
    double peak_altitude_m,
    LunaSilScenario scenario,
    LunaTelemetryFrame *out_frame);

#endif /* LUNA_SIL_H */
