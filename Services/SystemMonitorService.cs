using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpeedBall.Services;

public sealed class ProcessItemModel
{
    public int Pid { get; init; }
    public string Name { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public int InstanceCount { get; init; } = 1;
    public string FilePath { get; init; } = "";
    public long WorkingSetBytes { get; init; }
    public double MemoryRatio { get; init; } // 相对榜单最大项的归一化比例 (0..1)
    public double CpuPercent { get; init; }
    public int ConnectionCount { get; init; }
    public double DownBytesPerSec { get; init; }
    public double UpBytesPerSec { get; init; }
    public double TotalNetBytesPerSec => DownBytesPerSec + UpBytesPerSec;
    public bool HasLiveNetSpeed { get; init; }
    public string MemoryText => FormatBytes(WorkingSetBytes);
    public string CpuText => $"{CpuPercent:F1}%";
    public string ConnText => ConnectionCount > 0 ? L.Format("Proc.ConnCount", ConnectionCount) : L.Get("Proc.Local");
    public string NetDownText => $"↓ {SystemMonitorService.FormatSpeedCompact(DownBytesPerSec)}";
    public string NetUpText => $"↑ {SystemMonitorService.FormatSpeedCompact(UpBytesPerSec)}";
    public string NetSummaryText => HasLiveNetSpeed
        ? $"↓ {SystemMonitorService.FormatSpeedCompact(DownBytesPerSec)}  ↑ {SystemMonitorService.FormatSpeedCompact(UpBytesPerSec)}"
        : (ConnectionCount > 0 ? L.Format("Proc.ActiveConns", ConnectionCount) : L.Get("Proc.NoActiveConns"));
    public ImageSource? Icon { get; init; }
    public bool HasIcon => Icon != null;
    public string Monogram { get; init; } = "?";
    public string AvatarBgHex { get; init; } = "#FF5C728A";
    public bool IsProtected { get; init; }
    public bool CanKill => !IsProtected;
    public bool HasFilePath => !string.IsNullOrWhiteSpace(FilePath);

    public static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes} B";
    }
}

public sealed class SystemSnapshot
{
    public int MemoryPercent { get; init; }
    public ulong UsedMemBytes { get; init; }
    public ulong TotalMemBytes { get; init; }
    public double CpuPercent { get; init; }
    public double DownBytesPerSec { get; init; }
    public double UpBytesPerSec { get; init; }
    public int ProcessCount { get; init; }
    public string ActiveAdapterName { get; init; } = "";
    public IReadOnlyList<double> DownHistory { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> UpHistory { get; init; } = Array.Empty<double>();
}

public sealed class SystemMonitorService : IDisposable
{
    // 柔和低饱和莫兰迪调色板（兼顾深色与浅色冰川白主题的白色文字对比度）
    private static readonly string[] MorandiPalette =
    {
        "#FF5C728A", // 雾霾蓝
        "#FF627A70", // 莫兰迪绿
        "#FF7B688C", // 烟熏紫
        "#FF8A6B60", // 陶土棕
        "#FF557884", // 青瓷蓝
        "#FF77705E", // 暖卡其
        "#FF8C6575", // 干枯玫瑰
        "#FF5B6986", // 暮色靛
        "#FF5D7B75", // 松烟青
        "#FF826F5C", // 燕麦棕
        "#FF6B6886", // 灰丁香
        "#FF637680"  // 冰川灰
    };

    // System32 / SysWOW64 中自带简陋旧图标或纯无界面后台服务的系统二进制，统一使用莫兰迪首字母徽章
    private static readonly HashSet<string> GenericSystemBinaries = new(StringComparer.OrdinalIgnoreCase)
    {
        "svchost", "conhost", "cmd", "powershell", "pwsh", "dllhost", "rundll32",
        "taskhostw", "sihost", "ctfmon", "fontdrvhost", "audiodg", "dwm", "csrss",
        "lsass", "services", "smss", "wininit", "winlogon", "spoolsv", "WmiPrvSE",
        "SearchIndexer", "SearchProtocolHost", "SearchFilterHost", "RuntimeBroker",
        "backgroundTaskHost", "ApplicationFrameHost", "dasHost", "CompPkgSrv",
        "SecurityHealthService", "SecurityHealthSystray", "MoUsoCoreWorker",
        "TiWorker", "TrustedInstaller", "msiexec", "wsl", "wslhost", "vmmem",
        "vmmemWSL", "smartscreen", "OpenConsole", "Locator", "lsaiso", "LsaIso",
        "SgrmBroker", "Memory Compression", "Registry", "Idle", "System",
        "WUDFHost", "unsecapp", "sppsvc", "msdtc", "AggregatorHost", "TextInputHost",
        "ShellExperienceHost", "StartMenuExperienceHost", "LockApp", "Widgets",
        "WidgetService", "SearchHost", "SystemSettingsBroker", "UserOOBEBroker",
        "PhoneExperienceHost", "CrossDeviceService", "msedgewebview2"
    };

    private readonly ProcessNetworkTracker _netTracker = new();
    private long _lastRx;
    private long _lastTx;
    private DateTime _lastNetTime = DateTime.MinValue;
    private string _lastAdapterGroup = "";

    private ulong _lastIdleTime;
    private ulong _lastKernelTime;
    private ulong _lastUserTime;

    private const int HistoryCapacity = 36;
    private readonly Queue<double> _downHistory = new(HistoryCapacity);
    private readonly Queue<double> _upHistory = new(HistoryCapacity);

    private readonly Dictionary<int, (TimeSpan Cpu, DateTime Time)> _procCpuPrev = new();
    private readonly Dictionary<int, (string ProcName, string Path, string Desc)> _pidMetaCache = new();
    private readonly ConcurrentDictionary<string, ImageSource?> _iconCache = new(StringComparer.OrdinalIgnoreCase);

    private readonly object _basicSyncLock = new();
    private readonly object _captureSyncLock = new();
    private readonly object _cacheLock = new();
    private (List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet)? _lastCachedLists;
    private Task<(List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet)>? _inFlightCapture;

    public bool IsPerProcessNetActive => _netTracker.IsActive;
    public string PerProcessNetStatus => _netTracker.StatusNote;

    /// <summary>
    /// 线程安全的最近一次采集结果缓存，供弹窗 0ms 瞬开直接绑定，避免等待进程枚举。
    /// </summary>
    public (List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet)? LastCachedLists
    {
        get
        {
            lock (_cacheLock)
                return _lastCachedLists;
        }
    }

    public SystemMonitorService()
    {
        // 不再预填 36 个假 0，交由采样自然增长，避免启动初期曲线前 35 点拉平末尾突兀尖刺
        _netTracker.Start();
    }

    public void Dispose() => _netTracker.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    private struct PERFORMANCE_INFORMATION
    {
        public uint cb;
        public UIntPtr CommitTotal;
        public UIntPtr CommitLimit;
        public UIntPtr CommitPeak;
        public UIntPtr PhysicalTotal;
        public UIntPtr PhysicalAvailable;
        public UIntPtr SystemCache;
        public UIntPtr KernelTotal;
        public UIntPtr KernelPaged;
        public UIntPtr KernelNonpaged;
        public UIntPtr PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(ref PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[]? phiconLarge, IntPtr[]? phiconSmall, uint nIcons);

    public SystemSnapshot CaptureBasicSnapshot()
    {
        var mem = new NativeMethods.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>() };
        NativeMethods.GlobalMemoryStatusEx(ref mem);
        ulong used = mem.ullTotalPhys > mem.ullAvailPhys ? mem.ullTotalPhys - mem.ullAvailPhys : 0;

        // 随 1s 心跳定期排空 ETW 单进程累计桶，防止弹窗长期未打开时词典堆积或首次打开显示数小时均值
        if (_netTracker.IsActive)
        {
            _netTracker.SampleRates();
        }

        double cpuPct;
        double down;
        double up;
        string adapterLabel;
        double[] downSnapshot;
        double[] upSnapshot;

        lock (_basicSyncLock)
        {
            cpuPct = SampleTotalCpu();
            (down, up, adapterLabel) = SampleNetworkSpeed();

            _downHistory.Enqueue(down);
            if (_downHistory.Count > HistoryCapacity) _downHistory.Dequeue();
            _upHistory.Enqueue(up);
            if (_upHistory.Count > HistoryCapacity) _upHistory.Dequeue();

            downSnapshot = _downHistory.ToArray();
            upSnapshot = _upHistory.ToArray();
        }

        return new SystemSnapshot
        {
            MemoryPercent = (int)mem.dwMemoryLoad,
            UsedMemBytes = used,
            TotalMemBytes = mem.ullTotalPhys,
            CpuPercent = cpuPct,
            DownBytesPerSec = down,
            UpBytesPerSec = up,
            ProcessCount = GetFastProcessCount(),
            ActiveAdapterName = adapterLabel,
            DownHistory = downSnapshot,
            UpHistory = upSnapshot
        };
    }

    private static int GetFastProcessCount()
    {
        try
        {
            uint size = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>();
            var pi = new PERFORMANCE_INFORMATION { cb = size };
            if (GetPerformanceInfo(ref pi, size) && pi.ProcessCount > 0)
                return (int)pi.ProcessCount;
        }
        catch { }

        try
        {
            var procs = Process.GetProcesses();
            int count = procs.Length;
            foreach (var p in procs) p.Dispose();
            return count;
        }
        catch
        {
            return 0;
        }
    }

    private double SampleTotalCpu()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user))
            return 0;

        ulong uIdle = (ulong)idle;
        ulong uKernel = (ulong)kernel;
        ulong uUser = (ulong)user;

        if ((_lastKernelTime == 0 && _lastUserTime == 0)
            || uIdle < _lastIdleTime
            || uKernel < _lastKernelTime
            || uUser < _lastUserTime)
        {
            _lastIdleTime = uIdle;
            _lastKernelTime = uKernel;
            _lastUserTime = uUser;
            return 0;
        }

        ulong dIdle = uIdle - _lastIdleTime;
        ulong dKernel = uKernel - _lastKernelTime;
        ulong dUser = uUser - _lastUserTime;

        _lastIdleTime = uIdle;
        _lastKernelTime = uKernel;
        _lastUserTime = uUser;

        ulong total = dKernel + dUser;
        if (total == 0 || dIdle >= total) return 0;
        double busy = (total - dIdle) * 100.0 / total;
        return Math.Clamp(busy, 0, 100);
    }

    private (double Down, double Up, string Label) SampleNetworkSpeed()
    {
        try
        {
            var allNics = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                            && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .ToList();

            static bool IsVirtualOrTunnel(NetworkInterface n)
            {
                string d = (n.Description + " " + n.Name).ToLowerInvariant();
                return d.Contains("wintun") || d.Contains("mihomo") || d.Contains("clash")
                       || d.Contains("tailscale") || d.Contains("vethernet") || d.Contains("hyper-v")
                       || d.Contains("vmware") || d.Contains("virtualbox") || d.Contains("wireguard")
                       || d.Contains("tap-") || d.Contains("tun") || d.Contains("loopback")
                       || d.Contains("bluetooth") || d.Contains("meta tunnel");
            }

            var physicalNics = allNics.Where(n => !IsVirtualOrTunnel(n)).ToList();
            var targetNics = physicalNics.Count > 0 ? physicalNics : allNics;

            long rx = 0, tx = 0;
            var names = new List<string>();
            foreach (var nic in targetNics)
            {
                try
                {
                    var st = nic.GetIPStatistics();
                    rx += st.BytesReceived;
                    tx += st.BytesSent;
                    names.Add(nic.Name);
                }
                catch { }
            }

            string groupKey = string.Join("+", names);
            var now = DateTime.UtcNow;
            double down = 0, up = 0;

            if (_lastNetTime != DateTime.MinValue && groupKey == _lastAdapterGroup)
            {
                double secs = (now - _lastNetTime).TotalSeconds;
                if (secs > 0.2)
                {
                    down = Math.Max(0, (rx - _lastRx) / secs);
                    up = Math.Max(0, (tx - _lastTx) / secs);
                }
            }

            _lastRx = rx;
            _lastTx = tx;
            _lastNetTime = now;
            _lastAdapterGroup = groupKey;
            return (down, up, names.Count > 0 ? string.Join(" / ", names) : L.Get("Net.Disconnected"));
        }
        catch
        {
            return (0, 0, L.Get("Net.Unknown"));
        }
    }

    /// <summary>
    /// 后台异步采集进程内存与实时网速排行（内置并发防重入：若已有采集中任务则复用该 Task，绝不阻塞 UI 线程）。
    /// </summary>
    public Task<(List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet)> CaptureProcessListsAsync(HashSet<string> whitelist)
    {
        var wlSnapshot = new HashSet<string>(whitelist, StringComparer.OrdinalIgnoreCase);

        lock (_cacheLock)
        {
            if (_inFlightCapture != null && !_inFlightCapture.IsCompleted)
                return _inFlightCapture;

            _inFlightCapture = Task.Run(() => CaptureProcessLists(wlSnapshot));
            return _inFlightCapture;
        }
    }

    public (List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet) CaptureProcessLists(HashSet<string> whitelist)
    {
        (List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet) result;
        lock (_captureSyncLock)
        {
            result = CaptureProcessListsCore(whitelist);
        }

        lock (_cacheLock)
        {
            _lastCachedLists = result;
        }

        return result;
    }

    private sealed class RawProcessSample
    {
        public int Pid;
        public string Name = "";
        public string DisplayName = "";
        public string FilePath = "";
        public long WorkingSetBytes;
        public double CpuPercent;
        public int ConnectionCount;
        public double DownBytesPerSec;
        public double UpBytesPerSec;
        public bool IsProtected;
    }

    private (List<ProcessItemModel> TopMem, List<ProcessItemModel> TopNet) CaptureProcessListsCore(HashSet<string> whitelist)
    {
        var connMap = GetProcessConnectionCounts();
        var netRates = _netTracker.SampleRates();
        bool hasLiveSpeed = _netTracker.IsActive;
        var now = DateTime.UtcNow;
        int cores = Math.Max(1, Environment.ProcessorCount);
        var samples = new List<RawProcessSample>(256);
        var alivePids = new HashSet<int>();

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                int pid = p.Id;
                if (pid <= 4) continue;
                alivePids.Add(pid);

                string procName = p.ProcessName;
                long ws = p.WorkingSet64;

                // 按 PID + 进程名校验元数据缓存，防止 Windows 快速复用 PID 后错用旧进程路径、描述或 CPU 基准
                bool metaHit = _pidMetaCache.TryGetValue(pid, out var meta)
                               && string.Equals(meta.ProcName, procName, StringComparison.OrdinalIgnoreCase);
                if (!metaHit)
                {
                    _procCpuPrev.Remove(pid);
                    string path = "";
                    string desc = "";
                    try
                    {
                        var mod = p.MainModule;
                        path = mod?.FileName ?? "";
                        desc = mod?.FileVersionInfo?.FileDescription ?? "";
                    }
                    catch { }
                    meta = (procName, path, desc);
                    _pidMetaCache[pid] = meta;
                }

                double cpuPct = 0;
                try
                {
                    var totalCpu = p.TotalProcessorTime;
                    if (_procCpuPrev.TryGetValue(pid, out var prev))
                    {
                        double dtMs = (now - prev.Time).TotalMilliseconds;
                        if (dtMs > 200)
                        {
                            double dCpuMs = (totalCpu - prev.Cpu).TotalMilliseconds;
                            cpuPct = Math.Clamp(dCpuMs / (dtMs * cores) * 100.0, 0, 100);
                        }
                    }
                    _procCpuPrev[pid] = (totalCpu, now);
                }
                catch { }

                string display = !string.IsNullOrWhiteSpace(meta.Desc) ? meta.Desc.Trim() : procName;
                if (display.Length > 26) display = display[..26] + "…";

                connMap.TryGetValue(pid, out int conns);
                netRates.TryGetValue(pid, out var rate);
                bool isProt = whitelist.Contains(procName);

                samples.Add(new RawProcessSample
                {
                    Pid = pid,
                    Name = procName,
                    DisplayName = display,
                    FilePath = meta.Path,
                    WorkingSetBytes = ws,
                    CpuPercent = cpuPct,
                    ConnectionCount = conns,
                    DownBytesPerSec = rate.Down,
                    UpBytesPerSec = rate.Up,
                    IsProtected = isProt
                });
            }
            catch { }
            finally { p.Dispose(); }
        }

        // 清理已退出进程的 CPU 与元数据缓存
        foreach (var oldPid in _procCpuPrev.Keys.Where(k => !alivePids.Contains(k)).ToList())
            _procCpuPrev.Remove(oldPid);
        foreach (var oldPid in _pidMetaCache.Keys.Where(k => !alivePids.Contains(k)).ToList())
            _pidMetaCache.Remove(oldPid);

        var rawGrouped = samples
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var leader = g.OrderByDescending(x => x.WorkingSetBytes).First();
                string bestPath = !string.IsNullOrWhiteSpace(leader.FilePath)
                    ? leader.FilePath
                    : (g.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.FilePath))?.FilePath ?? "");
                return new
                {
                    Leader = leader,
                    BestPath = bestPath,
                    Count = g.Count(),
                    SumWs = g.Sum(x => x.WorkingSetBytes),
                    SumCpu = Math.Min(100, g.Sum(x => x.CpuPercent)),
                    SumConn = g.Sum(x => x.ConnectionCount),
                    SumDown = g.Sum(x => x.DownBytesPerSec),
                    SumUp = g.Sum(x => x.UpBytesPerSec)
                };
            })
            .ToList();

        long maxWs = Math.Max(1, rawGrouped.Max(x => (long?)x.SumWs) ?? 1);
        double maxSpeed = Math.Max(1024.0, rawGrouped.Max(x => (double?)(x.SumDown + x.SumUp)) ?? 1024.0);
        int maxConn = Math.Max(1, rawGrouped.Max(x => (int?)x.SumConn) ?? 1);

        // 仅对 Top 12 榜单项解析冻结图标，彻底降低开销
        var topMem = rawGrouped
            .OrderByDescending(x => x.SumWs)
            .Take(12)
            .Select(x => new ProcessItemModel
            {
                Pid = x.Leader.Pid,
                Name = x.Leader.Name,
                DisplayName = x.Leader.DisplayName,
                InstanceCount = x.Count,
                FilePath = x.BestPath,
                WorkingSetBytes = x.SumWs,
                MemoryRatio = Math.Clamp((double)x.SumWs / maxWs, 0.04, 1.0),
                CpuPercent = x.SumCpu,
                ConnectionCount = x.SumConn,
                DownBytesPerSec = x.SumDown,
                UpBytesPerSec = x.SumUp,
                HasLiveNetSpeed = hasLiveSpeed,
                Icon = GetCachedIcon(x.BestPath, x.Leader.Name),
                Monogram = ComputeMonogram(x.Leader.DisplayName, x.Leader.Name),
                AvatarBgHex = ComputeAvatarHex(x.Leader.Name),
                IsProtected = x.Leader.IsProtected
            })
            .ToList();

        var topNet = rawGrouped
            .Where(x => x.SumDown + x.SumUp >= 1 || x.SumConn > 0)
            .OrderByDescending(x => hasLiveSpeed ? (x.SumDown + x.SumUp) : 0)
            .ThenByDescending(x => x.SumConn)
            .ThenByDescending(x => x.SumWs)
            .Take(12)
            .Select(x =>
            {
                double totalRate = x.SumDown + x.SumUp;
                double ratio = hasLiveSpeed
                    ? (totalRate >= 1 ? Math.Clamp(totalRate / maxSpeed, 0.06, 1.0) : 0.0)
                    : Math.Clamp((double)x.SumConn / maxConn, 0.05, 1.0);

                return new ProcessItemModel
                {
                    Pid = x.Leader.Pid,
                    Name = x.Leader.Name,
                    DisplayName = x.Leader.DisplayName,
                    InstanceCount = x.Count,
                    FilePath = x.BestPath,
                    WorkingSetBytes = x.SumWs,
                    MemoryRatio = ratio,
                    CpuPercent = x.SumCpu,
                    ConnectionCount = x.SumConn,
                    DownBytesPerSec = x.SumDown,
                    UpBytesPerSec = x.SumUp,
                    HasLiveNetSpeed = hasLiveSpeed,
                    Icon = GetCachedIcon(x.BestPath, x.Leader.Name),
                    Monogram = ComputeMonogram(x.Leader.DisplayName, x.Leader.Name),
                    AvatarBgHex = ComputeAvatarHex(x.Leader.Name),
                    IsProtected = x.Leader.IsProtected
                };
            })
            .ToList();

        return (topMem, topNet);
    }

    private static Dictionary<int, int> GetProcessConnectionCounts()
    {
        const uint ERROR_INSUFFICIENT_BUFFER = 122;
        var map = new Dictionary<int, int>();

        try
        {
            int buffSize = 0;
            NativeMethods.GetExtendedTcpTable(IntPtr.Zero, ref buffSize, false, 2, 5, 0);
            for (int attempt = 0; attempt < 3 && buffSize > 0; attempt++)
            {
                int allocSize = buffSize + 4096;
                IntPtr ptr = Marshal.AllocHGlobal(allocSize);
                try
                {
                    int reqSize = allocSize;
                    uint status = NativeMethods.GetExtendedTcpTable(ptr, ref reqSize, false, 2, 5, 0);
                    if (status == 0)
                    {
                        int num = Marshal.ReadInt32(ptr);
                        int rowSize = Marshal.SizeOf<NativeMethods.MIB_TCPROW_OWNER_PID>();
                        if (num > 0 && 4L + (long)num * rowSize <= allocSize)
                        {
                            IntPtr rowPtr = IntPtr.Add(ptr, 4);
                            for (int i = 0; i < num; i++)
                            {
                                var row = Marshal.PtrToStructure<NativeMethods.MIB_TCPROW_OWNER_PID>(rowPtr);
                                if (row.owningPid > 4 && (row.state == 5 || row.state == 3 || row.state == 4))
                                {
                                    int pid = (int)row.owningPid;
                                    map[pid] = map.TryGetValue(pid, out int c) ? c + 1 : 1;
                                }
                                rowPtr = IntPtr.Add(rowPtr, rowSize);
                            }
                        }
                        break;
                    }
                    if (status != ERROR_INSUFFICIENT_BUFFER) break;
                    buffSize = reqSize;
                }
                finally { Marshal.FreeHGlobal(ptr); }
            }
        }
        catch { }

        try
        {
            int buffSize = 0;
            NativeMethods.GetExtendedUdpTable(IntPtr.Zero, ref buffSize, false, 2, 1, 0);
            for (int attempt = 0; attempt < 3 && buffSize > 0; attempt++)
            {
                int allocSize = buffSize + 4096;
                IntPtr ptr = Marshal.AllocHGlobal(allocSize);
                try
                {
                    int reqSize = allocSize;
                    uint status = NativeMethods.GetExtendedUdpTable(ptr, ref reqSize, false, 2, 1, 0);
                    if (status == 0)
                    {
                        int num = Marshal.ReadInt32(ptr);
                        int rowSize = Marshal.SizeOf<NativeMethods.MIB_UDPROW_OWNER_PID>();
                        if (num > 0 && 4L + (long)num * rowSize <= allocSize)
                        {
                            IntPtr rowPtr = IntPtr.Add(ptr, 4);
                            for (int i = 0; i < num; i++)
                            {
                                var row = Marshal.PtrToStructure<NativeMethods.MIB_UDPROW_OWNER_PID>(rowPtr);
                                if (row.owningPid > 4)
                                {
                                    int pid = (int)row.owningPid;
                                    map[pid] = map.TryGetValue(pid, out int c) ? c + 1 : 1;
                                }
                                rowPtr = IntPtr.Add(rowPtr, rowSize);
                            }
                        }
                        break;
                    }
                    if (status != ERROR_INSUFFICIENT_BUFFER) break;
                    buffSize = reqSize;
                }
                finally { Marshal.FreeHGlobal(ptr); }
            }
        }
        catch { }

        return map;
    }

    /// <summary>
    /// 仅提取具备真实内嵌图标资源的应用图标；无路径、无内嵌图标、或 System32/SysWOW64 命令行/服务进程返回 null，
    /// 由前端渲染为精致圆角莫兰迪首字母徽章，彻底杜绝难看的 Windows 默认白框蓝顶图标。
    /// </summary>
    private ImageSource? GetCachedIcon(string path, string procName)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (GenericSystemBinaries.Contains(procName)) return null;

        if (_iconCache.Count > 512)
        {
            _iconCache.Clear();
        }

        return _iconCache.GetOrAdd(path, p =>
        {
            try
            {
                if (!File.Exists(p)) return null;

                // System32 / SysWOW64 / WinSxS 下的控制台、宿主与后台服务通常无现代图标，优先使用首字母徽章
                if (IsSystemDirectoryPath(p) && ShouldSkipSystemDirIcon(p))
                    return null;

                // 使用 ExtractIconEx(index=-1) 精确检测可执行文件内嵌图标数量：0 或 UINT_MAX(失败) 直接返回 null
                uint iconCount = ExtractIconEx(p, -1, null, null, 0);
                if (iconCount == 0 || iconCount == uint.MaxValue) return null;

                IntPtr[] large = new IntPtr[1];
                IntPtr[] small = new IntPtr[1];
                uint extracted = ExtractIconEx(p, 0, large, small, 1);
                try
                {
                    if (extracted == 0 || extracted == uint.MaxValue) return null;
                    IntPtr hIcon = large[0] != IntPtr.Zero ? large[0] : small[0];
                    if (hIcon == IntPtr.Zero) return null;

                    var src = Imaging.CreateBitmapSourceFromHIcon(
                        hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    // 后台线程创建的 BitmapSource 必须成功 Freeze 后才能跨线程交付 UI，否则退回 null 由首字母徽章兜底
                    if (!src.CanFreeze) return null;
                    src.Freeze();
                    return src;
                }
                finally
                {
                    if (large[0] != IntPtr.Zero) NativeMethods.DestroyIcon(large[0]);
                    if (small[0] != IntPtr.Zero) NativeMethods.DestroyIcon(small[0]);
                }
            }
            catch
            {
                return null;
            }
        });
    }

    private static bool IsSystemDirectoryPath(string path)
    {
        return path.Contains(@"\Windows\System32\", StringComparison.OrdinalIgnoreCase)
               || path.Contains(@"\Windows\SysWOW64\", StringComparison.OrdinalIgnoreCase)
               || path.Contains(@"\Windows\WinSxS\", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ShouldSkipSystemDirIcon(string path)
    {
        string fileName = Path.GetFileNameWithoutExtension(path);
        if (GenericSystemBinaries.Contains(fileName)) return true;

        // 常见后台宿主/服务/命令行工具后缀特征
        return fileName.EndsWith("Host", StringComparison.OrdinalIgnoreCase)
               || fileName.EndsWith("Broker", StringComparison.OrdinalIgnoreCase)
               || fileName.EndsWith("Service", StringComparison.OrdinalIgnoreCase)
               || fileName.EndsWith("Svc", StringComparison.OrdinalIgnoreCase);
    }

    public static string ComputeMonogram(string displayName, string procName)
    {
        string source = !string.IsNullOrWhiteSpace(displayName) ? displayName.Trim() : procName.Trim();
        foreach (char ch in source)
        {
            if (char.IsLetterOrDigit(ch))
                return char.ToUpperInvariant(ch).ToString();
        }
        return string.IsNullOrWhiteSpace(procName) ? "•" : char.ToUpperInvariant(procName[0]).ToString();
    }

    public static string ComputeAvatarHex(string procName)
    {
        string key = (procName ?? "").Trim().ToLowerInvariant();
        // FNV-1a 32-bit 稳定哈希，保证跨重启配色一致
        uint hash = 2166136261u;
        foreach (char c in key)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return MorandiPalette[hash % MorandiPalette.Length];
    }

    public static string FormatSpeed(double bytesPerSec)
    {
        if (bytesPerSec >= 1024 * 1024 * 1024) return $"{bytesPerSec / (1024 * 1024 * 1024):F1} GB/s";
        if (bytesPerSec >= 1024 * 1024) return $"{bytesPerSec / (1024 * 1024):F1} MB/s";
        if (bytesPerSec >= 1024) return $"{bytesPerSec / 1024:F1} KB/s";
        return $"{bytesPerSec:F0} B/s";
    }

    public static string FormatSpeedCompact(double bytesPerSec)
    {
        if (bytesPerSec >= 1024 * 1024 * 1024) return $"{bytesPerSec / (1024 * 1024 * 1024):F1}G/s";
        if (bytesPerSec >= 1024 * 1024) return $"{bytesPerSec / (1024 * 1024):F1}M/s";
        if (bytesPerSec >= 1024) return $"{bytesPerSec / 1024:F1}K/s";
        return $"{bytesPerSec:F0}B/s";
    }
}
