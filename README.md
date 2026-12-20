<div align="center">

# PulseOrb

**A lightweight, zero-driver Windows desktop RAM booster & per-process network monitor.**

**`English` | [简体中文](./README.zh-CN.md)**

[![.NET 6](https://img.shields.io/badge/.NET-6.0%20Windows-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%26%2011-0078D6?style=flat-square&logo=windows&logoColor=white)](https://github.com/pangtianlu/PulseOrb)
[![Zero Kernel Driver](https://img.shields.io/badge/Kernel%20Driver-Zero%20.sys-10B981?style=flat-square)](#security)
[![Single File](https://img.shields.io/badge/Binary-~465%20KB-0EA5E9?style=flat-square)](#quickstart)
[![Bilingual](https://img.shields.io/badge/UI-EN%20%2F%20%E4%B8%AD%E6%96%87-6366F1?style=flat-square)](#features)
[![License](https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square)](./LICENSE)

[Features](#features) · [Themes](#themes) · [Architecture & Security](#security) · [Quick Start](#quickstart) · [Contributing](./CONTRIBUTING.md)

</div>

---

## Why PulseOrb?

Floating desktop performance widgets used to be one of the handiest utilities on Windows—until legacy suites ruined them with two dealbreakers:

- **Bloat & Interruptions**: Bundled installers, background daemons, pop-up ads, and telemetry.
- **Kernel-Level Fragility**: Third-party `.sys` filter drivers injected for per-process bandwidth or memory cleanup—frequently causing BSODs, network stack deadlocks, or anti-cheat conflicts.

**PulseOrb** (`SpeedBall.exe`) returns to native restraint: **zero third-party NuGet dependencies, zero `.sys` kernel drivers, and zero telemetry**. Built purely on **Win32 API + WPF + Windows ETW**, it ships as a single **~465 KB** portable executable (including a custom 7-resolution HD icon) that feels as crisp and refined as modern macOS and Fluent desktop utilities.

---

## Preview

> Place live captures in `docs/screenshots/` to display screenshots directly on the repository homepage.

| 4 Holistic Themes (Dual Capsule · Floating Orb · Compact Pill) | Live Monitor Console (36s Sparkline & Per-Process Lists) |
| :---: | :---: |
| *`docs/screenshots/themes-showcase.png`*<br><sub>Obsidian · Frost · Hud · Aurora across all desktop form factors</sub> | *`docs/screenshots/detail-panel.png`*<br><sub>Dual-channel network sparkline + anti-misclick process controls</sub> |

---

<a id="features"></a>
## Features

- **Built-in Bilingual UI (`English` / `简体中文`)**  
  Automatically follows your Windows display language on startup. Hot-switch between **Auto (System)**, **English**, and **简体中文** anytime from the right-click or system tray menu—no restart required.

- **4 Holistic Themes (`Obsidian` · `Frost` · `Hud` · `Aurora`)**  
  More than a palette swap. Each theme coordinates its own **orb renderer** (dual-wave liquid glass, minimal ring, 24-segment HUD radar, rotating aurora glow), **typeface stack**, **border stroke & corner radii**, and **36-second sparkline style**.

- **Intuitive Interaction & Tactile Feedback**  
  Choose between **Dual Capsule**, **Floating Orb**, and **Compact Pill** layouts with unified controls across every mode:
  - **Single-click** toggles the **4-way edge-adaptive console**—multi-monitor & 125%–200% DPI aware, automatically aligning up/down and left/right without ever overlapping the taskbar.
  - **Double-click** frees memory instantly with a **two-phase luminous sweep arc**, **14 glowing spark particles**, **damped spring drop-in**, **rolling percentage counter**, and a **direction-adaptive Toast**.

- **Zero-Driver Per-Process Live Network Speed (ETW)**  
  Tracks per-PID TCPv4/TCPv6/UDPv4/UDPv6 upload and download throughput directly through Windows' built-in `Microsoft-Windows-Kernel-Network` ETW session. Automatically excludes virtual and tunnel adapters (`Clash`, `Mihomo`, `Wintun`, `Tailscale`, `WireGuard`, `Hyper-V`, `VMware`, `VirtualBox`) to prevent double-counted proxy traffic. In standard user mode, it degrades gracefully to active connection counts and offers one-click elevation inside the panel.

- **Anti-Misclick Process Management**  
  Zero visual clutter at rest—action buttons stay hidden until you hover a row, revealing subtle ghost icons for **Open File Location** and **End Process (`×`)**. Clicking `×` expands an **inline red confirmation pill** and pauses list re-sorting so rows never jump under your cursor; it auto-cancels after 3.5s, on pointer exit, or on `Esc`. Multi-instance processes group automatically (`×N`), core system & proxy processes are protected by a built-in whitelist, and headless services without native icons render crisp FNV-1a Morandi monogram badges.

- **Smart Automation & Desktop Ergonomics**
  - **Auto Free RAM (≥82%)**: Silently reclaims idle memory only after 3 consecutive high-usage samples (~3s) with a 5-minute cooldown—preventing false triggers on transient spikes.
  - **Edge Auto-Hide**: Drag the orb to the left, right, or top screen edge to snap; it smoothly tucks away after 650ms idle and slides back on hover.
  - **UAC-Free Admin Auto-Start**: Enabling *Start with Windows* while elevated registers a native Windows Scheduled Task (`ONLOGON` + `/RL HIGHEST`) so PulseOrb launches silently with full ETW and standby-list capabilities—no UAC prompt at every login. In standard mode, it cleanly uses `HKCU\...\Run`.
  - **Temp Cleaner & Live Tray Icon**: Safely sweeps unlocked files older than 10 minutes from `%TEMP%` and `%WINDIR%\Temp`. The system tray icon dynamically renders current RAM usage in green/amber/crimson—double-click to boost anytime.

---

<a id="themes"></a>
## Holistic Theme Matrix

| Theme ID | Mood | Orb Renderer (`OrbVisualStyle`) | Typography (`UiFont` / `DisplayFont` / `MonoFont`) | Borders & Radii | 36s Sparkline (`SparklineStyle`) |
| :--- | :---: | :--- | :--- | :--- | :--- |
| **`Obsidian`** | Dark | `LiquidGlass` — dual-layer sine liquid waves, crescent specular sheen, outer progress arc | `Segoe UI Variable Text` / `Display` / `Cascadia Mono` | `1.0px` frosted hairline<br>Capsule `26` · Panel `16` · Card `11` | `SmoothArea` — smooth cubic/quadratic area gradient |
| **`Frost`** | Light | `MinimalRing` — ceramic glass dial with hairline track & gradient ring (near-zero idle redraw) | `Segoe UI Variable Text` / `Display` / `Segoe UI Variable Display` | `1.0px` cool slate stroke + porcelain inner glow<br>Capsule `26` · Panel `18` · Card `12` | `CrispLine` — crisp dual hairlines with subtle download tint |
| **`Hud`** | Dark | `HudRadar` — 24-segment precision dial with live sweeping radar sector | `Bahnschrift` / `Cascadia Mono` / `Cascadia Mono` | `1.1px` electric cyan stroke + chamfered corners<br>Capsule `12` · Panel `10` · Card `7` | `SteppedBar` — equal-width stepped pulse spectrum |
| **`Aurora`** | Dark | `AuroraGlow` — deep violet nebula cavity with dual rotating luminous arcs | `Segoe UI Variable Text` / `Display` / `Cascadia Mono` | `1.1px` soft lavender rim + generous radii<br>Capsule `30` · Panel `20` · Card `14` | `SmoothArea` — smooth luminous area gradient |

> Core orb rendering runs on a throttled **30–42fps** hardware-accelerated pipeline (dropping to **0% CPU** when idle), transitioning smoothly into warning hues at **62%** (amber) and **80%** (crimson).

---

<a id="security"></a>
## Architecture & Security Guarantees

### 1. Memory Reclamation (Pure User-Mode + Native NT API)

- **Safe Working-Set Trimming**: Enumerates accessible processes with minimal permissions (`PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION`) and calls `psapi.dll!EmptyWorkingSet` to return idle physical pages to Windows. **Never kills apps or discards unsaved work.**
- **Admin Deep Cache Purge (Optional)**: When elevated with `SeProfileSingleProcessPrivilege`, invokes `ntdll.dll!NtSetSystemInformation` using the same native system memory list commands pioneered by [Mem Reduct](https://github.com/henrypp/memreduct):
  - `SystemMemoryListInformation (80)`: `MemoryEmptyWorkingSets` + `MemoryPurgeStandbyList`
  - `SystemFileCacheInformation (21)`: trims redundant system file cache working sets
- **Self-Footprint Hygiene**: Runs internal `GC.Collect` and self working-set trimming after every boost to keep resident memory minimal.

### 2. Per-Process Network Telemetry (Zero-Driver Native ETW)

- Uses direct `advapi32.dll` P/Invoke (`StartTrace` / `EnableTraceEx2` / `OpenTrace` / `ProcessTrace`) to run a dedicated real-time session (`SpeedBall_PerProcNet_ETW`).
- Subscribes to Windows' native `Microsoft-Windows-Kernel-Network` provider (`{7dd42a49-5329-4832-8dfd-43d979153a88}`), filtering strictly for **IPv4 (`0x10`)** and **IPv6 (`0x20`)** keywords on a `ThreadPriority.BelowNormal` worker thread to tally per-PID Send/Recv bytes only.
- When running without administrator privileges, silently falls back to `iphlpapi.dll` (`GetExtendedTcpTable` / `GetExtendedUdpTable`) to surface per-process active connection counts with zero error dialogs.

### 3. Security & Privacy Commitments

| Guarantee | Implementation |
| :--- | :--- |
| **Zero `.sys` Kernel Drivers** | No driver installation, no kernel hooks, zero risk of driver-induced BSODs or anti-cheat conflicts. |
| **Zero Telemetry, Zero Network Calls, Zero Ads** | Zero HTTP or external socket code anywhere in the codebase—strictly offline, no analytics, no silent updaters. |
| **Zero Third-Party NuGet Dependencies** | Built exclusively on the .NET 6 Windows BCL and native Windows DLLs; every line is straightforward to audit. |
| **Portable Single-File Binary (~465 KB)** | Runs from any folder with settings and process whitelists stored transparently alongside the executable in `speedball-config.json`. |

---

<a id="quickstart"></a>
## Quick Start & Build from Source

### System Requirements

- **OS**: Windows 10 (1809+) or Windows 11 (`x64`)
- **Runtime**: [.NET 6.0 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0/runtime) (required for the lightweight framework-dependent binary)

### Option 1: Download Prebuilt Release

1. Download the latest `PulseOrb-v*-win-x64.zip` from [GitHub Releases](https://github.com/pangtianlu/PulseOrb/releases).
2. Extract the archive and run `SpeedBall.exe`—the floating orb appears in the top-right corner of your desktop.
3. Settings are stored locally in `speedball-config.json`. To uninstall cleanly, disable auto-start, exit PulseOrb, and delete the folder.

### Option 2: Build from Source

Install the [.NET 6.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/6.0), then run:

```powershell
# 1. Clone the repository
git clone https://github.com/pangtianlu/PulseOrb.git
cd PulseOrb

# 2. Publish the lightweight single-file executable (~465 KB, requires .NET 6 Desktop Runtime)
dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# (Optional) Build a self-contained single-file binary with no .NET 6 runtime prerequisite:
# dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained true `
#   -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist-standalone
```

Your single-file binary will be output to `dist\SpeedBall.exe`.

### Standard vs. Administrator Mode

`app.manifest` intentionally requests **`asInvoker`** so PulseOrb launches immediately without forcing a UAC prompt. Elevated capabilities are strictly opt-in and transparent:

| Capability | Standard User (Default) | Administrator (Opt-In) |
| :--- | :---: | :---: |
| Floating orb, 36s global sparkline, 4 themes, bilingual UI | ✅ Full | ✅ Full |
| User-mode RAM trimming (`EmptyWorkingSet`) & temp cleaner | ✅ Full | ✅ Full |
| Standby List & System File Cache purge (`NtSetSystemInformation`) | — | ✅ Unlocked (`SeProfileSingleProcessPrivilege`) |
| Zero-driver ETW per-process live upload/download speed | Active connection counts | ✅ Unlocked (Windows requires admin for Kernel-Network ETW) |
| UAC-free elevated auto-start on login | `HKCU\...\Run` | ✅ Unlocked (`ONLOGON` `/RL HIGHEST` Scheduled Task) |

> Click **Restart as Admin** in the network tab banner or right-click menu whenever you want full privileges. Every privileged API call is fully auditable in [`Services/MemoryCleanerService.cs`](./Services/MemoryCleanerService.cs), [`Services/ProcessNetworkTracker.cs`](./Services/ProcessNetworkTracker.cs), and [`Services/AppSettings.cs`](./Services/AppSettings.cs).

---

## Interaction Cheat Sheet

| Action | Result |
| :--- | :--- |
| **Single-click orb / capsule / pill** | Toggle the 4-way edge-adaptive monitor console |
| **Double-click orb / capsule / pill** | Free memory immediately with sweep arc, 14 spark particles & Toast |
| **Drag to left / right / top screen edge** | Snap to edge, auto-hide when idle, glide out on hover |
| **Right-click orb / Double-click tray icon** | Switch style, theme, language, auto-boost, auto-start / Instant boost |

---

## Contributing & License

Bug reports, theme ideas, translations, and pull requests are welcome! Please read [CONTRIBUTING.md](./CONTRIBUTING.md) ([简体中文](./CONTRIBUTING.zh-CN.md)) for the codebase map, theme authoring guide, and engineering standards.

Released under the [MIT License](./LICENSE).
