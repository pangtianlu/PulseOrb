# Contributing to PulseOrb

**`English` | [简体中文](./CONTRIBUTING.zh-CN.md)**

Thank you for your interest in **PulseOrb** (`SpeedBall`)! Bug fixes, performance refinements, UI/UX polish, and translations are all warmly welcome.

---

## 1. Development Environment

- **OS**: Windows 10 (1809+) or Windows 11 (`x64`)
- **SDK**: [.NET 6.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)
- **IDE**: Visual Studio 2022, JetBrains Rider, or VS Code with C# Dev Kit

Verify that your local environment can build the single-file release executable (`~465 KB`):

```powershell
dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

---

## 2. Project Structure

```text
SpeedBall/
├── .github/workflows/
│   └── release.yml                     # Automated win-x64 single-file build, packaging & GitHub Release
├── Assets/
│   └── app.ico                         # Custom 7-resolution HD application icon
├── Controls/
│   ├── NetworkSparklineControl.cs      # 36s dual-channel network sparkline control
│   └── WaterOrbControl.cs              # Hardware-accelerated core orb + two-phase boost physics
├── Services/
│   ├── AppSettings.cs                  # speedball-config.json persistence, process whitelist & UAC-free auto-start
│   ├── AutoBoostScheduler.cs           # High-load (≥82%) 3-hit confirmation & 5-minute cooldown scheduler
│   ├── LocalizationService.cs          # Zero-dependency EN / zh-CN runtime hot-switch localization engine (L)
│   ├── MemoryCleanerService.cs         # EmptyWorkingSet + NtSetSystemInformation + temp cache cleanup
│   ├── NativeMethods.cs                # Win32 / NTAPI / IP Helper P/Invoke declarations & privilege helpers
│   ├── ProcessNetworkTracker.cs        # Zero-driver per-PID network tracker via Microsoft-Windows-Kernel-Network ETW
│   ├── SystemMonitorService.cs         # Async CPU / RAM / physical NIC / process & icon collection service
│   └── WindowVisualHelper.cs           # Win11 DWM dark mode, Alt+Tab hiding & high-DPI vector icon helper
├── Themes/
│   └── ThemeManager.cs                 # Theme registry & frozen DynamicResource hot-swap engine
├── App.xaml / App.xaml.cs              # App entry point, global DynamicResources, vector icons & dynamic tray icon
├── BallWindow.xaml / .cs               # Main floating widget (3 modes, click/double-click, edge dock, Toast, menu)
├── DetailPopupWindow.xaml / .cs        # 4-way edge-adaptive monitor console (sparkline, process lists, inline confirm)
├── SpeedBall.csproj                    # .NET 6 Windows (WPF + WinForms) project — zero third-party NuGet packages
└── app.manifest                        # asInvoker execution level & Windows 10/11 compatibility manifest
```

---

## 3. Theme & Visual Extension Architecture

PulseOrb decouples appearance from window logic via a frozen `DynamicResource` hot-swap pipeline:

- **`Themes/ThemeManager.cs`**: Defines theme descriptors (`ThemeDescriptor`) and registers colors, gradients, fonts, borders, and corner radii at runtime via `ApplyTheme(...)` (all static brushes are frozen via `.Freeze()`).
- **`Controls/WaterOrbControl.cs`**: Renders orb visuals, throttled 30–42fps animations, two-phase boost physics, and semantic load transitions (`<62%`, `62%–79%`, `≥80%`) based on the active `OrbVisualStyle` and dynamic resources.
- **`Controls/NetworkSparklineControl.cs`**: Draws the 36-second traffic sparkline using the active `SparklineStyle` and theme accent brushes.
- **Wiring & Localization**: When extending presets, add matching `Menu.Theme.*` keys in `Services/LocalizationService.cs` and wire the selection entries in `BallWindow`, `DetailPopupWindow`, and `App.xaml.cs`.

---

## 4. Localization Guidelines (`Services/LocalizationService.cs`)

PulseOrb ships with a zero-dependency runtime bilingual engine (`L`):

- Never hardcode user-facing English or Chinese strings in `.xaml` code-behind or services—always resolve through `L.Get("Key")` or `L.Format("Key", args...)`.
- Every PR adding or changing UI copy **must update both `En` and `Zh` dictionaries** in `Services/LocalizationService.cs`.
- Any window or control presenting localized text should subscribe to `L.LanguageChanged` and refresh all labels, tooltips, and menu items immediately without requiring an app restart.

---

## 5. Engineering Standards

To preserve PulseOrb's ultra-lightweight, auditable footprint, all contributions must follow these rules:

1. **Zero Third-Party NuGet Packages & Zero `.sys` Drivers**: Rely exclusively on the .NET 6 Windows BCL and native Win32 / NTAPI / ETW calls.
2. **Strict Unmanaged Resource Disposal**: Every `OpenProcess`, `OpenProcessToken`, `Marshal.AllocHGlobal`, `ExtractIconEx` handle, and ETW session must be deterministically released via `try / finally` or `IDisposable`.
3. **Zero UI-Thread Blocking**: Process enumeration, temp file scans, RAM trimming, and icon extraction must stay off the WPF dispatcher thread.
4. **Low-Overhead Rendering**: Freeze static `Brush` / `Pen` / `StreamGeometry` instances; respect the dynamic 30–42fps throttle and drop to 0% CPU when idle.
5. **No Runtime Artifacts or Local Configs**: Never commit `speedball-config.json`, `dist/`, `bin/`, `obj/`, or `*.pdb` files (all ignored by `.gitignore`).

---

## 6. Issues & Pull Requests

### Filing an Issue

- **Bug Reports**: Include your Windows build (e.g., Windows 11 24H2), monitor count & DPI scaling, Standard vs. Admin mode, active theme/language/layout, and minimal reproduction steps.
- **Feature Proposals**: Describe the use case, expected behavior, and any relevant mockups or references.

### Submitting a Pull Request

1. Fork the repository and branch from `main` using a descriptive name (e.g., `feat/custom-boost-threshold`, `fix/etw-session-cleanup`).
2. Follow [Conventional Commits](https://www.conventionalcommits.org/) (e.g., `feat: add customizable high-load threshold`, `fix: prevent edge dock flicker across mixed-DPI monitors`).
3. Before opening your PR, verify that `Release` single-file publishing succeeds and manually test:
   - Single-click 4-way edge-adaptive panel positioning (multi-monitor & taskbar avoidance);
   - Double-click memory boost (sweep arc, 14 spark particles, spring drop-in, rolling counter, Toast);
   - Live `English` ↔ `简体中文` hot-switching via context menu and tray menu;
   - Edge docking / auto-hide, anti-misclick inline process termination, and Standard vs. Admin ETW fallback.
4. Include a concise summary of motivation and verification in your PR description, plus before/after screenshots for UI changes.
