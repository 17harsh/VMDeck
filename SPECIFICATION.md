# VMDeck — Project specification

Status: agreed v1 scope; implementation not started.

## Purpose
A small Windows floating widget for controlling already-created local VMware virtual machines (VMs), including Ubuntu running without the VMware window. The owner uses a Windows 10 laptop with 8 GB RAM and currently starts Ubuntu with a batch file. VMDeck provides visible status and controls without opening Resource Monitor or the full VMware interface.

## Platform and stack
- Windows 10/11 x64; local VMware Workstation installation with a working `vmrun.exe`.
- C#, .NET Framework 4.8, WPF/XAML, lightweight MVVM (separate screen state from UI and business logic).
- Windows Process APIs for host-side process measurements, VMware logs for verified VM-to-process mapping, local JSON settings.
- No Electron, browser runtime, guest agent, database, network backend or always-running Windows service.

## Functional requirements
| ID | Requirement |
| --- | --- |
| VM-01 | Add an existing VM by selecting its .vmx file, give it a friendly name, select it from a saved list, and remove/rename entries. Removing an entry never deletes or changes the VM. Reject missing/invalid paths and duplicate canonical paths. |
| VM-02 | Start selected VM headlessly; never open the VMware UI intentionally. |
| VM-03 | Request a graceful shutdown only; show confirmation and outcome. Never force power off. |
| VM-04 | Detect running VMs via successful `vmrun list`, including VMs started/stopped outside VMDeck. |
| VM-05 | Show Running, Stopped, Starting, Shutting down or Unknown; present actionable errors separately. |
| VM-06 | Support multiple saved VMs; each VM has independent status and controls. Switching selection never changes VM state. |
| MON-01 | For each running VM, map its .vmx to the correct live vmware-vmx process using validated VMware log evidence; if mapping is ambiguous/unavailable, show unavailable rather than attributing another VM's resources. |
| MON-02 | Show host-side CPU percentage, process RAM and elapsed process runtime (label as uptime estimate, not guest uptime). |
| MON-03 | Display short rolling CPU/RAM graphs for the selected VM in expanded mode. Reset history after VM process restart; gaps for missing data. |
| UI-01 | Small, draggable floating window, compact and expanded modes, readable even at laptop resolution. |
| UI-02 | Optional always-on-top, snap to screen edges, remember position and restore within a visible monitor work area. |
| UI-03 | System tray access with show/hide and complete Exit. Exiting VMDeck leaves all VM power states unchanged. |
| UI-04 | Light and dark themes; settings for theme, always-on-top, widget mode and VMware executable path. |
| CFG-01 | Persist saved VM list and selected VM, preferences and window position locally as JSON. Recover safely from invalid/missing config; never save credentials. |

## Interaction and UX
Compact view: VM selector, plain status, enabled Start or Shutdown control, and CPU/RAM summary (when available). Expanded view adds name/path management, uptime estimate, graphs and preferences. Provide tray menu to show/hide/exit. Use status text as well as color. Disable incompatible actions during transitions; hide invalid metrics rather than showing zero.

## VMware integration contract
- Discover vmrun via configured path and common installation locations; allow browsing to executable. Confirm version/help and actual capabilities on the target system. Use executable directly with correctly escaped arguments (not cmd.exe).
- Proposed commands (confirm on installed version; add Workstation target selector if required):
  - `vmrun list`
  - `vmrun start "<absolute-vmx-path>" nogui`
  - `vmrun stop "<absolute-vmx-path>" soft`
- Capture stdout, stderr and exit code with a bounded timeout, run asynchronously, and dispose child process handles. Do not kill VMware VM processes. A timed-out command is not proof of failure or success; refresh status.
- Parse a successful list response into normalized paths, compare case-insensitively on Windows. A malformed or failed listing produces Unknown, not Stopped. A successful, confirmed absence means Stopped (not present in running list; does not distinguish suspended or powered-off VMs).
- On start/stop, recheck status, prevent overlapping power operations on the same VM, set transition state, then query list until target state is observed or a timeout occurs. Acknowledge that soft shutdown may depend on guest configuration/VMware Tools. Never fall back to hard stop. On failure, display details and refresh state.
- No implicit VM starts/stops; only user-directed operations. Never start/stop/enable VMware services. Report missing dependencies clearly.
- The existing batch scripts are useful local references for supported options but are not required runtime dependencies.

## Measurement contract
Read the current VM log and validate the current process identity (PID, expected image, path association and process start time where available); a bare PID or old log entry is insufficient. Treat PID reuse, multiple candidates, log rotation, permission failure and process exit as unavailable; re-resolve. During milestone 1, verify actual installed-version log format and how its current VM identity/PID can be established on Windows. If mapping cannot be proven, keep host metrics unavailable and report the limitation.

- CPU = change in process TotalProcessorTime / elapsed wall time / logical processor count × 100 (0–100% of host CPU capacity). First sample unavailable; use a monotonic clock and reset baseline on process change.
- RAM = process WorkingSet64 converted to MiB, labeled "Host RAM"; not allocated VM RAM or guest usage.
- Uptime estimate = elapsed time since verified process start.
- Only publish valid readings for the matched running VM. Sample in background, avoid overlapping polls, release process handles, stop polling when exiting. Initial proposed defaults: status every 3 seconds; metrics every 2 seconds; bounded 60-point history. Tune based on actual host load.
- Graphs never interpolate unavailable readings or represent missing values as zero. No history persistence required.

## Persistence and security
Use a per-user directory under LocalAppData, e.g. VMDeck/settings.json. Save atomically (temp file then replace/move). Keep only preferences and paths. Validate schema on read, recover from corrupt settings with a clear message. No admin requirement introduced by VMDeck; if VMware cannot operate under the current user, report the issue. Avoid shell command injection, avoid logging secrets, avoid writing inside VM directories.

## Non-goals / deferred
Guest-level CPU/RAM, disk or network metrics; auto-start at Windows login; desktop embedding; VMware service management; creating or configuring VMs; snapshots; forced shutdown; remote VMs; background Windows service. Do not implement unless scope is explicitly revised.

## Acceptance
- A saved Ubuntu .vmx can be selected, started without the VMware UI, observed running, and shut down gracefully; state reflects actual listings.
- An external start/stop is noticed automatically. Two saved VMs never show each other's metrics.
- Incorrect installation/path, unavailable VMware, timeout, invalid list, stale PID and missing log cause clear errors or unknown/unavailable states without a crash.
- Compact/expanded, themes, snapping, always-on-top, tray, complete exit and settings survive the expected interactions. Complete exit stops VMDeck tasks only, not VMware or any VM.
- App remains responsive and lightweight on the owner's laptop; measure actual idle CPU/RAM during manual verification rather than promising untested resource figures.
- All targeted build/tests pass where supported, with real Windows/VMware checks performed by the owner before release.

## Reference
VMware, *Using vmrun to Control Virtual Machines* (historical command reference): https://www.schroeter-edv.de/userfiles/docs/VMware%20-%20VIX%20111%20-%20vmrun%20command.pdf
Installed `vmrun` help and a real local VM are the authority for compatibility.
