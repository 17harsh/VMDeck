# VMDeck — Project specification

Status: VMDeck v1.1.1 is the current maintenance release (EXE 1.1.1.0). See PROGRESS.md for verification results and deferred checks.

## Purpose
A small Windows floating widget for controlling already-created local VMware virtual machines (VMs), including Ubuntu running without the VMware window. The owner uses a Windows 10 laptop with 8 GB RAM and currently starts Ubuntu with a batch file. VMDeck provides visible status and controls without opening Resource Monitor or the full VMware interface.

## Platform and stack
- Windows 10/11 x64; local VMware Workstation installation with a working `vmrun.exe`.
- C#, .NET Framework 4.8, WPF/XAML, lightweight MVVM (separate screen state from UI and business logic).
- Windows Process APIs for host-side process measurements, VMware logs for verified VM-to-process mapping, local JSON settings.
- Optional Linux guest monitoring uses the existing Windows OpenSSH client and an explicitly configured SSH host alias per VM. No Electron, browser runtime, guest agent, database, network backend or always-running Windows service.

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
| MON-03 | Show rolling host and VM CPU graphs and RAM bars in expanded mode. Reset VM history on process restart and preserve gaps. |
| MON-04 | Optional Linux guest CPU and RAM via key-authenticated SSH. Keep guest readings separate from host and VMware process readings. |
| UI-01 | Small, draggable floating window, compact and expanded modes, readable even at laptop resolution. |
| UI-02 | Optional always-on-top, snap to screen edges, remember position and restore within a visible monitor work area. |
| UI-03 | Minimize hides the widget. The tray menu provides Open VMDeck and Exit. Exiting VMDeck leaves all VM power states unchanged. |
| UI-04 | Light and dark themes. The settings gear opens a separate owned panel for theme selection and VMware control tool discovery or browsing. |
| UI-05 | One instance per Windows user/session. Further launches restore and activate the existing widget, including when hidden or minimized. |
| UI-06 | An information icon beside the title opens structured offline help with version/build information. Help and Settings share the custom dialog frame, draggable heading and bottom Close button, with no native window controls; Esc closes either panel. |
| UI-07 | Temporary notices expire after about eight seconds and clear when their workflow is restarted or resolved. Command errors clear on the next refresh after expiry or when the requested VM state is confirmed. Active status/SSH errors clear on recovery. An unrelated successful background check must not clear a newer action notice. |
| CFG-01 | Persist saved VM list and selected VM, preferences and window position locally as JSON. Recover safely from invalid/missing config; never save credentials. |

## Interaction and UX
Follow [UX_SPECIFICATION.md](UX_SPECIFICATION.md) for the widget. Both modes share the logo, title, pin, settings gear, mode toggle and minimize control. Icon controls have tooltips and accessible names. Show strong keyboard focus in both themes and VM dialogs.

Compact view shows the selected VM, status, power icons, host CPU and RAM, and guest CPU and RAM when enabled. VMware process readings appear only in expanded mode. Expanded view shows host metrics and a scrollable tile per VM with independent power controls, rename, confirmed removal, process metrics, uptime and available VMX configuration. The footer shows the VMware Authorization service status and opens Workstation on request. Persist the global Show Locations preference, initially off. Hide VM metrics and their divider unless the VM is running. Indicate unavailable readings for running VMs.

## VMware integration contract
- Discover vmrun via configured path and common installation locations; allow browsing to executable. Confirm version/help and actual capabilities on the target system. Use executable directly with correctly escaped arguments (not cmd.exe).
- Proposed commands (confirm on installed version; add Workstation target selector if required):
  - `vmrun list`
  - `vmrun start "<absolute-vmx-path>" nogui`
  - `vmrun stop "<absolute-vmx-path>" soft`
- Capture stdout, stderr and exit code with a bounded timeout, run asynchronously, and dispose child process handles. Do not kill VMware VM processes. A timed-out command is not proof of failure or success; refresh status.
- Parse a successful list response into normalized paths, compare case-insensitively on Windows. A malformed or failed listing produces Unknown, not Stopped. A successful, confirmed absence means Stopped (not present in running list; does not distinguish suspended or powered-off VMs).
- On start/stop, recheck status, prevent overlapping power operations on the same VM, set transition state, then query list until target state is observed or a timeout occurs. Default the shutdown confirmation to Cancel. Acknowledge that soft shutdown may depend on guest configuration/VMware Tools. Never fall back to hard stop. On failure, display details and refresh state.
- No implicit VM starts/stops; only user-directed operations. Never start/stop/enable VMware services. Report missing dependencies clearly.
- The existing batch scripts are useful local references for supported options but are not required runtime dependencies.

## Measurement contract
Read the current VM log and validate the current process identity (PID, expected image, path association and process start time where available); a bare PID or old log entry is insufficient. Treat PID reuse, multiple candidates, log rotation, permission failure and process exit as unavailable; re-resolve. During milestone 1, verify actual installed-version log format and how its current VM identity/PID can be established on Windows. If mapping cannot be proven, keep host metrics unavailable and report the limitation.

- CPU = change in process TotalProcessorTime / elapsed wall time / logical processor count × 100 (0–100% of host CPU capacity). First sample unavailable; use a monotonic clock and reset baseline on process change.
- VM process RAM = WorkingSet64. Display the working set relative to the VMX allocation, with the allocation also shown in the tile. If the allocation is unknown, show the measured amount alone. This comparison cannot measure guest OS usage.
- Host CPU uses Windows system time deltas. Host RAM shows used and total physical memory and percentage. Keep host and VM histories separate and skip rendering hidden charts.
- Uptime estimate = elapsed time since verified process start.
- Only publish valid readings for the matched running VM. Sample in background, avoid overlapping polls, release process handles, stop polling when exiting. Initial proposed defaults: status every 3 seconds; metrics every 2 seconds; bounded 60-point history. Tune based on actual host load.
- Graphs never interpolate unavailable readings or represent missing values as zero. No history persistence required.

### Linux guest monitoring
Use a single read-only SSH session for each configured running VM. The optional setup wizard checks access before saving and offers public-key installation only on an explicit user action. Require an existing verified host key and noninteractive public-key authentication. Save only the SSH alias, never passwords or private keys. Stop polling on shutdown, removal, disable or application exit. If a session fails, show guest readings as unavailable with an amber warning and retry after 15 seconds. An inline Retry action reconnects immediately in either layout; ignore late results from canceled sessions. VM status still comes from vmrun.
- CPU uses consecutive aggregate /proc/stat readings. Count idle and I/O wait as idle and avoid double-counting guest counters. The first sample and counter resets have no CPU reading.
- RAM uses MemTotal minus MemAvailable from /proc/meminfo, compared with the guest's reported total. Keep the existing Windows process comparison separate.

## Persistence and security
Use a per-user directory under LocalAppData, e.g. VMDeck/settings.json. Save atomically (temp file then replace/move). Keep only preferences and paths. Validate schema on read, recover from corrupt settings with a clear message. No admin requirement introduced by VMDeck; if VMware cannot operate under the current user, report the issue. Avoid shell command injection, avoid logging secrets, avoid writing inside VM directories.

## Non-goals / deferred
Guest disk or network metrics; auto-start at Windows login; desktop embedding; VMware service management; creating or configuring VMs; snapshots; forced shutdown; remote VMs; background Windows service. Do not implement unless scope is explicitly revised.

## Acceptance
- A saved Ubuntu .vmx can be selected, started without the VMware UI, observed running, and shut down gracefully; state reflects actual listings.
- An external start/stop is noticed automatically. Two saved VMs never show each other's metrics.
- Incorrect installation/path, unavailable VMware, timeout, invalid list, stale PID and missing log cause clear errors or unknown/unavailable states without a crash.
- Compact/expanded, themes, snapping, always-on-top, tray, complete exit and settings survive the expected interactions. Complete exit stops VMDeck tasks only, not VMware or any VM.
- App remains responsive and lightweight on the owner's laptop; measure actual idle CPU/RAM during manual verification rather than promising untested resource figures.
- With a verified SSH profile, compare guest CPU and RAM against Ubuntu. A failed guest connection leaves VM status and Windows readings independent.
- All targeted build/tests pass where supported, with real Windows/VMware checks performed by the owner before release.

## Reference
VMware, *Using vmrun to Control Virtual Machines* (historical command reference): https://www.schroeter-edv.de/userfiles/docs/VMware%20-%20VIX%20111%20-%20vmrun%20command.pdf
Installed `vmrun` help and a real local VM are the authority for compatibility.
