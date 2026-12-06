# Software Product Assurance & Quality Plan (SPAP / SQAP)
**Document ID:** `LUNA-SPAP-001`  
**Version:** `2.0.0`  
**Date:** `December 2026`  
**Applicable Standards:** ECSS-Q-ST-80C Rev.2 (2025), ISO/IEC 25010:2023, ISO/IEC 12207

---

## 1. Software Product Assurance Objectives
This Software Product Assurance Plan (SPAP) adapts **ECSS-Q-ST-80C Rev.2** and **ISO/IEC 25010** to the Luna Space Mission Assurance Platform. Its purpose is to guarantee measurable code quality, deterministic verification, risk visibility, configuration discipline, and automated CI/CD enforcement throughout the software lifecycle.

---

## 2. Software Criticality Categorization (ECSS-Q-ST-80C Section 6.2.2)

Per ECSS-Q-ST-80C criticality classification (Categories A–D):

| Subsystem | ECSS Criticality Category | Rationale | Required Assurance Controls |
| :--- | :---: | :--- | :--- |
| `firmware/` (STM32 SIL Telemetry & Fault Flags) | **Category B / C** *(Student SVF tailored)* | Incorrect flight sensor framing or undetected power drop could cause loss of model satellite mission objectives. | MISRA-C subset (no dynamic memory, bounded buffers), strict `-Werror -Wconversion`, `Cppcheck --enable=all`, C unit tests, CRC-16 parity check. |
| `src/Luna.Core` (Validation, RTM & Assurance Engine) | **Category C** | Failure in anomaly detection or CRC checking could conceal flight hazards during mission review. | `.NET 8` Roslyn analyzers (`-warnaserror`), `>= 80%` automated coverage CI gate, 14 traceable RTM test cases, SonarCloud ISO 25010 gate. |
| `src/Luna.App` & `UnityProject` (UI & 3D Digital Twin) | **Category D** | Display/rendering glitches do not affect core validation calculations or recorded raw telemetry. | Process isolation for Unity player, invalid frame isolation, clean disposal, manual demonstration checklist. |

---

## 3. ISO/IEC 25010 Quality Model & Automated Quality Gates

| ISO/IEC 25010 Characteristic | Metric / Control | Target Threshold | Automated Tooling |
| :--- | :--- | :--- | :--- |
| **Functional Suitability** | SRS Requirement Verification Coverage (RTM) | `100%` (14/14 passing) | `VerificationEngine` + `Luna.Tests` |
| **Reliability** | Unit Test Pass Rate & Line Coverage (`Luna.Core`) | `100%` pass, `>= 80%` line coverage | `xUnit` + `Coverlet` + GitHub Actions Gate |
| **Maintainability** | Compiler & Roslyn Static Analysis Warnings | `0 warnings` (`-warnaserror`) | `.NET Analyzers`, `.editorconfig`, `SonarCloud` |
| **Maintainability (C11)** | Embedded C Static Analysis Defects | `0 errors / 0 warnings` | `GCC -Wall -Wextra -Werror` + `Cppcheck` |
| **Security** | Known Vulnerable Dependencies & Input Safety | `0 Critical/High CVEs`, XSS-escaped HTML, `<= 2048 B` line guard | `dotnet list --vulnerable`, CycloneDX SBOM, unit tests |
| **Compatibility / Portability** | Cross-Platform Core & SIL Verification | Passes on `windows-latest` & `ubuntu-latest` | GitHub Actions Multi-OS CI Matrix |

---

## 4. Coding Standards Enforcement
- **C# (.NET 8):** Enforced via root `.editorconfig` and `Directory.Build.props` (`AnalysisLevel=latest-recommended`, `Nullable=enable`, `EnforceCodeStyleInBuild=true`, `CultureInfo.InvariantCulture` for all telemetry I/O). Checked automatically by `dotnet format --verify-no-changes`.
- **ISO C11 (STM32 SIL):** Enforced via `firmware/Makefile` (`-std=c11 -Wall -Wextra -Werror -Wpedantic -Wconversion`), prohibiting `malloc`/`free`, `gets`/`sprintf`/`strcpy`, and unchecked buffer writes. Verified by `cppcheck --enable=all --error-exitcode=1`.

---

## 5. Configuration Management & Non-Conformance (SPR/NCR) Process
1. **Version Control:** GitHub Flow (`main` protected, `feature/<req-id>-*` and `fix/<spr-id>-*` branches, Conventional Commits, mandatory PR checklist in `.github/PULL_REQUEST_TEMPLATE.md`).
2. **Release Traceability:** Tagged releases (`v*`) automatically trigger GitHub Actions packaging of `Luna-Windows.zip` alongside `docs/`, `samples/`, CycloneDX SBOM, and HTML coverage artifacts.
3. **Problem Reporting (SPR/NCR):** Detected telemetry anomalies automatically spawn SPR records inside `Luna.App` and can be formally tracked as GitHub Issues using `.github/ISSUE_TEMPLATE/spr_nonconformance.md` through the ECSS lifecycle: `Open -> Investigating -> Resolved -> VerifiedClosed`.
