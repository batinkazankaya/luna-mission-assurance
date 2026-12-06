# Risk Analysis (FMECA) & Bidirectional Requirements Traceability Matrix (RTM)
**Document ID:** `LUNA-RTM-001`  
**Version:** `2.0.0`  
**Date:** `December 2026`  
**Applicable Standards:** ECSS-Q-ST-80C Rev.2, ECSS-E-ST-40C Rev.1, ISO/IEC/IEEE 29148:2018, ISO 14971 (Risk Methodology Reference)

---

## 1. Software FMECA / Hazard & Risk Analysis Matrix

Risk Score = Likelihood (1–5) $\times$ Impact (1–5). Implemented live in `Luna.Core.Assurance.RiskAndSprManager.GetDefaultFmecaRegister()` and displayed on Screen 5 of `Luna.App`.

| Risk ID | Subsystem | Hazard / Failure Mode | ECSS Criticality | L | I | Score | Level | Mitigation Control | Linked Req |
| :--- | :--- | :--- | :---: | :-: | :-: | :-: | :---: | :--- | :--- |
| **RSK-001** | LoRa Telemetry | Wireless packet loss hides apogee or payload separation event | Cat C | 4 | 4 | **16** | Kritik | Sequence gap detector (`VAL-01`), missing packet counter, mission replay recording | `REQ-VAL-001` |
| **RSK-002** | Serial / LoRa Link | RF bit corruption misread as valid altitude/attitude telemetry | Cat B | 3 | 5 | **15** | Kritik | Shared CRC-16/CCITT-FALSE (`0x1021`) in `luna_crc16.c` & `Crc16Ccitt.cs` (`VAL-05`) | `REQ-VAL-005` |
| **RSK-003** | BMP280 Barometer | Temperature/pressure fault causes erroneous barometric altitude | Cat B | 3 | 4 | **12** | Yüksek | Operating envelope checks (`VAL-06`, `VAL-07`) + GPS cross-check (`VAL-08`) | `REQ-VAL-008` |
| **RSK-004** | Power (2S LiPo) | Battery brownout (`< 6.0 V`) causes STM32 reset mid-flight | Cat B | 2 | 5 | **10** | Yüksek | Dual-threshold alert (`< 6.6 V` Minor / `< 6.0 V` Critical) (`VAL-10`) | `REQ-VAL-010` |
| **RSK-005** | Comms Timing | High telemetry delay (`> 500 ms`) desynchronizes 3D Digital Twin | Cat C | 3 | 3 | **9** | Yüksek | Latency detector (`VAL-03`) and timestamped replay buffer | `REQ-VAL-003` |
| **RSK-006** | Serial Parser | Malformed, `NaN`, or oversized UART lines crash ground station | Cat C | 3 | 4 | **12** | Yüksek | `2048`-byte line cap, finite-number guard, safe `TryParse` (`VAL-04`) | `REQ-VAL-004` |
| **RSK-007** | STM32 Firmware | Onboard hardware/sensor fault not propagated to mission control | Cat B | 2 | 4 | **8** | Orta | 4-bit `ErrorCode` bitmask (`luna_compute_error_code`) + `VAL-11` + auto SPR | `REQ-VAL-011` |
| **RSK-008** | Unity 3D Twin | Unity player crashes or receives corrupted Euler angles | Cat D | 2 | 2 | **4** | Düşük | Out-of-process isolation (`UnityTwinHost`), invalid frame filtering, 2D fallback chart | `REQ-TWN-001` |

---

## 2. Bidirectional Requirements Traceability Matrix (SRS $\leftrightarrow$ Design $\leftrightarrow$ Code $\leftrightarrow$ Verification)

| Req ID | Requirement Summary | Design Module | Implementation File | Automated Unit Test | App RTM Test Case | Status |
| :--- | :--- | :--- | :--- | :--- | :---: | :---: |
| **REQ-TEL-001** | Nominal 17-field telemetry monitoring | `Simulation`, `Validation` | `MissionSimulator.cs`, `MissionForm.cs` | `MissionSimulatorTests`, `TelemetryValidatorTests` | `TC-001` | **PASS** |
| **REQ-VAL-001** | Packet loss / sequence gap detection (`VAL-01`) | `Validation` | `TelemetryValidator.cs` | `TelemetryValidatorTests.ValidateMission_DetectsLargeSequenceGapEfficiently` | `TC-002` | **PASS** |
| **REQ-VAL-002** | Out-of-order / duplicate sequence (`VAL-02`) | `Validation` | `TelemetryValidator.cs` | `AssuranceAndScoringTests.VerificationEngine_All14TraceabilityTestsPass` | `TC-003` | **PASS** |
| **REQ-VAL-003** | Telemetry latency `> 500 ms` (`VAL-03`) | `Validation` | `TelemetryValidator.cs` | `TelemetryValidatorTests.ValidateMission_CombinedMultiFault_TriggersAllExpectedRules` | `TC-004` | **PASS** |
| **REQ-VAL-004** | Corrupted / oversized frame guard (`VAL-04`) | `Protocol`, `Validation` | `TelemetryPacketParser.cs`, `TelemetryValidator.cs` | `TelemetryPacketParserTests.TryParse_OversizedLine_RejectedForSafety` | `TC-005` | **PASS** |
| **REQ-VAL-005** | CRC-16/CCITT-FALSE integrity (`VAL-05`) | `Protocol`, `firmware` | `Crc16Ccitt.cs`, `luna_crc16.c` | `Crc16CcittTests`, `firmware/tests/test_firmware.c` | `TC-006` | **PASS** |
| **REQ-VAL-006** | BMP280 temperature envelope (`VAL-06`) | `Validation`, `firmware` | `TelemetryValidator.cs`, `luna_telemetry.c` | `TelemetryValidatorTests`, `test_firmware.c` | `TC-007` | **PASS** |
| **REQ-VAL-007** | BMP280 pressure envelope (`VAL-07`) | `Validation`, `firmware` | `TelemetryValidator.cs`, `luna_telemetry.c` | `MissionSimulatorTests`, `AssuranceAndScoringTests` | `TC-008` | **PASS** |
| **REQ-VAL-008** | Baro vs GPS altitude cross-check (`VAL-08`) | `Validation`, `firmware` | `TelemetryValidator.cs`, `luna_telemetry.c` | `TelemetryValidatorTests`, `test_firmware.c` | `TC-009` | **PASS** |
| **REQ-VAL-009** | Vertical speed spike detection (`VAL-09`) | `Validation` | `TelemetryValidator.cs` | `MissionSimulatorTests`, `AssuranceAndScoringTests` | `TC-010` | **PASS** |
| **REQ-VAL-010** | 2S LiPo battery threshold alert (`VAL-10`) | `Validation`, `firmware` | `TelemetryValidator.cs`, `luna_telemetry.c` | `TelemetryValidatorTests.ValidateMission_DetectsBatteryWarningAndCriticalLevels` | `TC-011` | **PASS** |
| **REQ-VAL-011** | STM32 `ErrorCode` flag propagation (`VAL-11`) | `Validation`, `firmware` | `TelemetryValidator.cs`, `luna_telemetry.c` | `MissionSimulatorTests`, `test_firmware.c` | `TC-012` | **PASS** |
| **REQ-SAF-001** | Combined multi-fault detection resilience | `Simulation`, `Validation` | `MissionSimulator.cs`, `TelemetryValidator.cs` | `TelemetryValidatorTests.ValidateMission_CombinedMultiFault_TriggersAllExpectedRules` | `TC-013` | **PASS** |
| **REQ-ICD-001** | 17+CRC wire protocol & ACK filtering | `Protocol`, `firmware` | `TelemetryPacketParser.cs`, `luna_telemetry.c` | `TelemetryPacketParserTests` | `TC-014` | **PASS** |
| **REQ-SAF-002** | FMECA Risk Register & SPR lifecycle | `Assurance` | `RiskAndSprManager.cs` | `AssuranceAndScoringTests.RiskAndSprManager_ProvidesFmecaRegisterAndAdvancesSprLifecycle` | Auto | **PASS** |
| **REQ-RPT-001** | XSS-safe HTML/PDF & JSON audit reports | `Reporting` | `HtmlReportGenerator.cs`, `JsonReportExporter.cs` | `ReportingAndReplayTests` | Auto | **PASS** |
| **REQ-TWN-001** | Unity 3D twin & replay CSV service | `Reporting`, `Luna.App` | `ReplayCsvService.cs`, `UnityTwinHost.cs` | `ReportingAndReplayTests.ReplayCsvService_RoundTripsUnityReplayAndRawSilTelemetry` | Demo | **PASS** |
| **REQ-NFR-001..006** | Modularity, `>=80%` coverage, CI/CD, MISRA-C, SBOM | `CI/CD`, `Build` | `.github/workflows/ci-cd.yml`, `.editorconfig`, `Makefile` | GitHub Actions Pipelines (`dotnet`, `cppcheck`, `CycloneDX`) | CI Gate | **PASS** |
