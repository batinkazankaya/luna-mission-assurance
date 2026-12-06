#include "luna_telemetry.h"

#include <math.h>
#include <stdio.h>
#include <string.h>

#include "luna_config.h"
#include "luna_crc16.h"

void luna_compute_error_code(const LunaTelemetryFrame *frame, char out_code[5])
{
    if (out_code == NULL) {
        return;
    }

    out_code[0] = '0';
    out_code[1] = '0';
    out_code[2] = '0';
    out_code[3] = '0';
    out_code[4] = '\0';

    if (frame == NULL) {
        out_code[3] = '1';
        return;
    }

    if ((frame->bmp280.temperature_c < LUNA_TEMP_MIN_C) ||
        (frame->bmp280.temperature_c > LUNA_TEMP_MAX_C) ||
        (frame->bmp280.pressure_pa < LUNA_PRESSURE_MIN_PA) ||
        (frame->bmp280.pressure_pa > LUNA_PRESSURE_MAX_PA)) {
        out_code[0] = '1';
    }

    if (fabs(frame->bmp280.altitude_m - frame->gps.altitude_m) > LUNA_BARO_GPS_MAX_DIFF_M) {
        out_code[1] = '1';
    }

    if (frame->battery_voltage_v < LUNA_BATTERY_CRIT_V) {
        out_code[2] = '1';
    }
}

int luna_format_packet(
    const LunaTelemetryFrame *frame,
    bool include_crc,
    bool corrupt_crc,
    char *buffer,
    size_t buffer_size)
{
    if ((frame == NULL) || (buffer == NULL) || (buffer_size < 32U)) {
        return -1;
    }

    const int payload_len = snprintf(
        buffer,
        buffer_size,
        "%u,%d,%s,%s,%.1f,%.2f,%.2f,%.2f,%.2f,%.6f,%.6f,%.2f,%.2f,%.2f,%.2f,%s,%u",
        frame->packet_number,
        (int)frame->state,
        frame->error_code,
        frame->mission_clock,
        frame->bmp280.pressure_pa,
        frame->bmp280.altitude_m,
        frame->vertical_speed_ms,
        frame->bmp280.temperature_c,
        frame->battery_voltage_v,
        frame->gps.latitude_deg,
        frame->gps.longitude_deg,
        frame->gps.altitude_m,
        frame->bno055.pitch_deg,
        frame->bno055.roll_deg,
        frame->bno055.yaw_deg,
        frame->rhrhrh_code,
        frame->team_id);

    if ((payload_len < 0) || ((size_t)payload_len >= buffer_size)) {
        return -1;
    }

    if (!include_crc) {
        return payload_len;
    }

    const size_t remaining = buffer_size - (size_t)payload_len;
    if (remaining < 6U) {
        return -1;
    }

    const uint16_t crc = corrupt_crc
        ? 0xDEADU
        : luna_crc16_ccitt((const uint8_t *)buffer, (size_t)payload_len);

    const int crc_len = snprintf(
        buffer + payload_len,
        remaining,
        ",%04X",
        (unsigned int)crc);

    if ((crc_len < 0) || ((size_t)crc_len >= remaining)) {
        return -1;
    }

    return payload_len + crc_len;
}
