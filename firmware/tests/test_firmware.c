#include <assert.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#include "luna_config.h"
#include "luna_crc16.h"
#include "luna_sil.h"
#include "luna_telemetry.h"

static void test_crc16_standard_vector(void)
{
    const char *vector = "123456789";
    const uint16_t crc = luna_crc16_ccitt((const uint8_t *)vector, strlen(vector));
    assert(crc == 0x29B1U);

    const uint16_t empty_crc = luna_crc16_ccitt((const uint8_t *)"", 0U);
    assert(empty_crc == 0xFFFFU);
}

static void test_nominal_sil_frame_and_serialization(void)
{
    LunaTelemetryFrame frame;
    luna_sil_build_frame(30U, 60U, 650.0, LUNA_SIL_NORMAL, &frame);

    assert(frame.packet_number == 31U);
    assert(frame.bmp280.altitude_m > 640.0);
    assert(frame.bmp280.pressure_pa < LUNA_ISA_PRESSURE_PA);
    assert(strcmp(frame.error_code, "0000") == 0);
    assert(frame.team_id == LUNA_TEAM_ID);

    char packet[LUNA_MAX_PACKET_LEN];
    const int len = luna_format_packet(&frame, true, false, packet, sizeof(packet));
    assert(len > 50);

    /* Re-verify emitted CRC suffix matches payload */
    const char *last_comma = strrchr(packet, ',');
    assert(last_comma != NULL);
    const size_t payload_len = (size_t)(last_comma - packet);
    const uint16_t expected_crc = luna_crc16_ccitt((const uint8_t *)packet, payload_len);
    char expected_hex[9];
    (void)snprintf(expected_hex, sizeof(expected_hex), "%04X", (unsigned int)expected_crc);
    assert(strcmp(last_comma + 1, expected_hex) == 0);
}

static void test_fault_error_code_bits(void)
{
    LunaTelemetryFrame frame;
    luna_sil_build_frame(22U, 60U, 650.0, LUNA_SIL_SENSOR_FAULT, &frame);
    assert(frame.error_code[0] == '1');

    luna_sil_build_frame(26U, 60U, 650.0, LUNA_SIL_COMBINED, &frame);
    assert(frame.error_code[1] == '1');

    luna_sil_build_frame(30U, 60U, 650.0, LUNA_SIL_BATTERY_LOW, &frame);
    assert(frame.error_code[2] == '1');
}

static void test_buffer_bounds_safety(void)
{
    LunaTelemetryFrame frame;
    luna_sil_build_frame(1U, 60U, 650.0, LUNA_SIL_NORMAL, &frame);

    char tiny[16];
    const int tiny_rc = luna_format_packet(&frame, true, false, tiny, sizeof(tiny));
    assert(tiny_rc == -1);
    const int null_rc = luna_format_packet(NULL, true, false, tiny, sizeof(tiny));
    assert(null_rc == -1);
}

int main(void)
{
    test_crc16_standard_vector();
    test_nominal_sil_frame_and_serialization();
    test_fault_error_code_bits();
    test_buffer_bounds_safety();

    printf("ALL FIRMWARE C11 UNIT TESTS PASSED (4/4)\n");
    return 0;
}
