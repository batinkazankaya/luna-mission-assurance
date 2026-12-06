#ifndef LUNA_TELEMETRY_H
#define LUNA_TELEMETRY_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

typedef enum {
    LUNA_STATE_BOOT = 0,
    LUNA_STATE_IDLE = 1,
    LUNA_STATE_ASCENT = 2,
    LUNA_STATE_MODEL_DESCENT = 3,
    LUNA_STATE_SEPARATION = 4,
    LUNA_STATE_PAYLOAD_DESCENT = 5,
    LUNA_STATE_RECOVERY = 6
} LunaSatelliteState;

typedef struct {
    double pressure_pa;
    double altitude_m;
    double temperature_c;
} LunaBmp280Data;

typedef struct {
    double pitch_deg;
    double roll_deg;
    double yaw_deg;
} LunaBno055Data;

typedef struct {
    double latitude_deg;
    double longitude_deg;
    double altitude_m;
} LunaGpsData;

typedef struct {
    uint32_t packet_number;
    LunaSatelliteState state;
    char error_code[5];
    char mission_clock[16];
    LunaBmp280Data bmp280;
    double vertical_speed_ms;
    double battery_voltage_v;
    LunaGpsData gps;
    LunaBno055Data bno055;
    char rhrhrh_code[8];
    uint32_t team_id;
} LunaTelemetryFrame;

/**
 * Evaluates onboard sensor bounds and fills a 4-character error flag string ("0000" = nominal):
 *   char[0]: BMP280 temperature/pressure out of bounds
 *   char[1]: Baro vs GPS altitude discrepancy (>35 m)
 *   char[2]: 2S LiPo battery voltage critical (<6.0 V)
 *   char[3]: Reserved / subsystem fault
 */
void luna_compute_error_code(const LunaTelemetryFrame *frame, char out_code[5]);

/**
 * Serializes a telemetry frame into the ICD-TEL-01 17-field CSV + CRC-16 format.
 * If corrupt_crc is true, emits intentionally invalid CRC ("DEAD") for fault injection.
 * Returns number of bytes written (excluding null terminator), or -1 on error / truncation.
 */
int luna_format_packet(
    const LunaTelemetryFrame *frame,
    bool include_crc,
    bool corrupt_crc,
    char *buffer,
    size_t buffer_size);

#endif /* LUNA_TELEMETRY_H */
