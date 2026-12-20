using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SpeedBall.Themes;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace SpeedBall.Controls;

/// <summary>
/// 随主题深度融合的 4 形态低开销核心监控球（Apple Watch / iStat Menus / Linear 级材质与微交互）：
/// - LiquidGlass: 深邃黑曜石内腔 + 双层渐变液面 + 上缘极细镜面月牙高光 + 精致外环进度弧
/// - MinimalRing: Apple 瓷白玻璃盘 + 超细浅灰刻度轨 + 亮蓝-翡翠渐变进度弧 + 顶部柔和点光源
/// - HudRadar:    24 段高精刻度 + 实时旋转扇形微光雷达扫描 + 内圈细十字准星微纹
/// - AuroraGlow:  深空紫黑底 + 柔雾呼吸极光双流光弧 + 梦幻渐变液面
///
/// 内置两阶段清理内存物理动效（纯 DrawingContext 硬件加速，动态 30~42fps，静止最低 0% CPU）：
/// - StartBoostingEffect(): 高速尾迹流光扫弧 + 液面抽吸旋涡 + 中心柔和呼吸径向高光
/// - FinishBoostingEffect(bool): 10~14 颗微光粒子优雅迸发 + 错峰 120ms 双层细光环 + 阻尼弹性水位落位
/// </summary>
public sealed class WaterOrbControl : FrameworkElement
{
    public static readonly DependencyProperty PercentProperty =
        DependencyProperty.Register(
            nameof(Percent),
            typeof(double),
            typeof(WaterOrbControl),
            new FrameworkPropertyMetadata(35.0, FrameworkPropertyMetadataOptions.AffectsRender, OnPercentChanged));

    public double Percent
    {
        get => (double)GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    private struct SparkParticle
    {
        public bool Active;
        public double AngleRad;
        public double RadiusOffset;
        public double RadialSpeed;
        public double TangentialRadSpeed;
        public double BaseRadius; // 0.75 ~ 1.6 px (直径 1.5 ~ 3.2 px)
        public double Age;
        public double Lifetime;
        public byte Variant; // 0=主色, 1=提亮高亮, 2=副点缀色
    }

    private static readonly TimeSpan HighFpsInterval = TimeSpan.FromMilliseconds(24); // ~42fps 清理与弹簧高帧率
    private static readonly TimeSpan NormalFpsInterval = TimeSpan.FromMilliseconds(33); // ~30fps 日常轻盈动画
    private static readonly double[] HudRadarSliceSweeps = { 68.0, 52.0, 38.0, 25.0, 14.0, 6.0 };
    private static readonly byte[] HudRadarSliceAlphas = { 8, 9, 11, 14, 18, 24 };

    // 跨实例共享的完全静态冻结渐变（零重复分配）
    private static readonly LinearGradientBrush LiquidTopSheenBrush = CreateFrozenLinearGradient(
        WpfColor.FromArgb(42, 255, 255, 255), WpfColor.FromArgb(0, 255, 255, 255),
        new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
    private static readonly LinearGradientBrush MinimalDiscBrush = CreateMinimalDiscBrush();
    private static readonly RadialGradientBrush MinimalPointLightBrush = CreateMinimalPointLightBrush();
    private static readonly RadialGradientBrush HudDialBrush = CreateHudDialBrush();
    private static readonly RadialGradientBrush AuroraNebulaBrush = CreateAuroraNebulaBrush();
    private static readonly LinearGradientBrush AuroraBackWaveBrush = CreateFrozenLinearGradient(
        WpfColor.FromArgb(95, 236, 72, 153), WpfColor.FromArgb(45, 99, 102, 241),
        new WpfPoint(0, 0), new WpfPoint(1, 1));
    private static readonly LinearGradientBrush AuroraTopGlossBrush = CreateFrozenLinearGradient(
        WpfColor.FromArgb(44, 245, 243, 255), WpfColor.FromArgb(0, 245, 243, 255),
        new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));

    // 按 (OrbVisualStyle, StatusBand, ScaleBucket, OrbCoreBg) 缓存冻结画刷/画笔，消除 30fps 稳态渲染每帧 ~25 次 Freezable GC 分配
    private sealed class StylePaintCache
    {
        public OrbVisualStyle Style;
        public int StatusBand;
        public int ScaleBucket;
        public WpfColor CoreBg;

        // LiquidGlass
        public RadialGradientBrush? LiquidCavityBrush;
        public LinearGradientBrush? LiquidBackWaveBrush;
        public LinearGradientBrush? LiquidFrontWaveBrush;
        public WpfPen? LiquidCrestPen;
        public WpfPen? LiquidInnerShadowPen;
        public WpfPen? LiquidCrescentOuterPen;
        public WpfPen? LiquidCrescentCorePen;
        public WpfPen? LiquidBottomBouncePen;
        public WpfPen? LiquidTrackPen;
        public WpfPen? LiquidArcPen;

        // MinimalRing
        public WpfPen? MinimalOuterHairline;
        public WpfPen? MinimalTrackPen;
        public WpfPen? MinimalMinorTickPen;
        public WpfPen? MinimalMajorTickPen;
        public WpfPen? MinimalHaloPen;
        public WpfPen? MinimalArcPen;

        // HudRadar
        public WpfPen? HudBezelPen;
        public SolidColorBrush[]? HudWedgeBrushes;
        public WpfPen? HudBeamPen;
        public WpfPen? HudScanArcPen;
        public WpfPen? HudReticlePen;
        public WpfPen? HudCrossPen;
        public WpfPen? HudUnlitPen;
        public WpfPen? HudLitPen;
        public WpfPen? HudHeadLitPen;

        // AuroraGlow
        public LinearGradientBrush? AuroraFrontWaveBrush;
        public WpfPen? AuroraCrestPen;
        public WpfPen? AuroraBaseTrackPen;
    }

    private StylePaintCache? _paintCache;
    private bool _coreBgResolved;
    private WpfColor _cachedOrbCoreBg = WpfColor.FromRgb(10, 13, 18);

    // 尺寸不变时缓存静态裁剪与镜面反光弧几何
    private double _cachedGeoW;
    private double _cachedGeoH;
    private EllipseGeometry? _liquidClipGeo;
    private EllipseGeometry? _auroraClipGeo;
    private StreamGeometry? _crescentOuterGeo;
    private StreamGeometry? _crescentCoreGeo;
    private StreamGeometry? _bottomBounceGeo;

    private readonly SparkParticle[] _particles = new SparkParticle[16];
    private int _activeParticleCount;

    private double _displayPercent = 35.0;
    private double _levelVelocity;
    private bool _hasInitializedDisplay;

    // 连续波浪 / 极光 / 雷达相位
    private double _phase1;
    private double _phase2 = 1.9;
    private double _auroraAngle;
    private double _auroraBreath;

    // 清理阶段 1（StartBoostingEffect）状态
    private bool _isBoosting;
    private double _boostEnergy;      // 0..1 扫弧与中心呼吸强度
    private double _boostSweepAngle;  // 高速流光扫弧头部角度（度）
    private double _boostElapsed;     // 呼吸相位计时
    private double _boostDipOffset;   // 液面抽吸下潜偏移量（百分比单位）
    private double _boostWaveAmp;     // 液面激荡波幅强度

    // 清理阶段 2（FinishBoostingEffect）状态
    private double _springSettleRemaining; // >0 期间启用欠阻尼弹性落位物理
    private bool _freedSignificant;
    private double _ring1Progress = 1.0;   // 主脉冲细光环 0..1
    private double _ring2Delay;            // 副细光环延迟（120ms = 0.12s）
    private double _ring2Progress = 1.0;   // 副细光环 0..1
    private double _finishFlash;           // 完成瞬间外缘精致提亮余辉 1..0

    private DateTime _lastTick = DateTime.UtcNow;
    private DispatcherTimer? _animTimer;

    public WaterOrbControl()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private static double SanitizePercent(double v) => double.IsFinite(v) ? Math.Clamp(v, 0.0, 100.0) : 0.0;

    private static void OnPercentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WaterOrbControl orb)
        {
            if (!orb._hasInitializedDisplay)
            {
                orb._displayPercent = SanitizePercent((double)e.NewValue);
                orb._hasInitializedDisplay = true;
            }
            orb.EnsureTimerRunning(highFps: orb.NeedsHighFps());
            orb.InvalidateVisual();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_hasInitializedDisplay)
        {
            _displayPercent = SanitizePercent(Percent);
            _hasInitializedDisplay = true;
        }

        ThemeManager.ThemeChanged -= OnThemeChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        _coreBgResolved = false;
        _paintCache = null;
        _animTimer ??= new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = NormalFpsInterval
        };
        _animTimer.Tick -= OnAnimTick;
        _animTimer.Tick += OnAnimTick;

        _lastTick = DateTime.UtcNow;
        EnsureTimerRunning(highFps: NeedsHighFps());
        InvalidateVisual();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        if (_animTimer != null)
        {
            _animTimer.Stop();
            _animTimer.Tick -= OnAnimTick;
            _animTimer = null;
        }
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _lastTick = DateTime.UtcNow;
            EnsureTimerRunning(highFps: NeedsHighFps());
            InvalidateVisual();
        }
        else
        {
            _animTimer?.Stop();
        }
    }

    private void OnThemeChanged(ThemeDescriptor _)
    {
        _coreBgResolved = false;
        _paintCache = null;
        EnsureTimerRunning(highFps: NeedsHighFps());
        InvalidateVisual();
    }

    /// <summary>
    /// 保留原有兼容接口：触发一次轻巧的脉冲光环、微光粒子与水波涟漪。
    /// </summary>
    public void TriggerBoostRipple()
    {
        _boostWaveAmp = Math.Max(_boostWaveAmp, 0.85);
        _ring1Progress = 0.0;
        _ring2Delay = 0.12;
        _ring2Progress = 0.0;
        _finishFlash = 0.65;
        SpawnBurstParticles(count: 10, vigorous: false);
        EnsureTimerRunning(highFps: true);
        InvalidateVisual();
    }

    /// <summary>
    /// 清理阶段 1（清理中 0.3~0.8s）：外圈高速流光尾迹扫弧 + 液面抽吸旋涡 + 中心柔和呼吸高光。
    /// </summary>
    public void StartBoostingEffect()
    {
        _isBoosting = true;
        _boostElapsed = 0.0;
        _boostSweepAngle = -90.0;
        _boostWaveAmp = Math.Max(_boostWaveAmp, 0.55);
        _springSettleRemaining = 0.0;
        EnsureTimerRunning(highFps: true);
        InvalidateVisual();
    }

    /// <summary>
    /// 清理阶段 2（清理完成瞬间）：10~14 颗微光粒子四周迸发 + 错峰 120ms 双细光环 + 阻尼弹性水位落位。
    /// </summary>
    public void FinishBoostingEffect(bool freedSignificant)
    {
        double visualPct = Math.Clamp(_displayPercent - _boostDipOffset, 0.0, 100.0);
        _isBoosting = false;
        _freedSignificant = freedSignificant;

        // 将抽吸下潜水位无缝衔接至阻尼弹簧系统，赋予轻盈弹性的回落/收敛动量
        _displayPercent = visualPct;
        _boostDipOffset = 0.0;

        double target = SanitizePercent(Percent);
        double delta = target - _displayPercent;
        _levelVelocity = delta < -0.5
            ? Math.Clamp(delta * 2.8 - (freedSignificant ? 18.0 : 10.0), -110.0, -16.0)
            : Math.Clamp(delta * 3.0 + (freedSignificant ? 18.0 : 10.0), -45.0, 68.0);

        _springSettleRemaining = freedSignificant ? 1.35 : 1.05;
        _boostWaveAmp = freedSignificant ? 0.98 : 0.65;

        // 双层错峰细光环（主脉冲即刻扩散，副细环精确延迟 120ms）
        _ring1Progress = 0.0;
        _ring2Delay = 0.12;
        _ring2Progress = 0.0;
        _finishFlash = freedSignificant ? 1.0 : 0.68;

        // 迸发 10~14 颗轻巧微光粒子
        SpawnBurstParticles(count: freedSignificant ? 14 : 11, vigorous: freedSignificant);

        EnsureTimerRunning(highFps: true);
        InvalidateVisual();
    }

    private void SpawnBurstParticles(int count, bool vigorous)
    {
        int n = Math.Clamp(count, 10, _particles.Length);
        var rng = Random.Shared;
        double baseStep = (Math.PI * 2.0) / n;
        double phaseOffset = rng.NextDouble() * Math.PI * 2.0;

        for (int i = 0; i < _particles.Length; i++)
        {
            if (i >= n)
            {
                _particles[i].Active = false;
                continue;
            }

            double jitter = (rng.NextDouble() - 0.5) * baseStep * 0.42;
            double speedMin = vigorous ? 26.0 : 21.0;
            double speedSpan = vigorous ? 17.0 : 13.0;

            _particles[i] = new SparkParticle
            {
                Active = true,
                AngleRad = phaseOffset + i * baseStep + jitter,
                RadiusOffset = -0.3 + rng.NextDouble() * 1.4,
                RadialSpeed = speedMin + rng.NextDouble() * speedSpan,
                TangentialRadSpeed = 0.18 + rng.NextDouble() * 0.34, // 继承顺时针扫弧微弱切向惯性
                BaseRadius = 0.75 + rng.NextDouble() * 0.85,         // 直径 1.5 ~ 3.2 px
                Age = 0.0,
                Lifetime = (vigorous ? 0.54 : 0.48) + rng.NextDouble() * 0.28,
                Variant = (byte)(i % 3)
            };
        }

        _activeParticleCount = n;
    }

    private bool NeedsHighFps()
    {
        return _isBoosting
            || _boostEnergy > 0.01
            || _ring1Progress < 1.0
            || _ring2Progress < 1.0
            || _ring2Delay > 0.0
            || _activeParticleCount > 0
            || _finishFlash > 0.01
            || _springSettleRemaining > 0.0
            || _boostWaveAmp > 0.02
            || Math.Abs(_boostDipOffset) > 0.05;
    }

    private void EnsureTimerRunning(bool highFps)
    {
        if (_animTimer == null || !IsLoaded || !IsVisible) return;

        var targetInterval = highFps ? HighFpsInterval : NormalFpsInterval;
        if (_animTimer.Interval != targetInterval)
            _animTimer.Interval = targetInterval;

        if (!_animTimer.IsEnabled)
        {
            _lastTick = DateTime.UtcNow;
            _animTimer.Start();
        }
    }

    private void OnAnimTick(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            _animTimer?.Stop();
            return;
        }

        var now = DateTime.UtcNow;
        double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0.005, 0.065);
        _lastTick = now;

        double targetPct = SanitizePercent(Percent);
        var style = ThemeManager.Current.OrbStyle;

        // 1. 阶段 1 清理中状态推进（扫弧加速 + 液面抽吸下潜 + 中心呼吸）
        if (_isBoosting)
        {
            _boostElapsed += dt;
            _boostEnergy = Math.Min(1.0, _boostEnergy + dt * 7.2);
            double sweepDegPerSec = 520.0 + 180.0 * _boostEnergy;
            _boostSweepAngle = (_boostSweepAngle + dt * sweepDegPerSec) % 360.0;

            double targetDip = Math.Min(11.5, Math.Max(4.8, _displayPercent * 0.24));
            _boostDipOffset += (targetDip - _boostDipOffset) * Math.Min(1.0, dt * 7.5);
            _boostWaveAmp += (0.95 - _boostWaveAmp) * Math.Min(1.0, dt * 8.5);
        }
        else
        {
            if (_boostEnergy > 0.005)
            {
                _boostEnergy = Math.Max(0.0, _boostEnergy - dt * 4.2);
                _boostSweepAngle = (_boostSweepAngle + dt * (360.0 * _boostEnergy + 120.0)) % 360.0;
            }
            else
            {
                _boostEnergy = 0.0;
            }

            if (Math.Abs(_boostDipOffset) > 0.04)
                _boostDipOffset *= Math.Pow(0.04, dt);
            else
                _boostDipOffset = 0.0;

            if (_boostWaveAmp > 0.008)
                _boostWaveAmp *= Math.Pow(0.14, dt);
            else
                _boostWaveAmp = 0.0;
        }

        // 2. 水位物理更新（清理完成后启用欠阻尼弹性落位，常规状态平滑临界阻尼追踪）
        if (_springSettleRemaining > 0.0)
        {
            _springSettleRemaining = Math.Max(0.0, _springSettleRemaining - dt);
            double omega = _freedSignificant ? 14.5 : 13.0;
            double zeta = _freedSignificant ? 0.38 : 0.46;

            int subSteps = dt > 0.02 ? 2 : 1;
            double h = dt / subSteps;
            for (int s = 0; s < subSteps; s++)
            {
                double accel = (targetPct - _displayPercent) * (omega * omega) - _levelVelocity * (2.0 * zeta * omega);
                _levelVelocity += accel * h;
                _displayPercent = Math.Clamp(_displayPercent + _levelVelocity * h, 0.0, 100.0);
            }
        }
        else if (!_isBoosting)
        {
            double diff = targetPct - _displayPercent;
            _displayPercent += diff * Math.Min(1.0, dt * 7.2);
            _levelVelocity *= Math.Pow(0.08, dt);
        }

        // 3. 双层错峰光环与余辉更新
        if (_ring1Progress < 1.0)
            _ring1Progress = Math.Min(1.0, _ring1Progress + dt * 1.72); // ~0.58s

        if (_ring2Delay > 0.0)
        {
            _ring2Delay = Math.Max(0.0, _ring2Delay - dt);
        }
        else if (_ring2Progress < 1.0)
        {
            _ring2Progress = Math.Min(1.0, _ring2Progress + dt * 1.56); // ~0.64s
        }

        if (_finishFlash > 0.008)
            _finishFlash = Math.Max(0.0, _finishFlash - dt * 3.1);
        else
            _finishFlash = 0.0;

        // 4. 微光粒子运动学更新（初速爆发 + 指数空气阻尼衰减 + 切向柔飘）
        if (_activeParticleCount > 0)
        {
            double drag = Math.Pow(0.075, dt);
            int alive = 0;
            for (int i = 0; i < _particles.Length; i++)
            {
                if (!_particles[i].Active) continue;

                _particles[i].Age += dt;
                if (_particles[i].Age >= _particles[i].Lifetime)
                {
                    _particles[i].Active = false;
                    continue;
                }

                _particles[i].RadiusOffset += _particles[i].RadialSpeed * dt;
                _particles[i].RadialSpeed *= drag;
                _particles[i].AngleRad += _particles[i].TangentialRadSpeed * dt;
                _particles[i].TangentialRadSpeed *= Math.Pow(0.35, dt);
                alive++;
            }
            _activeParticleCount = alive;
        }

        // 5. 连续波浪 / 雷达扫描 / 极光呼吸相位更新
        double waveSpeedMul = 1.0 + _boostEnergy * 3.2 + _boostWaveAmp * 1.6;
        _phase1 = (_phase1 + dt * 2.35 * waveSpeedMul) % (Math.PI * 2.0);
        _phase2 = (_phase2 - dt * 1.75 * waveSpeedMul) % (Math.PI * 2.0);
        _auroraBreath = (_auroraBreath + dt * 1.65) % (Math.PI * 2.0);

        double baseRotDeg = style switch
        {
            OrbVisualStyle.AuroraGlow => 44.0,
            OrbVisualStyle.HudRadar => 68.0,
            _ => 36.0
        };
        _auroraAngle = (_auroraAngle + dt * (baseRotDeg + _boostEnergy * 130.0)) % 360.0;

        // 6. 智能帧率调控与空闲 0% CPU 休眠
        bool highFps = NeedsHighFps();
        bool levelSettling = Math.Abs(targetPct - _displayPercent) > 0.08 || Math.Abs(_levelVelocity) > 0.12;
        bool needsContinuous = style != OrbVisualStyle.MinimalRing;

        if (!highFps && !levelSettling && !needsContinuous)
        {
            _displayPercent = targetPct;
            _levelVelocity = 0.0;
            InvalidateVisual();
            _animTimer?.Stop(); // MinimalRing 稳态真正 0% CPU
            return;
        }

        var desiredInterval = highFps ? HighFpsInterval : NormalFpsInterval;
        if (_animTimer != null && _animTimer.Interval != desiredInterval)
            _animTimer.Interval = desiredInterval;

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 6 || h <= 6) return;

        double r = Math.Min(w, h) / 2.0 - 2.2;
        if (r <= 2.0) return;

        double scale = Math.Clamp(r / 20.8, 0.72, 1.25);
        var center = new WpfPoint(w / 2.0, h / 2.0);
        double effectivePct = SanitizePercent(_displayPercent - _boostDipOffset);
        var style = ThemeManager.Current.OrbStyle;

        GetStatusColors(effectivePct, style, out var cPrimary, out var cDeep, out var cAccent);
        var cache = EnsurePaintCache(style, effectivePct, scale, cPrimary, cDeep, cAccent);
        EnsureStaticGeometries(w, h, center, r, scale);

        // 1. 按主题绘制核心球体结构
        switch (style)
        {
            case OrbVisualStyle.MinimalRing:
                RenderMinimalRing(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.HudRadar:
                RenderHudRadar(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.AuroraGlow:
                RenderAuroraGlow(dc, center, r, scale, effectivePct, cache);
                break;
            default:
                RenderLiquidGlass(dc, center, r, scale, effectivePct, cache);
                break;
        }

        // 2. 清理阶段 1：中心柔和呼吸径向高光 + 外圈高速流光尾迹扫弧
        if (_boostEnergy > 0.01)
        {
            RenderBoostCenterBreath(dc, center, r, style, cPrimary, cAccent);
            RenderBoostSweepArc(dc, center, r, scale, style, cPrimary, cAccent);
        }

        // 3. 清理完成瞬间外缘柔和提亮余辉
        if (_finishFlash > 0.01)
        {
            double flashR = style == OrbVisualStyle.MinimalRing ? r - 2.1 * scale : r;
            var flashColor = style == OrbVisualStyle.MinimalRing
                ? cAccent
                : LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.35);
            byte flashAlpha = (byte)(155 * _finishFlash);
            var flashPen = new WpfPen(CreateFrozenBrush(WithAlpha(flashColor, flashAlpha)), 2.2 * scale);
            flashPen.Freeze();
            dc.DrawEllipse(null, flashPen, center, flashR, flashR);
        }

        // 4. 清理阶段 2：错峰 120ms 双层扩散细光环
        RenderStaggeredRipples(dc, center, r, scale, style, cPrimary, cAccent);

        // 5. 清理阶段 2：10~14 颗微光粒子优雅迸发
        if (_activeParticleCount > 0)
        {
            RenderSparkParticles(dc, center, r, scale, style, cPrimary, cAccent);
        }
    }

    private WpfColor ResolveOrbCoreBg()
    {
        if (!_coreBgResolved)
        {
            _cachedOrbCoreBg = (TryFindResource("OrbCoreBg") as SolidColorBrush)?.Color ?? WpfColor.FromRgb(10, 13, 18);
            _coreBgResolved = true;
        }
        return _cachedOrbCoreBg;
    }

    private StylePaintCache EnsurePaintCache(
        OrbVisualStyle style,
        double pct,
        double scale,
        WpfColor cPrimary,
        WpfColor cDeep,
        WpfColor cAccent)
    {
        int statusBand = pct >= 80.0 ? 2 : (pct >= 62.0 ? 1 : 0);
        int scaleBucket = (int)Math.Round(scale * 100.0);
        var coreBg = ResolveOrbCoreBg();

        if (_paintCache != null
            && _paintCache.Style == style
            && _paintCache.StatusBand == statusBand
            && _paintCache.ScaleBucket == scaleBucket
            && _paintCache.CoreBg == coreBg)
        {
            return _paintCache;
        }

        var c = new StylePaintCache
        {
            Style = style,
            StatusBand = statusBand,
            ScaleBucket = scaleBucket,
            CoreBg = coreBg
        };

        switch (style)
        {
            case OrbVisualStyle.MinimalRing:
                c.MinimalOuterHairline = CreateFrozenPen(WpfColor.FromArgb(26, 15, 23, 42), 0.9 * scale, roundCap: false);
                c.MinimalTrackPen = CreateFrozenPen(WpfColor.FromArgb(24, 15, 23, 42), 2.55 * scale, roundCap: false);
                c.MinimalMinorTickPen = CreateFrozenPen(WpfColor.FromArgb(28, 15, 23, 42), 0.65 * scale, roundCap: false);
                c.MinimalMajorTickPen = CreateFrozenPen(WpfColor.FromArgb(46, 15, 23, 42), 0.8 * scale, roundCap: false);
                c.MinimalHaloPen = CreateFrozenGradientPen(
                    WithAlpha(cPrimary, 42), WithAlpha(cAccent, 42), 4.4 * scale, roundCap: true);
                c.MinimalArcPen = CreateFrozenGradientPen(cPrimary, cAccent, 2.75 * scale, roundCap: true);
                break;

            case OrbVisualStyle.HudRadar:
                c.HudBezelPen = CreateFrozenPen(WithAlpha(cAccent, 72), 0.95 * scale, roundCap: false);
                var wedges = new SolidColorBrush[HudRadarSliceAlphas.Length];
                for (int i = 0; i < HudRadarSliceAlphas.Length; i++)
                    wedges[i] = CreateFrozenBrush(WithAlpha(cAccent, HudRadarSliceAlphas[i]));
                c.HudWedgeBrushes = wedges;
                c.HudBeamPen = CreateFrozenPen(WithAlpha(cPrimary, 175), 0.95 * scale, roundCap: true);
                c.HudScanArcPen = CreateFrozenPen(WithAlpha(cPrimary, 145), 1.15 * scale, roundCap: true);
                c.HudReticlePen = CreateFrozenPen(WithAlpha(cAccent, 38), 0.7 * scale, roundCap: false);
                c.HudCrossPen = CreateFrozenPen(WithAlpha(cPrimary, 52), 0.75 * scale, roundCap: false);
                c.HudUnlitPen = CreateFrozenPen(WpfColor.FromArgb(40, 125, 211, 252), 1.0 * scale, roundCap: false);
                c.HudLitPen = CreateFrozenPen(cAccent, 1.75 * scale, roundCap: false);
                c.HudHeadLitPen = CreateFrozenPen(LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.35), 1.95 * scale, roundCap: false);
                break;

            case OrbVisualStyle.AuroraGlow:
                var auroraStops = new GradientStopCollection
                {
                    new GradientStop(WithAlpha(cAccent, 210), 0.0),
                    new GradientStop(WithAlpha(cPrimary, 215), 0.45),
                    new GradientStop(WithAlpha(cDeep, 238), 1.0)
                };
                var auroraFront = new LinearGradientBrush(auroraStops, new WpfPoint(0.15, 0), new WpfPoint(0.85, 1));
                auroraFront.Freeze();
                c.AuroraFrontWaveBrush = auroraFront;
                c.AuroraCrestPen = CreateFrozenPen(WpfColor.FromArgb(135, 245, 208, 254), 0.9 * scale, roundCap: false);
                c.AuroraBaseTrackPen = CreateFrozenPen(WpfColor.FromArgb(34, 196, 181, 253), 1.3 * scale, roundCap: false);
                break;

            default: // LiquidGlass
                var cavityStops = new GradientStopCollection
                {
                    new GradientStop(LerpColor(coreBg, WpfColor.FromRgb(30, 37, 50), 0.42), 0.0),
                    new GradientStop(coreBg, 0.72),
                    new GradientStop(WpfColor.FromRgb(6, 8, 12), 1.0)
                };
                var cavity = new RadialGradientBrush(cavityStops)
                {
                    Center = new WpfPoint(0.45, 0.35),
                    GradientOrigin = new WpfPoint(0.42, 0.30),
                    RadiusX = 0.78,
                    RadiusY = 0.78
                };
                cavity.Freeze();
                c.LiquidCavityBrush = cavity;

                c.LiquidBackWaveBrush = CreateFrozenLinearGradient(
                    WithAlpha(cPrimary, 98), WithAlpha(cDeep, 45),
                    new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));

                var frontStops = new GradientStopCollection
                {
                    new GradientStop(WithAlpha(LerpColor(cPrimary, WpfColor.FromRgb(255, 255, 255), 0.14), 232), 0.0),
                    new GradientStop(WithAlpha(cPrimary, 218), 0.38),
                    new GradientStop(WithAlpha(cDeep, 240), 1.0)
                };
                var frontWave = new LinearGradientBrush(frontStops, new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                frontWave.Freeze();
                c.LiquidFrontWaveBrush = frontWave;

                var crestColor = LerpColor(cPrimary, WpfColor.FromRgb(255, 255, 255), 0.56);
                c.LiquidCrestPen = CreateFrozenPen(WithAlpha(crestColor, 145), 0.95 * scale, roundCap: true);
                c.LiquidInnerShadowPen = CreateFrozenPen(WpfColor.FromArgb(90, 0, 0, 0), 1.2 * scale, roundCap: false);
                c.LiquidCrescentOuterPen = CreateFrozenPen(WpfColor.FromArgb(62, 255, 255, 255), 1.15 * scale, roundCap: true);
                c.LiquidCrescentCorePen = CreateFrozenPen(WpfColor.FromArgb(132, 255, 255, 255), 0.85 * scale, roundCap: true);
                c.LiquidBottomBouncePen = CreateFrozenPen(WpfColor.FromArgb(28, 255, 255, 255), 0.8 * scale, roundCap: true);
                c.LiquidTrackPen = CreateFrozenPen(WpfColor.FromArgb(30, 255, 255, 255), 1.55 * scale, roundCap: false);
                c.LiquidArcPen = CreateFrozenGradientPen(
                    LerpColor(cPrimary, WpfColor.FromRgb(255, 255, 255), 0.16), cAccent, 1.95 * scale, roundCap: true);
                break;
        }

        _paintCache = c;
        return c;
    }

    private void EnsureStaticGeometries(double w, double h, WpfPoint center, double r, double scale)
    {
        if (_liquidClipGeo != null
            && Math.Abs(_cachedGeoW - w) < 0.01
            && Math.Abs(_cachedGeoH - h) < 0.01)
        {
            return;
        }

        _cachedGeoW = w;
        _cachedGeoH = h;

        double liquidInnerR = Math.Max(1.0, r - 1.35 * scale);
        _liquidClipGeo = new EllipseGeometry(center, liquidInnerR, liquidInnerR);
        _liquidClipGeo.Freeze();

        double auroraInnerR = Math.Max(1.0, r - 1.5 * scale);
        _auroraClipGeo = new EllipseGeometry(center, auroraInnerR, auroraInnerR);
        _auroraClipGeo.Freeze();

        double crescentR = Math.Max(1.0, liquidInnerR - 0.7 * scale);
        _crescentOuterGeo = BuildArcGeometry(center, crescentR, -148, 116);
        _crescentCoreGeo = BuildArcGeometry(center, crescentR, -126, 72);
        _bottomBounceGeo = BuildArcGeometry(center, crescentR, 48, 84);
    }

    private void RenderLiquidGlass(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        double pct,
        StylePaintCache cache)
    {
        // 深邃黑曜石内腔（径向景深渐变）
        dc.DrawEllipse(cache.LiquidCavityBrush, null, center, r, r);

        // 球内双层丝滑渐变液面（裁剪于内腔）
        double innerR = Math.Max(1.0, r - 1.35 * scale);
        dc.PushClip(_liquidClipGeo);

        double baseY = center.Y + innerR - (2.0 * innerR * (pct / 100.0));
        double swirl = Math.Clamp(_boostEnergy * 0.9 + _boostWaveAmp * 0.6, 0.0, 1.0);
        double ampBack = (1.55 + _boostWaveAmp * 3.4) * scale;
        double ampFront = (2.15 + _boostWaveAmp * 4.2) * scale;

        // 后层半透柔和浪波
        dc.DrawGeometry(cache.LiquidBackWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY - 0.9 * scale, ampBack, _phase2, 1.65, swirl * 0.75));

        // 前层通透饱满液面渐变
        dc.DrawGeometry(cache.LiquidFrontWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY, ampFront, _phase1, 1.32, swirl));

        // 液面张力极细高光棱线（仅在液面位于球体内可见区绘制）
        if (pct > 3.0 && pct < 97.0)
        {
            dc.DrawGeometry(null, cache.LiquidCrestPen,
                BuildWaveCrestGeometry(center.X - innerR - 1, center.X + innerR + 1, baseY, ampFront, _phase1, 1.32, swirl));
        }

        // 上半部极柔和曲面玻璃雾感折射（克制不发白）
        dc.DrawEllipse(LiquidTopSheenBrush, null, new WpfPoint(center.X, center.Y - innerR * 0.50), innerR * 0.66, innerR * 0.28);

        // 内腔极细暗色凹槽阴影环，增强玻璃球体厚度
        dc.DrawEllipse(null, cache.LiquidInnerShadowPen, center, innerR, innerR);

        dc.Pop();

        // 上缘极细镜面月牙高光 + 下缘折射反光弧（复用预冻结几何）
        dc.DrawGeometry(null, cache.LiquidCrescentOuterPen, _crescentOuterGeo);
        dc.DrawGeometry(null, cache.LiquidCrescentCorePen, _crescentCoreGeo);
        dc.DrawGeometry(null, cache.LiquidBottomBouncePen, _bottomBounceGeo);

        // 外环精致玻璃轨道 + 渐变进度弧
        dc.DrawEllipse(null, cache.LiquidTrackPen, center, r, r);

        if (pct > 0.5)
        {
            dc.DrawGeometry(null, cache.LiquidArcPen, BuildArcGeometry(center, r, -90, Math.Min(359.4, pct * 3.6)));
        }
    }

    private void RenderMinimalRing(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        double pct,
        StylePaintCache cache)
    {
        // Apple 瓷白玻璃盘（上亮下微冷的细腻瓷釉质感）
        dc.DrawEllipse(MinimalDiscBrush, cache.MinimalOuterHairline, center, r, r);

        // 顶部柔和点光源（极简克制，绝无厚重水波）
        dc.DrawEllipse(MinimalPointLightBrush, null, center, r - 1.0, r - 1.0);

        // 超细浅灰刻度轨（底环 + 24 段瑞表感超细微刻度）
        double ringR = r - 2.1 * scale;
        dc.DrawEllipse(null, cache.MinimalTrackPen, center, ringR, ringR);

        const int ticks = 24;
        double tickOuter = ringR - 2.1 * scale;
        double tickInnerMinor = ringR - 3.2 * scale;
        double tickInnerMajor = ringR - 3.9 * scale;

        for (int i = 0; i < ticks; i++)
        {
            double rad = (-90.0 + i * (360.0 / ticks)) * Math.PI / 180.0;
            bool isMajor = (i % 6) == 0;
            double ir = isMajor ? tickInnerMajor : tickInnerMinor;
            var p1 = new WpfPoint(center.X + ir * Math.Cos(rad), center.Y + ir * Math.Sin(rad));
            var p2 = new WpfPoint(center.X + tickOuter * Math.Cos(rad), center.Y + tickOuter * Math.Sin(rad));
            dc.DrawLine(isMajor ? cache.MinimalMajorTickPen : cache.MinimalMinorTickPen, p1, p2);
        }

        // 渐变亮蓝-翡翠圆角进度弧（附微弱悬浮托光）
        if (pct > 0.5)
        {
            double sweep = Math.Min(359.3, pct * 3.6);
            var arcGeo = BuildArcGeometry(center, ringR, -90, sweep);
            dc.DrawGeometry(null, cache.MinimalHaloPen, arcGeo);
            dc.DrawGeometry(null, cache.MinimalArcPen, arcGeo);
        }
    }

    private void RenderHudRadar(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        double pct,
        StylePaintCache cache)
    {
        // 深邃战术碳黑表盘
        dc.DrawEllipse(HudDialBrush, cache.HudBezelPen, center, r, r);

        double outerTickR = r - 1.7 * scale;
        double innerTickR = r - 5.2 * scale;
        double radarR = innerTickR - 1.1 * scale;

        // 实时旋转扇形微光雷达扫描（6 层嵌套余辉扇面，零接缝真实荧光雷达质感）
        if (radarR > 3.0)
        {
            var wedges = cache.HudWedgeBrushes!;
            for (int i = 0; i < HudRadarSliceSweeps.Length; i++)
            {
                double sweep = HudRadarSliceSweeps[i];
                double startDeg = _auroraAngle - sweep;
                dc.DrawGeometry(wedges[i], null, BuildPieSectorGeometry(center, radarR, startDeg, sweep));
            }

            // 雷达扫描前沿细光针 + 前沿弧
            double headRad = _auroraAngle * Math.PI / 180.0;
            var beamStart = new WpfPoint(center.X + radarR * 0.22 * Math.Cos(headRad), center.Y + radarR * 0.22 * Math.Sin(headRad));
            var beamEnd = new WpfPoint(center.X + radarR * Math.Cos(headRad), center.Y + radarR * Math.Sin(headRad));
            dc.DrawLine(cache.HudBeamPen, beamStart, beamEnd);
            dc.DrawGeometry(null, cache.HudScanArcPen, BuildArcGeometry(center, radarR, _auroraAngle - 46.0, 46.0));
        }

        // 内圈精密同心距离环 + 细十字准星微纹（中心留白不遮挡百分比数字）
        dc.DrawEllipse(null, cache.HudReticlePen, center, radarR * 0.82, radarR * 0.82);

        double crossInner = radarR * 0.56;
        double crossOuter = radarR * 0.96;
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X - crossOuter, center.Y), new WpfPoint(center.X - crossInner, center.Y));
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X + crossInner, center.Y), new WpfPoint(center.X + crossOuter, center.Y));
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X, center.Y - crossOuter), new WpfPoint(center.X, center.Y - crossInner));
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X, center.Y + crossInner), new WpfPoint(center.X, center.Y + crossOuter));

        // 24 段高精刻度（四方位主刻度略微加长，点亮段克制锐利）
        const int segments = 24;
        int litCount = (int)Math.Round(segments * pct / 100.0);

        for (int i = 0; i < segments; i++)
        {
            double deg = -90.0 + i * (360.0 / segments);
            double rad = deg * Math.PI / 180.0;
            bool cardinal = (i % 6) == 0;
            double segInner = cardinal ? innerTickR - 0.95 * scale : innerTickR;
            var p1 = new WpfPoint(center.X + segInner * Math.Cos(rad), center.Y + segInner * Math.Sin(rad));
            var p2 = new WpfPoint(center.X + outerTickR * Math.Cos(rad), center.Y + outerTickR * Math.Sin(rad));

            bool lit = i < litCount;
            bool isHead = lit && i == litCount - 1;
            dc.DrawLine(isHead ? cache.HudHeadLitPen : (lit ? cache.HudLitPen : cache.HudUnlitPen), p1, p2);
        }
    }

    private void RenderAuroraGlow(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        double pct,
        StylePaintCache cache)
    {
        // 深空紫黑底（星云径向渐变）
        dc.DrawEllipse(AuroraNebulaBrush, null, center, r, r);

        // 梦幻双层极光渐变液面
        double innerR = Math.Max(1.0, r - 1.5 * scale);
        dc.PushClip(_auroraClipGeo);

        double baseY = center.Y + innerR - (2.0 * innerR * (pct / 100.0));
        double swirl = Math.Clamp(_boostEnergy * 0.9 + _boostWaveAmp * 0.6, 0.0, 1.0);
        double ampBack = (1.5 + _boostWaveAmp * 3.2) * scale;
        double ampFront = (2.05 + _boostWaveAmp * 4.0) * scale;

        dc.DrawGeometry(AuroraBackWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY - 1.0 * scale, ampBack, _phase2, 1.55, swirl * 0.7));

        dc.DrawGeometry(cache.AuroraFrontWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY, ampFront, _phase1, 1.28, swirl));

        if (pct > 3.0 && pct < 97.0)
        {
            dc.DrawGeometry(null, cache.AuroraCrestPen,
                BuildWaveCrestGeometry(center.X - innerR - 1, center.X + innerR + 1, baseY, ampFront, _phase1, 1.28, swirl));
        }

        // 上缘轻雾玻璃微光
        dc.DrawEllipse(AuroraTopGlossBrush, null, new WpfPoint(center.X, center.Y - innerR * 0.50), innerR * 0.64, innerR * 0.26);
        dc.Pop();

        // 暗紫底轨 + 柔雾呼吸极光双流光弧
        double breath = 0.72 + 0.28 * Math.Sin(_auroraBreath);
        dc.DrawEllipse(null, cache.AuroraBaseTrackPen, center, r, r);

        var arc1Geo = BuildArcGeometry(center, r, _auroraAngle, 142);
        var arc2Geo = BuildArcGeometry(center, r, (_auroraAngle + 180.0) % 360.0, 118);

        // 柔雾外光晕层（随呼吸轻盈舒张明暗）
        var mist1Grad = new LinearGradientBrush(
            WpfColor.FromArgb((byte)(58 * breath), 167, 139, 250),
            WpfColor.FromArgb((byte)(46 * breath), 56, 189, 248),
            new WpfPoint(0, 0), new WpfPoint(1, 1));
        mist1Grad.Freeze();
        var mist1Pen = new WpfPen(mist1Grad, 4.2 * scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        mist1Pen.Freeze();
        dc.DrawGeometry(null, mist1Pen, arc1Geo);

        var mist2Grad = new LinearGradientBrush(
            WpfColor.FromArgb((byte)(52 * breath), 192, 132, 252),
            WpfColor.FromArgb((byte)(46 * breath), 244, 114, 182),
            new WpfPoint(1, 0), new WpfPoint(0, 1));
        mist2Grad.Freeze();
        var mist2Pen = new WpfPen(mist2Grad, 3.8 * scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        mist2Pen.Freeze();
        dc.DrawGeometry(null, mist2Pen, arc2Geo);

        // 清晰核心流光丝带
        var core1Grad = new LinearGradientBrush(
            WpfColor.FromArgb((byte)(235 * breath), 196, 181, 253),
            WpfColor.FromArgb((byte)(220 * breath), 56, 189, 248),
            new WpfPoint(0, 0), new WpfPoint(1, 1));
        core1Grad.Freeze();
        var core1Pen = new WpfPen(core1Grad, 1.9 * scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        core1Pen.Freeze();
        dc.DrawGeometry(null, core1Pen, arc1Geo);

        var core2Grad = new LinearGradientBrush(
            WpfColor.FromArgb((byte)(225 * breath), 216, 180, 254),
            WpfColor.FromArgb((byte)(215 * breath), 244, 114, 182),
            new WpfPoint(1, 0), new WpfPoint(0, 1));
        core2Grad.Freeze();
        var core2Pen = new WpfPen(core2Grad, 1.7 * scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        core2Pen.Freeze();
        dc.DrawGeometry(null, core2Pen, arc2Geo);
    }

    /// <summary>
    /// 阶段 1：球体中心柔和呼吸径向高光。
    /// </summary>
    private void RenderBoostCenterBreath(
        DrawingContext dc,
        WpfPoint center,
        double r,
        OrbVisualStyle style,
        WpfColor cPrimary,
        WpfColor cAccent)
    {
        double breath = 0.60 + 0.40 * Math.Sin(_boostElapsed * 10.8);
        bool isLight = style == OrbVisualStyle.MinimalRing;
        var glowColor = isLight ? cPrimary : LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.30);
        byte centerAlpha = (byte)((isLight ? 46 : 74) * _boostEnergy * breath);
        if (centerAlpha < 2) return;

        var radial = new RadialGradientBrush(
            WithAlpha(glowColor, centerAlpha),
            WithAlpha(glowColor, 0));
        radial.Freeze();
        double glowR = r * (0.76 + 0.10 * breath);
        dc.DrawEllipse(radial, null, center, glowR, glowR);
    }

    /// <summary>
    /// 阶段 1：外圈高速旋转流光扫弧（14 段无缝叠加实现锥形渐变透明度尾迹 + 头部星芒光点）。
    /// </summary>
    private void RenderBoostSweepArc(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        OrbVisualStyle style,
        WpfColor cPrimary,
        WpfColor cAccent)
    {
        bool isLight = style == OrbVisualStyle.MinimalRing;
        double sweepR = isLight ? r - 2.1 * scale : r + 0.4 * scale;

        const int segCount = 14;
        const double totalTailDeg = 142.0;
        double stepDeg = totalTailDeg / segCount;

        // 外柔光带（集中在前半段 80°）
        var auraColor = isLight ? cPrimary : cAccent;
        var auraPen = new WpfPen(CreateFrozenBrush(WithAlpha(auraColor, (byte)(44 * _boostEnergy))), 4.8 * scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        auraPen.Freeze();
        dc.DrawGeometry(null, auraPen, BuildArcGeometry(center, sweepR, _boostSweepAngle - 78.0, 78.0));

        // 14 段渐变尾迹弧（尾端透明轻细 -> 头部高光饱满）
        var white = WpfColor.FromRgb(255, 255, 255);
        for (int i = 0; i < segCount; i++)
        {
            double t = (i + 1) / (double)segCount; // 0 -> 1 (尾 -> 头)
            double segStart = _boostSweepAngle - totalTailDeg + i * stepDeg;
            double segSweep = stepDeg + 1.8; // 轻微重叠消除接缝

            byte alpha = (byte)(Math.Clamp(Math.Pow(t, 1.85) * 245.0 * _boostEnergy, 0, 255));
            if (alpha < 4) continue;

            var segColor = isLight
                ? LerpColor(cPrimary, cAccent, t)
                : LerpColor(LerpColor(cPrimary, cAccent, t), white, Math.Pow(t, 3.0) * 0.62);

            double thickness = (0.75 + 1.95 * Math.Pow(t, 1.25)) * scale;
            var segPen = new WpfPen(CreateFrozenBrush(WithAlpha(segColor, alpha)), thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            segPen.Freeze();
            dc.DrawGeometry(null, segPen, BuildArcGeometry(center, sweepR, segStart, segSweep));
        }

        // 扫弧头部星芒光点
        double headRad = _boostSweepAngle * Math.PI / 180.0;
        var headPt = new WpfPoint(center.X + sweepR * Math.Cos(headRad), center.Y + sweepR * Math.Sin(headRad));
        var headHalo = new RadialGradientBrush(
            WithAlpha(isLight ? cPrimary : white, (byte)(185 * _boostEnergy)),
            WithAlpha(auraColor, 0));
        headHalo.Freeze();
        double haloR = 3.8 * scale;
        dc.DrawEllipse(headHalo, null, headPt, haloR, haloR);

        var beadColor = isLight ? cAccent : white;
        dc.DrawEllipse(CreateFrozenBrush(WithAlpha(beadColor, (byte)(245 * _boostEnergy))), null, headPt, 1.25 * scale, 1.25 * scale);
    }

    /// <summary>
    /// 阶段 2：错峰 120ms 双层扩散细光环（主脉冲 + 副细环）。
    /// </summary>
    private void RenderStaggeredRipples(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        OrbVisualStyle style,
        WpfColor cPrimary,
        WpfColor cAccent)
    {
        bool isLight = style == OrbVisualStyle.MinimalRing;

        // 主脉冲环
        if (_ring1Progress < 1.0)
        {
            double t = _ring1Progress;
            double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
            double pr = r + ease * 10.2 * scale;
            byte alpha = (byte)(Math.Clamp((1.0 - t) * (1.0 - t * 0.25) * (isLight ? 195 : 220), 0, 255));
            double stroke = (1.85 - t * 1.15) * scale;
            var ringColor = isLight ? cPrimary : cAccent;
            var pen = new WpfPen(CreateFrozenBrush(WithAlpha(ringColor, alpha)), Math.Max(0.45, stroke));
            pen.Freeze();
            dc.DrawEllipse(null, pen, center, pr, pr);
        }

        // 延迟 120ms 副细环（更轻盈、更通透、略广扩散）
        if (_ring2Delay <= 0.0 && _ring2Progress < 1.0)
        {
            double t = _ring2Progress;
            double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
            double pr = r + ease * 12.8 * scale;
            byte alpha = (byte)(Math.Clamp((1.0 - t) * (isLight ? 145 : 165), 0, 255));
            double stroke = (1.2 - t * 0.78) * scale;
            var ring2Color = isLight
                ? cAccent
                : LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.42);
            var pen = new WpfPen(CreateFrozenBrush(WithAlpha(ring2Color, alpha)), Math.Max(0.35, stroke));
            pen.Freeze();
            dc.DrawEllipse(null, pen, center, pr, pr);
        }
    }

    /// <summary>
    /// 阶段 2：10~14 颗微光粒子优雅迸发（大小 1.5~3.2px，速度衰减与平滑透明度淡出）。
    /// </summary>
    private void RenderSparkParticles(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        OrbVisualStyle style,
        WpfColor cPrimary,
        WpfColor cAccent)
    {
        bool isLight = style == OrbVisualStyle.MinimalRing;
        var white = WpfColor.FromRgb(255, 255, 255);

        for (int i = 0; i < _particles.Length; i++)
        {
            ref readonly var p = ref _particles[i];
            if (!p.Active) continue;

            double lifeT = Math.Clamp(p.Age / p.Lifetime, 0.0, 1.0);
            // 迅速亮起 + 丝滑三次方淡出
            double alphaFactor = lifeT < 0.12
                ? lifeT / 0.12
                : Math.Pow(1.0 - (lifeT - 0.12) / 0.88, 1.75);
            if (alphaFactor <= 0.01) continue;

            double dist = r + p.RadiusOffset * scale;
            var pt = new WpfPoint(center.X + dist * Math.Cos(p.AngleRad), center.Y + dist * Math.Sin(p.AngleRad));

            WpfColor pColor = p.Variant switch
            {
                0 => cAccent,
                1 => isLight ? cPrimary : LerpColor(cAccent, white, 0.52),
                _ => isLight ? LerpColor(cPrimary, cAccent, 0.5) : LerpColor(cPrimary, white, 0.72)
            };

            double shrink = 1.0 - lifeT * 0.45;
            double dotR = Math.Clamp(p.BaseRadius * shrink * scale, 0.55, 1.85);
            double haloR = dotR * 2.25;

            byte haloAlpha = (byte)(Math.Clamp(alphaFactor * (isLight ? 95 : 125), 0, 255));
            var haloBrush = new RadialGradientBrush(
                WithAlpha(pColor, haloAlpha),
                WithAlpha(pColor, 0));
            haloBrush.Freeze();
            dc.DrawEllipse(haloBrush, null, pt, haloR, haloR);

            byte coreAlpha = (byte)(Math.Clamp(alphaFactor * 245, 0, 255));
            dc.DrawEllipse(CreateFrozenBrush(WithAlpha(pColor, coreAlpha)), null, pt, dotR, dotR);
        }
    }

    private static void GetStatusColors(double pct, OrbVisualStyle style, out WpfColor primary, out WpfColor deep, out WpfColor accent)
    {
        if (pct >= 80)
        {
            primary = WpfColor.FromRgb(251, 113, 133);
            deep = WpfColor.FromRgb(225, 29, 72);
            accent = WpfColor.FromRgb(244, 63, 94);
            return;
        }
        if (pct >= 62)
        {
            primary = WpfColor.FromRgb(251, 191, 36);
            deep = WpfColor.FromRgb(217, 119, 6);
            accent = WpfColor.FromRgb(245, 158, 11);
            return;
        }

        switch (style)
        {
            case OrbVisualStyle.MinimalRing:
                primary = WpfColor.FromRgb(14, 165, 233);
                deep = WpfColor.FromRgb(2, 132, 199);
                accent = WpfColor.FromRgb(16, 185, 129);
                break;
            case OrbVisualStyle.HudRadar:
                primary = WpfColor.FromRgb(103, 232, 249);
                deep = WpfColor.FromRgb(8, 145, 178);
                accent = WpfColor.FromRgb(34, 211, 238);
                break;
            case OrbVisualStyle.AuroraGlow:
                primary = WpfColor.FromRgb(139, 92, 246);
                deep = WpfColor.FromRgb(79, 70, 229);
                accent = WpfColor.FromRgb(192, 132, 252);
                break;
            default:
                primary = WpfColor.FromRgb(52, 211, 153);
                deep = WpfColor.FromRgb(5, 150, 105);
                accent = WpfColor.FromRgb(16, 185, 129);
                break;
        }
    }

    private static StreamGeometry BuildWaveGeometry(
        double xStart,
        double xEnd,
        double yBottom,
        double yBase,
        double amp,
        double phase,
        double freq,
        double swirlAmount)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        double width = xEnd - xStart;
        const int steps = 22;
        double dx = width / steps;

        ctx.BeginFigure(new WpfPoint(xStart, yBottom), true, true);
        for (int i = 0; i <= steps; i++)
        {
            double x = xStart + i * dx;
            double u = i / (double)steps;
            double rad = u * Math.PI * 2.0 * freq + phase;
            double y = yBase + Math.Sin(rad) * amp;
            if (swirlAmount > 0.01)
                y += Math.Sin(rad * 1.95 - phase * 1.45) * amp * 0.34 * swirlAmount;
            ctx.LineTo(new WpfPoint(x, y), true, false);
        }
        ctx.LineTo(new WpfPoint(xEnd, yBottom), true, false);
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildWaveCrestGeometry(
        double xStart,
        double xEnd,
        double yBase,
        double amp,
        double phase,
        double freq,
        double swirlAmount)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        double width = xEnd - xStart;
        const int steps = 22;
        double dx = width / steps;

        for (int i = 0; i <= steps; i++)
        {
            double x = xStart + i * dx;
            double u = i / (double)steps;
            double rad = u * Math.PI * 2.0 * freq + phase;
            double y = yBase + Math.Sin(rad) * amp;
            if (swirlAmount > 0.01)
                y += Math.Sin(rad * 1.95 - phase * 1.45) * amp * 0.34 * swirlAmount;

            var pt = new WpfPoint(x, y);
            if (i == 0) ctx.BeginFigure(pt, false, false);
            else ctx.LineTo(pt, true, true);
        }
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildArcGeometry(WpfPoint center, double radius, double startDeg, double sweepDeg)
    {
        double clampedSweep = Math.Clamp(sweepDeg, 0.2, 359.5);
        double safeR = Math.Max(0.5, radius);
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = (startDeg + clampedSweep) * Math.PI / 180.0;
        var p1 = new WpfPoint(center.X + safeR * Math.Cos(startRad), center.Y + safeR * Math.Sin(startRad));
        var p2 = new WpfPoint(center.X + safeR * Math.Cos(endRad), center.Y + safeR * Math.Sin(endRad));

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(p1, false, false);
        ctx.ArcTo(p2, new WpfSize(safeR, safeR), 0, clampedSweep > 180.0, SweepDirection.Clockwise, true, false);
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildPieSectorGeometry(WpfPoint center, double radius, double startDeg, double sweepDeg)
    {
        double clampedSweep = Math.Clamp(sweepDeg, 0.2, 359.5);
        double safeR = Math.Max(0.5, radius);
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = (startDeg + clampedSweep) * Math.PI / 180.0;
        var pStart = new WpfPoint(center.X + safeR * Math.Cos(startRad), center.Y + safeR * Math.Sin(startRad));
        var pEnd = new WpfPoint(center.X + safeR * Math.Cos(endRad), center.Y + safeR * Math.Sin(endRad));

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(center, true, true);
        ctx.LineTo(pStart, false, false);
        ctx.ArcTo(pEnd, new WpfSize(safeR, safeR), 0, clampedSweep > 180.0, SweepDirection.Clockwise, false, false);
        geo.Freeze();
        return geo;
    }

    private static WpfColor WithAlpha(WpfColor c, byte alpha) => WpfColor.FromArgb(alpha, c.R, c.G, c.B);

    private static WpfColor LerpColor(WpfColor a, WpfColor b, double t)
    {
        double u = Math.Clamp(t, 0.0, 1.0);
        return WpfColor.FromArgb(
            (byte)Math.Round(a.A + (b.A - a.A) * u),
            (byte)Math.Round(a.R + (b.R - a.R) * u),
            (byte)Math.Round(a.G + (b.G - a.G) * u),
            (byte)Math.Round(a.B + (b.B - a.B) * u));
    }

    private static SolidColorBrush CreateFrozenBrush(WpfColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static WpfPen CreateFrozenPen(WpfColor color, double thickness, bool roundCap)
    {
        var pen = new WpfPen(CreateFrozenBrush(color), thickness);
        if (roundCap)
        {
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
        }
        pen.Freeze();
        return pen;
    }

    private static WpfPen CreateFrozenGradientPen(WpfColor start, WpfColor end, double thickness, bool roundCap)
    {
        var grad = CreateFrozenLinearGradient(start, end, new WpfPoint(0, 0), new WpfPoint(1, 1));
        var pen = new WpfPen(grad, thickness);
        if (roundCap)
        {
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
        }
        pen.Freeze();
        return pen;
    }

    private static LinearGradientBrush CreateFrozenLinearGradient(WpfColor c1, WpfColor c2, WpfPoint start, WpfPoint end)
    {
        var brush = new LinearGradientBrush(c1, c2, start, end);
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush CreateMinimalDiscBrush()
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(WpfColor.FromRgb(255, 255, 255), 0.0),
            new GradientStop(WpfColor.FromRgb(247, 250, 253), 0.65),
            new GradientStop(WpfColor.FromRgb(236, 242, 249), 1.0)
        };
        var brush = new LinearGradientBrush(stops, new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateMinimalPointLightBrush()
    {
        var brush = new RadialGradientBrush(
            WpfColor.FromArgb(235, 255, 255, 255),
            WpfColor.FromArgb(0, 255, 255, 255))
        {
            Center = new WpfPoint(0.5, 0.22),
            GradientOrigin = new WpfPoint(0.5, 0.16),
            RadiusX = 0.52,
            RadiusY = 0.34
        };
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateHudDialBrush()
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(WpfColor.FromRgb(12, 20, 34), 0.0),
            new GradientStop(WpfColor.FromRgb(6, 10, 18), 0.78),
            new GradientStop(WpfColor.FromRgb(4, 7, 13), 1.0)
        };
        var brush = new RadialGradientBrush(stops);
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateAuroraNebulaBrush()
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(WpfColor.FromRgb(28, 19, 54), 0.0),
            new GradientStop(WpfColor.FromRgb(14, 10, 30), 0.72),
            new GradientStop(WpfColor.FromRgb(8, 5, 18), 1.0)
        };
        var brush = new RadialGradientBrush(stops)
        {
            Center = new WpfPoint(0.45, 0.38),
            GradientOrigin = new WpfPoint(0.40, 0.32),
            RadiusX = 0.82,
            RadiusY = 0.82
        };
        brush.Freeze();
        return brush;
    }
}
