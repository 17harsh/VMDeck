# VMDeck — Progress

Current status: M5 complete. Remaining manual checks deferred.

## Milestones
- [x] M0 — Skeleton
- [x] M1 — VMware command proof
- [x] M2 — Saved list and power controls
- [x] M3 — Resource monitoring
- [x] M4 — Widget UX
- [x] M5 — Verification and packaging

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

## M1 — 2026-12-27
Added vmrun discovery, configured path support, asynchronous commands and strict list parsing. List timeout is 10 seconds and power command timeout is 30 seconds.
Debug build, window smoke test and simulated quoting, list, error and timeout tests passed.
Workstation 25.0.1 (vmrun 1.17.0.25219725) help confirmed nogui and soft options. Both list and -T ws list returned zero running VMs. VMDeck also returned zero.
With Ubuntu running, VMDeck returned one VM. The current vmware.log header PID matched the live vmware-vmx process and the Config file entry matched the listed path. The header timestamp followed process start by 0.66 seconds. This supports mapping on this installation. M3 must validate each match. An invalid target still returned a successful list, so failed listings were tested with simulations only. With permission, VMDeck requested soft shutdown and confirmed Ubuntu disappeared from the running list. Headless start succeeded and the same VM reappeared in the list.

```powershell
$ErrorActionPreference = 'Stop'
[Reflection.Assembly]::LoadFrom((Resolve-Path .\src\VMDeck\bin\Debug\VMDeck.exe).Path) | Out-Null
$client = [VMDeck.Services.Vmrun]::new($null)
$running = $client.ListAsync().GetAwaiter().GetResult()
"Live count: $($running.Count)"
```

## M2 — 2026-12-27
Added VM selection, add/rename/remove, atomic JSON settings in LocalAppData, three-second status polling and confirmed graceful shutdown. Power actions recheck status and prevent overlapping requests for the same VM.
Debug build and automated tests passed, including settings recovery, duplicate paths, simulated transitions, stale responses and timeouts.
Read-only window check with temporary settings: Ubuntu showed Running with Shutdown enabled. Both power buttons were disabled with no selection.

## Manual review
Owner confirmed add, rename, remove, Start and Shutdown worked. Debug and Release builds passed with the VS Code tasks. Selection restoration after reopening, external state changes and a second live VM remain unverified.

## M3 — 2026-12-27
Added two-second host CPU, RAM and uptime sampling for running VMs. The current log must match the VM path, process ID, image and start time. Missing samples create gaps. Each VM keeps 60 readings and resets history on process restart.
Release build and automated tests passed. Debug executable was locked by the open app. Live Ubuntu comparison with Windows process readings showed matching RAM and uptime within one second. CPU varied slightly across sampling intervals. A second live VM and visual Task Manager comparison remain pending.
Launch `.\src\VMDeck\bin\Release\VMDeck.exe` and select a running VM. CPU appears after two readings. Compare with the corresponding vmware-vmx process in Task Manager.

## M4 — 2026-12-27
Added compact and expanded views, CPU and RAM graphs, title bar dragging, edge snapping, tray controls, light and dark themes, always-on-top and vmrun path selection. Preferences and position use the existing JSON settings.
Debug build and automated tests passed. A live window check with temporary settings verified graph updates, compact mode, saved theme, topmost and position, tray hide/show and exit. Ubuntu stayed running.
Snap during dragging only, within 20 pixels when approaching an edge. Debug build and automated tests passed. Simulated Windows move messages verified snapping, immediate pull-away and no snap on release.
Manual review: drag the title bar near an edge, switch modes and themes, check keyboard access and tray controls, then reopen. Check high DPI and multiple monitors if available.

## M5 — 2026-12-27
Release build and automated tests passed. The ignored archive `artifacts/VMDeck.zip` contains VMDeck.exe and Setup.txt. Verified the extracted executable against the build. It restored the selected VM, accepted keyboard focus, switched modes and exited cleanly.
With Ubuntu running, the expanded widget averaged 0.052% of host CPU and 55.6 MiB working set over 30 seconds (57.2 MiB peak). It stayed responsive and Ubuntu remained running after Exit.
Deferred manual checks: stopped-state measurement, external state changes, second live VM, visual Task Manager comparison, full keyboard navigation, high DPI and multiple monitors.

## Next task
Review the package and complete the deferred checks when convenient.
## Update format (keep short)
- Milestone and date:
- Changes:
- Build/tests (actual results):
- Manual checks / unresolved issues:
- Next task:
