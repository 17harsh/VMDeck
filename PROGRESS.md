# VMDeck — Progress

Current status: M0 built and smoke-tested. Manual launch review pending.

## Milestones
- [x] M0 — Skeleton
- [ ] M1 — VMware command proof
- [ ] M2 — Saved list and power controls
- [ ] M3 — Resource monitoring
- [ ] M4 — Widget UX
- [ ] M5 — Verification and packaging

## M0 — 2026-12-27
Created the .NET Framework 4.8 WPF solution and dependency-free smoke test.
Visual Studio 2022 MSBuild Debug build passed. The test opened the window, verified visibility and title, and closed it.

## Build and test from the repository root in PowerShell
```powershell
$msbuild = (Get-Item "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\*\MSBuild\Current\Bin\MSBuild.exe" | Select-Object -First 1).FullName
& $msbuild .\VMDeck.sln /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& .\tests\VMDeck.Tests\bin\Debug\VMDeck.Tests.exe
```

## Manual launch
Run `.\src\VMDeck\bin\Debug\VMDeck.exe`. Expect a small centered window titled VMDeck with VMDeck text. Close it with X.

## Next task
After review, start M1. Verify installed VMware version, vmrun syntax and log/PID format.
## Update format (keep short)
- Milestone and date:
- Changes:
- Build/tests (actual results):
- Manual checks / unresolved issues:
- Next task:
