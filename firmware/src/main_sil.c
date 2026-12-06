#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#include "luna_config.h"
#include "luna_sil.h"
#include "luna_telemetry.h"

static LunaSilScenario parse_scenario(const char *arg)
{
    if (strcmp(arg, "packet_loss") == 0) {
        return LUNA_SIL_PACKET_LOSS;
    }
    if (strcmp(arg, "crc_fault") == 0) {
        return LUNA_SIL_CRC_FAULT;
    }
    if (strcmp(arg, "sensor_fault") == 0) {
        return LUNA_SIL_SENSOR_FAULT;
    }
    if (strcmp(arg, "battery_low") == 0) {
        return LUNA_SIL_BATTERY_LOW;
    }
    if (strcmp(arg, "combined") == 0) {
        return LUNA_SIL_COMBINED;
    }
    return LUNA_SIL_NORMAL;
}

int main(int argc, char **argv)
{
    LunaSilScenario scenario = LUNA_SIL_NORMAL;
    uint32_t duration_s = 60U;

    for (int i = 1; i < argc; ++i) {
        if ((strcmp(argv[i], "--scenario") == 0) && ((i + 1) < argc)) {
            scenario = parse_scenario(argv[++i]);
        }
    }

    printf("# Luna STM32 Software-in-the-Loop (SIL) Telemetry Stream (ICD-TEL-01 v2.0)\n");

    char line_buffer[LUNA_MAX_PACKET_LEN];
    for (uint32_t sec = 0U; sec <= duration_s; ++sec) {
        if (((scenario == LUNA_SIL_PACKET_LOSS) || (scenario == LUNA_SIL_COMBINED)) && (sec == 20U)) {
            continue; /* Simulated LoRa packet drop (#21) */
        }

        LunaTelemetryFrame frame;
        luna_sil_build_frame(sec, duration_s, 650.0, scenario, &frame);

        const bool corrupt_crc = ((scenario == LUNA_SIL_CRC_FAULT) || (scenario == LUNA_SIL_COMBINED))
            && (sec == 24U);

        const int len = luna_format_packet(&frame, true, corrupt_crc, line_buffer, sizeof(line_buffer));
        if (len < 0) {
            fprintf(stderr, "Error formatting packet at second %u\n", sec);
            return 1;
        }

        printf("%s\n", line_buffer);
    }

    return 0;
}
