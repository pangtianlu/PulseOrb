<div align="center">

# PulseOrb · SpeedBall

**轻量、零驱动、Fluent 风格的 Windows 桌面内存释放与单进程网速悬浮球**

[![.NET 6](https://img.shields.io/badge/.NET-6.0%20Windows-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%26%2011-0078D6?style=flat-square&logo=windows&logoColor=white)](https://github.com/pangtianlu/PulseOrb)
[![Zero Kernel Driver](https://img.shields.io/badge/Kernel%20Driver-Zero%20.sys-10B981?style=flat-square)](#security)
[![Single File](https://img.shields.io/badge/Binary-~465%20KB-0EA5E9?style=flat-square)](#quickstart)
[![License](https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square)](./LICENSE)

[核心特性](#features) · [主题皮肤](#themes) · [技术原理与安全](#security) · [快速开始](#quickstart) · [参与贡献](./CONTRIBUTING.md)

</div>

---

## 为什么做 PulseOrb / SpeedBall？

桌面加速球曾是 Windows 上最顺手的效率微件，但传统工具往往伴随着两类让人头疼的问题：

- **捆绑与打扰**：全家桶弹窗、后台驻留服务、静默推广与广告推荐。
- **驱动级风险**：为实现单进程测速或内存清理而注入第三方 `.sys` 内核过滤驱动，极易引发系统蓝屏（BSOD）、网络栈死锁或反作弊冲突。

**PulseOrb / SpeedBall** 选择回归原生与克制：**零第三方 NuGet 依赖、零 `.sys` 内核驱动、零联网遥测**，完全基于原生 **Win32 API + WPF + Windows ETW** 构建。单文件编译体积仅约 **465 KB**（含 7 档多分辨率定制矢量图标），既保留“随手一按释放内存、抬眼即见实时网速”的爽快感，又带来媲美现代 Fluent / macOS 桌面工具的视觉质感。

---

## 📸 实机预览

> 提示：将实机截图放入 `docs/screenshots/` 目录后，替换下方占位路径即可在 GitHub 主页直接展示。

| 悬浮球四套全融合主题（胶囊 / 圆球 / 迷你条） | 详情监控控制台（36 秒网速曲线 & 单进程榜） |
| :---: | :---: |
| *`docs/screenshots/themes-showcase.png`*<br><sub>（预留截图位：Obsidian / Frost / Hud / Aurora 四形态展示）</sub> | *`docs/screenshots/detail-panel.png`*<br><sub>（预留截图位：实时双通道曲线 + 防误触进程列表）</sub> |

---

<a id="features"></a>
## ✨ 核心特性一览

- **四套全融合主题皮肤**：内置 `Obsidian` / `Frost` / `Hud` / `Aurora` 四套完整视觉体系。切换皮肤不仅换色，还会同步替换**核心球绘制形态**（双层正弦水波 / 极简细圆环 / 24 段 HUD 雷达 / 旋转极光光环）、**字体族**、**边框线宽**、**圆角曲率**与**网速曲线画法**。
- **一键丝滑内存释放 + 粒子与波纹动效**：提供「双联胶囊 / 独立圆球 / 极简条」三种桌面形态。全模式统一 **单击展开 / 收起详情面板、双击立即释放内存**，伴随扩散双光圈、水波旋涡、矢量小火箭与微光粒子动效，并以方向自适应弹簧 Toast 实时反馈释放量。
- **四向自适应零卡顿控制台**：单击胶囊即时按所在象限智能向上 / 向下、左对齐 / 右对齐弹出，严格兼容多屏与高 DPI（125%–200%），绝不侵入任务栏。后台线程防重入异步预热并刷新进程、连接与图标，杜绝 UI 卡顿。
- **36 秒双通道实时网速曲线**：按秒采样并绘制近 36 秒上传/下载趋势图；自动过滤 `Clash` / `Mihomo` / `Wintun` / `Tailscale` / `WireGuard` / `Hyper-V` / `VMware` / `VirtualBox` 等虚拟或隧道网卡，避免代理环境下网速翻倍误算。
- **免驱动 ETW 单进程实时上传 / 下载网速**：直接调用 Windows 原生 `Microsoft-Windows-Kernel-Network` ETW 会话，精准统计每个 PID 的 TCPv4/TCPv6/UDPv4/UDPv6 实时字节率；非管理员模式下优雅降级为活跃连接数榜单，并支持在面板内一键提权解锁。
- **悬停才浮现的防误触行内结束进程**：同名多实例进程自动合并（展示 `×N` 徽标），无原生图标的系统后台服务自动渲染为 FNV-1a 莫兰迪首字母徽章。仅当鼠标悬停进程行时才浮现「打开文件位置」与「结束进程 `×`」幽灵图标；点击 `×` 后**就地展开红色「确认结束」胶囊**并自动暂停列表排序防跳行，3.5 秒未操作、移出该行或按 `Esc` 自动安全复位；系统核心与代理白名单进程默认锁定保护。
- **高负载自动静默释放**：当系统物理内存持续处于高占用区间时，自动在后台温和回收闲置工作集，防止系统掉帧卡死且不弹窗打扰。
- **贴边自动半隐藏与丝滑滑出**：将悬浮球拖至屏幕左、右或上边缘即可自动吸附，鼠标离开 650ms 后平滑缩入边沿半隐藏，鼠标靠近瞬间滑出。
- **开机免 UAC 自启**：在管理员模式下开启「开机自动启动」时，自动注册 Windows 登录计划任务（`ONLOGON` + `/RL HIGHEST`），开机静默启动并直接具备单进程 ETW 测速与深度内存清理能力，不再反复弹出 UAC 提示；普通用户模式下自动使用标准用户注册表 `HKCU\...\Run`。
- **轻量系统工具集**：支持安全清理 `%TEMP%` 与 `%WINDIR%\Temp` 中超过 10 分钟未被锁定的临时文件；系统托盘图标实时以绿/琥珀/红三色动态绘制当前内存百分比，双击托盘图标即可立即加速。

---

<a id="themes"></a>
## 🎨 四套全融合主题矩阵

| 主题 ID | 中文名称 | 视觉调性 | 球体结构 (`OrbVisualStyle`) | 字体体系 (`UiFont` / `DisplayFont` / `MonoFont`) | 边框与圆角语言 | 36 秒网速曲线 (`SparklineStyle`) |
| :--- | :--- | :---: | :--- | :--- | :--- | :--- |
| **`Obsidian`** | 暗夜黑曜石 · Liquid | 深色 | `LiquidGlass`：双层动态正弦液态水波 + 玻璃镜面高光 + 圆角进度外弧 | `Segoe UI Variable Text` / `Display` / `Cascadia Mono` | `1.0px` 通透微光灰白边<br>胶囊 `26` · 面板 `16` · 卡片 `11` | `SmoothArea`：平滑二次贝塞尔渐变面积曲线 |
| **`Frost`** | 冰川极简白 · Ring | 浅色 | `MinimalRing`：macOS / Apple Watch 风格高精度细圆弧环（平稳期近零重绘） | `Segoe UI Variable Text` / `Display` / `Segoe UI Variable Display` | `1.0px` 极细冷灰线 + 瓷白内高光<br>胶囊 `26` · 面板 `18` · 卡片 `12` | `CrispLine`：清爽极简双细线（下载微透填充） |
| **`Hud`** | 赛博仪表盘 · HUD | 深色 | `HudRadar`：24 段精密等分仪表刻度 + 持续旋转雷达扫描弧 | `Bahnschrift` / `Cascadia Mono` / `Cascadia Mono` | `1.2px` 锐利电光青边 + 机械小倒角<br>胶囊 `12` · 面板 `10` · 卡片 `7` | `SteppedBar`：极客等宽圆角柱状脉冲频谱 |
| **`Aurora`** | 深空极光紫 · Aurora | 深色 | `AuroraGlow`：深空曜紫柔和液面 + 紫粉双弧旋转极光光环 | `Segoe UI Variable Text` / `Display` / `Cascadia Mono` | `1.1px` 薰衣草紫微光边 + 大圆角<br>胶囊 `30` · 面板 `20` · 卡片 `14` | `SmoothArea`：平滑二次贝塞尔渐变面积曲线 |

> 核心球使用 30fps 节流渲染（`DispatcherTimer` 33ms），并在负载达到 `62%`（琥珀黄）与 `80%`（绯红）时自动平滑过渡警示色。

---

<a id="security"></a>
## 🛡️ 技术原理与安全隐私承诺

### 1. 内存释放原理（纯用户态 + Windows 原生 NT API）

- **用户态工作集安全裁剪**：遍历当前可访问的用户进程，以最小必要权限（`PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION`）调用 `psapi.dll!EmptyWorkingSet`，将进程长时间闲置的物理内存页归还给操作系统管理器。**不强杀任何进程，不丢失未保存数据**。
- **管理员级深度缓存清理**：当进程具备 `SeProfileSingleProcessPrivilege`（管理员模式）时，同步调用 `ntdll.dll!NtSetSystemInformation`，执行与 [Mem Reduct](https://github.com/henrypp/memreduct) 同源的原生内存列表指令：
  - `SystemMemoryListInformation (80)`：`MemoryEmptyWorkingSets` + `MemoryPurgeStandbyList`
  - `SystemFileCacheInformation (21)`：释放冗余系统文件缓存工作集
- **自身托管堆回收**：清理完成后同步执行自身 `GC.Collect` 与工作集整理，确保工具常驻内存极低。

### 2. 单进程实时网速原理（零驱动原生 ETW）

- 通过 `advapi32.dll` 原生 P/Invoke（`StartTrace` / `EnableTraceEx2` / `OpenTrace` / `ProcessTrace`）启动独立实时会话 `SpeedBall_PerProcNet_ETW`。
- 订阅 Windows 内建事件提供程序 `Microsoft-Windows-Kernel-Network`（GUID: `{7dd42a49-5329-4832-8dfd-43d979153a88}`），并**仅过滤 IPv4 (`0x10`) 与 IPv6 (`0x20`) 关键词**，在低优先级后台线程（`ThreadPriority.BelowNormal`）中只解析 Send/Recv 事件的 PID 与字节数。
- 当未以管理员身份运行时，不报错弹窗，自动降级为 `iphlpapi.dll`（`GetExtendedTcpTable` / `GetExtendedUdpTable`）统计各进程活跃连接数。

### 3. 安全与隐私承诺

| 承诺项 | 实现保障 |
| :--- | :--- |
| **零第三方 `.sys` 内核驱动** | 不安装、不注册任何内核驱动，绝不污染系统内核栈，彻底规避驱动蓝屏/死锁 |
| **零联网、零遥测、零广告** | 源码中无任何 HTTP/Socket 外部通信逻辑，无数据上报、无推广弹窗、无静默更新 |
| **零第三方 NuGet 依赖** | 仅依赖 .NET 6 Windows BCL 与系统原生 DLL，全部源码直观可审计 |
| **绿色便携单文件（约 260 KB）** | 单一可执行文件运行，所有设置与进程白名单均透明保存在同目录 `speedball-config.json` |

---

<a id="quickstart"></a>
## 🚀 快速开始与源码编译

### 运行环境

- **操作系统**：Windows 10 (1809+) 或 Windows 11（x64）
- **运行时**：[.NET 6.0 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0/runtime)（使用单文件依赖框架版本时需安装；若本机已有 .NET 6 桌面运行时可直接双击运行）

### 方式一：下载预编译 Release

1. 前往仓库的 [Releases](https://github.com/pangtianlu/PulseOrb/releases) 页面，下载最新 `PulseOrb-v*-win-x64.zip`。
2. 解压后直接运行 `SpeedBall.exe`，悬浮球默认出现在屏幕右上角。
3. 所有配置自动生成在同级目录 `speedball-config.json`，如需彻底卸载，直接关闭程序（取消开机自启）并删除文件夹即可。

### 方式二：源码编译与单文件发布

确保本地已安装 [.NET 6.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)：

```powershell
# 1. 克隆仓库并进入项目目录
git clone https://github.com/pangtianlu/PulseOrb.git
cd PulseOrb

# 2. 发布轻量单文件版本（依赖系统 .NET 6 桌面运行时，体积约 260 KB）
dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# （可选）若目标电脑未安装 .NET 6 Desktop Runtime，可构建独立自包含单文件：
# dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained true `
#   -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist-standalone
```

发布完成后，在 `dist\SpeedBall.exe` 即可获得单文件成品。

### 为什么部分功能需要管理员权限？安全吗？

程序清单（`app.manifest`）默认声明为 **`asInvoker`**（普通用户权限即可直接启动），**不会强制弹窗索取权限**。两种运行模式的能力边界完全透明：

| 功能模块 | 普通用户模式（默认） | 管理员模式（可选按需开启） |
| :--- | :---: | :---: |
| 悬浮球监控、36 秒全局网速曲线、4 套主题切换 | ✅ 完整支持 | ✅ 完整支持 |
| 用户态进程内存清理（`EmptyWorkingSet`）与垃圾清理 | ✅ 完整支持 | ✅ 完整支持 |
| 系统级 Standby List / File Cache 深度内存释放 | — | ✅ 解锁（需 `SeProfileSingleProcessPrivilege`） |
| 免驱动 ETW 单进程实时上传 / 下载网速 | 降级为活跃连接数 | ✅ 解锁（Windows 规定内核网络 ETW 会话需管理员） |
| 开机免 UAC 高权限计划任务自启 | 回退至 `HKCU\Run` | ✅ 解锁（注册 `ONLOGON` `/RL HIGHEST` 任务） |

> 你可以随时在网络榜单顶部的提示栏或悬浮球右键菜单点击 **「以管理员重启」** 按需提权，所有涉及提权的 API 调用均可直接在 [`Services/MemoryCleanerService.cs`](./Services/MemoryCleanerService.cs)、[`Services/ProcessNetworkTracker.cs`](./Services/ProcessNetworkTracker.cs) 与 [`Services/AppSettings.cs`](./Services/AppSettings.cs) 中逐行审计。

---

## ⌨️ 常用交互速查

| 操作 | 效果 |
| :--- | :--- |
| **单击悬浮胶囊 / 圆球** | 0ms 展开 / 收起详情控制台（四向自动适应屏幕边缘） |
| **双击悬浮胶囊 / 圆球** | 立即释放内存并播放流光与微光粒子动效 |
| **拖拽至左 / 右 / 上屏幕边缘** | 贴边吸附，静置后自动半隐藏，靠近滑出 |
| **右键悬浮球 / 双击系统托盘图标** | 切换形态、主题、置顶、贴边、自启 / 立即加速 |

---

## 🤝 参与贡献与开源协议

欢迎提交 Issue 反馈问题、提出新主题灵感或直接发起 Pull Request！在开始修改代码前，请先阅读 [CONTRIBUTING.md](./CONTRIBUTING.md) 了解目录结构与新增全融合主题皮肤的完整步骤。

本项目基于 [MIT License](./LICENSE) 开源。
