# Software Test Plan, Design & Verification Report
**Document ID:** `LUNA-STR-001`  
**Version:** `2.1.0`  
**Date:** `December 2026`  
**Applicable Standards:** ISO/IEC/IEEE 29119-2 (Test Processes), ISO/IEC/IEEE 29119-3 (Test Documentation), ECSS-E-ST-40C Rev.1

---

## 1. Test Plan Summary (ISO/IEC/IEEE 29119-3)

### 1.1 Test Scope & Levels
1. **Unit & Component Testing (C# `.NET 8`):** Automated `xUnit` test suite (`tests/Luna.Tests`) covering `Crc16Ccitt`, `TelemetryPacketParser`, `MissionSimulator`, `TelemetryValidator`, `VerificationEngine`, `RiskAndSprManager`, `MissionScoreCalculator`, `HtmlReportGenerator`, `JsonReportExporter`, `ReplayCsvService`, `CodeQualityScanner`, `SbomAnalyzer`, `StandardsComplianceEvaluator`, and `SpacecraftCommandConsole`.
2. **Embedded SIL Unit Testing (ISO C11):** Automated C11 unit test harness (`firmware/tests/test_firmware.c`) verifying CRC-16 standard test vector parity (`0x29B1`), flight state transitions, onboard `ErrorCode` flags, and buffer-overflow bounds safety.
3. **Fault-Injection & System Verification:** 10 preset scenarios (including combined 6-fault multi-anomaly stress scenario), interactive live fault injection, `$CMD -> ACK` uplink verification, and 14 requirement-linked RTM cases (`TC-001`..`TC-014`).
4. **Static Analysis, MISRA-C & Security Testing:** Roslyn `.NET Analyzers` (`-warnaserror`), `dotnet format --verify-no-changes`, built-in MISRA-C rule scanner (`6/6` pass), `Cppcheck --enable=all`, XSS payload escaping test, oversized line (`>2048 B`) DoS protection test, and NuGet CVE + CycloneDX 1.5 SBOM audit.

### 1.2 Entry & Exit Criteria
- **Entry:** Code builds cleanly under `.NET 8` SDK with zero warnings and passes `dotnet format --verify-no-changes`.
- **Exit (ECSS-Q-ST-80C Quality Gate):**
  - `100%` of automated `xUnit` and C11 tests pass (`0` failures, `0` skipped).
  - `Luna.Core` line coverage `>= 80.0%` (enforced programmatically in GitHub Actions and verifiable live inside `Luna.App` Screen 5).
  - `14/14` live RTM verification cases pass (`100%` requirement verification coverage).
  - `0` High/Critical dependency CVEs and `0` MISRA-C violations in `firmware/`.

---

## 2. Test Design Techniques Applied (ISO 29119-4)
- **Equivalence Partitioning:** Nominal vs. out-of-range telemetry inputs (17-field legacy, 18-field CSV CRC, `*XXXX` NMEA CRC, control ACK lines, valid vs. invalid `RHRHRH` uplink commands).
- **Boundary Value Analysis:** BMP280 temperature limits (`-40 °C`, `+85 °C`), pressure limits (`30,000 Pa`, `110,000 Pa`), battery thresholds (`6.6 V` warning, `6.0 V` critical), latency limit (`500 ms`), line length cap (`2048` bytes), large sequence gap (`> 100` packets), ECSS severity safety caps (`<= 68` on 1 Critical fault, `<= 42` on `>= 2` Critical faults).
- **Fault Injection / Error Guessing:** Bit-flipped CRC (`DEAD`), `NaN`/`Infinity` floating-point fields, `<script>alert(1)</script>` HTML XSS injection, empty inputs, and simultaneous 6-fault combined stress testing.

---

## 3. Executed Test Results Summary (Verified Final Run)

| Verification Suite | Framework / Tool | Executed | Passed | Failed | Skipped | Line Coverage | Branch Coverage | Status |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Luna.Tests (Unit & Integration)** | xUnit 2.9.2 + Coverlet 6.0.2 | **47** | **47** | 0 | 0 | **91.78%** (`1955/2130`) | **75.65%** (`631/834`) | **PASS** |
| **Live RTM Verification Engine** | `VerificationEngine.RunVerificationSuite()` | **14** | **14** | 0 | 0 | `100%` Req Coverage | — | **PASS** |
| **MISRA-C / ECSS Firmware Audit** | `CodeQualityScanner` + `Cppcheck` | **6 rules** | **6** | 0 | 0 | `0` violations | — | **PASS** |
| **C# Static Analysis & Style** | Roslyn `-warnaserror` + `dotnet format` | All 3 projects | 0 warnings | 0 | 0 | — | — | **PASS** |
| **STM32 SIL C11 Unit Tests** | `gcc -Werror` + `test_firmware.c` | **4** | Executed in CI | — | — | — | — | **CI Configured** |

---

## 4. Test Case Execution Log (`tests/Luna.Tests`)

| Test Class | Test Cases Verified | Key Assertions | Result |
| :--- | :---: | :--- | :---: |
| `Crc16CcittTests` | 3 | Standard vector `"123456789" -> 0x29B1`, empty `0xFFFF`, case-insensitive hex & malformed rejection | **PASS** |
| `TelemetryPacketParserTests` | 17 | 17-field legacy, 18-field CRC, `*XXXX` suffix, 7 malformed/NaN/Infinity inputs, `>2048 B` DoS rejection, 5 ACK filters, deep `Clone()` | **PASS** |
| `MissionSimulatorTests` | 12 | 61-frame ISA physics consistency, all 10 preset scenarios, custom multi-fault config & CRC-off mode | **PASS** |
| `TelemetryValidatorTests` | 5 | Clean 0-issue mission, 248-packet burst gap, dual battery thresholds (`6.4 V` Minor / `5.5 V` Critical), 6-rule combined multi-fault, empty safety | **PASS** |
| `AssuranceAndScoringTests` | 3 | `14/14` RTM pass, 8-risk FMECA + full SPR 4-stage lifecycle, ECSS severity caps (`100 A+`, `<= 68 C`, `<= 42 F`) | **PASS** |
| `ReportingAndReplayTests` | 3 | XSS-safe HTML + inline SVG + all tables, JSON schema v2.0.0 validation, Unity 5-col & 18-col SIL CSV roundtrip | **PASS** |
| `StandardsAndCommandTests` | 4 | Real repo ISO 25010 + MISRA-C (`6/6` pass), CycloneDX 1.5 SBOM export (`0` license conflicts), 6-standard compliance (`100%`), `$CMD -> ACK` uplink & invalid `RHRHRH` rejection | **PASS** |

---

## 5. Defect Log & Resolution Record (ISO 29119 / ECSS-Q-ST-80C)
| Defect ID | Found By | Description | Root Cause | Resolution | Verification |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **DEF-001** | `TelemetryValidatorTests` & `TC-013` | `CombinedMultiFault` scenario failed to emit `VAL-03` (High Latency). | `HighLatency` targeted packet `#21`, which was subsequently deleted by `PacketLoss`. | Offset subsequent injected faults by `+2` when `MissionFaults.PacketLoss` is active (`MissionSimulator.cs`). | `47/47 PASS`, `14/14 RTM PASS`. |
| **DEF-002** | System Verification | Critical single/multi-fault missions scored `95.7 / A+` (too lenient). | Raw packet ratio diluted 1–6 critical faults over 60 packets. | Implemented ECSS severity penalties (`Critical=-18`, `Major=-10`, `Minor=-4`) and hard flight-readiness caps (`MissionScoreCalculator.cs`). | `AssuranceAndScoringTests` passes all 4 severity gates. |
| **DEF-003** | Cockpit / 3D Integration Test | Artificial Horizon pitch & 3D parachute/separation timing misaligned with flight phase. | Independent sinusoidal pitch formula and early separation threshold (`0.62/0.68`). | Coupled attitude physics directly to flight phase + velocity (`0.75/0.80` separation at ~400m, `0°` on ground) in both C# & C11 SIL. | Verified visually across Ascent, ModelDescent, Separation, PayloadDescent & Recovery. |
