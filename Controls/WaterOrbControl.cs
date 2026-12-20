using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SpeedBall.Themes;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using WpfSize = System.Windows.Size;

namespace SpeedBall.Controls;

/// <summary>
/// 随主题深度融合的 14 形态低开销核心监控球（纯 DrawingContext 硬件加速 + 冻结画刷缓存）：
/// - 经典 4 态：LiquidGlass, MinimalRing, HudRadar, AuroraGlow
/// - 扩展 10 态：Hextech, StarWars, Marvel, Hogwarts, Evangelion, Minecraft, Cyberpunk, Ghibli, Zelda, Sakura
///
/// 内置两阶段清理内存物理动效（动态 30~42fps，MinimalRing 静止 0% CPU）与 10 套主题定制加速粒子特效：
/// - StartBoostingEffect(): 高速尾迹流光扫弧 + 液面抽吸旋涡 + 中心柔和呼吸高光（Marvel 额外迸发外圈电光蓝闪电）
/// - FinishBoostingEffect(bool): 10~14 颗主题专属粒子迸发 + 错峰 120ms 双细光环 + 阻尼弹性水位落位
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
        public double BaseRadius; // 0.75 ~ 1.6 px
        public double Rotation;
        public double SpinSpeed;
        public double Age;
        public double Lifetime;
        public byte Variant; // 0=主色, 1=提亮/高光, 2=主题点缀色
        public int Seed;
    }

    private static readonly TimeSpan HighFpsInterval = TimeSpan.FromMilliseconds(24); // ~42fps
    private static readonly TimeSpan NormalFpsInterval = TimeSpan.FromMilliseconds(33); // ~30fps
    private static readonly double[] HudRadarSliceSweeps = { 68.0, 52.0, 38.0, 25.0, 14.0, 6.0 };
    private static readonly byte[] HudRadarSliceAlphas = { 8, 9, 11, 14, 18, 24 };

    // 星战背景固定星点极坐标 (归一化半径 0..1, 角度 deg, 尺寸系数, 闪烁相位)
    private static readonly (double R, double Deg, double Size, double Phase)[] StarWarsStars =
    {
        (0.68, -145, 0.72, 0.3), (0.76, -62, 0.85, 1.4), (0.62, -24, 0.60, 2.2),
        (0.79, 28, 0.78, 3.1),   (0.70, 96, 0.65, 4.0),  (0.74, 152, 0.82, 5.1),
        (0.56, -108, 0.55, 2.7), (0.58, 128, 0.58, 0.9)
    };

    // 霍格沃茨 4 颗极小四角魔法星点 (归一化半径, 角度 deg, 相位)
    private static readonly (double R, double Deg, double Phase)[] HogwartsStars =
    {
        (0.70, -135, 0.0), (0.72, -38, 1.6), (0.68, 42, 3.1), (0.73, 138, 4.7)
    };

    // 宫崎骏森林 3 颗缓慢轻飘暖琥珀萤火点 (基础半径, 基础角度 deg, 飘动频率, 相位)
    private static readonly (double R, double Deg, double Freq, double Phase)[] GhibliFireflies =
    {
        (0.64, -125, 0.95, 0.4), (0.69, -28, 0.78, 2.3), (0.60, 148, 1.12, 4.2)
    };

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

    // 新增 10 套主题静态底盘冻结画刷
    private static readonly RadialGradientBrush HextechCavityBrush = CreateRadial3(
        WpfColor.FromRgb(16, 40, 62), WpfColor.FromRgb(8, 20, 36), WpfColor.FromRgb(4, 11, 22), 0.45, 0.35);
    private static readonly RadialGradientBrush StarWarsDiscBrush = CreateRadial3(
        WpfColor.FromRgb(22, 26, 36), WpfColor.FromRgb(11, 13, 19), WpfColor.FromRgb(5, 6, 10), 0.48, 0.36);
    private static readonly RadialGradientBrush MarvelCavityBrush = CreateRadial3(
        WpfColor.FromRgb(24, 34, 48), WpfColor.FromRgb(12, 18, 28), WpfColor.FromRgb(6, 9, 16), 0.5, 0.5);
    private static readonly RadialGradientBrush HogwartsDiscBrush = CreateRadial3(
        WpfColor.FromRgb(36, 26, 46), WpfColor.FromRgb(19, 14, 28), WpfColor.FromRgb(10, 7, 16), 0.44, 0.34);
    private static readonly RadialGradientBrush EvangelionDiscBrush = CreateRadial3(
        WpfColor.FromRgb(30, 16, 46), WpfColor.FromRgb(16, 9, 26), WpfColor.FromRgb(8, 5, 14), 0.5, 0.45);
    private static readonly RadialGradientBrush MinecraftSlateBrush = CreateRadial3(
        WpfColor.FromRgb(33, 41, 52), WpfColor.FromRgb(20, 25, 34), WpfColor.FromRgb(12, 15, 22), 0.45, 0.35);
    private static readonly RadialGradientBrush CyberpunkDiscBrush = CreateRadial3(
        WpfColor.FromRgb(24, 20, 34), WpfColor.FromRgb(13, 11, 20), WpfColor.FromRgb(7, 6, 12), 0.5, 0.42);
    private static readonly RadialGradientBrush GhibliForestBrush = CreateRadial3(
        WpfColor.FromRgb(18, 44, 38), WpfColor.FromRgb(10, 26, 24), WpfColor.FromRgb(6, 15, 14), 0.45, 0.32);
    private static readonly RadialGradientBrush ZeldaSlateBrush = CreateRadial3(
        WpfColor.FromRgb(30, 42, 56), WpfColor.FromRgb(18, 26, 37), WpfColor.FromRgb(11, 16, 24), 0.46, 0.36);
    private static readonly LinearGradientBrush SakuraWashiBrush = CreateSakuraWashiBrush();
    private static readonly RadialGradientBrush SakuraTopLightBrush = CreateSakuraTopLightBrush();

    // 按 (OrbVisualStyle, StatusBand, ScaleBucket, OrbCoreBg) 缓存冻结画刷/画笔，消除稳态 GC 分配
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

        // Hextech
        public LinearGradientBrush? HextechBackWaveBrush;
        public LinearGradientBrush? HextechFrontWaveBrush;
        public WpfPen? HextechCrestPen;
        public WpfPen? HextechGoldOuterPen;
        public WpfPen? HextechInnerRunePen;
        public WpfPen? HextechArcPen;
        public SolidColorBrush? HextechClaspFill;
        public WpfPen? HextechClaspStroke;

        // StarWars
        public WpfPen? StarWarsRimPen;
        public WpfPen? StarWarsEquatorPen;
        public WpfPen? StarWarsTrackPen;
        public WpfPen? StarWarsSaberGlowPen;
        public WpfPen? StarWarsSaberMidPen;
        public WpfPen? StarWarsSaberCorePen;

        // Marvel
        public RadialGradientBrush? MarvelCoreGlowBrush;
        public WpfPen? MarvelOuterBezelPen;
        public WpfPen? MarvelInnerRingPen;
        public WpfPen? MarvelSegUnlitPen;
        public WpfPen? MarvelSegLitPen;
        public WpfPen? MarvelSegGlowPen;

        // Hogwarts
        public WpfPen? HogwartsOuterGoldPen;
        public WpfPen? HogwartsAstrolabePen1;
        public WpfPen? HogwartsAstrolabePen2;
        public WpfPen? HogwartsArcGlowPen;
        public WpfPen? HogwartsArcPen;

        // Evangelion
        public WpfPen? EvaHoneycombPen;
        public WpfPen? EvaBezelPen;
        public WpfPen? EvaTrackPen;
        public WpfPen? EvaArcGlowPen;
        public WpfPen? EvaArcPen;
        public WpfPen? EvaNervTickPen;
        public WpfPen? EvaNervMinorPen;

        // Minecraft
        public WpfPen? McBezelPen;
        public WpfPen? McDiamondFacetPen;
        public RadialGradientBrush? McDiamondCoreBrush;
        public SolidColorBrush? McSegUnlitBrush;
        public SolidColorBrush[]? McSegLitBrushes;

        // Cyberpunk
        public WpfPen? CyberTrackPen;
        public WpfPen? CyberYellowOuterPen;
        public WpfPen? CyberYellowInnerPen;
        public WpfPen? CyberMagentaArcPen;
        public WpfPen? CyberTickPen;
        public WpfPen? CyberProgressPen;

        // Ghibli
        public LinearGradientBrush? GhibliBackWaveBrush;
        public LinearGradientBrush? GhibliFrontWaveBrush;
        public WpfPen? GhibliCrestPen;
        public WpfPen? GhibliTrackPen;
        public WpfPen? GhibliArcPen;

        // Zelda
        public WpfPen? ZeldaTriforcePen;
        public WpfPen? ZeldaRuneRingPen;
        public WpfPen? ZeldaRuneDotPen;
        public WpfPen? ZeldaArcGlowPen;
        public WpfPen? ZeldaArcPen;

        // Sakura
        public WpfPen? SakuraOuterHairline;
        public WpfPen? SakuraTrackPen;
        public WpfPen? SakuraHaloPen;
        public WpfPen? SakuraArcPen;
        public WpfPen? SakuraInnerArcPen;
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

    // 连续波浪 / 极光 / 雷达 / 主题装饰相位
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
    private double _springSettleRemaining;
    private bool _freedSignificant;
    private double _ring1Progress = 1.0;
    private double _ring2Delay;
    private double _ring2Progress = 1.0;
    private double _finishFlash;

    private DateTime _lastTick = DateTime.UtcNow;
    private DispatcherTimer? _animTimer;

    public WaterOrbControl()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private static double SafeDouble(double v, double fallback = 0.0) => double.IsFinite(v) ? v : fallback;
    private static double SanitizePercent(double v) => double.IsFinite(v) ? Math.Clamp(v, 0.0, 100.0) : 0.0;

    private static bool IsLightOrb(OrbVisualStyle style)
    {
        return (ThemeManager.Current?.IsLight ?? false)
            || style is OrbVisualStyle.MinimalRing or OrbVisualStyle.Sakura;
    }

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
    /// 保留原有兼容接口：触发一次轻巧的脉冲光环、主题定制粒子与水波涟漪。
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
    /// 清理阶段 2（清理完成瞬间）：10~14 颗主题定制粒子四周迸发 + 错峰 120ms 双细光环 + 阻尼弹性水位落位。
    /// </summary>
    public void FinishBoostingEffect(bool freedSignificant)
    {
        double visualPct = SanitizePercent(_displayPercent - _boostDipOffset);
        _isBoosting = false;
        _freedSignificant = freedSignificant;

        _displayPercent = visualPct;
        _boostDipOffset = 0.0;

        double target = SanitizePercent(Percent);
        double delta = target - _displayPercent;
        _levelVelocity = delta < -0.5
            ? Math.Clamp(delta * 2.8 - (freedSignificant ? 18.0 : 10.0), -110.0, -16.0)
            : Math.Clamp(delta * 3.0 + (freedSignificant ? 18.0 : 10.0), -45.0, 68.0);

        _springSettleRemaining = freedSignificant ? 1.35 : 1.05;
        _boostWaveAmp = freedSignificant ? 0.98 : 0.65;

        _ring1Progress = 0.0;
        _ring2Delay = 0.12;
        _ring2Progress = 0.0;
        _finishFlash = freedSignificant ? 1.0 : 0.68;

        SpawnBurstParticles(count: freedSignificant ? 13 : 11, vigorous: freedSignificant);

        EnsureTimerRunning(highFps: true);
        InvalidateVisual();
    }

    private void SpawnBurstParticles(int count, bool vigorous)
    {
        string particleStyle = ThemeManager.Current?.ParticleStyle ?? "Spark";
        int targetCount = particleStyle switch
        {
            "Lightning" => vigorous ? 13 : 11, // 前 6 颗为径向折线闪电，后 5~7 颗为碎电火花
            "Star" => vigorous ? 12 : 10,
            "Petal" => vigorous ? 12 : 10,
            _ => Math.Clamp(count, 10, 14)
        };
        int n = Math.Clamp(targetCount, 10, _particles.Length);
        var rng = Random.Shared;
        double baseStep = (Math.PI * 2.0) / n;
        double phaseOffset = rng.NextDouble() * Math.PI * 2.0;

        bool slowFloat = particleStyle is "Petal" or "Firefly";
        bool fastStreak = particleStyle is "Plasma" or "Glitch" or "Lightning";

        for (int i = 0; i < _particles.Length; i++)
        {
            if (i >= n)
            {
                _particles[i].Active = false;
                continue;
            }

            double jitter = (rng.NextDouble() - 0.5) * baseStep * 0.42;
            double speedMin = slowFloat ? 14.0 : (fastStreak ? 25.0 : (vigorous ? 23.0 : 19.0));
            double speedSpan = slowFloat ? 10.0 : (fastStreak ? 15.0 : (vigorous ? 14.0 : 11.0));
            double tanSpeed = slowFloat
                ? (rng.NextDouble() > 0.5 ? 1.0 : -1.0) * (0.35 + rng.NextDouble() * 0.45)
                : 0.16 + rng.NextDouble() * 0.30;
            double lifeBase = slowFloat ? 0.68 : (particleStyle == "Lightning" ? 0.40 : (vigorous ? 0.54 : 0.48));

            _particles[i] = new SparkParticle
            {
                Active = true,
                AngleRad = phaseOffset + i * baseStep + jitter,
                RadiusOffset = -0.2 + rng.NextDouble() * 1.2,
                RadialSpeed = speedMin + rng.NextDouble() * speedSpan,
                TangentialRadSpeed = tanSpeed,
                BaseRadius = 0.78 + rng.NextDouble() * 0.82,
                Rotation = rng.NextDouble() * Math.PI * 2.0,
                SpinSpeed = (rng.NextDouble() - 0.5) * (slowFloat ? 4.2 : 6.8),
                Age = 0.0,
                Lifetime = lifeBase + rng.NextDouble() * 0.24,
                Variant = (byte)(i % 3),
                Seed = rng.Next(1, 100000)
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
        double dt = Math.Clamp(SafeDouble((now - _lastTick).TotalSeconds, 0.033), 0.005, 0.065);
        _lastTick = now;

        double targetPct = SanitizePercent(Percent);
        var style = ThemeManager.Current?.OrbStyle ?? OrbVisualStyle.LiquidGlass;

        // 1. 阶段 1 清理中状态推进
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

        // 2. 水位物理更新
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
                _levelVelocity = SafeDouble(_levelVelocity + accel * h, 0.0);
                _displayPercent = SanitizePercent(_displayPercent + _levelVelocity * h);
            }
        }
        else if (!_isBoosting)
        {
            double diff = targetPct - _displayPercent;
            _displayPercent = SanitizePercent(_displayPercent + diff * Math.Min(1.0, dt * 7.2));
            _levelVelocity = SafeDouble(_levelVelocity * Math.Pow(0.08, dt), 0.0);
        }

        // 3. 双层错峰光环与余辉更新
        if (_ring1Progress < 1.0)
            _ring1Progress = Math.Min(1.0, _ring1Progress + dt * 1.72);

        if (_ring2Delay > 0.0)
            _ring2Delay = Math.Max(0.0, _ring2Delay - dt);
        else if (_ring2Progress < 1.0)
            _ring2Progress = Math.Min(1.0, _ring2Progress + dt * 1.56);

        if (_finishFlash > 0.008)
            _finishFlash = Math.Max(0.0, _finishFlash - dt * 3.1);
        else
            _finishFlash = 0.0;

        // 4. 粒子运动学更新（严格限制在安全半径内，防止窗口 Margin 裁切）
        if (_activeParticleCount > 0)
        {
            double drag = Math.Pow(0.085, dt);
            double tanDrag = Math.Pow(0.38, dt);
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

                _particles[i].RadiusOffset = Math.Clamp(_particles[i].RadiusOffset + _particles[i].RadialSpeed * dt, -1.0, 11.8);
                _particles[i].RadialSpeed *= drag;
                _particles[i].AngleRad += _particles[i].TangentialRadSpeed * dt;
                _particles[i].TangentialRadSpeed *= tanDrag;
                _particles[i].Rotation += _particles[i].SpinSpeed * dt;
                alive++;
            }
            _activeParticleCount = alive;
        }

        // 5. 连续波浪 / 雷达 / 主题装饰相位更新
        double waveSpeedMul = 1.0 + _boostEnergy * 3.2 + _boostWaveAmp * 1.6;
        _phase1 = (_phase1 + dt * 2.35 * waveSpeedMul) % (Math.PI * 2.0);
        _phase2 = (_phase2 - dt * 1.75 * waveSpeedMul) % (Math.PI * 2.0);
        _auroraBreath = (_auroraBreath + dt * 1.65) % (Math.PI * 2.0);

        double baseRotDeg = style switch
        {
            OrbVisualStyle.AuroraGlow => 44.0,
            OrbVisualStyle.HudRadar => 68.0,
            OrbVisualStyle.Hextech => 16.0,
            OrbVisualStyle.Hogwarts => 14.0,
            OrbVisualStyle.Zelda => 18.0,
            OrbVisualStyle.Cyberpunk => 26.0,
            OrbVisualStyle.Sakura => 14.0,
            _ => 30.0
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
            _animTimer?.Stop();
            return;
        }

        var desiredInterval = highFps ? HighFpsInterval : NormalFpsInterval;
        if (_animTimer != null && _animTimer.Interval != desiredInterval)
            _animTimer.Interval = desiredInterval;

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = SafeDouble(ActualWidth);
        double h = SafeDouble(ActualHeight);
        if (w <= 6.0 || h <= 6.0) return;

        double r = Math.Min(w, h) / 2.0 - 2.2;
        if (r <= 2.0) return;

        double scale = Math.Clamp(r / 20.8, 0.72, 1.25);
        var center = new WpfPoint(w / 2.0, h / 2.0);
        double effectivePct = SanitizePercent(_displayPercent - _boostDipOffset);
        var theme = ThemeManager.Current;
        var style = theme?.OrbStyle ?? OrbVisualStyle.LiquidGlass;
        string particleStyle = theme?.ParticleStyle ?? "Spark";
        bool isLight = IsLightOrb(style);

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
            case OrbVisualStyle.Hextech:
                RenderHextech(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.StarWars:
                RenderStarWars(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Marvel:
                RenderMarvel(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Hogwarts:
                RenderHogwarts(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Evangelion:
                RenderEvangelion(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Minecraft:
                RenderMinecraft(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Cyberpunk:
                RenderCyberpunk(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Ghibli:
                RenderGhibli(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Zelda:
                RenderZelda(dc, center, r, scale, effectivePct, cache);
                break;
            case OrbVisualStyle.Sakura:
                RenderSakura(dc, center, r, scale, effectivePct, cache);
                break;
            default:
                RenderLiquidGlass(dc, center, r, scale, effectivePct, cache);
                break;
        }

        // 2. 清理阶段 1：中心柔和呼吸径向高光 + 外圈高速流光尾迹扫弧（Marvel 额外迸发外圈闪电）
        if (_boostEnergy > 0.01)
        {
            RenderBoostCenterBreath(dc, center, r, isLight, cPrimary, cAccent);
            RenderBoostSweepArc(dc, center, r, scale, isLight, cPrimary, cAccent);
            if (style == OrbVisualStyle.Marvel || string.Equals(particleStyle, "Lightning", StringComparison.OrdinalIgnoreCase))
            {
                RenderMarvelBoostLightning(dc, center, r, scale, _boostEnergy);
            }
        }

        // 3. 清理完成瞬间外缘柔和提亮余辉
        if (_finishFlash > 0.01)
        {
            double flashR = isLight ? r - 2.0 * scale : r;
            var flashColor = isLight
                ? cAccent
                : LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.35);
            byte flashAlpha = (byte)Math.Clamp(155.0 * _finishFlash, 0.0, 255.0);
            var flashPen = CreateFrozenPen(WithAlpha(flashColor, flashAlpha), Math.Max(0.5, 2.2 * scale), roundCap: false);
            dc.DrawEllipse(null, flashPen, center, flashR, flashR);
        }

        // 4. 清理阶段 2：错峰 120ms 双层扩散细光环
        RenderStaggeredRipples(dc, center, r, scale, isLight, cPrimary, cAccent);

        // 5. 清理阶段 2：10 套主题定制加速粒子迸发
        if (_activeParticleCount > 0)
        {
            RenderThemedParticles(dc, center, r, scale, style, particleStyle, isLight, cPrimary, cAccent);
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
        int statusBand = style == OrbVisualStyle.StarWars
            ? (pct >= 75.0 ? 2 : 0)
            : (pct >= 80.0 ? 2 : (pct >= 62.0 ? 1 : 0));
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
                c.MinimalOuterHairline = CreateFrozenPen(WpfColor.FromArgb(26, 15, 23, 42), 0.9 * scale, false);
                c.MinimalTrackPen = CreateFrozenPen(WpfColor.FromArgb(24, 15, 23, 42), 2.55 * scale, false);
                c.MinimalMinorTickPen = CreateFrozenPen(WpfColor.FromArgb(28, 15, 23, 42), 0.65 * scale, false);
                c.MinimalMajorTickPen = CreateFrozenPen(WpfColor.FromArgb(46, 15, 23, 42), 0.8 * scale, false);
                c.MinimalHaloPen = CreateFrozenGradientPen(WithAlpha(cPrimary, 42), WithAlpha(cAccent, 42), 4.4 * scale, true);
                c.MinimalArcPen = CreateFrozenGradientPen(cPrimary, cAccent, 2.75 * scale, true);
                break;

            case OrbVisualStyle.HudRadar:
                c.HudBezelPen = CreateFrozenPen(WithAlpha(cAccent, 72), 0.95 * scale, false);
                var wedges = new SolidColorBrush[HudRadarSliceAlphas.Length];
                for (int i = 0; i < HudRadarSliceAlphas.Length; i++)
                    wedges[i] = CreateFrozenBrush(WithAlpha(cAccent, HudRadarSliceAlphas[i]));
                c.HudWedgeBrushes = wedges;
                c.HudBeamPen = CreateFrozenPen(WithAlpha(cPrimary, 175), 0.95 * scale, true);
                c.HudScanArcPen = CreateFrozenPen(WithAlpha(cPrimary, 145), 1.15 * scale, true);
                c.HudReticlePen = CreateFrozenPen(WithAlpha(cAccent, 38), 0.7 * scale, false);
                c.HudCrossPen = CreateFrozenPen(WithAlpha(cPrimary, 52), 0.75 * scale, false);
                c.HudUnlitPen = CreateFrozenPen(WpfColor.FromArgb(40, 125, 211, 252), 1.0 * scale, false);
                c.HudLitPen = CreateFrozenPen(cAccent, 1.75 * scale, false);
                c.HudHeadLitPen = CreateFrozenPen(LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.35), 1.95 * scale, false);
                break;

            case OrbVisualStyle.AuroraGlow:
                c.AuroraFrontWaveBrush = CreateFrozenLinear3(
                    WithAlpha(cAccent, 210), WithAlpha(cPrimary, 215), WithAlpha(cDeep, 238),
                    new WpfPoint(0.15, 0), new WpfPoint(0.85, 1));
                c.AuroraCrestPen = CreateFrozenPen(WpfColor.FromArgb(135, 245, 208, 254), 0.9 * scale, false);
                c.AuroraBaseTrackPen = CreateFrozenPen(WpfColor.FromArgb(34, 196, 181, 253), 1.3 * scale, false);
                break;

            case OrbVisualStyle.Hextech:
                c.HextechBackWaveBrush = CreateFrozenLinearGradient(
                    WithAlpha(cPrimary, 88), WithAlpha(cDeep, 48), new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                c.HextechFrontWaveBrush = CreateFrozenLinear3(
                    WithAlpha(LerpColor(cPrimary, WpfColor.FromRgb(224, 255, 255), 0.25), 220),
                    WithAlpha(cPrimary, 205),
                    WithAlpha(cDeep, 235),
                    new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                c.HextechCrestPen = CreateFrozenPen(WithAlpha(WpfColor.FromRgb(186, 255, 255), 150), 0.95 * scale, true);
                c.HextechGoldOuterPen = CreateFrozenGradientPen(
                    WpfColor.FromRgb(212, 175, 95), WpfColor.FromRgb(146, 108, 46), 1.55 * scale, false);
                c.HextechInnerRunePen = CreateFrozenPen(WpfColor.FromArgb(115, 103, 232, 249), 0.75 * scale, true);
                c.HextechArcPen = CreateFrozenGradientPen(
                    WpfColor.FromRgb(103, 232, 249), cPrimary, 1.9 * scale, true);
                c.HextechClaspFill = CreateFrozenBrush(WpfColor.FromRgb(200, 158, 76));
                c.HextechClaspStroke = CreateFrozenPen(WpfColor.FromRgb(245, 222, 150), 0.55 * scale, false);
                break;

            case OrbVisualStyle.StarWars:
                c.StarWarsRimPen = CreateFrozenPen(WpfColor.FromArgb(52, 148, 163, 184), 0.9 * scale, false);
                c.StarWarsEquatorPen = CreateFrozenPen(WpfColor.FromArgb(42, 203, 213, 225), 0.65 * scale, false);
                c.StarWarsTrackPen = CreateFrozenPen(WpfColor.FromArgb(26, 226, 232, 240), 1.7 * scale, false);
                c.StarWarsSaberGlowPen = CreateFrozenPen(WithAlpha(cPrimary, 66), 4.8 * scale, true);
                c.StarWarsSaberMidPen = CreateFrozenPen(WithAlpha(cPrimary, 235), 2.35 * scale, true);
                c.StarWarsSaberCorePen = CreateFrozenPen(WpfColor.FromArgb(235, 255, 255, 255), 0.95 * scale, true);
                break;

            case OrbVisualStyle.Marvel:
                c.MarvelCoreGlowBrush = new RadialGradientBrush(
                    WithAlpha(cPrimary, 78), WithAlpha(cPrimary, 0));
                c.MarvelCoreGlowBrush.Freeze();
                c.MarvelOuterBezelPen = CreateFrozenPen(WpfColor.FromArgb(72, 148, 163, 184), 1.15 * scale, false);
                c.MarvelInnerRingPen = CreateFrozenPen(WithAlpha(cPrimary, 90), 0.85 * scale, false);
                c.MarvelSegUnlitPen = CreateFrozenPen(WpfColor.FromArgb(36, 125, 211, 252), 2.35 * scale, false);
                c.MarvelSegLitPen = CreateFrozenPen(WithAlpha(cPrimary, 235), 2.45 * scale, false);
                c.MarvelSegGlowPen = CreateFrozenPen(WithAlpha(cAccent, 68), 4.5 * scale, false);
                break;

            case OrbVisualStyle.Hogwarts:
                c.HogwartsOuterGoldPen = CreateFrozenPen(WpfColor.FromArgb(72, 217, 173, 86), 1.0 * scale, false);
                c.HogwartsAstrolabePen1 = CreateFrozenPen(WpfColor.FromArgb(115, 245, 208, 118), 0.72 * scale, false);
                c.HogwartsAstrolabePen2 = CreateFrozenPen(WpfColor.FromArgb(88, 217, 158, 66), 0.65 * scale, false);
                c.HogwartsArcGlowPen = CreateFrozenPen(WithAlpha(cPrimary, 54), 4.2 * scale, true);
                c.HogwartsArcPen = CreateFrozenGradientPen(
                    WpfColor.FromRgb(254, 240, 138), cPrimary, 2.0 * scale, true);
                break;

            case OrbVisualStyle.Evangelion:
                c.EvaHoneycombPen = CreateFrozenPen(WpfColor.FromArgb(44, 168, 85, 247), 0.65 * scale, false);
                c.EvaBezelPen = CreateFrozenPen(WpfColor.FromArgb(108, 139, 92, 246), 1.05 * scale, false);
                c.EvaTrackPen = CreateFrozenPen(WpfColor.FromArgb(34, 74, 222, 128), 1.8 * scale, false);
                c.EvaArcGlowPen = CreateFrozenPen(WithAlpha(cPrimary, 56), 4.3 * scale, true);
                c.EvaArcPen = CreateFrozenGradientPen(cAccent, cPrimary, 2.2 * scale, true);
                c.EvaNervTickPen = CreateFrozenPen(WpfColor.FromArgb(220, 249, 115, 22), 1.75 * scale, false);
                c.EvaNervMinorPen = CreateFrozenPen(WpfColor.FromArgb(115, 249, 115, 22), 0.9 * scale, false);
                break;

            case OrbVisualStyle.Minecraft:
                c.McBezelPen = CreateFrozenPen(WpfColor.FromArgb(74, 100, 116, 139), 0.9 * scale, false);
                c.McDiamondFacetPen = CreateFrozenPen(WithAlpha(cPrimary, 64), 0.75 * scale, false);
                c.McDiamondCoreBrush = new RadialGradientBrush(
                    WithAlpha(cPrimary, 42), WithAlpha(cPrimary, 0));
                c.McDiamondCoreBrush.Freeze();
                c.McSegUnlitBrush = CreateFrozenBrush(WpfColor.FromArgb(42, 148, 163, 184));
                var mcBrushes = new SolidColorBrush[16];
                for (int i = 0; i < 16; i++)
                {
                    double t = i / 15.0;
                    mcBrushes[i] = CreateFrozenBrush(LerpColor(cPrimary, cAccent, t));
                }
                c.McSegLitBrushes = mcBrushes;
                break;

            case OrbVisualStyle.Cyberpunk:
                c.CyberTrackPen = CreateFrozenPen(WpfColor.FromArgb(36, 250, 204, 21), 1.2 * scale, false);
                c.CyberYellowOuterPen = CreateFrozenPen(WpfColor.FromRgb(250, 204, 21), 1.9 * scale, false);
                c.CyberYellowInnerPen = CreateFrozenPen(WpfColor.FromArgb(140, 250, 204, 21), 0.85 * scale, false);
                c.CyberMagentaArcPen = CreateFrozenPen(WpfColor.FromRgb(236, 72, 153), 1.85 * scale, false);
                c.CyberTickPen = CreateFrozenPen(WpfColor.FromArgb(125, 34, 211, 238), 0.85 * scale, false);
                c.CyberProgressPen = CreateFrozenGradientPen(cPrimary, cAccent, 2.35 * scale, false);
                break;

            case OrbVisualStyle.Ghibli:
                c.GhibliBackWaveBrush = CreateFrozenLinearGradient(
                    WithAlpha(cPrimary, 86), WithAlpha(cDeep, 48), new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                c.GhibliFrontWaveBrush = CreateFrozenLinear3(
                    WithAlpha(LerpColor(cPrimary, WpfColor.FromRgb(220, 252, 231), 0.22), 215),
                    WithAlpha(cPrimary, 198),
                    WithAlpha(cDeep, 230),
                    new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                c.GhibliCrestPen = CreateFrozenPen(WpfColor.FromArgb(132, 187, 247, 208), 0.9 * scale, true);
                c.GhibliTrackPen = CreateFrozenPen(WpfColor.FromArgb(36, 167, 243, 208), 1.35 * scale, false);
                c.GhibliArcPen = CreateFrozenGradientPen(cPrimary, WpfColor.FromRgb(167, 243, 208), 1.85 * scale, true);
                break;

            case OrbVisualStyle.Zelda:
                c.ZeldaTriforcePen = CreateFrozenPen(WpfColor.FromArgb(62, 234, 179, 8), 0.78 * scale, false);
                c.ZeldaRuneRingPen = CreateFrozenPen(WithAlpha(cPrimary, 55), 1.2 * scale, false);
                c.ZeldaRuneDotPen = CreateFrozenPen(WithAlpha(cPrimary, 145), 1.05 * scale, true);
                c.ZeldaArcGlowPen = CreateFrozenPen(WithAlpha(cPrimary, 58), 4.2 * scale, true);
                c.ZeldaArcPen = CreateFrozenGradientPen(
                    LerpColor(cPrimary, WpfColor.FromRgb(224, 242, 254), 0.35), cPrimary, 2.05 * scale, true);
                break;

            case OrbVisualStyle.Sakura:
                c.SakuraOuterHairline = CreateFrozenPen(WpfColor.FromArgb(46, 219, 39, 119), 0.9 * scale, false);
                c.SakuraTrackPen = CreateFrozenPen(WpfColor.FromArgb(34, 244, 114, 182), 2.15 * scale, false);
                c.SakuraHaloPen = CreateFrozenGradientPen(WithAlpha(cPrimary, 46), WithAlpha(cAccent, 42), 4.2 * scale, true);
                c.SakuraArcPen = CreateFrozenGradientPen(cPrimary, cAccent, 2.4 * scale, true);
                c.SakuraInnerArcPen = CreateFrozenPen(WpfColor.FromArgb(62, 244, 114, 182), 1.55 * scale, true);
                break;

            default: // LiquidGlass
                c.LiquidCavityBrush = CreateRadial3(
                    LerpColor(coreBg, WpfColor.FromRgb(30, 37, 50), 0.42), coreBg, WpfColor.FromRgb(6, 8, 12), 0.45, 0.35);
                c.LiquidBackWaveBrush = CreateFrozenLinearGradient(
                    WithAlpha(cPrimary, 98), WithAlpha(cDeep, 45), new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                c.LiquidFrontWaveBrush = CreateFrozenLinear3(
                    WithAlpha(LerpColor(cPrimary, WpfColor.FromRgb(255, 255, 255), 0.14), 232),
                    WithAlpha(cPrimary, 218),
                    WithAlpha(cDeep, 240),
                    new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
                var crestColor = LerpColor(cPrimary, WpfColor.FromRgb(255, 255, 255), 0.56);
                c.LiquidCrestPen = CreateFrozenPen(WithAlpha(crestColor, 145), 0.95 * scale, true);
                c.LiquidInnerShadowPen = CreateFrozenPen(WpfColor.FromArgb(90, 0, 0, 0), 1.2 * scale, false);
                c.LiquidCrescentOuterPen = CreateFrozenPen(WpfColor.FromArgb(62, 255, 255, 255), 1.15 * scale, true);
                c.LiquidCrescentCorePen = CreateFrozenPen(WpfColor.FromArgb(132, 255, 255, 255), 0.85 * scale, true);
                c.LiquidBottomBouncePen = CreateFrozenPen(WpfColor.FromArgb(28, 255, 255, 255), 0.8 * scale, true);
                c.LiquidTrackPen = CreateFrozenPen(WpfColor.FromArgb(30, 255, 255, 255), 1.55 * scale, false);
                c.LiquidArcPen = CreateFrozenGradientPen(
                    LerpColor(cPrimary, WpfColor.FromRgb(255, 255, 255), 0.16), cAccent, 1.95 * scale, true);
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

    #region 经典 4 套核心球体渲染

    private void RenderLiquidGlass(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(cache.LiquidCavityBrush, null, center, r, r);

        double innerR = Math.Max(1.0, r - 1.35 * scale);
        dc.PushClip(_liquidClipGeo);

        double baseY = center.Y + innerR - (2.0 * innerR * (pct / 100.0));
        double swirl = Math.Clamp(_boostEnergy * 0.9 + _boostWaveAmp * 0.6, 0.0, 1.0);
        double ampBack = (1.55 + _boostWaveAmp * 3.4) * scale;
        double ampFront = (2.15 + _boostWaveAmp * 4.2) * scale;

        dc.DrawGeometry(cache.LiquidBackWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY - 0.9 * scale, ampBack, _phase2, 1.65, swirl * 0.75));
        dc.DrawGeometry(cache.LiquidFrontWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY, ampFront, _phase1, 1.32, swirl));

        if (pct > 3.0 && pct < 97.0)
        {
            dc.DrawGeometry(null, cache.LiquidCrestPen,
                BuildWaveCrestGeometry(center.X - innerR - 1, center.X + innerR + 1, baseY, ampFront, _phase1, 1.32, swirl));
        }

        dc.DrawEllipse(LiquidTopSheenBrush, null, new WpfPoint(center.X, center.Y - innerR * 0.50), innerR * 0.66, innerR * 0.28);
        dc.DrawEllipse(null, cache.LiquidInnerShadowPen, center, innerR, innerR);
        dc.Pop();

        dc.DrawGeometry(null, cache.LiquidCrescentOuterPen, _crescentOuterGeo);
        dc.DrawGeometry(null, cache.LiquidCrescentCorePen, _crescentCoreGeo);
        dc.DrawGeometry(null, cache.LiquidBottomBouncePen, _bottomBounceGeo);
        dc.DrawEllipse(null, cache.LiquidTrackPen, center, r, r);

        if (pct > 0.5)
            dc.DrawGeometry(null, cache.LiquidArcPen, BuildArcGeometry(center, r, -90, Math.Min(359.4, pct * 3.6)));
    }

    private void RenderMinimalRing(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(MinimalDiscBrush, cache.MinimalOuterHairline, center, r, r);
        dc.DrawEllipse(MinimalPointLightBrush, null, center, Math.Max(1.0, r - 1.0), Math.Max(1.0, r - 1.0));

        double ringR = Math.Max(2.0, r - 2.1 * scale);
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
            dc.DrawLine(
                isMajor ? cache.MinimalMajorTickPen : cache.MinimalMinorTickPen,
                new WpfPoint(center.X + ir * Math.Cos(rad), center.Y + ir * Math.Sin(rad)),
                new WpfPoint(center.X + tickOuter * Math.Cos(rad), center.Y + tickOuter * Math.Sin(rad)));
        }

        if (pct > 0.5)
        {
            var arcGeo = BuildArcGeometry(center, ringR, -90, Math.Min(359.3, pct * 3.6));
            dc.DrawGeometry(null, cache.MinimalHaloPen, arcGeo);
            dc.DrawGeometry(null, cache.MinimalArcPen, arcGeo);
        }
    }

    private void RenderHudRadar(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(HudDialBrush, cache.HudBezelPen, center, r, r);

        double outerTickR = r - 1.7 * scale;
        double innerTickR = r - 5.2 * scale;
        double radarR = innerTickR - 1.1 * scale;

        if (radarR > 3.0)
        {
            var wedges = cache.HudWedgeBrushes!;
            for (int i = 0; i < HudRadarSliceSweeps.Length; i++)
            {
                double sweep = HudRadarSliceSweeps[i];
                dc.DrawGeometry(wedges[i], null, BuildPieSectorGeometry(center, radarR, _auroraAngle - sweep, sweep));
            }

            double headRad = _auroraAngle * Math.PI / 180.0;
            dc.DrawLine(cache.HudBeamPen,
                new WpfPoint(center.X + radarR * 0.22 * Math.Cos(headRad), center.Y + radarR * 0.22 * Math.Sin(headRad)),
                new WpfPoint(center.X + radarR * Math.Cos(headRad), center.Y + radarR * Math.Sin(headRad)));
            dc.DrawGeometry(null, cache.HudScanArcPen, BuildArcGeometry(center, radarR, _auroraAngle - 46.0, 46.0));
        }

        dc.DrawEllipse(null, cache.HudReticlePen, center, radarR * 0.82, radarR * 0.82);

        double crossInner = radarR * 0.56;
        double crossOuter = radarR * 0.96;
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X - crossOuter, center.Y), new WpfPoint(center.X - crossInner, center.Y));
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X + crossInner, center.Y), new WpfPoint(center.X + crossOuter, center.Y));
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X, center.Y - crossOuter), new WpfPoint(center.X, center.Y - crossInner));
        dc.DrawLine(cache.HudCrossPen, new WpfPoint(center.X, center.Y + crossInner), new WpfPoint(center.X, center.Y + crossOuter));

        const int segments = 24;
        int litCount = (int)Math.Round(segments * pct / 100.0);
        for (int i = 0; i < segments; i++)
        {
            double rad = (-90.0 + i * (360.0 / segments)) * Math.PI / 180.0;
            double segInner = (i % 6) == 0 ? innerTickR - 0.95 * scale : innerTickR;
            bool lit = i < litCount;
            bool isHead = lit && i == litCount - 1;
            dc.DrawLine(
                isHead ? cache.HudHeadLitPen : (lit ? cache.HudLitPen : cache.HudUnlitPen),
                new WpfPoint(center.X + segInner * Math.Cos(rad), center.Y + segInner * Math.Sin(rad)),
                new WpfPoint(center.X + outerTickR * Math.Cos(rad), center.Y + outerTickR * Math.Sin(rad)));
        }
    }

    private void RenderAuroraGlow(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(AuroraNebulaBrush, null, center, r, r);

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

        dc.DrawEllipse(AuroraTopGlossBrush, null, new WpfPoint(center.X, center.Y - innerR * 0.50), innerR * 0.64, innerR * 0.26);
        dc.Pop();

        double breath = 0.72 + 0.28 * Math.Sin(_auroraBreath);
        dc.DrawEllipse(null, cache.AuroraBaseTrackPen, center, r, r);

        var arc1Geo = BuildArcGeometry(center, r, _auroraAngle, 142);
        var arc2Geo = BuildArcGeometry(center, r, (_auroraAngle + 180.0) % 360.0, 118);

        var mist1Pen = CreateFrozenGradientPen(
            WpfColor.FromArgb((byte)(58 * breath), 167, 139, 250),
            WpfColor.FromArgb((byte)(46 * breath), 56, 189, 248), 4.2 * scale, true);
        var mist2Pen = CreateFrozenGradientPen(
            WpfColor.FromArgb((byte)(52 * breath), 192, 132, 252),
            WpfColor.FromArgb((byte)(46 * breath), 244, 114, 182), 3.8 * scale, true);
        var core1Pen = CreateFrozenGradientPen(
            WpfColor.FromArgb((byte)(235 * breath), 196, 181, 253),
            WpfColor.FromArgb((byte)(220 * breath), 56, 189, 248), 1.9 * scale, true);
        var core2Pen = CreateFrozenGradientPen(
            WpfColor.FromArgb((byte)(225 * breath), 216, 180, 254),
            WpfColor.FromArgb((byte)(215 * breath), 244, 114, 182), 1.7 * scale, true);

        dc.DrawGeometry(null, mist1Pen, arc1Geo);
        dc.DrawGeometry(null, mist2Pen, arc2Geo);
        dc.DrawGeometry(null, core1Pen, arc1Geo);
        dc.DrawGeometry(null, core2Pen, arc2Geo);
    }

    #endregion

    #region 新增 10 套特色主题球体渲染

    /// <summary>
    /// LoL 海克斯：深海蓝内腔 + 海克斯青流光液面 + 古铜金外环与 6 处六边形符文金属卡扣 + 缓慢旋转细海克斯符文内环。
    /// </summary>
    private void RenderHextech(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(HextechCavityBrush, null, center, r, r);

        double innerR = Math.Max(1.0, r - 1.5 * scale);
        dc.PushClip(_auroraClipGeo);

        double baseY = center.Y + innerR - (2.0 * innerR * (pct / 100.0));
        double swirl = Math.Clamp(_boostEnergy * 0.9 + _boostWaveAmp * 0.6, 0.0, 1.0);
        double ampBack = (1.35 + _boostWaveAmp * 3.0) * scale;
        double ampFront = (1.9 + _boostWaveAmp * 3.8) * scale;

        dc.DrawGeometry(cache.HextechBackWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY - 0.8 * scale, ampBack, _phase2, 1.55, swirl * 0.7));
        dc.DrawGeometry(cache.HextechFrontWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY, ampFront, _phase1, 1.30, swirl));

        if (pct > 3.0 && pct < 97.0)
        {
            dc.DrawGeometry(null, cache.HextechCrestPen,
                BuildWaveCrestGeometry(center.X - innerR - 1, center.X + innerR + 1, baseY, ampFront, _phase1, 1.30, swirl));
        }

        // 缓慢旋转的细海克斯符文内环（6 段断弧 + 符文节点）
        double runeR = innerR * 0.80;
        for (int i = 0; i < 6; i++)
        {
            double startDeg = _auroraAngle + i * 60.0;
            dc.DrawGeometry(null, cache.HextechInnerRunePen, BuildArcGeometry(center, runeR, startDeg, 36.0));
        }

        dc.DrawEllipse(LiquidTopSheenBrush, null, new WpfPoint(center.X, center.Y - innerR * 0.50), innerR * 0.60, innerR * 0.24);
        dc.Pop();

        // 古铜金外环 + 进度流光弧
        dc.DrawEllipse(null, cache.HextechGoldOuterPen, center, r, r);
        if (pct > 0.5)
        {
            dc.DrawGeometry(null, cache.HextechArcPen, BuildArcGeometry(center, r - 1.5 * scale, -90, Math.Min(359.3, pct * 3.6)));
        }

        // 6 处六边形符文金属卡扣
        double claspR = 1.65 * scale;
        for (int i = 0; i < 6; i++)
        {
            double rad = (-90.0 + i * 60.0) * Math.PI / 180.0;
            var pt = new WpfPoint(center.X + r * Math.Cos(rad), center.Y + r * Math.Sin(rad));
            dc.DrawGeometry(cache.HextechClaspFill, cache.HextechClaspStroke, BuildPolygonGeometry(pt, claspR, 6, rad));
        }
    }

    /// <summary>
    /// 星战光剑：银河碳黑盘 + 极简星点微纹 + 双色光剑能量弧（<75% 绝地蓝 #38BDF8，>=75% 西斯绯红 #EF4444）+ 死星式赤道瞄准环。
    /// </summary>
    private void RenderStarWars(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(StarWarsDiscBrush, cache.StarWarsRimPen, center, r, r);

        // 极简星点微纹（微弱呼吸闪烁）
        for (int i = 0; i < StarWarsStars.Length; i++)
        {
            var s = StarWarsStars[i];
            double rad = s.Deg * Math.PI / 180.0;
            double sr = r * s.R;
            var pt = new WpfPoint(center.X + sr * Math.Cos(rad), center.Y + sr * Math.Sin(rad));
            double twinkle = 0.45 + 0.55 * Math.Sin(_auroraBreath * 1.4 + s.Phase);
            byte alpha = (byte)Math.Clamp(165.0 * twinkle, 30.0, 220.0);
            double dotR = Math.Max(0.45, 0.85 * s.Size * scale);
            dc.DrawEllipse(CreateFrozenBrush(WpfColor.FromArgb(alpha, 226, 232, 240)), null, pt, dotR, dotR);
        }

        // 死星式极细赤道瞄准环与左右赤道槽刻度（避开中心百分比数字）
        double eqR = r * 0.78;
        dc.DrawEllipse(null, cache.StarWarsEquatorPen, center, eqR, eqR);
        dc.DrawLine(cache.StarWarsEquatorPen, new WpfPoint(center.X - r + 2.2 * scale, center.Y), new WpfPoint(center.X - eqR * 0.78, center.Y));
        dc.DrawLine(cache.StarWarsEquatorPen, new WpfPoint(center.X + eqR * 0.78, center.Y), new WpfPoint(center.X + r - 2.2 * scale, center.Y));

        // 外轨道 + 双色光剑能量弧（柔光外晕 + 饱和光刃 + 炙白内芯）
        double saberR = Math.Max(2.0, r - 1.5 * scale);
        dc.DrawEllipse(null, cache.StarWarsTrackPen, center, saberR, saberR);

        if (pct > 0.5)
        {
            double sweep = Math.Min(359.3, pct * 3.6);
            var arcGeo = BuildArcGeometry(center, saberR, -90, sweep);
            dc.DrawGeometry(null, cache.StarWarsSaberGlowPen, arcGeo);
            dc.DrawGeometry(null, cache.StarWarsSaberMidPen, arcGeo);
            dc.DrawGeometry(null, cache.StarWarsSaberCorePen, arcGeo);
        }
    }

    /// <summary>
    /// 漫威雷神/反应堆：阿斯加德深钢内腔 + 钢铁侠方舟反应堆式 10 段聚能环 + 中心微光核心（加速闪电在 OnRender 统一触发）。
    /// </summary>
    private void RenderMarvel(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(MarvelCavityBrush, cache.MarvelOuterBezelPen, center, r, r);

        // 中心柔和呼吸微光核心（不干扰百分比可读性）
        double pulse = 0.80 + 0.20 * Math.Sin(_auroraBreath * 1.8);
        double coreR = r * 0.62 * pulse;
        dc.DrawEllipse(cache.MarvelCoreGlowBrush, null, center, coreR, coreR);

        // 内圈精密反应堆骨架环
        double innerRingR = r * 0.66;
        dc.DrawEllipse(null, cache.MarvelInnerRingPen, center, innerRingR, innerRingR);

        // 10 段方舟反应堆聚能弧段（每段 36°，弧宽 26°，间隙 10°）
        const int coils = 10;
        double coilR = Math.Max(2.0, r - 2.6 * scale);
        int litCoils = (int)Math.Ceiling(coils * pct / 100.0);

        for (int i = 0; i < coils; i++)
        {
            double startDeg = -90.0 + i * 36.0 + 5.0;
            var segGeo = BuildArcGeometry(center, coilR, startDeg, 26.0);
            if (i < litCoils && pct > 0.5)
            {
                dc.DrawGeometry(null, cache.MarvelSegGlowPen, segGeo);
                dc.DrawGeometry(null, cache.MarvelSegLitPen, segGeo);
            }
            else
            {
                dc.DrawGeometry(null, cache.MarvelSegUnlitPen, segGeo);
            }
        }
    }

    /// <summary>
    /// 哈利波特魔法：暖夜幕底盘 + 金色星盘双偏心细金环（缓慢反向轻旋）+ 暖金流光进度弧 + 4 颗极小闪烁四角魔法星点。
    /// </summary>
    private void RenderHogwarts(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(HogwartsDiscBrush, cache.HogwartsOuterGoldPen, center, r, r);

        // 金色星盘双偏心细金环（缓慢反向轻旋，严格约束在内腔范围绝不越界）
        double a1 = _auroraAngle * Math.PI / 180.0;
        double a2 = (-_auroraAngle * 0.78 + 55.0) * Math.PI / 180.0;
        double ecc1 = 1.45 * scale;
        double ecc2 = 1.25 * scale;
        double ring1R = Math.Max(2.0, r * 0.77);
        double ring2R = Math.Max(2.0, r * 0.67);

        var c1 = new WpfPoint(center.X + ecc1 * Math.Cos(a1), center.Y + ecc1 * Math.Sin(a1));
        var c2 = new WpfPoint(center.X + ecc2 * Math.Cos(a2), center.Y + ecc2 * Math.Sin(a2));
        dc.DrawEllipse(null, cache.HogwartsAstrolabePen1, c1, ring1R, ring1R);
        dc.DrawEllipse(null, cache.HogwartsAstrolabePen2, c2, ring2R, ring2R);

        // 4 颗微微闪烁的极小四角魔法星点
        for (int i = 0; i < HogwartsStars.Length; i++)
        {
            var s = HogwartsStars[i];
            double rad = s.Deg * Math.PI / 180.0;
            var pt = new WpfPoint(center.X + r * s.R * Math.Cos(rad), center.Y + r * s.R * Math.Sin(rad));
            double twinkle = 0.45 + 0.55 * Math.Sin(_auroraBreath * 1.9 + s.Phase);
            byte alpha = (byte)Math.Clamp(230.0 * twinkle, 55.0, 245.0);
            double starR = (1.55 + 0.45 * twinkle) * scale;
            dc.DrawGeometry(
                CreateFrozenBrush(WpfColor.FromArgb(alpha, 254, 240, 138)),
                null,
                BuildFourPointStarGeometry(pt, starR, starR * 0.28, a1 * 0.4));
        }

        // 暖金流光进度弧
        double progR = Math.Max(2.0, r - 1.5 * scale);
        if (pct > 0.5)
        {
            var arcGeo = BuildArcGeometry(center, progR, -90, Math.Min(359.3, pct * 3.6));
            dc.DrawGeometry(null, cache.HogwartsArcGlowPen, arcGeo);
            dc.DrawGeometry(null, cache.HogwartsArcPen, arcGeo);
        }
    }

    /// <summary>
    /// EVA 初号机：深紫黑底 + AT 力场六边形蜂窝微纹 + 荧光机甲绿进度弧 + NERV 橙色警戒刻度块。
    /// </summary>
    private void RenderEvangelion(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(EvangelionDiscBrush, cache.EvaBezelPen, center, r, r);

        // AT 力场六边形蜂窝微纹（裁剪于内腔，中心嵌套八角/六边形力场环）
        dc.PushClip(_auroraClipGeo);
        double hexOuterR = r * 0.78;
        double hexInnerR = r * 0.54;
        dc.DrawGeometry(null, cache.EvaHoneycombPen, BuildPolygonGeometry(center, hexOuterR, 6, Math.PI / 6.0));
        dc.DrawGeometry(null, cache.EvaHoneycombPen, BuildPolygonGeometry(center, hexInnerR, 6, Math.PI / 6.0));
        // 周围 6 瓣蜂窝微格
        double cellR = r * 0.30;
        for (int i = 0; i < 6; i++)
        {
            double rad = (i * 60.0) * Math.PI / 180.0;
            var hc = new WpfPoint(center.X + r * 0.70 * Math.Cos(rad), center.Y + r * 0.70 * Math.Sin(rad));
            dc.DrawGeometry(null, cache.EvaHoneycombPen, BuildPolygonGeometry(hc, cellR, 6, Math.PI / 6.0));
        }
        dc.Pop();

        // NERV 橙色警戒刻度块（12 处刻度，四方位加粗警戒块）
        double tickOuter = r - 0.8 * scale;
        double tickInnerMajor = r - 3.6 * scale;
        double tickInnerMinor = r - 2.4 * scale;
        for (int i = 0; i < 12; i++)
        {
            double rad = (-90.0 + i * 30.0) * Math.PI / 180.0;
            bool major = (i % 3) == 0;
            double ir = major ? tickInnerMajor : tickInnerMinor;
            dc.DrawLine(
                major ? cache.EvaNervTickPen : cache.EvaNervMinorPen,
                new WpfPoint(center.X + ir * Math.Cos(rad), center.Y + ir * Math.Sin(rad)),
                new WpfPoint(center.X + tickOuter * Math.Cos(rad), center.Y + tickOuter * Math.Sin(rad)));
        }

        // 荧光机甲绿进度弧
        double progR = Math.Max(2.0, r - 2.2 * scale);
        dc.DrawEllipse(null, cache.EvaTrackPen, center, progR, progR);
        if (pct > 0.5)
        {
            var arcGeo = BuildArcGeometry(center, progR, -90, Math.Min(359.3, pct * 3.6));
            dc.DrawGeometry(null, cache.EvaArcGlowPen, arcGeo);
            dc.DrawGeometry(null, cache.EvaArcPen, arcGeo);
        }
    }

    /// <summary>
    /// 我的世界附魔钻石：深板岩底 + 像素阶梯感 16 段方块外圈进度（钻石青+绿宝石渐变）+ 内部菱形钻石微光切面。
    /// </summary>
    private void RenderMinecraft(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(MinecraftSlateBrush, cache.McBezelPen, center, r, r);

        // 内部菱形钻石微光切面
        dc.DrawEllipse(cache.McDiamondCoreBrush, null, center, r * 0.65, r * 0.65);
        double dOuter = r * 0.62;
        double dInner = r * 0.42;
        dc.DrawGeometry(null, cache.McDiamondFacetPen, BuildPolygonGeometry(center, dOuter, 4, -Math.PI / 2.0));
        dc.DrawGeometry(null, cache.McDiamondFacetPen, BuildPolygonGeometry(center, dInner, 4, -Math.PI / 2.0));

        // 16 段清晰像素方块外圈进度（锐利矩形块沿圆周阶梯排列）
        const int blocks = 16;
        int litCount = (int)Math.Round(blocks * pct / 100.0);
        double blockRingR = r - 2.4 * scale;
        double bw = 2.6 * scale;
        double bh = 2.35 * scale;
        var litBrushes = cache.McSegLitBrushes!;

        for (int i = 0; i < blocks; i++)
        {
            double deg = -90.0 + i * (360.0 / blocks);
            double rad = deg * Math.PI / 180.0;
            var pt = new WpfPoint(center.X + blockRingR * Math.Cos(rad), center.Y + blockRingR * Math.Sin(rad));
            var rect = new WpfRect(pt.X - bw * 0.5, pt.Y - bh * 0.5, bw, bh);

            dc.PushTransform(new RotateTransform(deg + 90.0, pt.X, pt.Y));
            var fill = (i < litCount && pct > 0.5) ? litBrushes[i] : cache.McSegUnlitBrush;
            dc.DrawRectangle(fill, null, rect);
            dc.Pop();
        }
    }

    /// <summary>
    /// 赛博朋克 2077：深暗底 + 标志赛博亮黄 #FACC15 不对称缺口双机械弧 + 霓虹洋红高能短弧 + 赛博刻度。
    /// </summary>
    private void RenderCyberpunk(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(CyberpunkDiscBrush, null, center, r, r);

        // 细暗黄机械底轨 + 8 处赛博青微刻度
        double outerR = r - 0.6 * scale;
        double innerR = r - 3.6 * scale;
        dc.DrawEllipse(null, cache.CyberTrackPen, center, outerR, outerR);

        for (int i = 0; i < 8; i++)
        {
            double rad = (-90.0 + i * 45.0) * Math.PI / 180.0;
            dc.DrawLine(cache.CyberTickPen,
                new WpfPoint(center.X + (innerR - 1.5 * scale) * Math.Cos(rad), center.Y + (innerR - 1.5 * scale) * Math.Sin(rad)),
                new WpfPoint(center.X + (innerR + 0.4 * scale) * Math.Cos(rad), center.Y + (innerR + 0.4 * scale) * Math.Sin(rad)));
        }

        // 标志赛博亮黄不对称缺口双机械弧（微微缓旋）
        double rot = _auroraAngle * 0.55;
        dc.DrawGeometry(null, cache.CyberYellowOuterPen, BuildArcGeometry(center, outerR, -118 + rot, 138));
        dc.DrawGeometry(null, cache.CyberYellowOuterPen, BuildArcGeometry(center, outerR, 52 + rot, 118));
        dc.DrawGeometry(null, cache.CyberYellowInnerPen, BuildArcGeometry(center, innerR, -75 - rot * 0.7, 96));

        // 霓虹洋红高能短弧（反向游走）
        dc.DrawGeometry(null, cache.CyberMagentaArcPen, BuildArcGeometry(center, outerR, 194 + rot, 42));

        // 内存负载赛博进度弧
        double progR = Math.Max(2.0, r - 2.3 * scale);
        if (pct > 0.5)
        {
            dc.DrawGeometry(null, cache.CyberProgressPen, BuildArcGeometry(center, progR, -90, Math.Min(359.3, pct * 3.6)));
        }
    }

    /// <summary>
    /// 宫崎骏森林：深松绿底 + 柔和翡翠林泉双层缓波 + 3 颗缓慢轻飘的暖琥珀萤火微光点。
    /// </summary>
    private void RenderGhibli(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(GhibliForestBrush, null, center, r, r);

        double innerR = Math.Max(1.0, r - 1.45 * scale);
        dc.PushClip(_auroraClipGeo);

        double baseY = center.Y + innerR - (2.0 * innerR * (pct / 100.0));
        double swirl = Math.Clamp(_boostEnergy * 0.8 + _boostWaveAmp * 0.5, 0.0, 1.0);
        double ampBack = (1.25 + _boostWaveAmp * 2.6) * scale;
        double ampFront = (1.75 + _boostWaveAmp * 3.4) * scale;

        dc.DrawGeometry(cache.GhibliBackWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY - 0.8 * scale, ampBack, _phase2 * 0.75, 1.35, swirl * 0.6));
        dc.DrawGeometry(cache.GhibliFrontWaveBrush, null,
            BuildWaveGeometry(center.X - innerR - 2, center.X + innerR + 2, center.Y + innerR + 2,
                baseY, ampFront, _phase1 * 0.75, 1.12, swirl));

        if (pct > 3.0 && pct < 97.0)
        {
            dc.DrawGeometry(null, cache.GhibliCrestPen,
                BuildWaveCrestGeometry(center.X - innerR - 1, center.X + innerR + 1, baseY, ampFront, _phase1 * 0.75, 1.12, swirl));
        }

        // 3 颗缓慢轻飘暖琥珀萤火微光点
        for (int i = 0; i < GhibliFireflies.Length; i++)
        {
            var f = GhibliFireflies[i];
            double t = _auroraBreath * f.Freq + f.Phase;
            double rad = (f.Deg + 14.0 * Math.Sin(t * 0.7)) * Math.PI / 180.0;
            double fr = innerR * (f.R + 0.07 * Math.Cos(t));
            var pt = new WpfPoint(center.X + fr * Math.Cos(rad), center.Y + fr * Math.Sin(rad));
            double glow = 0.55 + 0.45 * Math.Sin(t * 1.4);

            double haloR = (2.8 + 0.7 * glow) * scale;
            var halo = new RadialGradientBrush(
                WpfColor.FromArgb((byte)(130 * glow), 251, 191, 36),
                WpfColor.FromArgb(0, 251, 191, 36));
            halo.Freeze();
            dc.DrawEllipse(halo, null, pt, haloR, haloR);
            dc.DrawEllipse(CreateFrozenBrush(WpfColor.FromArgb((byte)(230 * glow), 254, 243, 199)), null, pt, 0.95 * scale, 0.95 * scale);
        }

        dc.Pop();

        dc.DrawEllipse(null, cache.GhibliTrackPen, center, r, r);
        if (pct > 0.5)
        {
            dc.DrawGeometry(null, cache.GhibliArcPen, BuildArcGeometry(center, r, -90, Math.Min(359.3, pct * 3.6)));
        }
    }

    /// <summary>
    /// 塞尔达希卡之石：古代石板蓝灰底 + 发光希卡蓝符文外环 + 淡淡海拉鲁金色内三角纹路。
    /// </summary>
    private void RenderZelda(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(ZeldaSlateBrush, cache.ZeldaRuneRingPen, center, r, r);

        // 淡淡海拉鲁金色内三角纹路（外接正三角 + 内倒三角）
        double triR = r * 0.72;
        dc.DrawGeometry(null, cache.ZeldaTriforcePen, BuildPolygonGeometry(center, triR, 3, -Math.PI / 2.0));
        dc.DrawGeometry(null, cache.ZeldaTriforcePen, BuildPolygonGeometry(center, triR * 0.52, 3, Math.PI / 2.0));

        // 缓慢旋转的希卡蓝符文短点环（12 段符文短弧）
        double runeR = r - 3.6 * scale;
        for (int i = 0; i < 12; i++)
        {
            double startDeg = _auroraAngle * 0.6 + i * 30.0;
            dc.DrawGeometry(null, cache.ZeldaRuneDotPen, BuildArcGeometry(center, runeR, startDeg, 11.0));
        }

        // 发光希卡蓝外环进度弧
        double progR = Math.Max(2.0, r - 1.3 * scale);
        if (pct > 0.5)
        {
            var arcGeo = BuildArcGeometry(center, progR, -90, Math.Min(359.3, pct * 3.6));
            dc.DrawGeometry(null, cache.ZeldaArcGlowPen, arcGeo);
            dc.DrawGeometry(null, cache.ZeldaArcPen, arcGeo);
        }
    }

    /// <summary>
    /// 京都樱花（浅色主题）：通透粉白和纸瓷盘（无暗脏阴影）+ 柔和樱花粉-绯红渐变细圆环 + 球内轻柔漂浮极淡樱粉弧光。
    /// </summary>
    private void RenderSakura(DrawingContext dc, WpfPoint center, double r, double scale, double pct, StylePaintCache cache)
    {
        dc.DrawEllipse(SakuraWashiBrush, cache.SakuraOuterHairline, center, r, r);
        dc.DrawEllipse(SakuraTopLightBrush, null, center, Math.Max(1.0, r - 1.0), Math.Max(1.0, r - 1.0));

        // 球内轻柔漂浮的极淡樱粉双弧光
        double drift = _auroraAngle * 0.65;
        double innerGlowR = r * 0.68;
        dc.DrawGeometry(null, cache.SakuraInnerArcPen, BuildArcGeometry(center, innerGlowR, -140 + drift, 88));
        dc.DrawGeometry(null, cache.SakuraInnerArcPen, BuildArcGeometry(center, innerGlowR, 40 + drift, 76));

        // 柔和樱花粉-绯红渐变细圆环进度
        double ringR = Math.Max(2.0, r - 2.0 * scale);
        dc.DrawEllipse(null, cache.SakuraTrackPen, center, ringR, ringR);

        if (pct > 0.5)
        {
            var arcGeo = BuildArcGeometry(center, ringR, -90, Math.Min(359.3, pct * 3.6));
            dc.DrawGeometry(null, cache.SakuraHaloPen, arcGeo);
            dc.DrawGeometry(null, cache.SakuraArcPen, arcGeo);
        }
    }

    #endregion

    #region 加速特效与 10 套主题定制粒子渲染

    private void RenderBoostCenterBreath(DrawingContext dc, WpfPoint center, double r, bool isLight, WpfColor cPrimary, WpfColor cAccent)
    {
        double breath = 0.60 + 0.40 * Math.Sin(_boostElapsed * 10.8);
        var glowColor = isLight ? cPrimary : LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.30);
        byte centerAlpha = (byte)Math.Clamp((isLight ? 46.0 : 74.0) * _boostEnergy * breath, 0.0, 255.0);
        if (centerAlpha < 2) return;

        var radial = new RadialGradientBrush(WithAlpha(glowColor, centerAlpha), WithAlpha(glowColor, 0));
        radial.Freeze();
        double glowR = r * (0.76 + 0.10 * breath);
        dc.DrawEllipse(radial, null, center, glowR, glowR);
    }

    private void RenderBoostSweepArc(DrawingContext dc, WpfPoint center, double r, double scale, bool isLight, WpfColor cPrimary, WpfColor cAccent)
    {
        double sweepR = isLight ? r - 2.0 * scale : r + 0.4 * scale;
        const int segCount = 14;
        const double totalTailDeg = 142.0;
        double stepDeg = totalTailDeg / segCount;

        var auraColor = isLight ? cPrimary : cAccent;
        var auraPen = CreateFrozenPen(WithAlpha(auraColor, (byte)Math.Clamp(44.0 * _boostEnergy, 0, 255)), 4.8 * scale, true);
        dc.DrawGeometry(null, auraPen, BuildArcGeometry(center, sweepR, _boostSweepAngle - 78.0, 78.0));

        var white = WpfColor.FromRgb(255, 255, 255);
        for (int i = 0; i < segCount; i++)
        {
            double t = (i + 1) / (double)segCount;
            double segStart = _boostSweepAngle - totalTailDeg + i * stepDeg;
            byte alpha = (byte)Math.Clamp(Math.Pow(t, 1.85) * 245.0 * _boostEnergy, 0, 255);
            if (alpha < 4) continue;

            var segColor = isLight
                ? LerpColor(cPrimary, cAccent, t)
                : LerpColor(LerpColor(cPrimary, cAccent, t), white, Math.Pow(t, 3.0) * 0.62);

            double thickness = (0.75 + 1.95 * Math.Pow(t, 1.25)) * scale;
            dc.DrawGeometry(null, CreateFrozenPen(WithAlpha(segColor, alpha), thickness, true),
                BuildArcGeometry(center, sweepR, segStart, stepDeg + 1.8));
        }

        double headRad = _boostSweepAngle * Math.PI / 180.0;
        var headPt = new WpfPoint(center.X + sweepR * Math.Cos(headRad), center.Y + sweepR * Math.Sin(headRad));
        var headHalo = new RadialGradientBrush(
            WithAlpha(isLight ? cPrimary : white, (byte)Math.Clamp(185.0 * _boostEnergy, 0, 255)),
            WithAlpha(auraColor, 0));
        headHalo.Freeze();
        double haloR = 3.8 * scale;
        dc.DrawEllipse(headHalo, null, headPt, haloR, haloR);
        dc.DrawEllipse(CreateFrozenBrush(WithAlpha(isLight ? cAccent : white, (byte)Math.Clamp(245.0 * _boostEnergy, 0, 255))),
            null, headPt, 1.25 * scale, 1.25 * scale);
    }

    /// <summary>
    /// 漫威雷神加速阶段 1 外圈电光蓝折线闪电。
    /// </summary>
    private void RenderMarvelBoostLightning(DrawingContext dc, WpfPoint center, double r, double scale, double energy)
    {
        int tickSeed = (int)(_boostElapsed * 18.0);
        byte alpha = (byte)Math.Clamp(225.0 * energy, 0, 255);
        var glowPen = CreateFrozenPen(WpfColor.FromArgb((byte)(alpha * 0.42), 56, 189, 248), 2.8 * scale, true);
        var corePen = CreateFrozenPen(WpfColor.FromArgb(alpha, 224, 247, 255), 1.05 * scale, true);

        const int bolts = 4;
        for (int b = 0; b < bolts; b++)
        {
            double baseAngle = (_boostSweepAngle * 0.8 + b * 90.0 + ((tickSeed * 37 + b * 53) % 28)) * Math.PI / 180.0;
            double boltLen = (6.5 + ((tickSeed + b * 17) % 5)) * scale;
            var boltGeo = BuildLightningBoltGeometry(center, r - 0.5 * scale, boltLen, baseAngle, scale, tickSeed * 13 + b * 29);
            dc.DrawGeometry(null, glowPen, boltGeo);
            dc.DrawGeometry(null, corePen, boltGeo);
        }
    }

    private void RenderStaggeredRipples(DrawingContext dc, WpfPoint center, double r, double scale, bool isLight, WpfColor cPrimary, WpfColor cAccent)
    {
        if (_ring1Progress < 1.0)
        {
            double t = _ring1Progress;
            double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
            double pr = r + ease * 10.0 * scale;
            byte alpha = (byte)Math.Clamp((1.0 - t) * (1.0 - t * 0.25) * (isLight ? 190 : 215), 0, 255);
            double stroke = Math.Max(0.45, (1.85 - t * 1.15) * scale);
            dc.DrawEllipse(null, CreateFrozenPen(WithAlpha(isLight ? cPrimary : cAccent, alpha), stroke, false), center, pr, pr);
        }

        if (_ring2Delay <= 0.0 && _ring2Progress < 1.0)
        {
            double t = _ring2Progress;
            double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
            double pr = r + ease * 12.2 * scale;
            byte alpha = (byte)Math.Clamp((1.0 - t) * (isLight ? 140 : 160), 0, 255);
            double stroke = Math.Max(0.35, (1.2 - t * 0.78) * scale);
            var ring2Color = isLight ? cAccent : LerpColor(cAccent, WpfColor.FromRgb(255, 255, 255), 0.42);
            dc.DrawEllipse(null, CreateFrozenPen(WithAlpha(ring2Color, alpha), stroke, false), center, pr, pr);
        }
    }

    /// <summary>
    /// 阶段 2：按 ThemeManager.Current.ParticleStyle 绘制 10 套主题定制加速粒子特效（全部约束于安全 Margin 内不裁切）。
    /// </summary>
    private void RenderThemedParticles(
        DrawingContext dc,
        WpfPoint center,
        double r,
        double scale,
        OrbVisualStyle style,
        string particleStyle,
        bool isLight,
        WpfColor cPrimary,
        WpfColor cAccent)
    {
        var white = WpfColor.FromRgb(255, 255, 255);

        for (int i = 0; i < _particles.Length; i++)
        {
            ref readonly var p = ref _particles[i];
            if (!p.Active) continue;

            double lifeT = Math.Clamp(p.Age / Math.Max(0.05, p.Lifetime), 0.0, 1.0);
            double alphaFactor = lifeT < 0.12
                ? lifeT / 0.12
                : Math.Pow(1.0 - (lifeT - 0.12) / 0.88, 1.72);
            if (alphaFactor <= 0.01) continue;

            double dist = r + Math.Min(11.8, p.RadiusOffset) * scale;
            var pt = new WpfPoint(center.X + dist * Math.Cos(p.AngleRad), center.Y + dist * Math.Sin(p.AngleRad));
            double shrink = 1.0 - lifeT * 0.42;

            switch (particleStyle)
            {
                case "Lightning":
                    if ((i % 2) == 0 && i < 14)
                    {
                        // 6~7 条（5~7 条）从球缘 360° 均匀向外劈出的锯齿电光蓝闪电折线
                        double boltLen = Math.Clamp((4.2 + p.RadiusOffset * 0.72) * scale, 3.0 * scale, 11.8 * scale);
                        var boltGeo = BuildLightningBoltGeometry(center, r - 0.4 * scale, boltLen, p.AngleRad, scale, p.Seed + (int)(lifeT * 6));
                        byte gA = (byte)Math.Clamp(alphaFactor * 125.0, 0, 255);
                        byte cA = (byte)Math.Clamp(alphaFactor * 245.0, 0, 255);
                        dc.DrawGeometry(null, CreateFrozenPen(WpfColor.FromArgb(gA, 56, 189, 248), 2.7 * scale, true), boltGeo);
                        dc.DrawGeometry(null, CreateFrozenPen(WpfColor.FromArgb(cA, 224, 247, 255), 1.05 * scale, true), boltGeo);
                    }
                    else
                    {
                        // 穿插于闪电间隙迸发的碎电火花
                        var spColor = p.Variant == 0 ? WpfColor.FromRgb(56, 189, 248) : WpfColor.FromRgb(224, 247, 255);
                        double sr = Math.Clamp(p.BaseRadius * shrink * scale * 0.85, 0.5, 1.45);
                        dc.DrawEllipse(CreateFrozenBrush(WithAlpha(spColor, (byte)Math.Clamp(alphaFactor * 245, 0, 255))), null, pt, sr, sr);
                    }
                    break;

                case "Star":
                {
                    // 霍格沃茨 Lumos：旋转金色四角魔法星芒
                    var starColor = p.Variant switch
                    {
                        0 => WpfColor.FromRgb(254, 240, 138),
                        1 => WpfColor.FromRgb(245, 158, 11),
                        _ => WpfColor.FromRgb(255, 251, 235)
                    };
                    double outerR = Math.Clamp(p.BaseRadius * 2.15 * shrink * scale, 1.1, 3.3);
                    var halo = new RadialGradientBrush(WithAlpha(starColor, (byte)Math.Clamp(alphaFactor * 110, 0, 255)), WithAlpha(starColor, 0));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, pt, outerR * 1.35, outerR * 1.35);
                    dc.DrawGeometry(
                        CreateFrozenBrush(WithAlpha(starColor, (byte)Math.Clamp(alphaFactor * 245, 0, 255))),
                        null,
                        BuildFourPointStarGeometry(pt, outerR, outerR * 0.30, p.Rotation));
                    break;
                }

                case "Hex":
                {
                    // LoL 海克斯（青金）& EVA（绿橙）：发光小六边形晶格碎片
                    WpfColor hexColor = style == OrbVisualStyle.Evangelion
                        ? (p.Variant == 0 ? WpfColor.FromRgb(74, 222, 128) : (p.Variant == 1 ? WpfColor.FromRgb(249, 115, 22) : WpfColor.FromRgb(192, 132, 252)))
                        : (p.Variant == 0 ? WpfColor.FromRgb(34, 211, 238) : (p.Variant == 1 ? WpfColor.FromRgb(234, 179, 8) : WpfColor.FromRgb(165, 243, 252)));
                    double hexR = Math.Clamp(p.BaseRadius * 1.65 * shrink * scale, 0.9, 2.5);
                    var hexGeo = BuildPolygonGeometry(pt, hexR, 6, p.Rotation);
                    byte fillA = (byte)Math.Clamp(alphaFactor * 185, 0, 255);
                    byte strokeA = (byte)Math.Clamp(alphaFactor * 245, 0, 255);
                    dc.DrawGeometry(
                        CreateFrozenBrush(WithAlpha(hexColor, fillA)),
                        CreateFrozenPen(WithAlpha(LerpColor(hexColor, white, 0.45), strokeA), Math.Max(0.45, 0.65 * scale), false),
                        hexGeo);
                    break;
                }

                case "Pixel":
                {
                    // 我的世界：锐利像素小方块（钻石青 / 绿宝石 / 附魔紫）
                    WpfColor pxColor = p.Variant switch
                    {
                        0 => WpfColor.FromRgb(56, 189, 248),
                        1 => WpfColor.FromRgb(16, 185, 129),
                        _ => WpfColor.FromRgb(168, 85, 247)
                    };
                    double side = Math.Clamp((1.5 + (p.Seed % 3) * 0.65) * shrink * scale, 1.1, 3.2);
                    var rect = new WpfRect(pt.X - side * 0.5, pt.Y - side * 0.5, side, side);
                    dc.DrawRectangle(
                        CreateFrozenBrush(WithAlpha(pxColor, (byte)Math.Clamp(alphaFactor * 245, 0, 255))),
                        CreateFrozenPen(WithAlpha(white, (byte)Math.Clamp(alphaFactor * 115, 0, 255)), 0.45, false),
                        rect);
                    break;
                }

                case "Petal":
                {
                    // 京都樱花：粉白樱花小花瓣（微倾椭圆带旋角）
                    WpfColor petalColor = p.Variant switch
                    {
                        0 => WpfColor.FromRgb(251, 207, 232),
                        1 => WpfColor.FromRgb(244, 114, 182),
                        _ => WpfColor.FromRgb(255, 241, 247)
                    };
                    double rx = Math.Clamp(p.BaseRadius * 1.95 * shrink * scale, 1.0, 2.9);
                    double ry = rx * 0.55;
                    dc.PushTransform(new RotateTransform(p.Rotation * 180.0 / Math.PI, pt.X, pt.Y));
                    dc.DrawEllipse(
                        CreateFrozenBrush(WithAlpha(petalColor, (byte)Math.Clamp(alphaFactor * 235, 0, 255))),
                        CreateFrozenPen(WithAlpha(WpfColor.FromRgb(219, 39, 119), (byte)Math.Clamp(alphaFactor * 85, 0, 255)), 0.45, false),
                        pt, rx, ry);
                    dc.Pop();
                    break;
                }

                case "Firefly":
                {
                    // 宫崎骏森林：暖琥珀柔和光晕萤火虫光点
                    double twinkle = 0.65 + 0.35 * Math.Sin(lifeT * 14.0 + p.Seed);
                    double aEff = alphaFactor * twinkle;
                    WpfColor ffColor = p.Variant == 2 ? WpfColor.FromRgb(167, 243, 208) : WpfColor.FromRgb(251, 191, 36);
                    double dotR = Math.Clamp(p.BaseRadius * shrink * scale, 0.6, 1.6);
                    double haloR = dotR * 3.1;
                    var halo = new RadialGradientBrush(WithAlpha(ffColor, (byte)Math.Clamp(aEff * 145, 0, 255)), WithAlpha(ffColor, 0));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, pt, haloR, haloR);
                    dc.DrawEllipse(CreateFrozenBrush(WithAlpha(WpfColor.FromRgb(254, 249, 195), (byte)Math.Clamp(aEff * 245, 0, 255))), null, pt, dotR, dotR);
                    break;
                }

                case "Plasma":
                {
                    // 星战光剑：蓝/红双色高速拉伸光束火花
                    WpfColor beamColor = p.Variant == 1 ? WpfColor.FromRgb(239, 68, 68) : WpfColor.FromRgb(56, 189, 248);
                    double len = Math.Clamp((3.2 + p.BaseRadius * 2.2) * (1.0 - lifeT * 0.35) * scale, 1.8, 6.2);
                    double cos = Math.Cos(p.AngleRad);
                    double sin = Math.Sin(p.AngleRad);
                    var pTail = new WpfPoint(pt.X - cos * len * 0.65, pt.Y - sin * len * 0.65);
                    var pHead = new WpfPoint(pt.X + cos * len * 0.35, pt.Y + sin * len * 0.35);
                    dc.DrawLine(CreateFrozenPen(WithAlpha(beamColor, (byte)Math.Clamp(alphaFactor * 115, 0, 255)), 2.8 * scale, true), pTail, pHead);
                    dc.DrawLine(CreateFrozenPen(WithAlpha(LerpColor(beamColor, white, 0.65), (byte)Math.Clamp(alphaFactor * 245, 0, 255)), 1.05 * scale, true), pTail, pHead);
                    break;
                }

                case "Glitch":
                {
                    // 赛博朋克 2077：黄/洋红/青细长横向赛博故障光条碎片
                    WpfColor gColor = p.Variant switch
                    {
                        0 => WpfColor.FromRgb(250, 204, 21),
                        1 => WpfColor.FromRgb(236, 72, 153),
                        _ => WpfColor.FromRgb(34, 211, 238)
                    };
                    double jitterX = (((p.Seed + (int)(lifeT * 12)) % 5) - 2) * 0.65 * scale;
                    double barW = Math.Clamp((3.4 + (p.Seed % 3) * 1.4) * shrink * scale, 2.0, 6.6);
                    double barH = Math.Clamp(1.05 * scale, 0.85, 1.6);
                    var rect = new WpfRect(pt.X - barW * 0.5 + jitterX, pt.Y - barH * 0.5, barW, barH);
                    dc.DrawRectangle(CreateFrozenBrush(WithAlpha(gColor, (byte)Math.Clamp(alphaFactor * 240, 0, 255))), null, rect);
                    break;
                }

                case "Rune":
                {
                    // 塞尔达希卡：发光希卡青菱形符文碎片
                    WpfColor runeColor = p.Variant == 2 ? WpfColor.FromRgb(234, 179, 8) : WpfColor.FromRgb(56, 189, 248);
                    double runeR = Math.Clamp(p.BaseRadius * 1.85 * shrink * scale, 1.0, 2.8);
                    var diamondGeo = BuildPolygonGeometry(pt, runeR, 4, p.Rotation * 0.5);
                    var halo = new RadialGradientBrush(WithAlpha(runeColor, (byte)Math.Clamp(alphaFactor * 95, 0, 255)), WithAlpha(runeColor, 0));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, pt, runeR * 1.6, runeR * 1.6);
                    dc.DrawGeometry(
                        CreateFrozenBrush(WithAlpha(runeColor, (byte)Math.Clamp(alphaFactor * 190, 0, 255))),
                        CreateFrozenPen(WithAlpha(LerpColor(runeColor, white, 0.55), (byte)Math.Clamp(alphaFactor * 245, 0, 255)), 0.65 * scale, false),
                        diamondGeo);
                    break;
                }

                default: // "Spark"（经典 4 主题优雅发光圆微粒）
                {
                    WpfColor pColor = p.Variant switch
                    {
                        0 => cAccent,
                        1 => isLight ? cPrimary : LerpColor(cAccent, white, 0.52),
                        _ => isLight ? LerpColor(cPrimary, cAccent, 0.5) : LerpColor(cPrimary, white, 0.72)
                    };
                    double dotR = Math.Clamp(p.BaseRadius * shrink * scale, 0.55, 1.85);
                    double haloR = dotR * 2.25;
                    var haloBrush = new RadialGradientBrush(
                        WithAlpha(pColor, (byte)Math.Clamp(alphaFactor * (isLight ? 95 : 125), 0, 255)),
                        WithAlpha(pColor, 0));
                    haloBrush.Freeze();
                    dc.DrawEllipse(haloBrush, null, pt, haloR, haloR);
                    dc.DrawEllipse(CreateFrozenBrush(WithAlpha(pColor, (byte)Math.Clamp(alphaFactor * 245, 0, 255))), null, pt, dotR, dotR);
                    break;
                }
            }
        }
    }

    #endregion

    private static void GetStatusColors(double pct, OrbVisualStyle style, out WpfColor primary, out WpfColor deep, out WpfColor accent)
    {
        // 星战主题专属规则：<75% 绝地光剑蓝 #38BDF8，>=75% 转西斯绯红 #EF4444
        if (style == OrbVisualStyle.StarWars)
        {
            if (pct >= 75.0)
            {
                primary = WpfColor.FromRgb(239, 68, 68);
                deep = WpfColor.FromRgb(153, 27, 27);
                accent = WpfColor.FromRgb(248, 113, 113);
            }
            else
            {
                primary = WpfColor.FromRgb(56, 189, 248);
                deep = WpfColor.FromRgb(2, 132, 199);
                accent = WpfColor.FromRgb(125, 211, 252);
            }
            return;
        }

        // 京都樱花在任何负载下保持柔和绯红/樱花色系，避免违和脏色
        if (style == OrbVisualStyle.Sakura)
        {
            if (pct >= 80.0)
            {
                primary = WpfColor.FromRgb(225, 29, 72);
                deep = WpfColor.FromRgb(159, 18, 57);
                accent = WpfColor.FromRgb(244, 63, 94);
            }
            else if (pct >= 62.0)
            {
                primary = WpfColor.FromRgb(251, 113, 133);
                deep = WpfColor.FromRgb(225, 29, 72);
                accent = WpfColor.FromRgb(244, 63, 94);
            }
            else
            {
                primary = WpfColor.FromRgb(244, 114, 182);
                deep = WpfColor.FromRgb(219, 39, 119);
                accent = WpfColor.FromRgb(225, 29, 72);
            }
            return;
        }

        if (pct >= 80.0)
        {
            primary = WpfColor.FromRgb(251, 113, 133);
            deep = WpfColor.FromRgb(225, 29, 72);
            accent = WpfColor.FromRgb(244, 63, 94);
            return;
        }
        if (pct >= 62.0)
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
            case OrbVisualStyle.Hextech:
                primary = WpfColor.FromRgb(34, 211, 238);
                deep = WpfColor.FromRgb(14, 116, 144);
                accent = WpfColor.FromRgb(234, 179, 8);
                break;
            case OrbVisualStyle.Marvel:
                primary = WpfColor.FromRgb(56, 189, 248);
                deep = WpfColor.FromRgb(3, 105, 161);
                accent = WpfColor.FromRgb(125, 211, 252);
                break;
            case OrbVisualStyle.Hogwarts:
                primary = WpfColor.FromRgb(245, 158, 11);
                deep = WpfColor.FromRgb(180, 83, 9);
                accent = WpfColor.FromRgb(253, 230, 138);
                break;
            case OrbVisualStyle.Evangelion:
                primary = WpfColor.FromRgb(74, 222, 128);
                deep = WpfColor.FromRgb(21, 128, 61);
                accent = WpfColor.FromRgb(163, 230, 53);
                break;
            case OrbVisualStyle.Minecraft:
                primary = WpfColor.FromRgb(56, 189, 248);
                deep = WpfColor.FromRgb(2, 132, 199);
                accent = WpfColor.FromRgb(16, 185, 129);
                break;
            case OrbVisualStyle.Cyberpunk:
                primary = WpfColor.FromRgb(250, 204, 21);
                deep = WpfColor.FromRgb(202, 138, 4);
                accent = WpfColor.FromRgb(236, 72, 153);
                break;
            case OrbVisualStyle.Ghibli:
                primary = WpfColor.FromRgb(52, 211, 153);
                deep = WpfColor.FromRgb(4, 120, 87);
                accent = WpfColor.FromRgb(251, 191, 36);
                break;
            case OrbVisualStyle.Zelda:
                primary = WpfColor.FromRgb(56, 189, 248);
                deep = WpfColor.FromRgb(2, 132, 199);
                accent = WpfColor.FromRgb(234, 179, 8);
                break;
            default:
                primary = WpfColor.FromRgb(52, 211, 153);
                deep = WpfColor.FromRgb(5, 150, 105);
                accent = WpfColor.FromRgb(16, 185, 129);
                break;
        }
    }

    #region 几何与冻结画刷工具方法

    private static StreamGeometry BuildWaveGeometry(
        double xStart, double xEnd, double yBottom, double yBase,
        double amp, double phase, double freq, double swirlAmount)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        double width = Math.Max(1.0, xEnd - xStart);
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
            ctx.LineTo(new WpfPoint(x, SafeDouble(y, yBase)), true, false);
        }
        ctx.LineTo(new WpfPoint(xEnd, yBottom), true, false);
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildWaveCrestGeometry(
        double xStart, double xEnd, double yBase,
        double amp, double phase, double freq, double swirlAmount)
    {
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        double width = Math.Max(1.0, xEnd - xStart);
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

            var pt = new WpfPoint(x, SafeDouble(y, yBase));
            if (i == 0) ctx.BeginFigure(pt, false, false);
            else ctx.LineTo(pt, true, true);
        }
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildArcGeometry(WpfPoint center, double radius, double startDeg, double sweepDeg)
    {
        double clampedSweep = Math.Clamp(SafeDouble(sweepDeg, 1.0), 0.2, 359.5);
        double safeR = Math.Max(0.5, SafeDouble(radius, 1.0));
        double startRad = SafeDouble(startDeg) * Math.PI / 180.0;
        double endRad = (SafeDouble(startDeg) + clampedSweep) * Math.PI / 180.0;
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
        double clampedSweep = Math.Clamp(SafeDouble(sweepDeg, 1.0), 0.2, 359.5);
        double safeR = Math.Max(0.5, SafeDouble(radius, 1.0));
        double startRad = SafeDouble(startDeg) * Math.PI / 180.0;
        double endRad = (SafeDouble(startDeg) + clampedSweep) * Math.PI / 180.0;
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

    private static StreamGeometry BuildPolygonGeometry(WpfPoint center, double radius, int sides, double rotationRad)
    {
        double safeR = Math.Max(0.5, SafeDouble(radius, 1.0));
        int n = Math.Max(3, sides);
        double step = (Math.PI * 2.0) / n;

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        for (int i = 0; i < n; i++)
        {
            double a = rotationRad + i * step;
            var pt = new WpfPoint(center.X + safeR * Math.Cos(a), center.Y + safeR * Math.Sin(a));
            if (i == 0) ctx.BeginFigure(pt, true, true);
            else ctx.LineTo(pt, true, false);
        }
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildFourPointStarGeometry(WpfPoint center, double outerR, double innerR, double rotationRad)
    {
        double ro = Math.Max(0.6, SafeDouble(outerR, 1.0));
        double ri = Math.Max(0.25, SafeDouble(innerR, ro * 0.3));
        const int points = 8;
        double step = Math.PI / 4.0;

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        for (int i = 0; i < points; i++)
        {
            double rad = rotationRad + i * step;
            double rr = (i % 2) == 0 ? ro : ri;
            var pt = new WpfPoint(center.X + rr * Math.Cos(rad), center.Y + rr * Math.Sin(rad));
            if (i == 0) ctx.BeginFigure(pt, true, true);
            else ctx.LineTo(pt, true, false);
        }
        geo.Freeze();
        return geo;
    }

    private static StreamGeometry BuildLightningBoltGeometry(
        WpfPoint center, double startR, double length, double angleRad, double scale, int seed)
    {
        double cos = Math.Cos(angleRad);
        double sin = Math.Sin(angleRad);
        double perpX = -sin;
        double perpY = cos;
        const int segs = 3;

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        var p0 = new WpfPoint(center.X + startR * cos, center.Y + startR * sin);
        ctx.BeginFigure(p0, false, false);

        for (int s = 1; s <= segs; s++)
        {
            double t = s / (double)segs;
            double dist = startR + length * t;
            double zig = s == segs
                ? 0.0
                : ((s % 2 == 1 ? 1.0 : -1.0) * (1.25 + ((Math.Abs(seed + s * 19) % 10) * 0.14)) * scale);
            var pt = new WpfPoint(
                center.X + dist * cos + perpX * zig,
                center.Y + dist * sin + perpY * zig);
            ctx.LineTo(pt, true, true);
        }

        geo.Freeze();
        return geo;
    }

    private static WpfColor WithAlpha(WpfColor c, byte alpha) => WpfColor.FromArgb(alpha, c.R, c.G, c.B);

    private static WpfColor LerpColor(WpfColor a, WpfColor b, double t)
    {
        double u = Math.Clamp(SafeDouble(t), 0.0, 1.0);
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
        var pen = new WpfPen(CreateFrozenBrush(color), Math.Max(0.25, SafeDouble(thickness, 1.0)));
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
        var pen = new WpfPen(grad, Math.Max(0.25, SafeDouble(thickness, 1.0)));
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

    private static LinearGradientBrush CreateFrozenLinear3(WpfColor c0, WpfColor c1, WpfColor c2, WpfPoint start, WpfPoint end)
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(c0, 0.0),
            new GradientStop(c1, 0.44),
            new GradientStop(c2, 1.0)
        };
        var brush = new LinearGradientBrush(stops, start, end);
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateRadial3(WpfColor c0, WpfColor c1, WpfColor c2, double cx, double cy)
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(c0, 0.0),
            new GradientStop(c1, 0.72),
            new GradientStop(c2, 1.0)
        };
        var brush = new RadialGradientBrush(stops)
        {
            Center = new WpfPoint(cx, cy),
            GradientOrigin = new WpfPoint(Math.Max(0.1, cx - 0.04), Math.Max(0.1, cy - 0.05)),
            RadiusX = 0.80,
            RadiusY = 0.80
        };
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

    private static LinearGradientBrush CreateSakuraWashiBrush()
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(WpfColor.FromRgb(255, 251, 253), 0.0),
            new GradientStop(WpfColor.FromRgb(253, 242, 248), 0.65),
            new GradientStop(WpfColor.FromRgb(252, 231, 243), 1.0)
        };
        var brush = new LinearGradientBrush(stops, new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateSakuraTopLightBrush()
    {
        var brush = new RadialGradientBrush(
            WpfColor.FromArgb(225, 255, 255, 255),
            WpfColor.FromArgb(0, 255, 255, 255))
        {
            Center = new WpfPoint(0.5, 0.24),
            GradientOrigin = new WpfPoint(0.5, 0.16),
            RadiusX = 0.56,
            RadiusY = 0.38
        };
        brush.Freeze();
        return brush;
    }

    #endregion
}
