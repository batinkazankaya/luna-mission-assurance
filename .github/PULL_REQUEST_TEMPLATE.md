## Summary
<!-- Briefly explain what changed and why. -->

## Linked Requirement & Issue
- SRS Requirement ID(s): `REQ-...`
- GitHub Issue / SPR ID: `#...`

## Standards Compliance Checklist (ECSS-Q-ST-80C / ISO 29119)
- [ ] `dotnet format --verify-no-changes` passes locally
- [ ] `dotnet build -c Release -warnaserror` succeeds with zero warnings
- [ ] New/updated xUnit tests added in `tests/Luna.Tests` (coverage >= 80%)
- [ ] Firmware C11 changes pass `make test` and `make check` (`cppcheck`)
- [ ] Relevant documentation in `docs/` (SRS, SDD, ICD, RTM) updated
- [ ] Peer review completed by at least one team member
