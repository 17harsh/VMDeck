# VMDeck — Implementation plan

Follow AGENTS.md. Complete and hand off one milestone at a time; user reviews and commits. No automated real VM operations. The file layout below is a proposed starting point, not a requirement to over-engineer.

## Suggested repository layout
```
VMDeck.sln
src/VMDeck/
  Models/           # VM entries, status, settings, metric samples
  Services/         # vmrun execution, VM status, PID mapping, metrics, settings
  ViewModels/       # screen state and user commands
  Views/            # WPF windows and shared styles
  App.xaml
tests/VMDeck.Tests/ # unit tests / sanitized fixtures
AGENTS.md
SPECIFICATION.md
IMPLEMENTATION_PLAN.md
PROGRESS.md
.gitignore
```
One WPF app and one small test project. Use .NET Framework-compatible tooling and dependencies. Confirm targeting pack/MSBuild availability on the real Windows development machine. Add a standard Visual Studio/.NET gitignore; settings, logs and test artifacts must not track private paths.

## M0 — Skeleton
- Scaffold .NET Framework 4.8 WPF app, solution and test project; minimal app launches.
- Set up straightforward build/test instructions (document actual commands in PROGRESS.md initially).
- Keep initial UI minimal. Build/test; user verifies launch.

## M1 — VMware command proof
- Find/configure vmrun, safe subprocess runner, bounded async command execution, parse running paths.
- Verify installed command syntax, representative successful/failed list output and sanitized current VMware log samples. Establish PID mapping feasibility; do not assume log format.
- Unit tests: command argument quoting, paths, empty/failed/malformed output, duplicate paths, timeouts.
- Manual user check: read-only list while Ubuntu is running and stopped. With user permission and data saved, test headless start and soft shutdown individually; confirm results through list. No service changes.

## M2 — Saved list and power controls
- Implement JSON settings, add/rename/remove/select existing .vmx, status polling and transition state.
- Add Start and Shutdown controls with async commands, shutdown confirmation, timeout/error handling, status reconciliation, selection and duplicate-operation guards.
- Tests: persistence/recovery, state transitions, concurrent actions, external changes with fake runner.
- Manual: add two existing VMs if available; external start/stop detection; shutdown safely. If only one VM is available, mark second-VM manual test pending.

## M3 — Resource monitoring
- Implement verified VM-log-to-process mapping, process identity checks, CPU/RAM/uptime sampling and capped history; no guessed mapping.
- Tests: log fixtures, stale/reused PID, ambiguity, process exit/restart, CPU delta normalization, missing samples, bounded history, separation per VM.
- Manual: compare measurements to Windows Resource Monitor/Task Manager for the correct process. Validate with more than one VM if available.

## M4 — Widget UX
- Compact/expanded views, graphs, drag/snapping, theme switch, optional always-on-top, window restore position, tray show/hide and Exit.
- Persist preferences. Stop polling and dispose tray resources when exiting; never shut down VM.
- Manual: laptop resolution/high DPI, multiple monitors if available, keyboard controls, theme readability, tray exit while VM remains running, resize/position behavior.

## M5 — Verification and packaging
- Build release configuration; run tests; complete manual acceptance checklist in SPECIFICATION.md.
- Fix confirmed defects without broad refactors. Check idle CPU/RAM and responsiveness with both stopped and running VMs.
- Provide simple launch/setup instructions and a release artifact using the verified Windows toolchain; no installer requirement unless requested.
- Report untested behavior explicitly. Stop for user review and release/commit decision.

## M6 — Dashboard and optional Linux guest monitoring

### Widget refinement
- Improve keyboard focus and dialog readability in both themes. Use rounded corners, labeled icon controls, a title-bar pin and gear, and a location reveal beside the selector.
- Verify the view switch, compact uptime, tighter spacing, graph grid and headroom. Check the selector and dialog focus without issuing real power commands.

### Dashboard update
- Follow UX_SPECIFICATION.md for the shared header, host summary, per-VM tiles, compact selector and tray-only exit.
- Verify Windows host readings, VMX metadata, per-tile controls, global path visibility, settings restoration and tray lifecycle with temporary entries and read-only live checks.

- Refine CPU plots and RAM bars, add compact VM readings, VMX OS labels and a read-only Workstation footer. Verify keyboard-to-mouse focus changes, corner overshoot, draggable rename and direct removal.

### Linux guest monitoring
- Add per-VM SSH profile selection and read-only guest CPU and RAM. Keep the Windows host and VMware process measurements separate.
- Test Linux counters, counter resets, SSH failure, per-VM settings, both layouts and shutdown cleanup. Compare live readings with Ubuntu once key authentication works.

### M6 review
- Compare live guest CPU and RAM with Ubuntu after successful SSH setup. Check that guest connection failures leave VM status intact.
- Record owner review, refresh the project overview and standalone UX specification with sample captures, and wait for the M6 commit before the next release pass.

## Repeat M5 after the M6 commit
- Rerun the Release build, tests and acceptance checks against the M6 code. Record remaining manual checks and resource measurements.
- Create README.md for GitHub with requirements, setup, usage, optional SSH monitoring, privacy notes and build instructions.
- Run tools/Package-VMDeck.ps1 to build, test and verify the app and setup guide before replacing dist/VMDeck.zip. Include the distributable ZIP in the release commit for owner review.

## v1.1.x maintenance
The release scope is complete. Limit changes to maintenance fixes and owner-approved UX corrections. Verify each change, update the EXE and product patch versions together, rerun the Release tests and packaging task, then synchronize the README, setup guide, specification, UX reference and verification notes. Share the changed ZIP for owner review; the owner stages and commits manually.

## Testing principle
Unit tests use test doubles and sanitized log/list fixtures, never a live VM. Manual integration tests run on the owner's Windows system. For each milestone, provide exact steps, expected outcome, build/test result and any blockers, then wait for user review.
