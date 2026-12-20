namespace SpeedBall.Services;

/// <summary>
/// 智能内存阈值守护器：要求连续 3 次（约 3 秒）达到/超过阈值且满足冷却间隔后才允许触发自动释放，
/// 避免瞬时内存尖峰误触发或持续高负载下反复死循环清理。
/// </summary>
public sealed class AutoBoostScheduler
{
    public const int RequiredConsecutiveHits = 3;

    private readonly object _sync = new();
    private bool _enabled;
    private int _thresholdPercent = 82;
    private TimeSpan _cooldown = TimeSpan.FromMinutes(5);
    private int _consecutiveHighCount;
    private DateTime _lastBoostUtc = DateTime.MinValue;

    /// <summary>
    /// 是否启用智能阈值自动释放内存。
    /// </summary>
    public bool Enabled
    {
        get
        {
            lock (_sync) return _enabled;
        }
        set
        {
            lock (_sync)
            {
                _enabled = value;
                if (!value) _consecutiveHighCount = 0;
            }
        }
    }

    /// <summary>
    /// 触发自动释放的内存占用百分比阈值（默认 82%）。
    /// </summary>
    public int ThresholdPercent
    {
        get
        {
            lock (_sync) return _thresholdPercent;
        }
        set
        {
            lock (_sync) _thresholdPercent = Math.Clamp(value, 1, 100);
        }
    }

    /// <summary>
    /// 两次清理之间的最小冷却时间间隔（默认 5 分钟）。
    /// </summary>
    public TimeSpan Cooldown
    {
        get
        {
            lock (_sync) return _cooldown;
        }
        set
        {
            lock (_sync) _cooldown = value < TimeSpan.Zero ? TimeSpan.Zero : value;
        }
    }

    /// <summary>
    /// 当前已连续达到/超过阈值的采样次数（用于诊断或状态展示）。
    /// </summary>
    public int ConsecutiveHighCount
    {
        get
        {
            lock (_sync) return _consecutiveHighCount;
        }
    }

    /// <summary>
    /// 最近一次自动或手动清理记录的 UTC 时间（未记录过则为 <see cref="DateTime.MinValue"/>）。
    /// </summary>
    public DateTime LastBoostUtc
    {
        get
        {
            lock (_sync) return _lastBoostUtc;
        }
    }

    /// <summary>
    /// 根据当前内存占用率与 UTC 时间判定是否应触发一次自动内存释放。
    /// 仅当已启用、已过冷却期且连续 3 次采样达到/超过 <see cref="ThresholdPercent"/> 时返回 <c>true</c>，
    /// 并在返回 <c>true</c> 时立即刷新冷却时间基准。
    /// </summary>
    public bool ShouldTrigger(int currentMemoryPercent, DateTime utcNow)
    {
        lock (_sync)
        {
            if (!_enabled)
            {
                _consecutiveHighCount = 0;
                return false;
            }

            if (currentMemoryPercent < _thresholdPercent)
            {
                _consecutiveHighCount = 0;
                return false;
            }

            if (_lastBoostUtc != DateTime.MinValue)
            {
                TimeSpan elapsed = utcNow - _lastBoostUtc;
                if (elapsed < TimeSpan.Zero)
                {
                    // 系统时钟发生回拨时重置冷却基准，防止冷却状态被长期锁死
                    _lastBoostUtc = utcNow;
                    _consecutiveHighCount = 0;
                    return false;
                }

                if (elapsed < _cooldown)
                {
                    _consecutiveHighCount = 0;
                    return false;
                }
            }

            _consecutiveHighCount++;
            if (_consecutiveHighCount < RequiredConsecutiveHits)
            {
                return false;
            }

            _consecutiveHighCount = 0;
            _lastBoostUtc = utcNow;
            return true;
        }
    }

    /// <summary>
    /// 手动清理后刷新冷却计时器并清零连续高负载计数。
    /// </summary>
    public void RecordManualBoost(DateTime utcNow)
    {
        lock (_sync)
        {
            _lastBoostUtc = utcNow;
            _consecutiveHighCount = 0;
        }
    }

    /// <summary>
    /// 获取距离下次允许自动清理的剩余冷却时间。
    /// </summary>
    public TimeSpan GetRemainingCooldown(DateTime utcNow)
    {
        lock (_sync)
        {
            if (_lastBoostUtc == DateTime.MinValue || _cooldown <= TimeSpan.Zero)
            {
                return TimeSpan.Zero;
            }

            TimeSpan elapsed = utcNow - _lastBoostUtc;
            if (elapsed < TimeSpan.Zero || elapsed >= _cooldown)
            {
                return TimeSpan.Zero;
            }

            return _cooldown - elapsed;
        }
    }

    /// <summary>
    /// 重置连续高负载计数与冷却状态。
    /// </summary>
    public void Reset()
    {
        lock (_sync)
        {
            _consecutiveHighCount = 0;
            _lastBoostUtc = DateTime.MinValue;
        }
    }
}
