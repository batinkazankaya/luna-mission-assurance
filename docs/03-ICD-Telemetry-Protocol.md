# Interface Control Document (ICD) — Telemetry & Digital Twin Protocol
**Document ID:** `LUNA-ICD-001` (`ICD-TEL-01`)  
**Version:** `2.0.0`  
**Date:** `December 2026`  
**Applicable Standards:** ECSS-E-ST-40C Rev.1, IEEE 1016

---

## 1. Physical & Transport Link (STM32 / LoRa <-> Ground Station)
| Parameter | Value |
| :--- | :--- |
| Interface | UART / USB-Serial Bridge (LoRa Transparent Mode) or SIL File Stream |
| Baud Rate | `115200 bps` (configurable: 9600–230400) |
| Framing | `8 data bits, No parity, 1 stop bit (8N1)` |
| Line Terminator | LF (`\n`) or CRLF (`\r\n`) |
| Max Frame Length | `2048 bytes` (frames exceeding this limit are rejected by `VAL-04`) |
| Encoding | ASCII / UTF-8 (invariant decimal point `.`) |

---

## 2. Downlink Telemetry Packet Format (17 Base Fields + Optional CRC-16)

Format A (Recommended, CRC-protected 18 fields):  
`<F0>,<F1>,<F2>,...,<F16>,<CRC16_HEX>\n`

Format B (NMEA-style CRC suffix):  
`<F0>,<F1>,<F2>,...,<F16>*<CRC16_HEX>\n`

Format C (Legacy 17 fields, backwards compatible):  
`<F0>,<F1>,<F2>,...,<F16>\n`

| Index | Field Name | Type | Unit / Format | Sensor / Source | Validation Rule |
| :---: | :--- | :--- | :--- | :--- | :--- |
| `0` | `PacketNumber` | `uint32` | Sequential `>= 0` | STM32 Counter | `VAL-01`, `VAL-02` |
| `1` | `SatelliteState` | `enum (0..6)` | `0=Boot..6=Recovery` | Flight FSM | Enum range check |
| `2` | `ErrorCode` | `char[4]` | 4-bit mask (`0000` OK) | STM32 Diagnostics | `VAL-11` |
| `3` | `MissionClock` | `string` | `HH:MM:SS` | RTC / SysTick | Format check |
| `4` | `PressurePa` | `double` | Pascals (`Pa`) | **BMP280** | `VAL-07` (`30k..110k Pa`) |
| `5` | `AltitudeM` | `double` | Meters (`m`) | **BMP280** (ISA) | `VAL-08` (vs GPS) |
| `6` | `VerticalSpeedMs` | `double` | `m/s` | Derived `dh/dt` | `VAL-09` (`\|v\| <= 120`) |
| `7` | `TemperatureC` | `double` | Celsius (`°C`) | **BMP280** | `VAL-06` (`-40..+85 °C`) |
| `8` | `BatteryVoltageV` | `double` | Volts (`V`) | ADC (2S LiPo) | `VAL-10` (`<6.6V / <6.0V`) |
| `9` | `GpsLatitude` | `double` | Decimal degrees | **GPS Module** | Finite float |
| `10` | `GpsLongitude` | `double` | Decimal degrees | **GPS Module** | Finite float |
| `11` | `GpsAltitudeM` | `double` | Meters (`m`) | **GPS Module** | `VAL-08` (`\|Δ\| <= 35 m`) |
| `12` | `PitchDeg` | `double` | Degrees (`°`) | **BNO055 IMU** | Unity 3D X-axis |
| `13` | `RollDeg` | `double` | Degrees (`°`) | **BNO055 IMU** | Unity 3D Z-axis |
| `14` | `YawDeg` | `double` | Degrees (`°`) | **BNO055 IMU** | Unity 3D Y-axis |
| `15` | `RhrhrhCode` | `string` | 4-char payload cmd | Ground / Onboard | Echo status |
| `16` | `TeamId` | `uint32` | `885855` | Config constant | Integer |
| `17` | `Crc16Hex` *(opt)* | `char[4]` | Uppercase Hex | **CRC-16/CCITT-FALSE** | `VAL-05` |

### 2.1 Onboard `ErrorCode` Bitmask Definition (`firmware/src/luna_telemetry.c`)
- `ErrorCode[0] == '1'`: BMP280 temperature or pressure out of operating envelope
- `ErrorCode[1] == '1'`: Barometric vs. GPS altitude discrepancy `> 35.0 m`
- `ErrorCode[2] == '1'`: 2S LiPo battery voltage critical `< 6.0 V`
- `ErrorCode[3] == '1'`: Reserved / general onboard hardware fault

### 2.2 CRC-16/CCITT-FALSE Specification
- **Polynomial:** `0x1021` ($x^{16} + x^{12} + x^5 + 1$)
- **Initial Value:** `0xFFFF`
- **Input/Output Reflection:** `False`
- **Final XOR:** `0x0000`
- **Verified Check Value:** ASCII `"123456789"` $\rightarrow$ `0x29B1` (verified in both `Crc16CcittTests.cs` and `firmware/tests/test_firmware.c`)

---

## 3. Control Command & Acknowledgement Lines
Control acknowledgements emitted by STM32 over the shared UART channel are recognized and filtered out from telemetry parsing by `TelemetryPacketParser.IsControlAckLine`:
- `SEP_ACK:1` — Payload separation command acknowledged (`$CMD,885855,SEP,1`)
- `APAM_ACK:1` — Auxiliary actuation command acknowledged (`$CMD,885855,APAM,1`)
- `S2D_ACK:<payload>` — Multi-spectral filter (`RHRHRH`) command acknowledged

---

## 4. Ground Station <-> Unity 3D Digital Twin Interface
`UnityTwinHost` launches `Unity3D/LunaTwin.exe` embedded via Win32 `-parentHWND <HWND>` in two modes:
1. **Live Streaming (`-lunaLive "<temp_file>"`):** Single-line invariant CSV updated per valid frame:  
   `<time_s>,<altitude_m>,<pitch_deg>,<roll_deg>,<yaw_deg>`
2. **Saved Replay (`-lunaReplay "<csv_path>"`):** Header-validated CSV file starting strictly with:  
   `time_s,altitude_m,pitch_deg,roll_deg,yaw_deg`
