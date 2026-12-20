<div align="center">

# PulseOrb

**轻量、零驱动、Fluent 风格的 Windows 桌面内存释放与单进程网速悬浮球**

**[English](./README.md) | `简体中文`**

[![.NET 6](https://img.shields.io/badge/.NET-6.0%20Windows-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%26%2011-0078D6?style=flat-square&logo=windows&logoColor=white)](https://github.com/pangtianlu/PulseOrb)
[![Zero Kernel Driver](https://img.shields.io/badge/Kernel%20Driver-Zero%20.sys-10B981?style=flat-square)](#security)
[![Single File](https://img.shields.io/badge/Binary-~465%20KB-0EA5E9?style=flat-square)](#quickstart)
[![Bilingual](https://img.shields.io/badge/UI-EN%20%2F%20%E4%B8%AD%E6%96%87-6366F1?style=flat-square)](#features)
[![License](https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square)](./LICENSE)

[核心特性](#features) · [主题矩阵](#themes) · [技术原理与安全](#security) · [快速开始](#quickstart) · [参与贡献](./CONTRIBUTING.zh-CN.md)

</div>

---

## 为什么做 PulseOrb？

桌面加速球曾是 Windows 上最顺手的效率微件，但传统工具往往伴随着两类令人头疼的问题：

- **捆绑与打扰**：全家桶弹窗、后台驻留服务、静默推广与遥测上报。
- **驱动级风险**：为实现单进程测速或内存清理而注入第三方 `.sys` 内核过滤驱动，极易引发系统蓝屏（BSOD）、网络栈死锁或反作弊冲突。

**PulseOrb**（`SpeedBall.exe`）选择回归原生与克制：**零第三方 NuGet 依赖、零 `.sys` 内核驱动、零联网遥测**，完全基于原生 **Win32 API + WPF + Windows ETW** 构建。单文件编译体积仅约 **~465 KB**（内置 7 档定制高清矢量图标），既保留“随手释放内存、抬眼即见实时网速”的爽快感，又带来媲美现代 macOS / Fluent 桌面工具的精致质感。

---

## 实机预览

> 将实机截图放入 `docs/screenshots/` 目录后，即可在 GitHub 仓库主页直接展示。

| 四套全融合主题（双联胶囊 · 独立圆球 · 极简条） | 实时监控控制台（36 秒网速曲线 & 单进程榜） |
| :---: | :---: |
| *`docs/screenshots/themes-showcase.png`*<br><sub>Obsidian · Frost · Hud · Aurora 四形态全览</sub> | *`docs/screenshots/detail-panel.png`*<br><sub>双通道实时曲线 + 防误触进程管理列表</sub> |

---

<a id="features"></a>
## 核心特性一览

- **内置中英双语界面（English / 简体中文）**  
  启动时自动跟随 Windows 系统显示语言，并支持在悬浮球右键菜单或系统托盘菜单中于 **跟随系统 / English / 简体中文** 之间**零重启热切换**。

- **四套全融合主题（`Obsidian` · `Frost` · `Hud` · `Aurora`）**  
  绝非简单换色。切换主题将联动整套视觉语言：**核心球绘制结构**（双层正弦液态玻璃 / 极简细圆环 / 24 段 HUD 雷达 / 深空双弧极光）、**字体体系**、**边框线宽与圆角曲率**，以及 **36 秒网速曲线画法**。

- **统一顺手的交互与物理级动效**  
  提供 **双联胶囊 / 独立圆球 / 极简条** 三种桌面形态，全模式操作完全一致：
  - **单击** 展开 / 收起 **四向自适应控制台**——完整支持多屏与 125%–200% 高 DPI，按所在象限自动向上/下、左/右弹出，绝不遮挡任务栏。
  - **双击** 立即释放内存——伴随 **两阶段高速流光扫弧**、**14 颗微光粒子迸发**、**阻尼弹簧水位回落**、**百分比数字滚动** 与 **方向自适应 Toast** 实时反馈释放量。

- **免驱动 ETW 单进程实时网速**  
  直连 Windows 原生 `Microsoft-Windows-Kernel-Network` ETW 实时会话，精准统计各 PID 的 TCPv4/TCPv6/UDPv4/UDPv6 上传与下载字节率。自动过滤 `Clash`、`Mihomo`、`Wintun`、`Tailscale`、`WireGuard`、`Hyper-V`、`VMware`、`VirtualBox` 等虚拟/隧道网卡，杜绝代理环境下网速双计。非管理员模式下优雅降级为活跃连接数榜单，并在面板内提供一键提权入口。

- **零干扰防误触进程列表**  
  平时列表保持 0 按钮纯净排版；鼠标悬停行时才浮现 **打开文件位置** 与 **结束进程（`×`）** 幽灵图标。点击 `×` 后**行内就地展开红色确认胶囊**并自动暂停列表重排防止跳行，3.5 秒未操作、鼠标移出或按 `Esc` 自动安全复位。同名多实例进程自动合并展示（`×N`），内置系统核心与代理白名单保护，无原生图标的后台服务自动渲染为 FNV-1a 莫兰迪首字母徽章。

- **智能守护与桌面人体工学**
  - **高负载自动释放（≥82%）**：需连续 3 次采样（约 3 秒）达到阈值且满足 5 分钟冷却期才温和触发，杜绝瞬时内存尖峰误触发或死循环清理。
  - **贴边自动半隐藏**：拖至屏幕左、右或上边缘自动吸附，鼠标移开 650ms 后平滑缩入边沿，靠近瞬间滑出。
  - **开机免 UAC 管理员自启**：在管理员模式下勾选「开机自动启动」时，自动注册原生 Windows 登录计划任务（`ONLOGON` + `/RL HIGHEST`），开机静默享有完整 ETW 测速与深度内存释放能力，不再反复弹出 UAC；普通模式下自动使用 `HKCU\...\Run`。
  - **临时垃圾清理 & 动态托盘图标**：安全清理 `%TEMP%` 与 `%WINDIR%\Temp` 中超过 10 分钟未被锁定的临时文件；托盘图标实时以绿 / 琥珀 / 绯红三色动态绘制当前内存占用率，双击即可加速。

---

<a id="themes"></a>
## 四套全融合主题矩阵

| 主题 ID | 调性 | 球体绘制 (`OrbVisualStyle`) | 字体体系 (`UiFont` / `DisplayFont` / `MonoFont`) | 边框与圆角语言 | 36 秒网速曲线 (`SparklineStyle`) |
| :--- | :---: | :--- | :--- | :--- | :--- |
| **`Obsidian`** | 深色 | `LiquidGlass`：双层正弦液态水波 + 月牙镜面高光 + 外环进度弧 | `Segoe UI Variable Text` / `Display` / `Cascadia Mono` | `1.0px` 通透微光描边<br>胶囊 `26` · 面板 `16` · 卡片 `11` | `SmoothArea`：平滑渐变面积曲线 |
| **`Frost`** | 浅色 | `MinimalRing`：瓷白玻璃盘 + 超细刻度轨与渐变圆弧（静息近零重绘） | `Segoe UI Variable Text` / `Display` / `Segoe UI Variable Display` | `1.0px` 极细冷灰边 + 瓷白内高光<br>胶囊 `26` · 面板 `18` · 卡片 `12` | `CrispLine`：极简清爽双细线（下载微透填充） |
| **`Hud`** | 深色 | `HudRadar`：24 段高精刻度 + 实时旋转扇形微光雷达 | `Bahnschrift` / `Cascadia Mono` / `Cascadia Mono` | `1.1px` 锐利电光青边 + 机械小倒角<br>胶囊 `12` · 面板 `10` · 卡片 `7` | `SteppedBar`：等宽圆角柱状脉冲频谱 |
| **`Aurora`** | 深色 | `AuroraGlow`：深空曜紫内腔 + 旋转紫粉双流光极光弧 | `Segoe UI Variable Text` / `Display` / `Cascadia Mono` | `1.1px` 薰衣草紫微光边 + 大圆角<br>胶囊 `30` · 面板 `20` · 卡片 `14` | `SmoothArea`：平滑极光渐变面积曲线 |

> 核心球采用 **30–42fps** 动态节流硬件渲染（静止期可降至 **0% CPU**），内存占用超过 **62%**（琥珀黄）与 **80%**（绯红）时平滑过渡警示色。

---

<a id="security"></a>
## 技术原理与安全隐私承诺

### 1. 内存释放原理（纯用户态 + Windows 原生 NT API）

- **安全裁剪用户态工作集**：以最小必要权限（`PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION`）调用 `psapi.dll!EmptyWorkingSet`，将闲置物理页安全交还操作系统管理。**绝不强杀任何应用，绝不丢失未保存数据。**
- **管理员深度缓存清理（可选）**：当具备 `SeProfileSingleProcessPrivilege` 时，调用 `ntdll.dll!NtSetSystemInformation`，执行与 [Mem Reduct](https://github.com/henrypp/memreduct) 同源的原生系统内存列表指令：
  - `SystemMemoryListInformation (80)`：`MemoryEmptyWorkingSets` + `MemoryPurgeStandbyList`
  - `SystemFileCacheInformation (21)`：释放冗余系统文件缓存工作集
- **自身极低占用**：每次清理完成后同步执行内部 `GC.Collect` 与自身工作集裁剪，保持极低常驻内存。

### 2. 单进程实时网速原理（零驱动原生 ETW）

- 通过 `advapi32.dll` 原生 P/Invoke（`StartTrace` / `EnableTraceEx2` / `OpenTrace` / `ProcessTrace`）启动独立实时会话 `SpeedBall_PerProcNet_ETW`。
- 订阅系统内建提供程序 `Microsoft-Windows-Kernel-Network`（GUID: `{7dd42a49-5329-4832-8dfd-43d979153a88}`），**仅开启 IPv4 (`0x10`) 与 IPv6 (`0x20`) 关键词过滤**，在 `ThreadPriority.BelowNormal` 后台线程中仅解析 Send/Recv 事件的 PID 与字节数。
- 未以管理员权限运行时不弹出报错，静默降级为 `iphlpapi.dll`（`GetExtendedTcpTable` / `GetExtendedUdpTable`）统计各进程活跃连接数。

### 3. 安全与隐私承诺

| 承诺项 | 实现保障 |
| :--- | :--- |
| **零第三方 `.sys` 内核驱动** | 不安装、不注册任何内核驱动，绝不污染内核栈，彻底规避驱动蓝屏或反作弊冲突 |
| **零联网、零遥测、零广告** | 源码中无任何 HTTP 或外部 Socket 通信逻辑，无数据上报、无广告弹窗、无静默更新 |
| **零第三方 NuGet 依赖** | 仅依赖 .NET 6 Windows BCL 与系统原生 DLL，源码精简直观、易于逐行审计 |
| **绿色便携单文件（~465 KB）** | 单一可执行文件随处运行，所有配置与白名单透明保存于同目录 `speedball-config.json` |

---

<a id="quickstart"></a>
## 快速开始与源码编译

### 运行环境

- **操作系统**：Windows 10 (1809+) 或 Windows 11（x64）
- **运行时**：[.NET 6.0 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0/runtime)（使用轻量框架依赖版本时需安装）

### 方式一：下载预编译 Release

1. 前往 [GitHub Releases](https://github.com/pangtianlu/PulseOrb/releases) 下载最新 `PulseOrb-v*-win-x64.zip`。
2. 解压后直接运行 `SpeedBall.exe`，悬浮球默认出现在屏幕右上角。
3. 所有配置保存在同级目录 `speedball-config.json`；如需彻底卸载，取消开机自启、退出程序并删除文件夹即可。

### 方式二：源码编译与单文件发布

确保已安装 [.NET 6.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/6.0)：

```powershell
# 1. 克隆仓库并进入目录
git clone https://github.com/pangtianlu/PulseOrb.git
cd PulseOrb

# 2. 发布轻量单文件版本（依赖系统 .NET 6 桌面运行时，约 ~465 KB）
dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# （可选）若目标设备未安装 .NET 6 Desktop Runtime，可构建独立自包含单文件：
# dotnet publish SpeedBall.csproj -c Release -r win-x64 --self-contained true `
#   -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist-standalone
```

发布完成后可在 `dist\SpeedBall.exe` 获取成品。

### 普通用户模式 vs 管理员模式

程序清单（`app.manifest`）默认声明为 **`asInvoker`**，**启动时不强制弹 UAC 索取权限**，两种模式能力边界完全透明：

| 功能模块 | 普通用户模式（默认） | 管理员模式（按需开启） |
| :--- | :---: | :---: |
| 悬浮球监控、36 秒全局网速曲线、4 套主题、中英双语切换 | ✅ 完整支持 | ✅ 完整支持 |
| 用户态工作集释放（`EmptyWorkingSet`）与临时文件清理 | ✅ 完整支持 | ✅ 完整支持 |
| 系统 Standby List / File Cache 深度释放（`NtSetSystemInformation`） | — | ✅ 解锁（需 `SeProfileSingleProcessPrivilege`） |
| 免驱动 ETW 单进程实时上传 / 下载网速 | 降级为活跃连接数 | ✅ 解锁（Windows 要求内核网络 ETW 具备管理员权限） |
| 开机免 UAC 高权限计划任务自启 | 回退至 `HKCU\...\Run` | ✅ 解锁（注册 `ONLOGON` `/RL HIGHEST` 计划任务） |

> 随时可在网络榜单顶部提示栏或右键菜单点击 **「以管理员重启」** 按需提权。全部提权与系统 API 调用均可在 [`Services/MemoryCleanerService.cs`](./Services/MemoryCleanerService.cs)、[`Services/ProcessNetworkTracker.cs`](./Services/ProcessNetworkTracker.cs) 与 [`Services/AppSettings.cs`](./Services/AppSettings.cs) 中逐行审计。

---

## 常用交互速查

| 操作 | 效果 |
| :--- | :--- |
| **单击悬浮胶囊 / 圆球 / 极简条** | 展开或收起四向自适应监控控制台 |
| **双击悬浮胶囊 / 圆球 / 极简条** | 立即释放内存并播放流光扫弧、14 颗微光粒子与 Toast 反馈 |
| **拖拽至屏幕左 / 右 / 上边缘** | 贴边吸附，静置自动半隐藏，鼠标靠近平滑滑出 |
| **右键悬浮球 / 双击系统托盘图标** | 切换形态、主题、语言、自动释放与开机自启 / 立即加速 |

---

## 参与贡献与开源协议

欢迎提交 Issue 反馈问题、提出新主题灵感、完善翻译或直接发起 Pull Request！开始前请先阅读 [CONTRIBUTING.zh-CN.md](./CONTRIBUTING.zh-CN.md)（[English](./CONTRIBUTING.md)）。

本项目基于 [MIT License](./LICENSE) 开源。
