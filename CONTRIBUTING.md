# Contributing & Configuration Management Guide (ECSS-M-ST-40C / Agile)

This project follows **GitHub Flow** with **Conventional Commits** and **ECSS-Q-ST-80C** peer-review quality gates.

## Branch Naming Convention
- `feature/<req-id>-short-description` (e.g., `feature/req-val-005-crc16-check`)
- `fix/<spr-id>-short-description` (e.g., `fix/spr-002-baro-gps-tolerance`)
- `docs/<doc-name>` (e.g., `docs/iso29119-test-report`)

## Commit Message Convention (Conventional Commits)
Format: `<type>(<scope>): <subject>`
- `feat(core): add CRC-16/CCITT-FALSE telemetry integrity check`
- `fix(firmware): enforce buffer boundary checks in luna_format_packet`
- `test(core): add boundary tests for VAL-01..VAL-11 rules`
- `docs(ecss): update bidirectional requirements traceability matrix`
- `ci(actions): add 80% code coverage gate and CycloneDX SBOM`

## Mandatory Local Pre-Push Verification
```powershell
dotnet format LunaMissionAssurance.sln --verify-no-changes
dotnet build LunaMissionAssurance.sln -c Release -warnaserror
dotnet test tests/Luna.Tests/Luna.Tests.csproj -c Release
```
For `firmware/` (Linux/WSL/MSYS2):
```bash
cd firmware && make all && make test && make check
```
