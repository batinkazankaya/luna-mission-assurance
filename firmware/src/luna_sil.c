#include "luna_sil.h"

#include <math.h>
#include <stdio.h>
#include <string.h>

#include "luna_config.h"

#define LUNA_PI 3.14159265358979323846
#define LUNA_BASE_LAT 40.991200
#define LUNA_BASE_LON 28.832100

static LunaSatelliteState determine_state(
    uint32_t second,
    uint32_t duration_s,
    double altitude_m,
    double velocity_ms)
{
    if (second == 0U) {
        return LUNA_STATE_IDLE;
    }

    if (second >= duration_s) {
        return LUNA_STATE_RECOVERY;
    }

    const double progress = (double)second / (double)duration_s;
    if (velocity_ms > 0.5) {
        return LUNA_STATE_ASCENT;
    }

    if (progress < 0.75) {
        return LUNA_STATE_MODEL_DESCENT;
    }

    if (progress < 0.80) {
        return LUNA_STATE_SEPARATION;
    }

    return (altitude_m > 5.0) ? LUNA_STATE_PAYLOAD_DESCENT : LUNA_STATE_RECOVERY;
}

void luna_sil_build_frame(
    uint32_t second,
    uint32_t duration_s,
    double peak_altitude_m,
    LunaSilScenario scenario,
    LunaTelemetryFrame *out_frame)
{
    if ((out_frame == NULL) || (duration_s == 0U)) {
        return;
    }

    memset(out_frame, 0, sizeof(*out_frame));

    const double normalized = (double)second / (double)duration_s;
    double altitude = peak_altitude_m * sin(LUNA_PI * normalized);
    if (altitude < 0.0) {
        altitude = 0.0;
    }

    const double velocity = ((second == 0U) || (second >= duration_s))
        ? 0.0
        : (peak_altitude_m * LUNA_PI / (double)duration_s) * cos(LUNA_PI * normalized);
    const double pressure = LUNA_ISA_PRESSURE_PA * pow(1.0 - (2.25577e-5 * altitude), 5.25588);
    const double temperature = LUNA_ISA_TEMP_C - (0.0065 * altitude);
    const double battery = 8.25 - (0.60 * normalized);

    out_frame->packet_number = second + 1U;
    out_frame->state = determine_state(second, duration_s, altitude, velocity);
    out_frame->bmp280.pressure_pa = pressure;
    out_frame->bmp280.altitude_m = altitude;
    out_frame->bmp280.temperature_c = temperature;
    out_frame->vertical_speed_ms = velocity;
    out_frame->battery_voltage_v = battery;

    out_frame->gps.latitude_deg = LUNA_BASE_LAT + (0.00018 * sin(LUNA_PI * normalized));
    out_frame->gps.longitude_deg = LUNA_BASE_LON + (0.00022 * normalized);
    double gps_alt = ((second == 0U) || (second >= duration_s))
        ? 0.0
        : altitude + (1.8 * sin((double)second * 0.5));
    if (gps_alt < 0.0) {
        gps_alt = 0.0;
    }
    out_frame->gps.altitude_m = gps_alt;

    const double yaw = fmod((double)second * 6.0, 360.0);
    double pitch = 0.0;
    double roll = 0.0;
    switch (out_frame->state) {
        case LUNA_STATE_ASCENT: {
            double climb = velocity / 34.0;
            if (climb < 0.0) {
                climb = 0.0;
            }
            if (climb > 1.0) {
                climb = 1.0;
            }
            pitch = 26.0 * sin(climb * LUNA_PI * 0.5);
            roll = 7.0 * sin((double)second * 0.45);
            break;
        }
        case LUNA_STATE_MODEL_DESCENT:
            pitch = -9.5 - (4.5 * sin(((double)second - 30.0) * 0.55));
            roll = 11.0 * sin(((double)second - 30.0) * 0.65);
            break;
        case LUNA_STATE_SEPARATION: {
            double sep = (normalized - 0.75) / 0.05;
            if (sep < 0.0) {
                sep = 0.0;
            }
            if (sep > 1.0) {
                sep = 1.0;
            }
            pitch = -18.0 + (4.0 * sep);
            roll = 19.0 * cos(sep * LUNA_PI * 0.5);
            break;
        }
        case LUNA_STATE_PAYLOAD_DESCENT: {
            double damp = 1.0 - ((normalized - 0.80) / 0.20);
            if (damp < 0.0) {
                damp = 0.0;
            }
            if (damp > 1.0) {
                damp = 1.0;
            }
            pitch = -14.0 * damp * cos(((double)second - 48.0) * 0.5);
            roll = 14.0 * damp * sin(((double)second - 48.0) * 0.6);
            break;
        }
        case LUNA_STATE_BOOT:
        case LUNA_STATE_IDLE:
        case LUNA_STATE_RECOVERY:
        default:
            pitch = 0.0;
            roll = 0.0;
            break;
    }

    out_frame->bno055.pitch_deg = pitch;
    out_frame->bno055.roll_deg = roll;
    out_frame->bno055.yaw_deg = (out_frame->state == LUNA_STATE_IDLE) ? 0.0 : yaw;

    const uint32_t hrs = (second / 3600U) % 100U;
    const uint32_t mins = (second % 3600U) / 60U;
    const uint32_t secs = second % 60U;
    (void)snprintf(
        out_frame->mission_clock,
        sizeof(out_frame->mission_clock),
        "%02u:%02u:%02u",
        hrs,
        mins,
        secs);

    (void)snprintf(
        out_frame->rhrhrh_code,
        sizeof(out_frame->rhrhrh_code),
        "%s",
        (out_frame->state >= LUNA_STATE_SEPARATION) ? "1R2G" : "0G0G");

    out_frame->team_id = LUNA_TEAM_ID;

    /* Deterministic SIL fault injection */
    if (((scenario == LUNA_SIL_SENSOR_FAULT) || (scenario == LUNA_SIL_COMBINED)) && (second == 22U)) {
        out_frame->bmp280.temperature_c = 195.0;
    }

    if ((scenario == LUNA_SIL_COMBINED) && (second == 26U)) {
        out_frame->gps.altitude_m = out_frame->bmp280.altitude_m + 95.0;
    }

    if (((scenario == LUNA_SIL_BATTERY_LOW) || (scenario == LUNA_SIL_COMBINED)) && (second == 30U)) {
        out_frame->battery_voltage_v = 5.45;
    }

    luna_compute_error_code(out_frame, out_frame->error_code);
}
