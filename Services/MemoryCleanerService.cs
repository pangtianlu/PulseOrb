using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace SpeedBall.Services;

public sealed class BoostResult
{
    public int BeforePercent { get; init; }
    public int AfterPercent { get; init; }
    public long FreedBytes { get; init; }
    public int TrimmedProcessCount { get; init; }
    public bool UsedKernelCachePurge { get; init; }
}

public sealed class JunkCleanResult
{
    public int DeletedFiles { get; init; }
    public long FreedBytes { get; init; }
}

public static class MemoryCleanerService
{
    public static Task<BoostResult> BoostMemoryAsync() => Task.Run(BoostMemoryCore);

    private static BoostResult BoostMemoryCore()
    {
        var before = ReadMem();
        int trimmed = 0;

        // 1. 尝试提升自身特权（以管理员运行时可清理系统级工作集与 Standby Cache，普通用户也能清理所有用户态进程）
        bool hasProfilePriv = NativeMethods.EnablePrivilege("SeProfileSingleProcessPrivilege");
        NativeMethods.EnablePrivilege("SeIncreaseQuotaPrivilege");
        NativeMethods.EnablePrivilege("SeDebugPrivilege");

        // 2. 遍历所有可访问进程，安全回收未使用的 WorkingSet（与 360 加速球一致，不杀进程、不丢数据）
        int selfPid = Environment.ProcessId;
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id <= 4 || proc.Id == selfPid) continue;
                IntPtr h = NativeMethods.OpenProcess(
                    NativeMethods.PROCESS_SET_QUOTA | NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION,
                    false,
                    proc.Id);
                if (h != IntPtr.Zero)
                {
                    try
                    {
                        if (NativeMethods.EmptyWorkingSet(h))
                            trimmed++;
                    }
                    finally
                    {
                        NativeMethods.CloseHandle(h);
                    }
                }
            }
            catch { }
            finally { proc.Dispose(); }
        }

        // 3. 若具备 SeProfileSingleProcessPrivilege（管理员权限），同步触发 Windows 原生内存列表清理（和 Mem Reduct 原理相同）
        bool kernelPurged = false;
        if (hasProfilePriv)
        {
            try
            {
                int cmd = NativeMethods.MemoryEmptyWorkingSets;
                IntPtr ptr = Marshal.AllocHGlobal(sizeof(int));
                try
                {
                    Marshal.WriteInt32(ptr, cmd);
                    if (NativeMethods.NtSetSystemInformation(NativeMethods.SystemMemoryListInformation, ptr, sizeof(int)) == 0)
                        kernelPurged = true;

                    Marshal.WriteInt32(ptr, NativeMethods.MemoryPurgeStandbyList);
                    NativeMethods.NtSetSystemInformation(NativeMethods.SystemMemoryListInformation, ptr, sizeof(int));
                }
                finally { Marshal.FreeHGlobal(ptr); }

                // 清系统文件缓存工作集
                int fcSize = Marshal.SizeOf<NativeMethods.SYSTEM_FILECACHE_INFORMATION>();
                IntPtr fcPtr = Marshal.AllocHGlobal(fcSize);
                try
                {
                    var fc = new NativeMethods.SYSTEM_FILECACHE_INFORMATION
                    {
                        MinimumWorkingSet = new IntPtr(-1),
                        MaximumWorkingSet = new IntPtr(-1)
                    };
                    Marshal.StructureToPtr(fc, fcPtr, false);
                    NativeMethods.NtSetSystemInformation(NativeMethods.SystemFileCacheInformation, fcPtr, fcSize);
                }
                finally { Marshal.FreeHGlobal(fcPtr); }
            }
            catch { }
        }

        // 4. 回收自身托管堆（使用伪句柄 -1 避免泄漏 Process 句柄）
        GC.Collect();
        GC.WaitForPendingFinalizers();
        NativeMethods.EmptyWorkingSet(new IntPtr(-1));

        Thread.Sleep(250);
        var after = ReadMem();

        long freed = after.ullAvailPhys > before.ullAvailPhys
            ? (long)(after.ullAvailPhys - before.ullAvailPhys)
            : 0;

        return new BoostResult
        {
            BeforePercent = (int)before.dwMemoryLoad,
            AfterPercent = (int)after.dwMemoryLoad,
            FreedBytes = freed,
            TrimmedProcessCount = trimmed,
            UsedKernelCachePurge = kernelPurged
        };
    }

    public static Task<JunkCleanResult> CleanTempJunkAsync() => Task.Run(() =>
    {
        int deleted = 0;
        long freed = 0;
        var dirs = new List<string>
        {
            Path.GetTempPath(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")
        };

        // 仅清理超过 10 分钟未被锁定的临时文件，跳过无权访问的子目录与符号链接/联接点（防止中途抛异常中断全目录扫描或越界删文件）
        var thresholdUtc = DateTime.UtcNow.AddMinutes(-10);
        var enumOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        };

        foreach (var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(dir)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*", enumOptions))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        if (fi.LastWriteTimeUtc > thresholdUtc) continue;
                        long len = fi.Length;
                        fi.Delete();
                        deleted++;
                        freed += len;
                    }
                    catch { }
                }
            }
            catch { }
        }

        return new JunkCleanResult { DeletedFiles = deleted, FreedBytes = freed };
    });

    public static (int Killed, int Failed) KillProcessGroup(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return (0, 0);
        int ok = 0, fail = 0;
        foreach (var p in Process.GetProcessesByName(processName))
        {
            try
            {
                if (p.Id <= 4 || p.Id == Environment.ProcessId) continue;
                p.Kill(false);
                ok++;
            }
            catch { fail++; }
            finally { p.Dispose(); }
        }
        return (ok, fail);
    }

    private static NativeMethods.MEMORYSTATUSEX ReadMem()
    {
        var mem = new NativeMethods.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>() };
        NativeMethods.GlobalMemoryStatusEx(ref mem);
        return mem;
    }
}
