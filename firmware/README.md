# Luna STM32 Software-in-the-Loop (SIL) Flight Software

This module implements the onboard telemetry processing and Software-in-the-Loop (SIL) flight simulation layer corresponding to the **STM32F4 + BNO055 + BMP280 + GPS + LoRa** hardware specification defined in Week 1 and **ECSS-E-ST-40C Section 5.8 (Software Validation Facility / SVF)**.

## Coding & Safety Standards
- **Language:** ISO C11 (`-std=c11 -Wall -Wextra -Werror -Wpedantic -Wconversion`)
- **MISRA-C / ECSS-Q-ST-80C Practices:**
  - Zero dynamic memory allocation (`malloc`/`free` forbidden)
  - Fixed-width integer types (`uint16_t`, `uint32_t`)
  - Bounded string formatting (`snprintf` with explicit length and truncation checks)
  - Static analysis enforced in CI via `cppcheck --enable=all --error-exitcode=1`
- **Protocol Parity:** `luna_crc16_ccitt` implements CRC-16/CCITT-FALSE (`0x1021`, init `0xFFFF`), bit-identical to `Luna.Core.Protocol.Crc16Ccitt` (check vector `"123456789" == 0x29B1`).

## Build, Test & Static Analysis
```bash
make all       # Compile luna_sil CLI and test_firmware
make test      # Run C11 unit tests
make check     # Run Cppcheck static analysis
make sil       # Generate samples/sil_normal_mission.csv & sil_fault_mission.csv
```

## Generating Telemetry for Luna Ground Station
```bash
./luna_sil --scenario normal   > ../samples/sil_normal_mission.csv
./luna_sil --scenario combined > ../samples/sil_fault_mission.csv
```
Load the resulting `.csv` file in `Luna.App` via **SIL CSV Yükle**.
