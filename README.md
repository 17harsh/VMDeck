# VMDeck v1.1.1

VMDeck is a floating Windows widget for managing existing local VMware Workstation VMs. Start a VM in the background, request a graceful shutdown, and see what the host and each VM are using.

![VMDeck expanded dashboard showing host, VM and optional Linux guest readings](docs/ux/expanded-dark.png)

[Compact view](docs/ux/compact-light.png) · [Simple PDF guide](VMDeck_Project_Overview.pdf) · [UX specification](UX_SPECIFICATION.md)

The PDF guide and dashboard captures reflect v1.1.1, including the separate Help/Settings panels and guest retry controls. The pictures use sample data.

**v1.1.1 is a maintenance release.** It fixes duplicate launches and guest connection retry controls, and makes help and settings consistent with the widget. EXE file version: **1.1.1.0**.

## Getting started

**Requirements** — Windows 10 or 11 x64, .NET Framework 4.8 or later, and VMware Workstation with `vmrun.exe`. VMDeck was tested with Workstation 25.0.1. Linux guest monitoring also needs Windows OpenSSH.

1. [Download VMDeck.zip](dist/VMDeck.zip?raw=true), extract it and run `VMDeck.exe`. No installer or build is required.
2. In expanded mode, click **Add VM**, select an existing `.vmx` file, and choose a display name.
3. If VMware detection fails, open **Settings** and use **Browse** to select `vmrun.exe` in the Workstation folder. **Auto-detect** restores automatic discovery.
4. Click **Start** to run a VM headlessly. Save your work before requesting **Shutdown**. The confirmation defaults to **Cancel**. Graceful shutdown may require VMware Tools.

VMDeck checks the running list every three seconds. **Stopped** means the VM is absent from that list, which can include suspended VMs. A failed check shows **Unknown**. VMDeck never forces a VM off or changes VMware services.

## Using the widget

- Drag the title bar to move the widget. It snaps near screen edges. Use the pin to keep it on top. The gear opens a separate settings panel for themes and VMware tool selection.
- Click the information icon beside **VMDeck** for structured offline help and version/build information. Help and Settings have draggable headings and a bottom **Close** button; **Esc** also closes them.
- The mode button switches between all VM tiles and a compact selector. Compact mode shows host totals and optional guest readings.
- The pencil edits the display name. **Show Locations** reveals saved paths. **⋯ → Delete VM** removes only the saved entry after confirmation.
- **Esc** cancels a dialog or hides the main window. Minimize keeps monitoring in the tray. Right-click the tray icon for **Open VMDeck** or **Exit**. Exiting leaves VMs running.
- Launching the EXE again restores the existing hidden or minimized widget. VMDeck uses one instance per Windows user/session. Exit old copies from the tray before replacing the EXE during an update; update a pinned shortcut if it points to an older extracted folder.
- Temporary notices, such as an already-saved VM, clear after about eight seconds or when a new action starts. Command errors clear when the requested state is confirmed or the notice expires. Active VMware/SSH problems remain visible until they recover.

## Reading the numbers

| Source | CPU | RAM |
| --- | --- | --- |
| Host | All activity on the Windows PC | Physical memory used / total |
| VM | VMware process CPU as a share of host capacity | Process working set / configured VM allocation |
| Guest | Linux CPU usage across virtual CPUs | Linux total minus available memory / Linux total |

VMDeck samples about every two seconds. CPU needs two readings. Missing data leaves a gap in the graph. Uptime estimates the age of the verified VMware process. VM process memory can differ from what Linux reports internally.

## Optional Linux guest monitoring

1. Start the VM. Confirm you can connect from Windows Terminal using `ssh <alias>`, replacing `<alias>` with the name of your SSH profile. Verify the host key before trusting a new host.
2. In expanded mode, choose **⋯ → SSH monitoring** for that VM. Confirm the alias and select **Test connection**.
3. If the server rejects the key, follow the wizard’s **Install public key** step. Enter your Linux password only in the terminal. If the dedicated key is missing, the wizard gives the Windows key-generation command. Never overwrite an existing key.
4. Click **Retry**, then **Save** after the test succeeds. **Turn off** disables guest monitoring.

VMDeck uses noninteractive key authentication for monitoring. SSH may still be starting after a VM boots. A failed connection shows an amber guest warning and retries automatically every 15 seconds while Windows readings continue. Click **↻ Retry** beside that warning to reconnect immediately; you do not need to reopen the setup wizard. If it persists, check the SSH alias, key and trusted host in SSH monitoring settings.

Settings live in `%LOCALAPPDATA%\VMDeck\settings.json` and include VM paths, preferences and configured SSH aliases. Passwords and private keys stay out of those settings. Protect the private key in your Windows SSH folder.

## Build and test

Use Visual Studio 2022 Build Tools with MSBuild and the .NET Framework 4.8 targeting pack. In VS Code, open the repository and press **Ctrl+Shift+B** to choose **Build VMDeck (Release)** or **Build VMDeck (Debug)**.

From a Visual Studio Developer PowerShell at the repository root:

```powershell
msbuild .\VMDeck.sln /p:Configuration=Release
.\tests\VMDeck.Tests\bin\Release\VMDeck.Tests.exe
.\src\VMDeck\bin\Release\VMDeck.exe
```

## Refresh the release ZIP

In VS Code, choose **Terminal → Run Task → Package VMDeck (Release)**. Alternatively, run this from the repository root in Windows PowerShell:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\tools\Package-VMDeck.ps1
```

It builds Release, runs the tests, and verifies the extracted app and [setup guide](tools/Setup.txt) before replacing [dist/VMDeck.zip](dist/VMDeck.zip). Commit that ZIP with the corresponding source changes to share the latest build. The archive contains only VMDeck.exe and Setup.txt.

Automated tests simulate power operations. See [verification notes](PROGRESS.md), [project requirements](SPECIFICATION.md) and the [implementation plan](IMPLEMENTATION_PLAN.md).

The [PDF guide's editable source](docs/VMDeck_Project_Overview.html) uses the screenshots in `docs/ux`. After updating the source for a release, run `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\tools\Export-Overview.ps1` to regenerate the PDF with installed Chrome or Edge. The script checks the source version against the Release EXE before exporting.
