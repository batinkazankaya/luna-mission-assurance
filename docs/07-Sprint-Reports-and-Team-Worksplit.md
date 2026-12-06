# Agile Sprint Progress Reports, Team Ownership & Final Presentation Script
**Document ID:** `LUNA-SPRINT-001`  
**Course:** Software Development with Standards — İstanbul Kültür Üniversitesi  
**Methodology:** Agile / Scrum (2-Week Sprints, GitHub Flow, ECSS-E-ST-40C / ECSS-Q-ST-80C)

---

## 1. Team Role & Deliverable Ownership Matrix (4 Members)

| Student ID | Team Member | Primary Role | Owned Modules & Standards Deliverables | Suggested Git Branch Prefix |
| :--- | :--- | :--- | :--- | :--- |
| `2200005795` | **Huriye Kayadelen** | Requirements & Assurance Lead | `docs/01-SRS-ISO29148.md`, `docs/06-Risk-FMECA-and-Traceability-Matrix.md`, `VerificationEngine.cs`, `RiskAndSprManager.cs`, Sprint Progress Reports | `feature/req-*`, `docs/srs-*` |
| `2200004323` | **Tuba Nazlı İpekyüz** | Verification, QA & Reporting Lead | `tests/Luna.Tests/*`, `docs/05-Test-Plan-and-Report-ISO29119.md`, `docs/04-SPAP-SQAP-ECSS80C.md`, `HtmlReportGenerator.cs`, `JsonReportExporter.cs`, Coverlet & SonarCloud setup | `test/*`, `feature/reporting-*` |
| `2200003429` | **Kübra Öyküm Aydın** | Architecture, UI & 3D Digital Twin Lead | `src/Luna.App/*` (`MissionForm.cs`, `TelemetryChartControl.cs`, `UnityTwinHost.cs`), `UnityProject/`, `docs/02-SDD-IEEE1016-ECSS40C.md`, Replay CSV integration | `feature/ui-*`, `feature/twin-*` |
| `2200005985` | **Batın Kazankaya** | Protocol, STM32 SIL Firmware & DevOps Lead | `firmware/*` (C11 SIL, `luna_crc16.c`, `test_firmware.c`, `Cppcheck`), `src/Luna.Core/Protocol/*`, `TelemetryValidator.cs`, `docs/03-ICD-Telemetry-Protocol.md`, `.github/workflows/ci-cd.yml` | `feature/sil-*`, `ci/*` |

> **Important for GitHub Grading:** Before final submission, each team member should push commits and merge at least 1–2 Pull Requests under their own GitHub account following `.github/PULL_REQUEST_TEMPLATE.md` so the professor can verify balanced team contribution in `GitHub Insights -> Contributors` and PR review history.

---

## 2. Bi-Weekly Sprint Summary (Progress Report Alignment)

### Sprint 1 (Weeks 1–2): Planning, Standards Selection & Legacy Prototype Audit
- Defined mission scope and ECSS-E-ST-40C, ECSS-Q-ST-80C, ISO 29148, and ISO 29119 tailoring (Week 1 Report).
- Audited initial WinForms `.NET Framework 4.7.2` prototype (`Form1.cs`, `MissionForm.cs`, `UnityProject`).
- Identified key gaps: monolithic UI class, legacy dead code, missing CRC-16, missing C/C++ SIL module, no unit test project, no CI/CD pipeline, and plain-text reporting.

### Sprint 2 (Weeks 3–4): Clean .NET 8 Architecture & Protocol Standardization
- Migrated solution to `.NET 8` SDK-style layered architecture (`Luna.Core`, `Luna.App`, `Luna.Tests`) with `Directory.Build.props` and `.editorconfig`.
- Standardized `ICD-TEL-01` (17 fields + backwards-compatible CRC-16/CCITT-FALSE) across both C# (`Luna.Core.Protocol`) and ISO C11 (`firmware/`).
- Implemented ISA physical mission simulator, 11 traceable validation rules (`VAL-01`..`VAL-11`), and C11 STM32 SIL generator.

### Sprint 3 (Weeks 5–6): Verification Suite, ECSS Assurance & CI/CD Quality Gates
- Built `VerificationEngine` (14 live RTM cases), `RiskAndSprManager` (8 FMECA risks + SPR workflow), `MissionScoreCalculator` (ISO 25010 scoring), and XSS-safe HTML/PDF + JSON reporting.
- Implemented automated `xUnit` suite exceeding `95%` line coverage and standalone C11 firmware tests.
- Configured GitHub Actions CI/CD with `dotnet format`, `-warnaserror`, `>= 80%` Coverlet gate, `Cppcheck`, CycloneDX SBOM, SonarCloud integration, and Windows Release packaging.
- Completed full ECSS/ISO/IEEE documentation suite (`docs/01`–`docs/07`).

---

## 3. Final Presentation Live Demo Checklist (10-Minute AA Pitch)
1. **Standards & Architecture (2 min):** Show `README.md` and `docs/01-SRS` → `docs/02-SDD (ADRs)` → `docs/03-ICD` → `docs/06-RTM`. Emphasize **ECSS-E-ST-40C Section 5.8 SIL/SVF** justification.
2. **Live Aerospace Cockpit & 3D Twin Walkthrough (4 min):**
   - Launch `Luna.exe` → click **`▶ Başlat`** (`Hız: 2x`) on **Görev Kontrol** → show live Flight Phase Stepper, Artificial Horizon (PFD), GPS Radar, Baro/GPS altitude chart, and **`100.0 / 100 (A+)`** score.
   - Click **`RHRHRH (2B3G)`** and **`Canlı Arıza`** in the `$CMD → ACK` terminal → watch live `S2D_ACK:2B3G`, immediate ECSS score drop, and SPR generation.
   - Switch to **3B Dijital İkiz** → show Ascent thruster (`15s`) → Parachute deploy (`36s`) → ~400m Separation (`46s`) → Active 4-Rotor Payload Descent (`53s`) → Recovery (`60s`), orbiting 360° with the mouse.
   - Click **SIL CSV Yükle** → load `samples/sil_fault_mission.csv` (75s / 850m) to prove C11 STM32 SIL ↔ C# `.NET 8` CRC-16 interoperability.
   - Show **Hata & Doğrulama** (`VAL-01`..`VAL-11` + `REQ-VAL-*`), **ECSS Güvence & Rapor** (14/14 RTM, FMECA, SPR lifecycle progression, and browser **HTML/PDF Report**).
3. **Live Standards, Code Audit & CI/CD Proof (3 min):**
   - Open **Screen 5 (`Kod & Standart Denetimi`)** → show **6 Standart Karnesi (%100)**, live **ISO 25010 Code Metrics**, **MISRA-C Firmware (6/6 · 0 İhlal)**, **CycloneDX SBOM**, and click **`▶ Gerçek xUnit + Coverage`** to run all 47 tests + Coverlet (`>91%`) LIVE on the projector!
   - Show live green GitHub Actions run (`dotnet format`, `-warnaserror`, `>= 80%` Coverlet gate, `Cppcheck`, CycloneDX SBOM, SonarCloud dashboard).
4. **Team Collaboration Proof (1 min):** Show GitHub Pull Requests, Conventional Commits, and balanced contributor graph across all 4 team members.
