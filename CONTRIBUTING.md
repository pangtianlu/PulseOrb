# 参与贡献指南 (Contributing to SpeedBall)

感谢你对 **PulseOrb / SpeedBall** 的关注！无论是修复 Bug、优化性能、改进交互细节，还是设计一套全新的全融合主题皮肤，都非常欢迎你的贡献。

---

## 1. 开发环境准备

- **操作系统**：Windows 10 (1809+) 或 Windows 11 (x64)
- **SDK**：[.NET 6.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)
- **IDE**：Visual Studio 2022、JetBrains Rider 或 VS Code（搭配 C# Dev Kit）

验证本地环境可以正常编译发布：

```powershell
dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

---

## 2. 项目目录结构说明

```text
SpeedBall/
├── .github/workflows/
│   └── release.yml                     # GitHub Actions 自动构建、打包与 Release 工作流
├── Controls/
│   ├── NetworkSparklineControl.cs      # 36 秒多风格网速图（SmoothArea / CrispLine / SteppedBar）
│   └── WaterOrbControl.cs              # 4 形态低开销核心监控球（30fps 节流绘制 + 加速动效）
├── Services/
│   ├── AppSettings.cs                  # speedball-config.json 持久化、进程白名单与免 UAC 计划任务自启
│   ├── MemoryCleanerService.cs         # EmptyWorkingSet + NtSetSystemInformation 内存与临时文件清理
│   ├── NativeMethods.cs                # Win32 / NTAPI / IP Helper P/Invoke 定义与特权提升
│   ├── ProcessNetworkTracker.cs        # 基于 Microsoft-Windows-Kernel-Network ETW 的零驱动单进程测速
│   └── SystemMonitorService.cs         # CPU / 内存 / 物理网卡网速 / 进程榜单后台异步采集与图标缓存
├── Themes/
│   └── ThemeManager.cs                 # 全融合主题皮肤注册表与动态资源热替换引擎
├── App.xaml / App.xaml.cs              # 程序入口、全局 DynamicResource、矢量图标库与动态托盘图标
├── BallWindow.xaml / .cs               # 主悬浮球窗口（3 形态、分区点击、贴边半隐藏、右键菜单、Toast）
├── DetailPopupWindow.xaml / .cs        # 详情监控控制台（曲线卡片、内存/网络双榜、防误触进程行内操作）
├── SpeedBall.csproj                    # .NET 6 Windows (WPF + WinForms) 项目文件，零第三方 NuGet
└── app.manifest                        # asInvoker 权限声明与 Windows 10/11 兼容性清单
```

---

## 3. 如何新增一套全融合主题皮肤

SpeedBall 的主题系统不是简单“换个背景色”，而是将 **色板、渐变、字体族、边框宽度、圆角半径、球体绘制形态、网速曲线风格** 统一联动。新增一套主题只需 4 步：

### Step 1：注册主题描述 (`Themes/ThemeManager.cs`)

在 `ThemeManager.Presets` 数组中追加新的 `ThemeDescriptor`：

```csharp
new ThemeDescriptor
{
    Id = "Nord",
    DisplayName = "北欧雾霭 · Nord",
    OrbStyle = OrbVisualStyle.MinimalRing, // 可复用现有枚举，或新增枚举并实现绘制
    ChartStyle = SparklineStyle.SmoothArea,
    IsLight = false
}
```

> **如需自定义全新球体形态或曲线画法**：
> - 在 `Themes/ThemeManager.cs` 扩展 `OrbVisualStyle` 或 `SparklineStyle` 枚举；
> - 在 `Controls/WaterOrbControl.cs` 的 `OnRender`、`OnAnimTick` 与 `GetStatusColors` 中新增对应渲染分支；
> - 在 `Controls/NetworkSparklineControl.cs` 的 `OnRender` 中新增对应曲线绘制方法。

### Step 2：补齐完整动态资源键 (`Themes/ThemeManager.cs`)

在 `ThemeManager.ApplyTheme(string themeId)` 的 `switch (desc.Id)` 中新增 `case` 分支，并使用内置辅助方法 `SetBrush` / `SetGradient` / `SetFont` / `SetRadius` / `SetThickness` 设置以下全部资源键（所有画刷会自动调用 `.Freeze()` 以保证跨帧渲染性能）：

- **表面与层级**：`SurfaceGlass`、`SurfacePanel`、`SurfaceCard`、`SurfaceCardAlt`、`SurfaceHover`、`MenuBg`、`MenuHover`、`OrbCoreBg`、`ToastBg`、`BarTrack`
- **边框与高光**：`BorderPrimary`、`BorderSubtle`、`BorderInnerGlow`、`CapsuleBorderWidth`
- **文字与语义色**：`TextPrimary`、`TextSecondary`、`TextMuted`、`OrbTextBrush`、`ToastText`、`DownAccent`、`UpAccent`、`BrandAccent`、`BrandAccentSoft`、`ActionDanger`、`ActionDangerBg`
- **渐变画刷**：`CapsuleBg`、`BoostBtnBg`
- **字体体系**：`UiFont`、`DisplayFont`、`MonoFont`
- **圆角曲率**：`CapsuleRadius`、`PanelRadius`、`CardRadius`

### Step 3：同步界面切换入口

1. **`BallWindow.xaml` & `BallWindow.xaml.cs`**：
   - 在右键菜单的「外观主题」子菜单新增 `MenuItem` 及其 `Click` 事件；
   - 在 `SyncMenuChecks()` 同步勾选态；
   - 在 `ApplyThemeVisuals(ThemeDescriptor theme)` 补充阴影深度、内高光不透明度与 `RocketGlow` 配色。
2. **`DetailPopupWindow.xaml` & `DetailPopupWindow.xaml.cs`**：
   - 在 Header 区域的主题色点栏新增一个 9px `ThemeDotBtn`（`Tag` 与 `ThemeDescriptor.Id` 一致）；
   - 在 `UpdateThemeSwatches` 中同步选中光环，并在 `UpdateConcentricRadii` 中配置与 `CardRadius` 协调的内层 Tab 圆角。
3. **`App.xaml.cs`**：
   - 在系统托盘右键「切换外观主题」子菜单中同步新增入口并更新 `Checked` 状态。

### Step 4：主题视觉自检清单

- 深浅主题下核心球数字、网速读数与进程列表在 `100%` / `125%` / `150%` DPI 下均清晰可读、无文字裁切；
- 内存占用低于 `62%`、处于 `62%~79%`、高于 `80%` 三个区间的警示色过渡自然；
- 切换主题后悬浮球、详情面板、网速曲线与右键菜单立即无闪烁刷新。

---

## 4. 工程红线与代码规范

为了保持 SpeedBall 极致轻量、安全可审计的定位，提交的代码请遵循以下约定：

1. **零第三方 NuGet 与零内核驱动**：优先使用 .NET 6 BCL 与 Windows 原生 Win32 / NTAPI / ETW，严禁引入 `.sys` 驱动或不必要的重型依赖包。
2. **非托管资源严格释放**：所有 `OpenProcess`、`OpenProcessToken`、`Marshal.AllocHGlobal`、`ExtractIconEx` 图标句柄与 ETW Session 必须在 `try / finally` 或 `IDisposable` 中可靠释放。
3. **UI 线程零阻塞**：进程枚举、磁盘临时文件遍历、内存清理及图标提取必须运行在后台线程，严禁在 WPF UI 线程执行同步耗时 I/O。
4. **图形渲染低开销**：静态 `Brush` / `StreamGeometry` 尽量调用 `.Freeze()`；动画遵守 30fps 节流或 WPF 原生硬件合成动画，避免空转拉高 CPU。
5. **不提交隐私与运行期产物**：切勿提交 `speedball-config.json`、`dist/`、`bin/`、`obj/`、`*.pdb` 等文件（均已在 `.gitignore` 中忽略）。

---

## 5. 提交 Issue 与 Pull Request

### 提交 Issue

- **Bug 反馈**：请附带 Windows 版本号（如 Windows 11 23H2）、DPI 缩放比例、是否以管理员运行、当前主题/悬浮形态及复现步骤。
- **功能建议 / 主题提案**：欢迎描述具体使用场景，若涉及视觉设计可附上配色 hex 或草图。

### 提交 Pull Request

1. Fork 本仓库，并从 `main` 拉取语义化分支（如 `feat/theme-nord`、`fix/etw-session-cleanup`）。
2. 提交信息建议遵循 [Conventional Commits](https://www.conventionalcommits.org/)（如 `feat: add Nord integrated theme`、`fix: prevent edge dock flicker on multi-monitor`）。
3. 发起 PR 前，请确认本地 `Release` 单文件发布通过，并实际运行测试：
   - 悬浮球三种形态切换、贴边吸附与滑出；
   - 点击释放内存、详情面板 0ms 展开与防误触行内结束进程；
   - 普通用户与管理员两种权限下的表现（含 ETW 优雅降级）。
4. 在 PR 描述中简要说明改动动机、验证结果；如涉及 UI 或主题变动，请附上前/后实机截图。
