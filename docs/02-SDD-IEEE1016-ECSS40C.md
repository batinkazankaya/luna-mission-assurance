# Software Design Description (SDD) & Architecture Decision Records
**Document ID:** `LUNA-SDD-001`  
**Version:** `2.0.0`  
**Date:** `December 2026`  
**Applicable Standards:** IEEE 1016-2009, ECSS-E-ST-40C Rev.1 (Section 5.4 & 5.8)

---

## 1. Architectural Overview (IEEE 1016 Context Viewpoint)

The Luna Space Mission Assurance Platform is structured into **four decoupled subsystems**, enforcing separation of concerns (ISO/IEC 25010 Maintainability) and hardware-independent Software-in-the-Loop (SIL) verification per **ECSS-E-ST-40C Section 5.8**:

```mermaid
flowchart LR
    subgraph Flight["Onboard / SIL Layer (ISO C11)"]
        FW["firmware/luna_sil\n(STM32 + BNO055/BMP280/GPS/LoRa Model)"]
        CRC_C["luna_crc16.c\n(CRC-16/CCITT-FALSE)"]
        FW --> CRC_C
    end

    subgraph Core["Ground Assurance Core (.NET 8 — Luna.Core)"]
        PAR["Protocol\nTelemetryPacketParser & Crc16Ccitt"]
        SIM["Simulation\nMissionSimulator & FaultInjection"]
        VAL["Validation\nTelemetryValidator (VAL-01..VAL-11)"]
        ASR["Assurance\nVerificationEngine, RiskAndSprManager, MissionScoreCalculator"]
        RPT["Reporting\nHtmlReportGenerator, JsonReportExporter, ReplayCsvService"]
        PAR --> VAL
        SIM --> VAL
        VAL --> ASR
        ASR --> RPT
    end

    subgraph UI["Presentation & Digital Twin"]
        APP["Luna.App (.NET 8 WinForms)\n5-Screen Console & TelemetryChartControl"]
        TWIN["Unity 3D Digital Twin\n(Scene3D.unity / LunaTwin.exe)"]
        APP <--> Core
        APP -->|"Temp IPC / Replay CSV"| TWIN
    end

    FW -->|"17+CRC CSV / UART 115200 8N1"| PAR
```

---

## 2. Decomposition & Module Dependency Viewpoint

| Subsystem | Project / Path | Responsibility | Dependencies |
| :--- | :--- | :--- | :--- |
| **Domain Core** | `src/Luna.Core` (`net8.0`) | Pure business logic: models, CRC-16, parser, ISA simulator, 11 validation rules, 14-case RTM engine, FMECA/SPR manager, ECSS severity scoring, HTML/JSON/CSV reporters, plus `Luna.Core.Standards` (ISO 25010 scanner, MISRA-C checker, CycloneDX 1.5 SBOM analyzer, `$CMD->ACK` console). | .NET 8 BCL only (zero external packages) |
| **Desktop Cockpit UI** | `src/Luna.App` (`net8.0-windows`) | 5-screen Carbon Graphite & Electric Cobalt aerospace WinForms console: Flight Phase Stepper, Primary Flight Display (Artificial Horizon), GPS Ground-Track Radar, built-in 3D Parachute/Separation Satellite Twin, live `$CMD->ACK` terminal, live `StandardsAuditView` (`dotnet test` + Coverlet runner), COM modal, and optional `UnityTwinHost`. | `Luna.Core`, `System.IO.Ports` |
| **Test Suite** | `tests/Luna.Tests` (`net8.0`) | 47 automated ISO 29119 unit, boundary, fault-injection, security (XSS/oversized), MISRA/SBOM, and command tests with Coverlet coverage (`91.70%` line coverage). | `Luna.Core`, `xUnit`, `coverlet.collector` |
| **Onboard SIL** | `firmware/` (ISO C11) | MISRA-C-aligned STM32 telemetry framing, CRC-16, onboard error bitmask, deterministic SIL mission generator, and standalone C unit tests. | Standard C11 library + `libm` |
| **3D Twin** | `UnityProject/` (Unity 2022.2) | 3D FBX model satellite rendering, Quaternion Slerp attitude replay (`LunaMissionReplay.cs`), live IPC reader. | Standalone player (`LunaTwin.exe`) |

---

## 3. Runtime Sequence Viewpoint (Telemetry Validation & Assurance Flow)

```mermaid
sequenceDiagram
    participant Src as STM32 SIL / COM / Simulator
    participant Parser as TelemetryPacketParser
    participant Val as TelemetryValidator
    participant Asr as RiskAndSprManager & ScoreCalc
    participant UI as MissionForm & UnityTwinHost

    Src->>Parser: Raw 17-field (+CRC-16) CSV line
    Parser->>Parser: Check line length (<=2048), filter ACKs, verify CRC-16
    Parser-->>Val: TelemetryPacket (IsStructurallyValid, CrcValid)
    Val->>Val: Evaluate VAL-01..VAL-11 rules
    Val-->>Asr: MissionValidationSummary
    Asr->>Asr: Generate SPR/NCR records & compute ISO 25010 score
    Asr-->>UI: Update KPI cards, charts, SPR table, RTM score
    alt Packet is structurally valid
        UI->>UI: Stream (time, alt, pitch, roll, yaw) to UnityTwinHost
    else Packet corrupted
        UI->>UI: Isolate corrupted frame from 3D Digital Twin
    end
```

---

## 4. Flight Software State Machine (STM32 & Simulator)

```mermaid
stateDiagram-v2
    [*] --> Boot
    Boot --> Idle: Sensors OK (BNO055/BMP280/GPS)
    Idle --> Ascent: Launch detected (v > 0.5 m/s)
    Ascent --> ModelDescent: Apogee reached (v <= 0.5 m/s)
    ModelDescent --> Separation: Separation altitude / timer
    Separation --> PayloadDescent: Payload deployed (RHRHRH active)
    PayloadDescent --> Recovery: Touchdown (altitude <= 5 m)
    Recovery --> [*]
```

---

## 5. Architecture Decision Records (ADRs)

### ADR-001: Migration from Legacy .NET Framework 4.7.2 Monolith to Layered .NET 8 SDK-Style Solution
- **Context:** The initial prototype (`LUNA_UYDU_TAKIMI_YENİ.csproj`) targeted legacy `.NET Framework 4.7.2`, retained 1,692 lines of unreachable `Form1.cs` code plus 15 unused NuGet packages (Accord, AForge, EntityFramework 6, SQLite, GMap.NET), and concentrated all UI, simulation, validation, and reporting logic inside a single 808-line `MissionForm.cs`.
- **Decision:** Migrate to `.NET 8` SDK-style projects with strict layered separation: `Luna.Core` (`net8.0`), `Luna.App` (`net8.0-windows`), and `Luna.Tests` (`net8.0`), eliminating all dead code and legacy NuGet bloat.
- **Consequences:** Enables cross-platform core testing, Roslyn analyzers with `-warnaserror`, Coverlet code coverage gates, CycloneDX SBOM generation, and clean ISO 25010 maintainability.

### ADR-002: Custom Double-Buffered Telemetry Chart Control Instead of Legacy Charting
- **Context:** `System.Windows.Forms.DataVisualization.Charting` is legacy `.NET Framework`-only and introduces unnecessary third-party dependency risk on `.NET 8`.
- **Decision:** Implement `TelemetryChartControl` using native GDI+ double-buffered rendering with anti-aliased multi-series plotting, anomaly vertical markers, and live playback cursor.
- **Consequences:** Zero external charting dependencies, cleaner SBOM (only `System.IO.Ports` in `Luna.App`), faster rendering, and consistent dark aerospace theme.

### ADR-003: Backwards-Compatible CRC-16/CCITT-FALSE Protocol Extension
- **Context:** Legacy 17-field TEKNOFEST serial telemetry packets lack integrity verification, allowing RF bit flips to masquerade as valid sensor measurements.
- **Decision:** Standardize on CRC-16/CCITT-FALSE (`0x1021`, init `0xFFFF`, check vector `0x29B1`) implemented identically in `firmware/src/luna_crc16.c` and `Luna.Core.Protocol.Crc16Ccitt`, accepted as an optional 18th field or `*XXXX` suffix.
- **Consequences:** Preserves 100% backwards compatibility with unmodified 17-field STM32 hardware while providing full cryptographic-grade bit-error detection when enabled.

### ADR-004: Software-in-the-Loop (SIL) STM32 Node per ECSS-E-ST-40C Section 5.8
- **Context:** Demonstrating and testing physical PCB/LoRa/GPS hardware reliably indoors and inside automated CI/CD pipelines is fragile and non-deterministic.
- **Decision:** Implement an ISO C11, MISRA-C-aligned SIL node (`firmware/`) modeling STM32 + BNO055 + BMP280 + GPS + LoRa with deterministic fault injection, C unit tests, and `Cppcheck` static analysis in CI, while retaining full live `SerialPort` support in `Luna.App`.
- **Consequences:** Reproducible CI/CD verification on every commit, zero live-demo hardware failure risk, and direct alignment with ESA/ECSS SVF standards.

### ADR-005: Standalone Print-to-PDF HTML + Machine-Readable JSON Reporting
- **Context:** Plain `.txt` reports lacked visual traceability, charts, risk tables, and executive readability for formal ECSS reviews.
- **Decision:** Generate self-contained XSS-safe HTML reports (with inline SVG flight profiles and `@media print` stylesheets for 1-click PDF export) alongside structured JSON audit files.
- **Consequences:** Zero heavyweight PDF library dependencies, instant visual inspection in any browser, and automated machine auditability.
