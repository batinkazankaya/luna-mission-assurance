#ifndef LUNA_CONFIG_H
#define LUNA_CONFIG_H

#include <stdint.h>

/* Target hardware abstraction profile (STM32F4 + BNO055 + BMP280 + GPS + LoRa) */
#define LUNA_TEAM_ID               885855U
#define LUNA_UART_BAUD_RATE        115200U
#define LUNA_MAX_PACKET_LEN        256U

/* BMP280 & power operating envelopes matching Luna.Core.Validation.TelemetryValidator */
#define LUNA_TEMP_MIN_C            (-40.0)
#define LUNA_TEMP_MAX_C            (85.0)
#define LUNA_PRESSURE_MIN_PA       (30000.0)
#define LUNA_PRESSURE_MAX_PA       (110000.0)
#define LUNA_BARO_GPS_MAX_DIFF_M   (35.0)
#define LUNA_BATTERY_CRIT_V        (6.0)
#define LUNA_BATTERY_WARN_V        (6.6)

/* Sea-level ISA reference values */
#define LUNA_ISA_PRESSURE_PA       (101325.0)
#define LUNA_ISA_TEMP_C            (22.0)

#endif /* LUNA_CONFIG_H */
