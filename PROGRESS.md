# VMDeck — Progress

Current status: VMDeck v1.1.1 (EXE 1.1.1.0) is prepared for owner review and manual commit.

## Milestones
- [x] M0 — Skeleton
- [x] M1 — VMware command proof
- [x] M2 — Saved list and power controls
- [x] M3 — Resource monitoring
- [x] M4 — Widget UX
- [x] M5 — Verification and packaging (initial release)
- [x] M6 — Dashboard and optional Linux guest monitoring
- [x] Repeat M5 — v1.1 release verification, packaging and GitHub README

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
Run `.\src\VMDeck\bin\Debug\VMDeck.exe`. Expect the dashboard or the saved compact view. Use Exit in the system tray to close VMDeck.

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

## M6 — Dashboard and optional Linux guest monitoring

### Widget refinement — 2026-12-27
Added high-contrast focus, themed VM dialogs and selector, rounded corners, icon controls, a settings gear, a title-bar pin and a VM path reveal. Moved the view toggle beside power controls. Shortened uptime, reduced bottom spacing and added graph grids and headroom.
Debug build and automated tests passed. Checked both theme previews, focus traversal, selector, location reveal, pin, compact mode and shutdown dialog focus. No power commands were issued.

### Dashboard redesign — 2026-12-27
Implemented UX_SPECIFICATION.md with a shared header, host resources, per-VM tiles, compact selector, global location toggle and tray-only Exit. Added read-only VMX allocation and vCPU details when available. Kept the existing two-second metrics and three-second status intervals.
Debug build and automated tests passed. Checked both layouts, host readings, selection, theme, pin, path visibility, rename, removal and settings restoration with one running VM and a temporary stopped entry. Tray Exit left the running VM untouched. No real power commands were issued.

Both themes use the same keyboard focus thickness, reduced by 25%. Verified stable button and dialog layouts in the Debug build. Automated tests passed.

Keyboard focus now uses a fixed overlay. Release tests confirmed button and dialog positions stay stable in both themes.

Embedded the blue cube icon in VMDeck.exe and used it for the Windows tray. Verified the 16-pixel preview, tray exit and Debug tests.

Added the Workstation footer with read-only Authorization service status, configured OS labels, wider filled CPU graphs, host-scaled RAM bars and compact VM metrics. Added a location icon, draggable rename title and direct removal. Keyboard outlines clear on mouse input. Fast corner moves snap during dragging.
Debug build and tests passed. Verified both layouts, service status, keyboard/mouse focus, simulated corner overshoot, rename and removal. The Open VMware action and physical drag gestures remain for manual review.

Reduced the expanded width to 80% (666 at standard scaling). Verified both layouts and reran the Debug tests.

Increased CPU chart height by 15%, thinned its line by 30%, removed the baseline stroke and widened the gap to RAM bars. Fixed the location icon and path alignment. Added a green running indicator for the Authorization service. Debug tests and visual checks passed.

Shortened the host RAM bar by 5% on the right. Verified the extra 10-pixel gap in the Release build. Automated tests passed.

Set host and VM CPU charts to 40 pixels at standard scaling and renamed the tile label to VM RAM. Debug tests passed. Verified all three charts in a two-entry window rendered at 40 pixels.

Added a subtle red tint to enabled Shutdown buttons. Verified both layouts and themes. Debug tests passed.

VM RAM now compares Windows process working set with configured VMX RAM. Guest usage remains outside scope. Compact power icons use green and red tints. Shutdown defaults to blue Cancel with faint red Shutdown. Release build and tests passed. Verified both themes and a simulated 1.0 / 2.0 GB (50%) reading. Enter canceled the test dialog. No VM power commands were issued.

Added 6 pixels below compact status messages. Verified the original height returns when the message clears. Debug tests passed.

Shutdown opens with Cancel highlighted. Verified immediate Enter cancels, Enter on highlighted Shutdown confirms, Esc cancels both dialog types and Esc hides the widget. Debug build and tests passed. No VM power commands were issued.

Removed the shutdown success message. The yellow transition indicator gives way to Stopped. Debug tests verified that timeout details remain visible.

### Linux guest monitoring — 2026-12-27
Added opt-in SSH guest CPU and RAM in both modes. Use the three-dot menu on a VM tile to open SSH monitoring. Test the Windows SSH alias and save after verification. Turn off disables monitoring. The connection requires an existing trusted host and key authentication. No credentials are stored.
Debug build and automated tests passed. Verified simulated guest readings, both layouts, disabling monitoring and unavailable guest readings while the VM remained Running. The Ubuntu profile rejected key authentication. No permanent VM association or SSH configuration changes were made.

Only running VMs show metrics and their divider. Shutdown highlights neutral Cancel. Rename highlights blue OK and selects the name for editing. Verified all five status layouts and both dialog defaults. Debug tests passed.

Renamed the expanded process CPU label to VM CPU. Compact mode now shows host and optional guest readings only. Debug tests passed and both layouts were verified with simulated guest readings.

Starting and Shutting down now use yellow status dots in both themes. Verified compact and expanded indicators with simulated states. Release build and automated tests passed.

Increased expanded width by 10% to 732 pixels at standard scaling. Compact width remains 392 pixels. Verified mode switching and Release tests.

Added a pencil beside the VM name and a three-dot menu for SSH and removal. Removal defaults to Cancel. Dialog outlines clear on input. The SSH wizard checks access before saving and offers public-key installation after rejected authentication.
Debug build and tests passed. Verified menu targeting, removal cancellation and confirmation with a temporary entry, rename emphasis and wizard Retry/Back while Ubuntu was stopped. No key was installed by the wizard.

Made the pencil borderless and the three-dot menu text-only. Delete VM confirms that only the saved entry is removed. Debug build and tests passed.

Removed the default WPF icon gutter from the options menu. Verified the rendered text-only menu and Release tests.

The SSH wizard now checks VM status before testing the connection. Verified the stopped-VM message and Release tests.

Removed the start success message to match shutdown. Release tests verified Running with no success message.

Errors and timeouts now use red text. Verified both dashboard modes and themes with a simulated timeout. Release tests passed.

Disabled preferred 32-bit execution so Windows x64 can find its OpenSSH client. Debug tests passed. Confirmed the client reached Ubuntu and the profile rejected the current public key. Guest readings still need successful key setup.

### M6 completion
Owner confirmed M6 worked in manual testing. Updated the project overview PDF and standalone UX specification with eight WPF captures using sample data. Verified the four rendered PDF pages and image references.

## Repeat M5 — 2026-12-27
Built Release from M6 commit 7685fb0. Automated tests passed. Added README.md and verified its links. Refreshed the ignored artifacts/VMDeck.zip with VMDeck.exe and Setup.txt. The original archive is preserved as artifacts/VMDeck-initial.zip.
Verified the extracted executable matches the build. With Ubuntu stopped, the widget restored selection and mode, showed the correct power controls, hid to the tray, reopened and stopped polling on tray Exit.
Stopped-state idle measurement over 30 seconds: 0.019% host CPU and 72.9 MiB mean working set (73.9 MiB peak). The window stayed responsive. The earlier running-state measurement applies to the original M5 release.

Added dist/VMDeck.zip for Git, tools/Package-VMDeck.ps1, tools/Setup.txt and a VS Code packaging task. Verified creation and replacement after Release tests. The ZIP contains only VMDeck.exe and Setup.txt.

## v1.1 release handoff
Set the executable file version to 1.1.0.0 and product version to 1.1. Release build, tests, ZIP verification and README link checks passed. Verified the extracted v1.1 dashboard, mode switching, saved selection, tray and polling shutdown. Commit dist/VMDeck.zip with the source and documentation.

The owner completed M6 manual testing. The repeat M5 pass used a stopped VM. A new running-state measurement and independent guest comparison were not performed. Earlier deferred checks remain recorded above.

## Maintenance
The v1.1.x line is in maintenance. Verify fixes and owner-approved UX corrections, rerun packaging and synchronize release documentation before owner review.

### v1.1.1 release handoff — 2026-12-28
- Product version 1.1.1; assembly/EXE file version 1.1.1.0. Help reads both from assembly metadata.
- Further launches signal the existing instance for the same Windows user/session and restore the hidden/minimized widget. Three isolated duplicate launches exited successfully and signaled activation.
- Guest errors now show a short amber warning, automatic-retry guidance and a right-aligned Retry action in both modes. Retry reconnects immediately and ignores late results from canceled sessions. Existing 15-second automatic retry remains. Compact Guest RAM now matches Guest CPU's semibold text.
- Help and Settings use the same borderless rounded frame, draggable heading, bottom Close button and Esc behavior. Settings no longer expands the widget. The title's info icon has pencil-style hover emphasis and opens structured offline help. Custom control/panel corner radii were reduced by 50%; logos retain their design.
- Synchronized README, specification, implementation plan, UX reference and Setup.txt. Refreshed dashboard, compact, guest retry, Help and Settings captures with sample data. Updated the PDF to v1.1.1; only the older SSH/shutdown reference captures remain labeled historical.
- Release build, all automated tests, documentation local-link checks and ZIP verification passed. Tests cover session cancellation/recovery, stopped-VM cleanup, hidden/minimized restoration, structured Help, custom panel frames, settings theme updates, Close and reopening. Rendered and inspected Help/Settings and confirmed displayed versions. Refreshed dist/VMDeck.zip with only VMDeck.exe and Setup.txt; confirmed the archived EXE hash and setup version match the release.
- Remaining manual checks: pinned-taskbar foreground activation and SSH recovery during a real VM boot. Earlier deferred integration, DPI and multi-monitor checks remain. No real VM power operations were run during this maintenance pass.
- Ready for owner review and manual staging/commit; no Git staging, commit or push performed.

### Human-readable PDF refresh — 2026-12-28
- Replaced the overview with a four-page v1.1.1 guide using plain language, short sections and current sample screenshots: getting started, controls/readings, optional guest SSH/troubleshooting, and help/updates/privacy.
- Added editable HTML source and tools/Export-Overview.ps1. Export checks the HTML version against the Release EXE. README and UX references now link to the current PDF and captures.
- Exported the PDF, confirmed four pages with the Windows PDF reader and rendered every page for visual inspection. No clipping or blank pages observed. No app code or ZIP contents changed during this documentation update.

### Notice lifetime and recovery — 2026-12-28
- Temporary footer notices now expire after eight seconds (one-second checks); new actions clear old action validation. Save/VMware recovery clears only its own notice. Repeated identical background failures do not revive expired banners; connection status still shows active failures.
- VM command messages clear on the next healthy refresh after expiry or when the requested state is confirmed. Successful status checks replace old query errors. Removed the redundant already-in-state notice. Name-validation errors clear when corrected; guest warnings continue to clear on readings, disable or VM stop.
- Added regression tests for expiry boundaries, hidden notice layout, unrelated/newer notices, repeated polling, recovery/new failures, name correction, delayed state success and command-error reconciliation. Release build, tests and ZIP verification passed. Updated Help, README, setup/spec/UX notes and the PDF; confirmed four PDF pages and inspected the changed page. No real VM power operations were run. Version remains 1.1.1 for the pending owner commit.

## Update format (keep short)
- Milestone and date:
- Changes:
- Build/tests (actual results):
- Manual checks / unresolved issues:
- Next task:
