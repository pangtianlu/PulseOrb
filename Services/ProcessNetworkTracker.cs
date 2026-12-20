using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace SpeedBall.Services;

/// <summary>
/// 基于 Windows 原生 ETW (Microsoft-Windows-Kernel-Network) 的零驱动、零依赖单进程实时网速采集器。
/// 统计每个 PID 的 TCPv4/TCPv6/UDPv4/UDPv6 收发字节率 (Bytes/s)。
/// 需要管理员权限启动 Trace Session；非管理员模式下优雅降级并上报 IsActive=false。
/// </summary>
public sealed class ProcessNetworkTracker : IDisposable
{
    private const string SessionName = "SpeedBall_PerProcNet_ETW";
    private static readonly Guid KernelNetworkProviderGuid = new("7dd42a49-5329-4832-8dfd-43d979153a88");

    private const uint WNODE_FLAG_TRACED_GUID = 0x00020000;
    private const uint EVENT_TRACE_REAL_TIME_MODE = 0x00000100;
    private const uint EVENT_TRACE_CONTROL_STOP = 1;
    private const uint PROCESS_TRACE_MODE_REAL_TIME = 0x00000100;
    private const uint PROCESS_TRACE_MODE_EVENT_RECORD = 0x10000000;
    private const uint EVENT_CONTROL_CODE_ENABLE_PROVIDER = 1;
    private const byte TRACE_LEVEL_INFORMATION = 4;
    private const int ExtraNameBufferBytes = 1024 * 2; // 预留充足空间存放 LoggerName / LogFileName，避免 ControlTrace 返回 ERROR_MORE_DATA(234)
    private const int MaxTrackedPids = 2048;

    private readonly ConcurrentDictionary<int, long> _rxAccum = new();
    private readonly ConcurrentDictionary<int, long> _txAccum = new();
    private readonly object _lifecycleLock = new();
    private readonly object _sampleLock = new();
    private Dictionary<int, (double Down, double Up)> _lastRates = new();
    private DateTime _lastSnapshotTime = DateTime.UtcNow;

    private ulong _sessionHandle;
    private ulong _traceHandle = ulong.MaxValue;
    private Thread? _consumerThread;
    private EventRecordCallback? _callbackDelegate;
    private EventTraceBufferCallback? _bufferCallbackDelegate;
    private enum StatusKind
    {
        NotStarted,
        NeedAdmin,
        StartFailed,
        ProviderFailed,
        OpenFailed,
        Active,
        CustomError
    }

    private sealed class StatusState
    {
        public StatusKind Kind { get; }
        public long Code { get; }
        public string? CustomMessage { get; }

        public StatusState(StatusKind kind, long code = 0, string? customMessage = null)
        {
            Kind = kind;
            Code = code;
            CustomMessage = customMessage;
        }
    }

    private volatile bool _isActive;
    private volatile StatusState _status = new(StatusKind.NotStarted);
    private volatile bool _disposed;

    public bool IsActive => _isActive;
    public string StatusNote
    {
        get
        {
            var s = _status;
            return s.Kind switch
            {
                StatusKind.NotStarted => L.Get("Etw.NotStarted"),
                StatusKind.NeedAdmin => L.Get("Etw.NeedAdmin"),
                StatusKind.StartFailed => L.Format("Etw.StartFailed", s.Code),
                StatusKind.ProviderFailed => L.Format("Etw.ProviderFailed", s.Code),
                StatusKind.OpenFailed => s.Code != 0
                    ? $"{L.Get("Etw.OpenFailed")}({s.Code})"
                    : L.Get("Etw.OpenFailed"),
                StatusKind.Active => L.Get("Etw.Active"),
                StatusKind.CustomError => s.CustomMessage ?? "",
                _ => L.Get("Etw.NotStarted")
            };
        }
    }

    public void Start()
    {
        lock (_lifecycleLock)
        {
            if (_isActive || _disposed) return;

            try
            {
                // 先停止可能残留的同名会话
                StopExistingSession(0);

                int propsSize = Marshal.SizeOf<EVENT_TRACE_PROPERTIES>() + ExtraNameBufferBytes;
                IntPtr propsPtr = Marshal.AllocHGlobal(propsSize);
                try
                {
                    ZeroMemory(propsPtr, propsSize);
                    var props = new EVENT_TRACE_PROPERTIES
                    {
                        Wnode = new WNODE_HEADER
                        {
                            BufferSize = (uint)propsSize,
                            Flags = WNODE_FLAG_TRACED_GUID,
                            ClientContext = 1 // QPC
                        },
                        BufferSize = 64,
                        MinimumBuffers = 4,
                        MaximumBuffers = 16,
                        LogFileMode = EVENT_TRACE_REAL_TIME_MODE,
                        FlushTimer = 1,
                        LoggerNameOffset = (uint)Marshal.SizeOf<EVENT_TRACE_PROPERTIES>()
                    };
                    Marshal.StructureToPtr(props, propsPtr, false);

                    uint status = StartTrace(out _sessionHandle, SessionName, propsPtr);
                    if (status != 0)
                    {
                        _sessionHandle = 0;
                        _isActive = false;
                        _status = status == 5
                            ? new StatusState(StatusKind.NeedAdmin)
                            : new StatusState(StatusKind.StartFailed, status);
                        return;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(propsPtr);
                }

                // 仅订阅 IPv4(0x10) + IPv6(0x20) 关键词，保持极低 CPU 占用
                Guid provider = KernelNetworkProviderGuid;
                uint enableStatus = EnableTraceEx2(
                    _sessionHandle,
                    ref provider,
                    EVENT_CONTROL_CODE_ENABLE_PROVIDER,
                    TRACE_LEVEL_INFORMATION,
                    0x30,
                    0,
                    0,
                    IntPtr.Zero);

                if (enableStatus != 0)
                {
                    StopExistingSession(_sessionHandle);
                    _sessionHandle = 0;
                    _isActive = false;
                    _status = new StatusState(StatusKind.ProviderFailed, enableStatus);
                    return;
                }

                _callbackDelegate = OnEventRecord;
                _bufferCallbackDelegate = OnBufferCallback;
                var logfile = new EVENT_TRACE_LOGFILE
                {
                    LoggerName = SessionName,
                    ProcessTraceMode = PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD,
                    BufferCallback = Marshal.GetFunctionPointerForDelegate(_bufferCallbackDelegate),
                    EventRecordCallback = Marshal.GetFunctionPointerForDelegate(_callbackDelegate)
                };

                _traceHandle = OpenTrace(ref logfile);
                if (IsInvalidTraceHandle(_traceHandle))
                {
                    int err = Marshal.GetLastWin32Error();
                    _traceHandle = ulong.MaxValue;
                    StopExistingSession(_sessionHandle);
                    _sessionHandle = 0;
                    _isActive = false;
                    _status = new StatusState(StatusKind.OpenFailed, err);
                    return;
                }

                _isActive = true;
                _status = new StatusState(StatusKind.Active);
                lock (_sampleLock)
                {
                    _lastSnapshotTime = DateTime.UtcNow;
                }

                // 先捕获局部句柄再启动消费线程，避免 Dispose 并发修改 _traceHandle 引发竞态
                ulong handleForThread = _traceHandle;
                _consumerThread = new Thread(() =>
                {
                    try
                    {
                        ulong[] handles = { handleForThread };
                        ProcessTrace(handles, 1, IntPtr.Zero, IntPtr.Zero);
                    }
                    catch { }
                })
                {
                    IsBackground = true,
                    Name = "SpeedBall-ETW-Net",
                    Priority = ThreadPriority.BelowNormal
                };
                _consumerThread.Start();
            }
            catch (Exception ex)
            {
                StopExistingSession(_sessionHandle);
                _sessionHandle = 0;
                _isActive = false;
                _status = new StatusState(StatusKind.CustomError, customMessage: ex.Message);
            }
        }
    }

    private uint OnBufferCallback(IntPtr _) => _disposed ? 0u : 1u;

    private static bool IsInvalidTraceHandle(ulong handle)
    {
        return handle == 0
               || handle == ulong.MaxValue
               || (!Environment.Is64BitProcess && handle == uint.MaxValue);
    }

    private void OnEventRecord(ref EVENT_RECORD record)
    {
        if (_disposed || record.UserData == IntPtr.Zero || record.UserDataLength < 8) return;
        if (record.EventHeader.ProviderId != KernelNetworkProviderGuid) return;

        ushort eventId = record.EventHeader.EventDescriptor.Id;
        // Microsoft-Windows-Kernel-Network:
        // Send: 10 (TCPv4), 26 (TCPv6), 42 (UDPv4), 58 (UDPv6)
        // Recv: 11 (TCPv4), 27 (TCPv6), 43 (UDPv4), 59 (UDPv6)
        // Payload Layout: [0..3]=PID (uint32), [4..7]=size (uint32)
        bool isSend = eventId == 10 || eventId == 26 || eventId == 42 || eventId == 58;
        bool isRecv = eventId == 11 || eventId == 27 || eventId == 43 || eventId == 59;
        if (!isSend && !isRecv) return;

        uint rawPid = unchecked((uint)Marshal.ReadInt32(record.UserData, 0));
        if (rawPid == 0) rawPid = record.EventHeader.ProcessId;
        uint rawSize = unchecked((uint)Marshal.ReadInt32(record.UserData, 4));
        if (rawPid <= 4 || rawPid > int.MaxValue || rawSize == 0 || rawSize > 64 * 1024 * 1024) return;

        int pid = (int)rawPid;
        long size = rawSize;

        var target = isRecv ? _rxAccum : _txAccum;
        if (!target.ContainsKey(pid) && target.Count >= MaxTrackedPids) return;
        target.AddOrUpdate(pid, size, (_, old) => old + size);
    }

    /// <summary>
    /// 抓取自上次采样以来每个 PID 的实时下载/上传速率 (Bytes/s)。
    /// </summary>
    public Dictionary<int, (double Down, double Up)> SampleRates()
    {
        lock (_sampleLock)
        {
            if (!_isActive) return _lastRates;

            var now = DateTime.UtcNow;
            double secs = (now - _lastSnapshotTime).TotalSeconds;
            if (secs < 0.35) return _lastRates;
            _lastSnapshotTime = now;

            var result = new Dictionary<int, (double Down, double Up)>();
            var pids = new HashSet<int>();
            foreach (var k in _rxAccum.Keys) pids.Add(k);
            foreach (var k in _txAccum.Keys) pids.Add(k);

            foreach (int pid in pids)
            {
                long rx = _rxAccum.TryRemove(pid, out long r) ? r : 0;
                long tx = _txAccum.TryRemove(pid, out long t) ? t : 0;
                double down = rx / secs;
                double up = tx / secs;
                if (down >= 1 || up >= 1)
                    result[pid] = (down, up);
            }

            _lastRates = result;
            return result;
        }
    }

    private static void StopExistingSession(ulong sessionHandle)
    {
        int propsSize = Marshal.SizeOf<EVENT_TRACE_PROPERTIES>() + ExtraNameBufferBytes;
        IntPtr propsPtr = Marshal.AllocHGlobal(propsSize);
        try
        {
            ZeroMemory(propsPtr, propsSize);
            var props = new EVENT_TRACE_PROPERTIES
            {
                Wnode = new WNODE_HEADER { BufferSize = (uint)propsSize },
                LoggerNameOffset = (uint)Marshal.SizeOf<EVENT_TRACE_PROPERTIES>()
            };
            Marshal.StructureToPtr(props, propsPtr, false);
            ControlTrace(sessionHandle, SessionName, propsPtr, EVENT_TRACE_CONTROL_STOP);
        }
        catch { }
        finally
        {
            Marshal.FreeHGlobal(propsPtr);
        }
    }

    public void Dispose()
    {
        ulong sessionHandleToStop;
        ulong traceHandleToClose;
        Thread? threadToJoin;

        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _disposed = true;
            _isActive = false;

            sessionHandleToStop = _sessionHandle;
            _sessionHandle = 0;
            traceHandleToClose = _traceHandle;
            _traceHandle = ulong.MaxValue;
            threadToJoin = _consumerThread;
            _consumerThread = null;
        }

        // 先停止内核会话再关闭消费句柄，并限时等待消费线程退出，防止回调委托在退出前被 GC 回收
        StopExistingSession(sessionHandleToStop);

        try
        {
            if (!IsInvalidTraceHandle(traceHandleToClose))
            {
                CloseTrace(traceHandleToClose);
            }
        }
        catch { }

        try
        {
            if (threadToJoin != null && threadToJoin.IsAlive && threadToJoin != Thread.CurrentThread)
            {
                threadToJoin.Join(1500);
            }
        }
        catch { }

        GC.KeepAlive(_callbackDelegate);
        GC.KeepAlive(_bufferCallbackDelegate);
        _rxAccum.Clear();
        _txAccum.Clear();
    }

    private static void ZeroMemory(IntPtr ptr, int length)
    {
        for (int i = 0; i < length; i++) Marshal.WriteByte(ptr, i, 0);
    }

    #region ETW P/Invoke Structures

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void EventRecordCallback(ref EVENT_RECORD eventRecord);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint EventTraceBufferCallback(IntPtr logfile);

    [StructLayout(LayoutKind.Sequential)]
    private struct WNODE_HEADER
    {
        public uint BufferSize;
        public uint ProviderId;
        public ulong HistoricalContext;
        public long TimeStamp;
        public Guid Guid;
        public uint ClientContext;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_TRACE_PROPERTIES
    {
        public WNODE_HEADER Wnode;
        public uint BufferSize;
        public uint MinimumBuffers;
        public uint MaximumBuffers;
        public uint MaximumFileSize;
        public uint LogFileMode;
        public uint FlushTimer;
        public uint EnableFlags;
        public int AgeLimit;
        public uint NumberOfBuffers;
        public uint FreeBuffers;
        public uint EventsLost;
        public uint BuffersWritten;
        public uint LogBuffersLost;
        public uint RealTimeBuffersLost;
        public IntPtr LoggerThreadId;
        public uint LogFileNameOffset;
        public uint LoggerNameOffset;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_DESCRIPTOR
    {
        public ushort Id;
        public byte Version;
        public byte Channel;
        public byte Level;
        public byte Opcode;
        public ushort Task;
        public ulong Keyword;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_HEADER
    {
        public ushort Size;
        public ushort HeaderType;
        public ushort Flags;
        public ushort EventProperty;
        public uint ThreadId;
        public uint ProcessId;
        public long TimeStamp;
        public Guid ProviderId;
        public EVENT_DESCRIPTOR EventDescriptor;
        public ulong ProcessorTime;
        public Guid ActivityId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ETW_BUFFER_CONTEXT
    {
        public ushort ProcessorIndex;
        public ushort LoggerId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_RECORD
    {
        public EVENT_HEADER EventHeader;
        public ETW_BUFFER_CONTEXT BufferContext;
        public ushort ExtendedDataCount;
        public ushort UserDataLength;
        public IntPtr ExtendedData;
        public IntPtr UserData;
        public IntPtr UserContext;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct EVENT_TRACE_LOGFILE
    {
        public string? LogFileName;
        public string? LoggerName;
        public long CurrentTime;
        public uint BuffersRead;
        public uint ProcessTraceMode;
        public EVENT_TRACE CurrentEvent;
        public TRACE_LOGFILE_HEADER LogfileHeader;
        public IntPtr BufferCallback;
        public uint BufferSize;
        public uint Filled;
        public uint EventsLost;
        public IntPtr EventRecordCallback;
        public uint IsKernelTrace;
        public IntPtr Context;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_TRACE_HEADER
    {
        public ushort Size;
        public ushort FieldTypeFlags;
        public uint Version;
        public uint ThreadId;
        public uint ProcessId;
        public long TimeStamp;
        public Guid Guid;
        public ulong ProcessorTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_TRACE
    {
        public EVENT_TRACE_HEADER Header;
        public uint InstanceId;
        public uint ParentInstanceId;
        public Guid ParentGuid;
        public IntPtr MofData;
        public uint MofLength;
        public uint ClientContext;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEMTIME
    {
        public ushort Year, Month, DayOfWeek, Day, Hour, Minute, Second, Milliseconds;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TIME_ZONE_INFORMATION
    {
        public int Bias;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string StandardName;
        public SYSTEMTIME StandardDate;
        public int StandardBias;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DaylightName;
        public SYSTEMTIME DaylightDate;
        public int DaylightBias;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TRACE_LOGFILE_HEADER
    {
        public uint BufferSize;
        public uint Version;
        public uint ProviderVersion;
        public uint NumberOfProcessors;
        public long EndTime;
        public uint TimerResolution;
        public uint MaximumFileSize;
        public uint LogFileMode;
        public uint BuffersWritten;
        public Guid LogInstanceGuid;
        public IntPtr LoggerName;
        public IntPtr LogFileName;
        public TIME_ZONE_INFORMATION TimeZone;
        public long BootTime;
        public long PerfFreq;
        public long StartTime;
        public uint ReservedFlags;
        public uint BuffersLost;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern uint StartTrace(out ulong SessionHandle, string SessionName, IntPtr Properties);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ControlTrace(ulong SessionHandle, string SessionName, IntPtr Properties, uint ControlCode);

    [DllImport("advapi32.dll")]
    private static extern uint EnableTraceEx2(ulong TraceHandle, ref Guid ProviderId, uint ControlCode, byte Level, ulong MatchAnyKeyword, ulong MatchAllKeyword, uint Timeout, IntPtr EnableParameters);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ulong OpenTrace(ref EVENT_TRACE_LOGFILE Logfile);

    [DllImport("advapi32.dll")]
    private static extern uint ProcessTrace(ulong[] HandleArray, uint HandleCount, IntPtr StartTime, IntPtr EndTime);

    [DllImport("advapi32.dll")]
    private static extern uint CloseTrace(ulong TraceHandle);

    #endregion
}
