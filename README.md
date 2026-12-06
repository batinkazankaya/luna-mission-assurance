# Luna · Space Mission Assurance Platform

**ECSS-Based Rocket & Model Satellite Telemetry Validation, STM32 Software-in-the-Loop (SIL), Mission Monitoring, and Unity 3D Digital Twin Platform**

> İstanbul Kültür Üniversitesi — *Software Development with Standards* Term Project  
> Team: **Huriye Kayadelen** · **Tuba Nazlı İpekyüz** · **Kübra Öyküm Aydın** · **Batın Kazankaya**

VİDEO LİNK: https://drive.google.com/drive/u/0/folders/1DvApTsf6a5vLwOKWImPMOgvoe6vSnBgX
---

## Standards Implemented

| Standard | Scope in Luna | Primary Artifacts |
| :--- | :--- | :--- |
| **ECSS-E-ST-40C Rev.1 (2025)** | Space Software Engineering, SVF/SIL validation, ICD, VCD | `docs/02-SDD`, `docs/03-ICD`, `firmware/` |
| **ECSS-Q-ST-80C Rev.2 (2025)** | Software Product Assurance, Criticality Cat B/C/D, FMECA, SPR/NCR | `docs/04-SPAP`, `docs/06-Risk-FMECA`, `RiskAndSprManager.cs` |
| **ISO/IEC/IEEE 29148:2018** | Formal *Shall* Requirements & Bidirectional RTM (`REQ-*`) | `docs/01-SRS`, `docs/06-Risk-FMECA`, `VerificationEngine.cs` |
| **ISO/IEC/IEEE 29119** | Test Plan, Test Design, xUnit + C11 Test Execution & Coverage Gate | `docs/05-Test-Plan-and-Report`, `tests/Luna.Tests`, `firmware/tests` |
| **ISO/IEC 25010** | Maintainability, Reliability, Security, Mission Quality Scoring | `MissionScoreCalculator.cs`, `.editorconfig`, SonarCloud, Roslyn |
| **IEEE 1016-2009** | Multi-Viewpoint Software Design Description & ADRs | `docs/02-SDD-IEEE1016-ECSS40C.md` |
| **MISRA-C Subset / Cppcheck** | Safe C11 STM32 SIL firmware (zero `malloc`, bounded `snprintf`) | `firmware/`, CI `cppcheck --enable=all` |
| **CycloneDX SBOM** | Supply-chain dependency transparency & CVE audit | `.github/workflows/ci-cd.yml` (`sbom-and-security`) |

---

## Repository Structure

```text
luna-mission-assurance/
├── .editorconfig                    # C# & C11 coding style rules enforced in CI
├── Directory.Build.props            # Shared .NET 8 Roslyn analyzers & determinism
├── LunaMissionAssurance.sln         # Clean .NET 8 SDK-style solution
├── sonar-project.properties         # SonarCloud ISO/IEC 25010 configuration
├── .github/
│   ├── workflows/ci-cd.yml          # 5-job CI/CD: .NET 8, Coverlet >=80%, Cppcheck, SBOM, SonarCloud, Release
│   ├── PULL_REQUEST_TEMPLATE.md     # ECSS peer-review checklist
│   └── ISSUE_TEMPLATE/              # ECSS SPR / NCR issue template
├── src/
│   ├── Luna.Core/                   # Pure cross-platform .NET 8 domain engine (zero UI dependencies)
│   └── Luna.App/                    # .NET 8 WinForms 5-screen Mission Assurance Console + Unity 3D Host
├── tests/
│   └── Luna.Tests/                  # ISO 29119 xUnit + Coverlet automated test suite
├── firmware/                        # ISO C11 STM32 SIL telemetry node (CRC-16, BMP280/BNO055/GPS/LoRa)
├── samples/                         # Pre-generated SIL telemetry CSVs & sample HTML verification report
├── docs/                            # Complete ECSS / ISO / IEEE documentation suite (01..07)
└── UnityProject/                    # Unity 2022.2 3D satellite digital twin project
```

---

## Quick Start (Windows · .NET 8)

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or .NET 9 SDK with .NET 8 Desktop Runtime)
- *(Optional for 3D Twin build)* Unity `2022.2.21f1` to compile `UnityProject/Assets/Scenes/Scene3D.unity` to `Unity3D/LunaTwin.exe`
- *(Optional for C11 SIL firmware build)* GCC / MinGW / WSL + `make` + `cppcheck`

### Build, Format Check & Run Tests
```powershell
dotnet format LunaMissionAssurance.sln --verify-no-changes
dotnet build LunaMissionAssurance.sln -c Release -warnaserror
dotnet test tests/Luna.Tests/Luna.Tests.csproj -c Release --collect:"XPlat Code Coverage"
```

### Launch Mission Assurance Console (`Luna.App`)
```powershell
dotnet run --project src/Luna.App/Luna.App.csproj -c Release
```

### Quick Demo Workflow (Türkçe Arayüz · 5 Ekran)
1. **Görev Kontrol (Uzay Kokpiti):** Üst çubuktan **`Hız: 1x/2x`** seçip **`▶ Başlat`**'a tıklayın — canlı Uçuş Fazı Şeridi, Yapay Ufuk (PFD), GPS Yörünge Radarı, Baro/GPS İrtifa eğrisi ve 17 alanlı sensör telemetrisi 25 FPS akıcılıkla akar. Alttaki terminalden **`Manuel Ayrılma`**, **`APAM`**, **`RHRHRH (2B3G)`** ve **`Canlı Arıza`** komutlarını gönderin.
2. **3B Dijital İkiz:** Gerçek zamanlı dahili 3B Model Uydu motoru tırmanışta roket alevi, tepe noktasında (`650 m`) açılan çok panelli paraşüt, `~400 m`'de taşıyıcı–görev yükü ayrılması ve aktif 4 pervaneli inişi canlandırır (fareyle 360° döndürülebilir; isteğe bağlı harici Unity 3B destekler).
3. **SIL CSV Yükle:** Sol alttan `samples/sil_fault_mission.csv` (75 sn / 850 m) dosyasını yükleyerek STM32 C11 SIL çıktısının gerçek zamanlı CRC-16 ve ECSS doğrulamasını izleyin.
4. **Hata & Doğrulama / ECSS Güvence & Rapor:** Özel hata enjeksiyonuyla `VAL-01`..`VAL-11` kurallarını, ECSS şiddet tabanlı skor düşüşünü (`100 A+ → 30 F`), 14/14 RTM matrisini, 8 maddelik FMECA risklerini, SPR yaşam döngüsünü ve tek tıkla **HTML/PDF & JSON** raporlamayı test edin.
5. **Kod & Standart Denetimi:** 6 standart uyumluluk karnesini (`%100`), gerçek ISO 25010 dosya metriklerini, MISRA-C (`6/6`) firmware denetimini, **CycloneDX 1.5 SBOM** çıktısını ve canlı **`▶ Gerçek xUnit + Coverage`** test koşusunu doğrudan uygulama içinden gösterin.

---

## Enabling SonarCloud Quality Gate (Public Repo)
1. Push this repository to a **public** GitHub repository.
2. Sign in to [SonarCloud](https://sonarcloud.io) with GitHub and import the repository.
3. Add `SONAR_TOKEN` under GitHub **Settings → Secrets and variables → Actions → Secrets**.
4. Optionally add `SONAR_ORGANIZATION` and `SONAR_PROJECT_KEY` under **Actions → Variables** (and update `sonar-project.properties`).
5. Push to `main` — the `sonarcloud` job activates automatically!
