# VMDeck UX specification — v1.1.1

This is the current design and interaction reference for the Windows 10/11 WPF widget. Dashboard, retry, Settings and Help captures reflect v1.1.1 and use fictional entries and sample readings. Only the SSH and shutdown captures remain historical v1.1 references; their older corner radii do not override this text. Actual values, VM names, paths and configuration come from the local machine. The overview PDF is a plain-language guide to v1.1.1.

## Reference views

| View | Light | Dark |
| --- | --- | --- |
| Expanded, one running and one stopped VM | [Light](docs/ux/expanded-light.png) | [Dark](docs/ux/expanded-dark.png) |
| Compact, guest monitoring enabled | [Light](docs/ux/compact-light.png) | [Dark](docs/ux/compact-dark.png) |

[Stopped VM](docs/ux/compact-stopped.png) · [Guest retry](docs/ux/guest-retry.png) · [Settings](docs/ux/settings.png) · [Help](docs/ux/help.png) · [SSH wizard (v1.1)](docs/ux/ssh-setup.png) · [Shutdown (v1.1)](docs/ux/shutdown.png)

![Expanded dashboard with host, VM and guest readings](docs/ux/expanded-dark.png)

![Compact dashboard with host and guest readings](docs/ux/compact-dark.png)

## 1. Window and layout

Use C# and WPF on .NET Framework 4.8. Use a transparent, borderless, non-resizable window with a single rounded outer border. The main widget has no native chrome, shadow, animation or close button; Help and Settings each have only a bottom Close button. Use layout rounding. Dimensions below are device-independent pixels at 96 DPI. Historical SSH/shutdown screenshots are at 2×; current captures are at 1×. Scale the interface with Windows DPI.

| Element | Dimensions and behavior |
| --- | --- |
| Expanded | Width 732.16, rounded to 732. Height follows visible content. The illustrated two-tile state is 543 high. |
| Compact | Width 392. Height 135 with just the host row, 159 with the guest row. |
| Outer border | Radius 8, thickness 1.5, Surface fill, Edge stroke. Padding left/top/right/bottom 15/10/15/6. |
| Header | Full width, 30 high, 10 below. Drag from the title, logo or blank area. Buttons consume their own clicks. |
| Tiles | Panel fill, Edge stroke 1, radius 5.5, padding 14 horizontal and 10 vertical, 10 below. Stack without horizontal scrolling. |
| List | Vertical scrolling as needed. Maximum height is the larger of 110 and the working-area height minus 290. Keep header, host, toolbar and footer outside the list. |
| Modal dialogs | Center on owner, size to content, rounded corners 7, border 1, padding 18. Width 340 for VM dialogs and 410 for SSH. Drag by title. |
| Help and Settings | Same custom frame as the dialogs: radius 7, border 1, padding 18, draggable heading and a bottom-right Close button. No native window controls. Help is 560 × 600 with scrolling; Settings is 500 wide and sizes to content. Constrain to the work area. |

Start expanded, light, unpinned and with hidden locations on first use. Center a new window. Restore saved mode and position, clamping the entire window to the nearest monitor work area after restoring, resizing or showing it. During dragging, snap each axis independently within 20 screen pixels when moving toward an edge. Catch overshoot, release immediately on movement away, and do not apply a second snap on mouse release. Save the final position.

## 2. Visual system

Use Segoe UI, 13 regular by default. The title is 20 semibold, section headings and VM names 17 semibold, dialog headings 18 semibold. Use 13 semibold for metric labels and values, regular for secondary details. Use Segoe MDL2 Assets for icons. Where unavailable, use an equivalent vector at the same size. Text wraps for errors and dialog instructions. Truncate long names and paths with an ellipsis and expose the full value on hover.

| Token | Light | Dark | Usage |
| --- | --- | --- | --- |
| Surface | #F7FAFF | #0C1526 | Outer widget, status pills |
| Panel | #FFFFFF | #142034 | Tiles, controls |
| Ink | #172334 | #E9F1FB | Primary text |
| Edge | #C5D3E6 | #364761 | Borders and dividers |
| Muted | #526579 | #B5C4D7 | Secondary text, inactive dot |
| Accent | #00794B | #43E491 | Running dot, CPU stroke |
| Transition | #E5A900 | #FFCC58 | Starting and Shutting down dots |
| Memory | #006CBF | #29B9FF | RAM fill |
| Track | #D9E4F1 | #38485D | RAM background |
| Logo | #0066BB | #269CFF | Logo, VM icon, links |
| Primary | #075BC3 | #0966D8 | Start, Save and OK |
| PlayTint / PlayEdge | #E8F8EE / #B3DFC3 | #15352E / #2C6954 | Compact Start |
| Stop | #BA283B | #FF808B | Errors, timeout text, compact stop icon |
| ShutdownTint / ShutdownEdge | #FFF2F2 / #EAB6B9 | #352333 / #77404D | Enabled Shutdown |
| Focus / FocusFill | #075BC3 / #D7E8FF | #FFCC58 / #39465C | Focus ring, selected controls |

### Controls and focus

- Standard buttons have radius 2, border 1, padding 10 horizontal and 5 vertical, 6 between buttons. Center content. Icon buttons are 32 × 30 with a 16 glyph, zero padding and a tooltip after 250 ms. Supply accessible names even for disabled controls.
- Hover changes the outline to Accent. Pressed content uses 70% opacity. Disabled controls use 50% opacity. Enabled primary buttons have a solid Primary background and white text. Disabled Start uses muted text on Surface. Enabled Shutdown uses the tinted background and edge with Ink text.
- Draw the keyboard outline as a 2.25 overlay in both themes, without affecting layout. Use the Focus token, not a dotted outline. For dropdown rows use a 1.5 outline and FocusFill. Show main-window emphasis during Tab or arrow navigation. Clear it on mouse input or deactivation. Opening a dialog highlights its default action. Any keypress or mouse interaction clears that initial outline without blocking typing or activation.
- A three-dot popup has Panel fill, Edge border 1, radius 3, padding 3. Render plain text rows with 12 horizontal and 8 vertical padding. Highlight the current row with FocusFill. No icons, white icon gutter or extra columns.

## 3. Shared header

Align a blue outlined cube and VMDeck on the left. Draw the cube with path `M14,1 L27,8 V22 L14,29 1,22 V8 Z M1,8 L14,15 27,8 M14,15 V29`, round joins, 2.6 Logo stroke, no fill and a 10 gap before the title.

Immediately after the VMDeck title, place a 23 × 23 information icon (E946, 13 glyph) with a 6 gap. Like the pencil, use a transparent background and border, normal Ink and the shared Accent hover outline. It opens offline help. Its accessible name is VMDeck help.

Right aligned, in order, with 6 gaps:

| Control | Glyph | Behavior |
| --- | --- | --- |
| Pin | E718 / E77A | Toggle always-on-top. Active uses Logo ink and FocusFill. Tooltip Always on top or Turn off always on top. |
| Gear | E713 | Open a separate owned settings panel, using FocusFill while open. Further clicks activate the same panel. |
| Mode | E73F / E740 | Compact view when expanded, Expand view when compact. Preserve selection and preferences. |
| Minimize | E921 | Minimize to tray. Hide the window and continue monitoring. |

## 4. Expanded dashboard

Order from top to bottom: shared header, host tile, toolbar, scrollable VM tiles, Workstation footer and optional error notice. Settings never consumes widget layout space.

**Host tile.** Use four columns, 86 / 1* / 1.2* / 100. Left is a 24 monitor glyph E7F4 with 10 gap and Host at 17 semibold. CPU column margins 6 left and 16 right. RAM margins 16 left and 6 right. Put each 13 semibold reading above a 40-high plot with 4 separation. The RAM bar is vertically centered and spans 95% of its column content, leaving 5% to the right. The last column has 12 left margin, VMware in semibold and a muted mode and connection line, e.g. Auto · Ready. This indicates command availability.

**Toolbar.** Margin 3/4/0/10. Left heading Virtual Machines (n), where n is the saved count. Right: Show Locations, then + Add VM. Show an 18 × 16 eye with an 8 gap and a diagonal slash for Hide Locations. This toggle controls all paths. Add VM browses for an existing .vmx file and opens a naming dialog. Reject duplicates and missing files. An empty list still shows the toolbar and host readings.

**VM tile.** The first row has a 24 Logo-colored monitor glyph and an 8 gap, then a name stack. Use the same generic monitor for unknown OS icons. First line is the 17 semibold name and a borderless 23 × 23 pencil (E70F, 13 glyph) 6 after it. The pencil retains the hover outline and opens Rename VM. Below, use muted 13 for the configured OS label and then Allocated 2,048 MiB · 2 vCPU, omitting unavailable fields. OS comes from guestOS, never from the friendly name. The name area yields space to the status and actions.

Right of the name stack, place the status pill and controls. The pill uses Surface, radius 7, padding 8/5, margins 6 left and 8 right, a 10 diameter dot and a 7 gap before the text. Right-aligned buttons in order: ▶ Start, ■ Shutdown, three-dot icon E712 (VM options). The menu contains **SSH monitoring** and **Delete VM**. No separate SSH or delete button on the tile.

If locations are visible, put the full VMX path in a muted line with 32 left margin and 6 above, aligned to the name. Display an ellipsis and a full-path tooltip. Put any action error below the identity area in Stop red.

**Power states.**

| State | Dot | Start | Shutdown | Management | VM metrics |
| --- | --- | --- | --- | --- | --- |
| Running | Accent | Disabled | Enabled | Enabled | Visible |
| Stopped | Muted | Enabled | Disabled | Enabled | Hidden |
| Starting / Shutting down | Transition | Disabled | Disabled | Disabled | Hidden |
| Unknown | Muted | Disabled | Disabled | Enabled | Hidden |

Start is headless. Shutdown always asks for confirmation and requests a graceful stop. Prevent overlapping requests for the same VM. A confirmed start or stop only changes status. Do not show success messages. A failed list gives Unknown. A successful list without the VM gives Stopped, which can also mean suspended.

**Metrics.** Only while Running, show a top divider 1 thick with 10 above and 8 below. Split the row into 0.9* and 1.1* columns with a 26 right margin on CPU and a 10 left margin on RAM. Align labels, values and plots vertically. CPU uses a 12 gap on either side of its value, RAM uses 8. Use VM CPU and VM RAM for Windows process metrics. If SSH is enabled, add the same layout 5 below with Guest CPU and Guest RAM, plus the guest connection warning described below when unavailable. Under the rows show muted Uptime estimate · HH:mm:ss, prefixed by Nd for elapsed days. This is the age of the verified process. Hide the entire section including the divider for non-running states.

**Footer.** Use a top Edge rule 1 and padding 4/10/0/4. At left show a 25 × 24 mark formed by two overlapping rounded squares in #F7AD18 and #66C950 with 3 strokes. Follow with VMware Workstation in semibold, a muted separator, Authorization service: and the current status with a dot. Running is green. The service is read-only and independent of VM state. Right-align Open VMware in Logo color with E8A7. Only this explicit action launches the VMware UI.

## 5. Compact dashboard

![Compact mode with a stopped VM](docs/ux/compact-stopped.png)

After the shared header use a row with top margin 2 and bottom 10. Reserve 70 on the right for two icon buttons with a 6 gap and leave 8 between them and the selector. Start uses E768 in Accent on PlayTint with PlayEdge. Shutdown uses E71A in Stop on ShutdownTint with ShutdownEdge. Apply the same status guards as expanded.

The selector fills the remaining space. Height 32, radius 2.5, Panel fill, Edge stroke. Show the status dot, semibold name, status and a down chevron. Use 9 left and 30 right interior margins. Dropdown width at least the selector width, with scrolling. Show No VMs and disable both buttons when empty. Keep the mode toggle available to add a VM in expanded mode.

Below the selector, show any error in red with 6 bottom margin. Use a 1-pixel divider and padding 3/9/3/5 for the footer. Left-align Host CPU and right-align Host RAM, both semibold. If the selected VM is running with SSH enabled, add Guest CPU on the left and Guest RAM on the right, both semibold, 7 below. Keep host readings visible in all states. No VMware process row, graphs, paths, uptime, management actions or Workstation footer.

## 6. Settings and dialogs

[Settings reference](docs/ux/settings.png)

The settings gear opens a separate modeless owned panel in either mode, without changing widget height. Use the shared custom frame, a draggable heading and only a bottom Close button; Esc also closes it. Opening it again activates the same panel. Theme changes apply immediately to both windows and persist. First line: Theme, Light and Dark radio choices. Then VMware control tool, a short explanation of vmrun.exe, status on the left and Auto-detect and Browse on the right. Below, show the detected or selected executable path with a tooltip. Only vmrun.exe controls VMs. Show a red error for missing or unavailable tools.

[Shutdown reference](docs/ux/shutdown.png) · [SSH setup reference](docs/ux/ssh-setup.png)

The information icon opens modal offline Help in the same custom frame. Show the product version and file build from assembly metadata near the top (v1.1.1, build 1.1.1.0 for this release). Use readable cards for Quick start, Everyday controls, Understand the readings, Set up guest readings and troubleshooting, with bold task labels, wrapping text and clear spacing. Keep the heading and bottom Close button outside the scrolling guide. Esc closes Help.

Use title, wrapping prompt, optional input and right-aligned actions. Leave 10 around the prompt and 12 below a name input. Cancel is always available. Esc cancels the active dialog. Enter applies the default choice when opened. Activation must never require a real VM operation for a UI test.

- **Add VM** uses the file name as the suggested name and blue Save. **Rename VM** selects the existing name for immediate editing and highlights blue OK. Trim input and reject blank names. Rename affects the saved display name only.
- **Shut down VM?** names the VM and reminds the user to save work. Neutral Cancel is initially focused and highlighted, with faint red Shutdown beside it. Enter cancels immediately. Tab then Enter confirms.
- **Delete VM entry?** asks whether to remove the named entry from VMDeck. Explain that the VM, its files and power state stay intact. Default Cancel, explicit Remove entry to confirm. Removal stops monitoring that entry only.
- **SSH monitoring** uses a three-step dialog. First show the selected VM, an editable SSH alias, and Test connection. Suggest a single configured alias only when unambiguous. Second check VMware status before connecting. If stopped, tell the user to start the VM. A rejected key offers Install public key only on an explicit click, with password entry in the terminal. Show Retry and Back. Third confirm that the guest returned readings and show Save. Turn off is available for a configured entry. Never save a password or key in settings.

## 7. Measurement and rendering

| Reading | Source and display |
| --- | --- |
| Host CPU | Windows system time deltas, normalized to 0–100% across all logical CPUs. Whole percent. |
| Host RAM | Used and total physical Windows RAM. |
| VM CPU | Verified vmware-vmx process CPU as a share of total host CPU capacity. One decimal place. |
| VM RAM | Windows working set compared with the VMX allocation. If allocation is unknown show the measured MiB only. |
| Guest CPU | Linux aggregate /proc/stat deltas. Exclude idle and I/O wait from busy time. One decimal place. |
| Guest RAM | Linux MemTotal minus MemAvailable, compared with MemTotal. |

Display RAM as used / total GB with one decimal and a whole percentage, using 1024 MiB per GB. Do not substitute one source for another. The first CPU sample is unavailable. Missing measurements are gaps rather than zeros. A failed SSH session shows Guest connection unavailable in Transition amber, with muted 11-point guidance: SSH may still be starting. Retrying automatically every 15 seconds. Put a small ↻ Retry action to its right, vertically centered, in both modes. A tooltip points to the SSH alias, key and trusted host. Retry restarts monitoring immediately, ignores late results from canceled sessions and clears the warning while reconnecting. VM status and process readings remain independent.

Use 60 samples at roughly two-second intervals. The newest point is at the right edge. On a 40-high plot, draw three faint Edge lines at 25%, 50% and 75% of height, thickness 0.5. Leave 1 inset horizontally. Map CPU to y = height − 1 − (height − 6) × CPU / 100. Stroke Accent at 1.19. Fill below each contiguous line segment with #4ADE80 at 55/255 opacity. Do not stroke the bottom edge or flat zero segments. Break the line on missing data. RAM bars are 10 high with radius 2.5, Track background and Memory fill proportional to the reading, limited to the track width. Stop rendering hidden graphs.

## 8. Lifecycle and acceptance

Refresh VM state every three seconds. Sample host and process metrics every two seconds without overlapping polls. Guest monitoring uses one authenticated, read-only SSH session per configured running VM. Retry failures after 15 seconds. Reset history on process restart. Keep preferences and per-VM aliases in local JSON, with no credentials or history. Keep polling while hidden. Tray menu: Open VMDeck and Exit. Double-click opens the widget. Further EXE launches signal the existing instance for the same Windows user/session to restore and activate, including from hidden or minimized state. Esc on the main window hides it. Exit releases monitoring and tray resources and leaves VM power states alone.

Check both themes and modes, empty and multiple VM lists, all five statuses, focus and dialog defaults, menu targeting, long paths, scrolling, high DPI, tray lifecycle and restored position. Verify a missing log or failed SSH connection never produces guessed readings. Use simulated data for automated power tests. Live integrations are owner checks.

Temporary footer notices expire after eight seconds, checked once per second, including while hidden. Starting a new action clears old action validation. Save and VMware recovery clear only notices from that source. Identical background connection failures must not repeatedly revive an expired footer notice; the active problem remains visible in connection/VM status. VM command errors clear on a healthy refresh once eight seconds pass or the requested state is reached. Status-query and guest errors clear on successful recovery. A name-validation error clears as soon as the input becomes nonblank; wizard errors are replaced by the next check or Back.
