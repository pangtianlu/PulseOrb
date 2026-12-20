# Contributing to PulseOrb

**`English` | [简体中文](./CONTRIBUTING.zh-CN.md)**

Thank you for your interest in **PulseOrb** (`SpeedBall`)! Bug fixes, performance refinements, UI/UX polish, translations, and brand-new holistic themes are all warmly welcome.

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
│   ├── NetworkSparklineControl.cs      # 36s multi-style sparkline (SmoothArea / CrispLine / SteppedBar)
│   └── WaterOrbControl.cs              # 4-style hardware-accelerated core orb + two-phase boost physics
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
│   └── ThemeManager.cs                 # Holistic theme registry & frozen DynamicResource hot-swap engine
├── App.xaml / App.xaml.cs              # App entry point, global DynamicResources, vector icons & dynamic tray icon
├── BallWindow.xaml / .cs               # Main floating widget (3 modes, click/double-click, edge dock, Toast, menu)
├── DetailPopupWindow.xaml / .cs        # 4-way edge-adaptive monitor console (sparkline, process lists, inline confirm)
├── SpeedBall.csproj                    # .NET 6 Windows (WPF + WinForms) project — zero third-party NuGet packages
└── app.manifest                        # asInvoker execution level & Windows 10/11 compatibility manifest
```

---

## 3. Adding a Holistic Theme

PulseOrb themes coordinate **palette, gradients, typography, border thickness, corner radii, orb rendering geometry, and sparkline styling** as a single cohesive system. Adding a new theme takes four steps:

### Step 1: Register the Theme Descriptor (`Themes/ThemeManager.cs`)

Add a new `ThemeDescriptor` entry to `ThemeManager.Presets`:

```csharp
new ThemeDescriptor
{
    Id = "Nord",
    DisplayName = "Nord",
    OrbStyle = OrbVisualStyle.MinimalRing, // Reuse an existing style or add a new enum value
    ChartStyle = SparklineStyle.SmoothArea,
    IsLight = false
}
```

> **If introducing a new orb or sparkline renderer**:
> - Extend `OrbVisualStyle` or `SparklineStyle` in `Themes/ThemeManager.cs`;
> - Add corresponding render branches in `Controls/WaterOrbControl.cs` (`OnRender`, `OnAnimTick`, `GetStatusColors`);
> - Add corresponding drawing logic in `Controls/NetworkSparklineControl.cs` (`OnRender`).

### Step 2: Populate All Dynamic Resource Keys (`Themes/ThemeManager.cs`)

Add a `case` branch inside `ThemeManager.ApplyTheme(string themeId)` using `SetBrush`, `SetGradient`, `SetFont`, `SetRadius`, and `SetThickness` (all brushes are automatically frozen via `.Freeze()`):

- **Surfaces**: `SurfaceGlass`, `SurfacePanel`, `SurfaceCard`, `SurfaceCardAlt`, `SurfaceHover`, `MenuBg`, `MenuHover`, `OrbCoreBg`, `ToastBg`, `BarTrack`
- **Borders & Highlights**: `BorderPrimary`, `BorderSubtle`, `BorderInnerGlow`, `CapsuleBorderWidth`
- **Text & Semantic Accents**: `TextPrimary`, `TextSecondary`, `TextMuted`, `OrbTextBrush`, `ToastText`, `DownAccent`, `UpAccent`, `BrandAccent`, `BrandAccentSoft`, `ActionDanger`, `ActionDangerBg`
- **Gradients**: `CapsuleBg`, `BoostBtnBg`
- **Typography**: `UiFont`, `DisplayFont`, `MonoFont`
- **Corner Radii**: `CapsuleRadius`, `PanelRadius`, `CardRadius`

### Step 3: Wire Up UI Switchers & Bilingual Strings

1. **`Services/LocalizationService.cs`**: Add `Menu.Theme.<Id>` to both the `En` and `Zh` dictionaries.
2. **`BallWindow.xaml` & `BallWindow.xaml.cs`**: Add the theme `MenuItem`, sync its checked state in `SyncMenuChecks()`, and update shadow/glow styling in `ApplyThemeVisuals(ThemeDescriptor theme)`.
3. **`DetailPopupWindow.xaml` & `DetailPopupWindow.xaml.cs`**: Add a swatch button (`Tag` matching `ThemeDescriptor.Id`), update `UpdateThemeSwatches`, and align concentric tab radii in `UpdateConcentricRadii`.
4. **`App.xaml.cs`**: Mirror the new theme entry and checked state in the system tray context menu.

### Step 4: Visual Verification Checklist

- Crisp legibility and zero text clipping at `100%`, `125%`, `150%`, and `200%` DPI across both light and dark desktop wallpapers;
- Smooth semantic color transitions across `<62%` (normal), `62%–79%` (amber), and `≥80%` (crimson);
- Instant, flicker-free hot-switching across the floating orb, 4-way adaptive panel, sparkline, and context menus.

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
- **Feature / Theme Proposals**: Share the use case, and include color hex codes or mockups for visual proposals.

### Submitting a Pull Request

1. Fork the repository and branch from `main` using a descriptive name (e.g., `feat/theme-nord`, `fix/etw-session-cleanup`).
2. Follow [Conventional Commits](https://www.conventionalcommits.org/) (e.g., `feat: add Nord holistic theme`, `fix: prevent edge dock flicker across mixed-DPI monitors`).
3. Before opening your PR, verify that `Release` single-file publishing succeeds and manually test:
   - Single-click 4-way edge-adaptive panel positioning (multi-monitor & taskbar avoidance);
   - Double-click memory boost (sweep arc, 14 spark particles, spring drop-in, rolling counter, Toast);
   - Live `English` ↔ `简体中文` hot-switching via context menu and tray menu;
   - Edge docking / auto-hide, anti-misclick inline process termination, and Standard vs. Admin ETW fallback.
4. Include a concise summary of motivation and verification in your PR description, plus before/after screenshots for UI changes.
