# Desk without Borders (DWB / 桌无界) v1.4.0

**Language:** [简体中文](README.md) | **English**

A standalone fork of [`microsoft/PowerToys`](https://github.com/microsoft/PowerToys) `main` (commit `9c158304dc9e30ab2cc28c7e3c86a089a8db6fd2`, `2026-12-23`) with PowerToys runtime and C++/WinRT dependencies stripped out. It preserves the classic settings window and first-run pairing wizard, adds modern Windows 11 Fluent Design theming and IP-initiated pairing, and provides a full Simplified Chinese UI.

- Chinese name: **桌无界** (English short name, executable, directory, and service identifiers use **`DWB`**)
- Author / Maintainer: [`imsancn`](https://github.com/imsancn)
- Repository: [`imsancn/desk-without-borders`](https://github.com/imsancn/desk-without-borders)
- Current version: `v1.4.0`
- License: GPL-3.0 (see [`LICENSE`](LICENSE); upstream Microsoft MIT notices in [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md))
- Target platform: Windows 10 / 11 (64-bit `win-x64`)
- Toolchain: `.NET 11 SDK` (`11.0.101`)
- Config file: `%LOCALAPPDATA%\DWB\settings.json` (automatically migrates once from legacy `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` on first launch while keeping the old file as backup)
- Log directory: `%LOCALAPPDATA%\DWB\Logs\`

---

## UI Previews

| Light Theme · Devices & Connection | Dark Theme · Devices & Connection |
| :---: | :---: |
| ![Light theme main window](docs/images/preview-light.png) | ![Dark theme main window](docs/images/preview-dark.png) |
| **Quick Pairing Wizard (IP-Initiated)** | **6-Digit Verification Code Dialog** |
| ![Quick pairing wizard](docs/images/preview-wizard.png) | ![Pairing confirmation dialog](docs/images/preview-pairing-confirm.png) |

---

## Key Features & Improvements

- **Standalone & lightweight**: Decoupled from PowerToys and C++/WinRT, available in both framework-dependent (`lite`) and self-contained (`full`) builds.
- **Modern Fluent UI & themes**: Rebuilt all windows and tray menus with custom Windows 11 Fluent Design controls, supporting Light / Dark / System theme switching and refreshed app & tray status icons.
- **Complete Simplified Chinese UI**: Main settings window, pairing wizard, About dialog, and system tray menu are fully localized in Simplified Chinese.
- **IP-initiated pairing with verification code**: No more copying 16-character keys — enter a peer's LAN IP (or hostname) to initiate pairing, verify the matching 6-digit code on both screens (encrypted over `ECDH P-256 + HKDF-SHA256 + AES-256-GCM`), and click to sync keys and IP mappings automatically. Manual security key pairing remains available as a fallback.
- **Reliability & diagnostics**: Atomic settings persistence, automatic IP mapping updates, and clearer key mismatch and connection failure diagnostics.
- **Seamless legacy migration**: Automatically migrates `%LOCALAPPDATA%\MouseWithoutBorders\settings.json` to `%LOCALAPPDATA%\DWB\settings.json` when upgrading from older standalone builds.
- **Edge-cursor retention on switch (Raw Input)**: Uses Windows Raw Input to capture relative mouse motion so the cursor stays naturally at the exit edge when switching to another machine and resumes smoothly when returning.
- **Elevated window compatibility (UIPI)**: Supports one-click **Restart as Administrator** from the tray and **Run as Administrator** in settings to fix cursor movement without clicks inside elevated apps or games.

---

## Release Notes

### v1.4.0
- **Bilingual UI & English documentation**: Added a live language switcher with persisted `Language` setting (`System` / Simplified Chinese / English) and added `README.en.md` (bundled in release packages).
- **Low-latency input pipeline**: Introduced `OutboundInputDispatcher`, `PeerSession`, and `ClipboardAssembler` to reduce cross-screen mouse movement latency and jitter.
- **Diagnostics, debug overlay & built-in log viewer**: Added `DebugMode`, real-time performance metrics and charts (`PerformanceDiagnostics` / `FluentPerfChart`), desktop debug overlay (`FrmDebugOverlay`), built-in log viewer (`LogViewerService`), and `FluentToast` / `FluentToolTip` components.
- **Unit tests**: Added `tests/MouseWithoutBorders.UnitTests` covering core modules.

### v1.3.0
- **Relicensed to GPL-3.0**: Switched the project and its derivative modifications to **GNU GPL v3.0**, adding [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) (bundled in release packages) to preserve upstream Microsoft and NuGet MIT license notices.
- **UI & tray status polish**: Removed redundant pairing buttons, elevated banner, and dead tray items; added live per-machine connection status dots to the tray hover tooltip with safe 63-character truncation.
- **Documentation previews**: Added sanitized preview screenshots of Light/Dark main windows, the IP-initiated pairing wizard, and the 6-digit verification code confirmation dialog.

### v1.2.1
- **Connection & reconnect reliability**: Avoided blocking reverse DNS lookups when accepting connections, auto-recorded usable LAN IPv4 addresses into IP mappings, prevented duplicate concurrent connect/resolve attempts per peer, and fixed subnet check and disconnect detection logic.
- **Settings persistence**: Added synchronous writes for critical pairing/setting changes, waited for pending saves on exit (`FlushPendingSaves`), and skipped redundant writes for unchanged values.

### v1.2.0
- **Chinese brand name**: Updated product display name to **桌无界 (Desk without Borders)** while keeping `DWB` identifiers for full compatibility.
- **Windows 11 Fluent Design overhaul**: Added a custom Fluent control library and redesigned the settings window, setup wizard, pairing confirmation dialog, machine matrix cards, About dialog, and tray menu.
- **Light / Dark / System theming**: Added a theme engine and persisted `ThemeMode` setting (defaults to `System`) with hot reload and DWM immersive titlebars.
- **New branding & icons**: Replaced app and tray connection status icons.

### v1.1.0
- **IP-initiated pairing with 6-digit verification code**: Reuses port `15101` with an ephemeral `ECDH P-256 + HKDF-SHA256 + AES-256-GCM` channel to sync pairing keys, IP mappings, and the machine matrix after confirmation.
- **Integrated wizard flow**: Settings and tray IP pairing entries reuse the setup wizard while preserving existing paired machines and connections; manual key pairing remains available.
- **Shorter package names & uninstall script**: Renamed release archives to `DWB-v1.1.0-x64-lite.zip` / `DWB-v1.1.0-x64-full.zip` and bundled `uninstall.ps1`.

### v1.0.0
- **Rebrand & first standalone release**: Renamed to **DWB (Desk without Borders)** as `v1.0.0`.
- **Binary & service rename**: Renamed outputs to `DWB.exe`, `DWBHelper.exe`, `DWBService.exe`, and optional Windows service to `DWB.Service`.
- **Config & log relocation**: Moved data to `%LOCALAPPDATA%\DWB\` (desktop transfers default to `Desktop\DWB\`) with automatic one-time migration from `%LOCALAPPDATA%\MouseWithoutBorders\settings.json`.
- **Raw Input edge-cursor fix**: Kept the cursor at the exit edge during machine switches.
- **Versioned archive naming**: Embedded version numbers directly in release folder and `.zip` names.

---

## Release Flavors

| Folder / Archive | Prerequisite | Notes |
| :--- | :--- | :--- |
| `DWB-v1.4.0-x64-lite` (`DWB-v1.4.0-x64-lite.zip`) | Requires **.NET 11 Desktop Runtime (x64)** | Compact download when the runtime is already installed |
| `DWB-v1.4.0-x64-full` (`DWB-v1.4.0-x64-full.zip`) | **No dependencies** | Self-contained; extract and run on any Windows 10/11 x64 PC |

Both flavors include the same 3 executables (must stay in the same directory):
- `DWB.exe`: Main app (tray icon, settings window, pairing wizard, input control, and networking)
- `DWBHelper.exe`: Helper process (clipboard and cross-screen file drag-and-drop)
- `DWBService.exe`: Optional Windows service (only needed for controlling lock screen / UAC prompts)

> If the `lite` package reports a missing runtime, install **.NET 11.0 Desktop Runtime (Windows x64)** from: <https://dotnet.microsoft.com/download/dotnet/11.0>

---

## Protocol Compatibility Notice

Recent PowerToys `main` upgraded the wire protocol to **AES-GCM + 100,000-iteration PBKDF2** (`AuthenticatedStream`), which is significantly stronger than the older 2024 Microsoft Garage `2.2.1.327` release:
- **Not compatible** with legacy Garage `2.2.1.327`
- Use **DWB** (or a matching-generation PowerToys Mouse without Borders) on **all** connected PCs

---

## Quick Setup Guide

> **Directory tip**: Extract the package to a standard user directory (e.g., `D:\Tools\DWB\` or your Desktop). Avoid folders with a Windows `Low Mandatory Level` integrity label, as Windows will block writing `%LOCALAPPDATA%` settings and launching the helper process.

### 1. Recommended: IP-Initiated Pairing (No Key Copy)
1. Launch `DWB.exe` on **both PCs** (allow port `15101` through Windows Firewall).
2. On **either PC**, open the pairing wizard home page (or later via tray menu **通过 IP 配对电脑...** / settings **通过 IP 配对...**), enter the other PC's LAN IPv4 address (shown directly on the wizard home page with a one-click copy button), and click **发起配对请求** (Send pairing request).
3. Both screens display the same **6-digit verification code** over an ephemeral `ECDH P-256 + AES-256-GCM` channel (reusing port `15101`).
4. Confirm the code matches and click **同意配对** (Accept) on the receiving PC. Keys, IP mappings, and the machine matrix sync automatically.

### 2. Fallback: Manual Security Key Pairing
To pair with other compatible PowerToys / DWB builds, use the bottom options on the wizard home page:
- **显示本机密钥** (Show local key): Displays the copyable security key, hostname, and LAN IP.
- **输入密钥连接** (Connect with key): Enter the peer's security key and hostname or LAN IP, then click **连接服务端**.

### 3. Arrange the Machine Matrix
1. Right-click the DWB tray icon and select **设置** (Settings), or left-click the tray icon.
2. Drag machine cards to match the physical layout of your monitors (single row `1×4` or two rows `2×2`).
3. Click **应用更改** (Apply).

### 4. Default Shortcuts
Editable under **快捷键** (Hotkeys) in the settings window:

| Shortcut | Action |
| :--- | :--- |
| `Ctrl + Alt + F1–F4` (or `1–4`) | Switch control to machine 1–4 |
| `Ctrl + Alt + L` (press twice) | Lock all machines |
| `Ctrl + Alt + R` | Reconnect to other machines |
| `Ctrl + Alt + E` | Toggle Easy Mouse on/off |
| Broadcast mode (disabled by default) | Send keyboard/mouse input to all connected machines |

### 5. Troubleshooting
- **Cannot connect / timed out**:
  - Verify all PCs are on the same LAN (no guest/AP isolation).
  - Allow `DWB.exe` through **Windows Security → Firewall & network protection → Allow an app through firewall**.
- **Hostname resolution fails**:
  - Go to **网络与 IP** (Network & IP) and add `Hostname IPAddress` entries one per line (find your IPv4 via `ipconfig`), e.g.:
    ```text
    MyLaptop 192.168.1.50
    MyDesktop 192.168.1.51
    ```
- **Cursor moves but clicks are ignored in elevated apps/games (UIPI)**:
  - A non-elevated client cannot inject input into an elevated window due to Windows UIPI.
  - Use **以管理员身份重启** (Restart as Administrator) from the tray menu or enable **以管理员身份运行** in settings.
- **Controlling lock screen / UAC prompts** (optional):
  - Open an elevated PowerShell prompt in the program folder and run `.\install-service.ps1 -Install` to register `DWB.Service` (`-Uninstall` to remove).

---

## Uninstall & Legacy / Cache Cleanup

Release packages include `uninstall.ps1` (`scripts\uninstall.ps1` in the repo) to uninstall DWB, clean up legacy `Mouse without Borders` remnants, and purge logs/temp/screenshot caches:

```powershell
# 1. Preview only (no files or registry entries are deleted)
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -DryRun

# 2. Clean legacy versions (MouseWithoutBorders / old caches & services) only; keep DWB
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -LegacyOnly

# 3. Clean legacy versions, logs, and caches while keeping current DWB settings.json
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -KeepSettings

# 4. Full cleanup (current DWB config, logs, caches, services, and startup entries)
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1

# 5. Full cleanup and also remove the current program folder (release folders only)
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1 -RemoveAppDir
```

> Run PowerShell as **Administrator** if you also want to remove Windows services (`DWB.Service` / legacy services) or clean `HKLM`, `Program Files`, and Windows Event Log sources. If an older Microsoft Garage `Mouse without Borders` MSI installation is detected, the script prints the corresponding uninstall command.

---

## Building from Source

With **.NET 11 SDK** installed, run the packaging script from the repository root to build both flavors (reads `<Version>` from `Directory.Build.props` automatically):

```powershell
.\scripts\build-all.ps1
```

If PowerShell execution policy blocks running scripts directly:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-all.ps1
```

Optional flags:
- `-Version <version>`: Override the package version tag (defaults to `<Version>` in `Directory.Build.props`).
- `-SkipZip`: Publish unpacked folders only without creating `.zip` archives.

Outputs are written to `dist\`.

---

## Credits & Acknowledgments

- Original author: Truong Do (Đỗ Đức Trường)
- Upstream project: [Microsoft PowerToys - Mouse without Borders](https://github.com/microsoft/PowerToys/tree/main/src/modules/MouseWithoutBorders) (MIT License)
- Desk without Borders (DWB / 桌无界) author & maintainer: [`imsancn`](https://github.com/imsancn) ([`imsancn/desk-without-borders`](https://github.com/imsancn/desk-without-borders))

---

## License

This project and its derivative modifications are licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See [`LICENSE`](LICENSE) for the full text.

Copyright and MIT license notices for upstream Microsoft `Mouse without Borders` components and third-party NuGet dependencies are preserved in [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md).
