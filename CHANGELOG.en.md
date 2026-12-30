# Desk without Borders (DWB / 桌无界) Changelog

**Language:** [简体中文](CHANGELOG.md) | **English** · [Back to README](README.en.md)

---

## v1.8.1

1. **Automated bilingual release notes**: Added `scripts/extract-release-notes.ps1` and wired it into `.github/workflows/release.yml` so tagged GitHub Releases automatically include matching Simplified Chinese and English changelog sections along with `full` / `lite` download notes and SHA-256 verification instructions.
2. **Backfill support for existing tags**: Added an optional `tag` input to `workflow_dispatch` in `release.yml` to regenerate or update release notes and assets for an existing tag on demand.

---

## v1.8.0

1. **Switched to .NET 10 LTS**: Moved target framework from `.NET 11` to `.NET 10 LTS` (`net10.0-windows10.0.26100.0`, package version `10.0.16`) for broader runtime availability and 3-year LTS support.
2. **Launch at Windows startup**: Added a bilingual startup toggle (`StartupManager`) under **Mouse & Control → System & Appearance**, adapting automatically across all three modes: `HKCU\Run\Desk without Borders` (standard), elevated Task Scheduler task `\DeskWithoutBorders\AutoStart` (admin without UAC prompt), and `DWB.Service` `start= auto` (service mode), with automatic migration of legacy `DWB` entries, portable path refresh, and `uninstall.ps1` cleanup.
3. **One-click Firewall TCP 15100/15101 toggle**: Added an inbound TCP port rule toggle under **Network & IP → Network Security** to resolve connections blocked by Windows Firewall.
4. **Manual "Check for Updates"**: Added a user-triggered update checker button (`UpdateChecker`) on the **About** page querying GitHub Releases only when clicked.
5. **Service & Helper crash logging**: Connected `DWBService` and `DWBHelper` to `%LOCALAPPDATA%\DWB\Logs\` with global unhandled exception logging.
6. **Release hardening, branding & CI/CD**: Embedded `DWB.exe.manifest` (Common-Controls v6, no version drift), removed 12 unused legacy files, renamed release archives to `DeskWithoutBorders-v1.8.0-x64-*.zip` with `DeskWithoutBorders-v*-SHA256SUMS.txt`, aligned external English UI branding to `Desk without Borders` (keeping `DWB` for executables, config directory, and Windows service name for seamless upgrades), and added GitHub Actions CI and tag-driven Release workflows.
7. **Expanded unit tests**: Added `StartupManagerTests`, `TcpFirewallRuleMatching`, and `UpdateCheckerTests`.

---

## v1.7.0

1. **Mouse polling rate monitoring**: Added `PollingRateMonitor` and a 40×7 dot-matrix distribution card (`FluentPollingRateCard`) supporting live 125–8000 Hz readouts, automatic tier detection, within-`±10%` percentage stats, and quick stop with `Esc`, integrated into the floating performance overlay and diagnostic snapshot report.
2. **Allow LAN ping probes (ICMPv4) setting**: Added a Windows Firewall ICMPv4 inbound echo rule toggle (`FirewallHelper`) under **Network & IP → Network Security** with multilingual rule matching and automatic UAC elevation to resolve "No ICMP reply" status in performance monitoring.
3. **Expanded unit tests**: Added `PollingRateMeasurement` and `IcmpFirewallRuleMatching` unit tests.

---

## v1.6.0

1. **Service mode management**: Added `ServiceModeManager` to handle `DWB.Service` installation, start/stop lifecycle, and interactive user config resolution, plus improved service launching and theme/tray icon handling under SYSTEM/elevated sessions.
2. **Batched received mouse moves**: Added `ReceivedMouseMoves` to submit consecutive same-direction relative deltas in batches away from screen edges, reducing high-frequency input overhead and jitter.
3. **TCP transport diagnostics**: Added `TcpConnectionStats` (Windows `SIO_TCP_INFO`) to sample RTT, bytes in flight, retransmissions, and timeout episodes without sending probes, integrated into the performance chart and debug overlay.
4. **Post-build sync & expanded tests**: Updated `scripts/build-all.ps1` with `-SyncDir`, `-CloudUrl`, `-NoOpenCloud`, and `scripts/upload.local.json` support; added `ReceivedMoveTests` and extended dispatcher and loopback unit tests.

---

## v1.5.0

1. **Cross-screen input** — Each connection has its own outgoing queue. Screen switches send the switch notification before the initial pointer position. On disconnect, DWB releases only keys and mouse buttons pressed through that connection.
2. **Clipboard and file transfers** — DWB assembles text and images per connection before writing them to the clipboard. Bulk transfers adjust their sending rate during keyboard and mouse activity.
3. **Performance diagnostics** — Copy Snapshot in Settings now reports latency percentiles for input handling, queuing, writing and receiving.
4. **Bilingual interface** — Added translations for the remaining tooltips and error dialogs.

---

## v1.4.0

1. **Bilingual UI & English documentation**: Added a live language switcher with persisted `Language` setting (`System` / Simplified Chinese / English) and added `README.en.md` (bundled in release packages).
2. **Low-latency input pipeline**: Introduced `OutboundInputDispatcher`, `PeerSession`, and `ClipboardAssembler` to reduce cross-screen mouse movement latency and jitter.
3. **Diagnostics, debug overlay & built-in log viewer**: Added `DebugMode`, real-time performance metrics and charts (`PerformanceDiagnostics` / `FluentPerfChart`), desktop debug overlay (`FrmDebugOverlay`), built-in log viewer (`LogViewerService`), and `FluentToast` / `FluentToolTip` components.
4. **Unit tests**: Added `tests/MouseWithoutBorders.UnitTests` covering core modules.

---

## v1.3.0

1. **Relicensed to GPL-3.0**: Switched the project and its derivative modifications to **GNU GPL v3.0**, adding [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) (bundled in release packages) to preserve upstream Microsoft and NuGet MIT license notices.
2. **UI & tray status polish**: Removed redundant pairing buttons, elevated banner, and dead tray items; added live per-machine connection status dots to the tray hover tooltip with safe 63-character truncation.
3. **Documentation previews**: Added sanitized preview screenshots of Light/Dark main windows, the IP-initiated pairing wizard, and the 6-digit verification code confirmation dialog.

---

## v1.2.1

1. **Connection & reconnect reliability**: Avoided blocking reverse DNS lookups when accepting connections, auto-recorded usable LAN IPv4 addresses into IP mappings, prevented duplicate concurrent connect/resolve attempts per peer, and fixed subnet check and disconnect detection logic.
2. **Settings persistence**: Added synchronous writes for critical pairing/setting changes, waited for pending saves on exit (`FlushPendingSaves`), and skipped redundant writes for unchanged values.

---

## v1.2.0

1. **Chinese brand name**: Updated product display name to **桌无界 (Desk without Borders)** while keeping `DWB` identifiers for full compatibility.
2. **Windows 11 Fluent Design overhaul**: Added a custom Fluent control library and redesigned the settings window, setup wizard, pairing confirmation dialog, machine matrix cards, About dialog, and tray menu.
3. **Light / Dark / System theming**: Added a theme engine and persisted `ThemeMode` setting (defaults to `System`) with hot reload and DWM immersive titlebars.
4. **New branding & icons**: Replaced app and tray connection status icons.

---

## v1.1.0

1. **IP-initiated pairing with 6-digit verification code**: Reuses port `15101` with an ephemeral `ECDH P-256 + HKDF-SHA256 + AES-256-GCM` channel to sync pairing keys, IP mappings, and the machine matrix after confirmation.
2. **Integrated wizard flow**: Settings and tray IP pairing entries reuse the setup wizard while preserving existing paired machines and connections; manual key pairing remains available.
3. **Shorter package names & uninstall script**: Renamed release archives to `DWB-v1.1.0-x64-lite.zip` / `DWB-v1.1.0-x64-full.zip` and bundled `uninstall.ps1`.

---

## v1.0.0

1. **Rebrand & first standalone release**: Renamed to **DWB (Desk without Borders)** as `v1.0.0`.
2. **Binary & service rename**: Renamed outputs to `DWB.exe`, `DWBHelper.exe`, `DWBService.exe`, and optional Windows service to `DWB.Service`.
3. **Config & log relocation**: Moved data to `%LOCALAPPDATA%\DWB\` (desktop transfers default to `Desktop\DWB\`) with automatic one-time migration from `%LOCALAPPDATA%\MouseWithoutBorders\settings.json`.
4. **Raw Input edge-cursor fix**: Kept the cursor at the exit edge during machine switches.
5. **Versioned archive naming**: Embedded version numbers directly in release folder and `.zip` names.
