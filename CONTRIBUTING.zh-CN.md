# 参与贡献指南

**[English](./CONTRIBUTING.md) | `简体中文`**

感谢你对 **PulseOrb**（`SpeedBall`）的关注！无论是修复 Bug、优化性能、打磨交互细节，还是完善双语文本，都非常欢迎你的贡献。

---

## 1. 开发环境准备

- **操作系统**：Windows 10 (1809+) 或 Windows 11（`x64`）
- **SDK**：[.NET 6.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)
- **IDE**：Visual Studio 2022、JetBrains Rider 或 VS Code（搭配 C# Dev Kit）

验证本地可以正常发布单文件成品（约 `~465 KB`）：

```powershell
dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

---

## 2. 项目目录结构

```text
SpeedBall/
├── .github/workflows/
│   └── release.yml                     # GitHub Actions 自动构建、打包与 Release 发布流水线
├── Assets/
│   └── app.ico                         # 7 档多分辨率定制高清应用图标
├── Controls/
│   ├── NetworkSparklineControl.cs      # 36 秒双通道实时网速曲线控件
│   └── WaterOrbControl.cs              # 低开销硬件加速核心球（动态 30–42fps 节流 + 两阶段加速动效）
├── Services/
│   ├── AppSettings.cs                  # speedball-config.json 持久化、进程白名单与免 UAC 计划任务自启
│   ├── AutoBoostScheduler.cs           # 高负载（≥82%）连续 3 次确认 + 5 分钟冷却自动释放调度器
│   ├── LocalizationService.cs          # 零依赖中英双语本地化引擎（L），支持系统检测与零重启热切换
│   ├── MemoryCleanerService.cs         # EmptyWorkingSet + NtSetSystemInformation 内存与临时文件清理
│   ├── NativeMethods.cs                # Win32 / NTAPI / IP Helper P/Invoke 定义与特权提升封装
│   ├── ProcessNetworkTracker.cs        # 基于 Microsoft-Windows-Kernel-Network ETW 的零驱动单进程测速
│   ├── SystemMonitorService.cs         # CPU / 内存 / 物理网卡网速 / 进程榜单后台异步采集与图标缓存
│   └── WindowVisualHelper.cs           # Win11 DWM 沉浸式深色模式、Alt+Tab 隐藏与高分矢量图标辅助
├── Themes/
│   └── ThemeManager.cs                 # 主题注册表与冻结 DynamicResource 动态热切换引擎
├── App.xaml / App.xaml.cs              # 程序入口、全局 DynamicResource、矢量图标库与动态托盘图标
├── BallWindow.xaml / .cs               # 主悬浮窗（3 形态、单击/双击交互、贴边半隐藏、右键菜单、Toast）
├── DetailPopupWindow.xaml / .cs        # 四向自适应监控控制台（曲线卡片、内存/网络双榜、行内防误触确认）
├── SpeedBall.csproj                    # .NET 6 Windows (WPF + WinForms) 项目文件，零第三方 NuGet
└── app.manifest                        # asInvoker 权限声明与 Windows 10/11 兼容性清单
```

---

## 3. 主题与视觉扩展机制

PulseOrb 采用与窗口逻辑解耦的冻结 `DynamicResource` 热切换机制管理外观：

- **`Themes/ThemeManager.cs`**：维护主题元数据（`ThemeDescriptor`），并在 `ApplyTheme(...)` 中统一注入画刷、渐变、字体、边框与圆角资源（静态画刷均通过 `.Freeze()` 冻结以降低渲染开销）。
- **`Controls/WaterOrbControl.cs`**：依据当前视觉样式（`OrbVisualStyle`）与动态资源驱动核心球绘制、30–42fps 动态节流动画、两阶段加速物理反馈，以及 `<62%` / `62%–79%` / `≥80%` 三段负载警示色过渡。
- **`Controls/NetworkSparklineControl.cs`**：按当前 `SparklineStyle` 与主题强调色绘制 36 秒实时网速曲线。
- **入口与本地化联动**：如需扩展新预设，只需在 `Services/LocalizationService.cs` 同步双语键（`Menu.Theme.*`），并在 `BallWindow`、`DetailPopupWindow` 与 `App.xaml.cs` 中挂载切换项。

---

## 4. 中英双语本地化规范 (`Services/LocalizationService.cs`)

PulseOrb 内置零依赖运行时本地化引擎（静态类 `L`）：

- 严禁在代码逻辑或菜单中硬编码可见中文/英文文案，统一通过 `L.Get("Key")` 或 `L.Format("Key", args...)` 读取；
- 任何新增或修改界面文案的 PR，**必须同步维护 `En` 与 `Zh` 两套词典**，确保中英文键名一一对应；
- 涉及多语言文本展示的窗口/菜单需订阅 `L.LanguageChanged`，保证用户切换语言时零重启实时刷新。

---

## 5. 工程红线与代码规范

为保持 PulseOrb 极致轻量、安全可审计的定位，提交代码请务必遵守以下约定：

1. **零第三方 NuGet 与零 `.sys` 内核驱动**：仅依赖 .NET 6 Windows BCL 与系统原生 Win32 / NTAPI / ETW，严禁引入内核驱动或重型外部包。
2. **非托管资源严格释放**：所有 `OpenProcess`、`OpenProcessToken`、`Marshal.AllocHGlobal`、`ExtractIconEx` 图标句柄与 ETW Session 必须在 `try / finally` 或 `IDisposable` 中可靠释放。
3. **UI 线程零阻塞**：进程枚举、临时目录遍历、内存释放与图标提取必须在后台线程执行，严禁阻塞 WPF UI 线程。
4. **图形渲染低开销**：静态 `Brush` / `Pen` / `StreamGeometry` 尽量 `.Freeze()`；动画遵守动态 30–42fps 节流，静止期回归 0% CPU。
5. **不提交隐私与运行期产物**：切勿提交 `speedball-config.json`、`dist/`、`bin/`、`obj/`、`*.pdb` 等文件（均已在 `.gitignore` 中忽略）。

---

## 6. 提交 Issue 与 Pull Request

### 提交 Issue

- **Bug 反馈**：请附带 Windows 版本号（如 Windows 11 24H2）、显示器数量与 DPI 缩放比例、是否以管理员运行、当前主题/语言/形态及复现步骤。
- **功能建议**：欢迎描述具体使用场景、预期效果及参考示意图。

### 提交 Pull Request

1. Fork 本仓库，并从 `main` 拉取语义化分支（如 `feat/custom-boost-threshold`、`fix/etw-session-cleanup`）。
2. 提交信息建议遵循 [Conventional Commits](https://www.conventionalcommits.org/)（如 `feat: add customizable high-load threshold`、`fix: prevent edge dock flicker on mixed-DPI monitors`）。
3. 发起 PR 前，请确认本地 `Release` 单文件发布通过，并实机验证：
   - 单击展开四向自适应监控控制台（多屏兼容、不遮挡任务栏）；
   - 双击释放内存（两阶段流光扫弧、14 颗微光粒子、弹簧回落、数字滚动与方向自适应 Toast）；
   - 右键菜单 / 托盘菜单零重启热切换 `English` ↔ `简体中文`；
   - 贴边半隐藏、防误触行内结束进程，以及普通用户与管理员模式下 ETW 降级/提权表现。
4. 在 PR 描述中简要说明改动动机与验证结果；涉及 UI 变化请附修改前后实机截图。
