using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SpeedBall.Themes;
using WpfColor = System.Windows.Media.Color;
using WpfDashStyle = System.Windows.Media.DashStyle;
using WpfPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;

namespace SpeedBall.Controls;

/// <summary>
/// 随主题自动切换绘制语言的 36 秒实时网速图：
/// - SmoothArea: 平滑多层渐变曲线 + Apple Stocks / iStat 级末端脉动锚点（黑曜石 / 极光）
/// - CrispLine:  Apple 极简清爽细双线 + 纯白描边高光锚点（冰川白）
/// - SteppedBar: 极客等宽柱状脉冲频谱 + 末端实时高亮信标（赛博 HUD）
/// 仅在面板可见时以低功耗 25fps 驱动末端微光脉动与 Y 轴平滑阻尼缩放，面板隐藏即刻停表 0 CPU。
/// </summary>
public sealed class NetworkSparklineControl : FrameworkElement
{
    private const int TimelineSlots = 36;
    private const double MinPeakBytesPerSec = 16 * 1024.0;
    private static readonly WpfDashStyle GridDashStyle = CreateFrozenDashStyle();

    private IReadOnlyList<double> _down = Array.Empty<double>();
    private IReadOnlyList<double> _up = Array.Empty<double>();

    private DispatcherTimer? _pulseTimer;
    private double _pulsePhase;
    private DateTime _lastTick = DateTime.UtcNow;

    // Y 轴峰值平滑阻尼缩放状态（快升缓降，避免瞬时脉冲移出窗口时整条曲线突兀跳变）
    private double _targetPeak = MinPeakBytesPerSec * 1.15;
    private double _displayPeak = MinPeakBytesPerSec * 1.15;
    private bool _hasPeakInitialized;

    // 主题级静态画刷/画笔缓存（仅切换主题时重建，避免 25fps 每帧重复 new Freezable）
    private string? _cachedThemeId;
    private bool _cachedIsLight;
    private SparklineStyle _cachedChartStyle;
    private WpfColor _downColor = WpfColor.FromRgb(56, 189, 248);
    private WpfColor _upColor = WpfColor.FromRgb(52, 211, 153);
    private WpfPen? _midPen;
    private WpfPen? _basePen;
    private SolidColorBrush? _downSolidBrush;
    private SolidColorBrush? _upSolidBrush;
    private WpfPen? _downLinePen;
    private WpfPen? _upLinePen;
    private WpfPen? _downGlowPen;
    private LinearGradientBrush? _downAreaBrush;
    private LinearGradientBrush? _upAreaBrush;
    private LinearGradientBrush? _downBarGrad;
    private LinearGradientBrush? _latestDownBarGrad;
    private LinearGradientBrush? _upBarGrad;
    private WpfPen? _primaryRimPen;
    private WpfPen? _secondaryRimPen;
    private WpfPen? _hudBeaconRimPen;

    // 曲线几何缓存（仅当数据、尺寸、主题或 _displayPeak 变化时重建，25fps 脉冲帧零几何分配）
    private bool _geometryDirty = true;
    private double _cachedGeoW;
    private double _cachedGeoH;
    private StreamGeometry? _downLineGeo;
    private StreamGeometry? _downAreaGeo;
    private StreamGeometry? _upLineGeo;
    private StreamGeometry? _upAreaGeo;
    private WpfPoint? _downEndPoint;
    private WpfPoint? _upEndPoint;

    public NetworkSparklineControl()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private static WpfDashStyle CreateFrozenDashStyle()
    {
        var ds = new WpfDashStyle(new[] { 2.5, 3.5 }, 0);
        ds.Freeze();
        return ds;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        _pulseTimer ??= new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(40) // 25fps 轻盈呼吸脉动，极低开销
        };
        _pulseTimer.Tick -= OnPulseTick;
        _pulseTimer.Tick += OnPulseTick;
        _cachedThemeId = null;
        _geometryDirty = true;
        UpdateTimerState();
        InvalidateVisual();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        if (_pulseTimer != null)
        {
            _pulseTimer.Stop();
            _pulseTimer.Tick -= OnPulseTick;
            _pulseTimer = null;
        }
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        UpdateTimerState();
        if (IsVisible) InvalidateVisual();
    }

    private void OnThemeChanged(ThemeDescriptor _)
    {
        _cachedThemeId = null;
        _geometryDirty = true;
        InvalidateVisual();
    }

    public void UpdateData(IReadOnlyList<double> downHistory, IReadOnlyList<double> upHistory)
    {
        _down = downHistory ?? Array.Empty<double>();
        _up = upHistory ?? Array.Empty<double>();

        _targetPeak = ComputeTargetPeak(_down, _up);
        if (!_hasPeakInitialized)
        {
            _displayPeak = _targetPeak;
            _hasPeakInitialized = true;
        }
        else if (_targetPeak > _displayPeak * 1.02)
        {
            // 突发流量到来时先迅速抬升一部分，避免顶点裁切同时保持柔和过渡
            _displayPeak += (_targetPeak - _displayPeak) * 0.45;
        }

        _geometryDirty = true;
        UpdateTimerState();
        InvalidateVisual();
    }

    private static double ComputeTargetPeak(IReadOnlyList<double> down, IReadOnlyList<double> up)
    {
        double peak = MinPeakBytesPerSec;
        for (int i = 0; i < down.Count; i++)
        {
            double v = down[i];
            if (double.IsFinite(v) && v > peak) peak = v;
        }
        for (int i = 0; i < up.Count; i++)
        {
            double v = up[i];
            if (double.IsFinite(v) && v > peak) peak = v;
        }
        return peak * 1.15;
    }

    private void UpdateTimerState()
    {
        if (_pulseTimer == null) return;
        bool shouldRun = IsLoaded && IsVisible && (_down.Count >= 1 || _up.Count >= 1);
        if (shouldRun && !_pulseTimer.IsEnabled)
        {
            _lastTick = DateTime.UtcNow;
            _pulseTimer.Start();
        }
        else if (!shouldRun && _pulseTimer.IsEnabled)
        {
            _pulseTimer.Stop();
        }
    }

    private void OnPulseTick(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            _pulseTimer?.Stop();
            return;
        }

        var now = DateTime.UtcNow;
        double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0.01, 0.1);
        _lastTick = now;

        _pulsePhase = (_pulsePhase + dt * 3.2) % (Math.PI * 2.0);

        // 平滑阻尼追踪目标峰值（快升缓降）
        double diff = _targetPeak - _displayPeak;
        if (Math.Abs(diff) > _targetPeak * 0.002)
        {
            double speed = diff > 0 ? 14.0 : 4.5;
            _displayPeak += diff * Math.Min(1.0, dt * speed);
            _geometryDirty = true;
        }
        else if (_displayPeak != _targetPeak)
        {
            _displayPeak = _targetPeak;
            _geometryDirty = true;
        }

        InvalidateVisual();
    }

    private void EnsureThemeResources(ThemeDescriptor theme)
    {
        if (_cachedThemeId == theme.Id
            && _cachedIsLight == theme.IsLight
            && _cachedChartStyle == theme.ChartStyle
            && _midPen != null)
        {
            return;
        }

        _cachedThemeId = theme.Id;
        _cachedIsLight = theme.IsLight;
        _cachedChartStyle = theme.ChartStyle;

        bool isLight = theme.IsLight;
        _downColor = (TryFindResource("DownAccent") as SolidColorBrush)?.Color ?? WpfColor.FromRgb(56, 189, 248);
        _upColor = (TryFindResource("UpAccent") as SolidColorBrush)?.Color ?? WpfColor.FromRgb(52, 211, 153);

        var gridColor = isLight
            ? WpfColor.FromArgb(26, 15, 23, 42)
            : WpfColor.FromArgb(22, 148, 163, 184);
        _midPen = new WpfPen(CreateFrozenBrush(gridColor), 0.85) { DashStyle = GridDashStyle };
        _midPen.Freeze();

        var baseColor = isLight
            ? WpfColor.FromArgb(22, 15, 23, 42)
            : WpfColor.FromArgb(16, 148, 163, 184);
        _basePen = new WpfPen(CreateFrozenBrush(baseColor), 0.8);
        _basePen.Freeze();

        _downSolidBrush = CreateFrozenBrush(_downColor);
        _upSolidBrush = CreateFrozenBrush(_upColor);

        bool crisp = theme.ChartStyle == SparklineStyle.CrispLine;
        byte downFillTop = crisp ? (byte)34 : (byte)68;
        byte downFillMid = crisp ? (byte)10 : (byte)22;
        byte upFillTop = crisp ? (byte)10 : (byte)32;
        byte upFillMid = crisp ? (byte)3 : (byte)10;
        double downStroke = crisp ? 1.9 : 1.8;
        double upStroke = crisp ? 1.35 : 1.25;
        byte upStrokeAlpha = crisp ? (byte)225 : (byte)215;

        _downAreaBrush = CreateVerticalAreaBrush(_downColor, downFillTop, downFillMid);
        _upAreaBrush = CreateVerticalAreaBrush(_upColor, upFillTop, upFillMid);

        _downLinePen = CreateRoundPen(WpfColor.FromArgb(255, _downColor.R, _downColor.G, _downColor.B), downStroke);
        _upLinePen = CreateRoundPen(WpfColor.FromArgb(upStrokeAlpha, _upColor.R, _upColor.G, _upColor.B), upStroke);
        _downGlowPen = !isLight
            ? CreateRoundPen(WpfColor.FromArgb(34, _downColor.R, _downColor.G, _downColor.B), downStroke + 2.2)
            : null;

        _downBarGrad = CreateTwoStopVerticalBrush(
            WpfColor.FromArgb(225, _downColor.R, _downColor.G, _downColor.B),
            WpfColor.FromArgb(80, _downColor.R, _downColor.G, _downColor.B));
        _latestDownBarGrad = CreateTwoStopVerticalBrush(
            WpfColor.FromArgb(255, _downColor.R, _downColor.G, _downColor.B),
            WpfColor.FromArgb(135, _downColor.R, _downColor.G, _downColor.B));
        _upBarGrad = CreateTwoStopVerticalBrush(
            WpfColor.FromArgb(205, _upColor.R, _upColor.G, _upColor.B),
            WpfColor.FromArgb(72, _upColor.R, _upColor.G, _upColor.B));

        var primaryRimColor = isLight
            ? WpfColor.FromArgb(255, 255, 255, 255)
            : WpfColor.FromArgb(230, 255, 255, 255);
        _primaryRimPen = new WpfPen(CreateFrozenBrush(primaryRimColor), isLight ? 1.25 : 1.05);
        _primaryRimPen.Freeze();

        var secondaryRimColor = isLight
            ? WpfColor.FromArgb(245, 255, 255, 255)
            : WpfColor.FromArgb(190, 255, 255, 255);
        _secondaryRimPen = new WpfPen(CreateFrozenBrush(secondaryRimColor), 0.9);
        _secondaryRimPen.Freeze();

        _hudBeaconRimPen = new WpfPen(CreateFrozenBrush(WpfColor.FromArgb(225, 240, 249, 255)), 0.9);
        _hudBeaconRimPen.Freeze();
    }

    private void EnsureSmoothGeometries(double w, double h, double peak)
    {
        if (!_geometryDirty
            && Math.Abs(_cachedGeoW - w) < 0.01
            && Math.Abs(_cachedGeoH - h) < 0.01)
        {
            return;
        }

        _cachedGeoW = w;
        _cachedGeoH = h;
        _geometryDirty = false;

        int totalSlots = Math.Max(TimelineSlots, Math.Max(_down.Count, _up.Count));
        BuildSmoothGeometries(_up, totalSlots, w, h, peak, out _upLineGeo, out _upAreaGeo, out _upEndPoint);
        BuildSmoothGeometries(_down, totalSlots, w, h, peak, out _downLineGeo, out _downAreaGeo, out _downEndPoint);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 12 || h <= 10) return;

        var theme = ThemeManager.Current;
        EnsureThemeResources(theme);

        // 精细参考刻度虚线 + 底部基线
        dc.DrawLine(_midPen, new WpfPoint(0, h * 0.5), new WpfPoint(w, h * 0.5));
        dc.DrawLine(_basePen, new WpfPoint(0, h - 2.0), new WpfPoint(w, h - 2.0));

        int count = Math.Max(_down.Count, _up.Count);
        if (count < 1) return;

        double peak = Math.Max(MinPeakBytesPerSec, _displayPeak);
        double pulse = 0.5 + 0.5 * Math.Sin(_pulsePhase);

        if (theme.ChartStyle == SparklineStyle.SteppedBar)
        {
            DrawBars(dc, _down, _up, w, h, peak, pulse);
            return;
        }

        EnsureSmoothGeometries(w, h, peak);

        // 先绘上传曲线，再绘下载主曲线
        if (_upAreaGeo != null) dc.DrawGeometry(_upAreaBrush, null, _upAreaGeo);
        if (_upLineGeo != null) dc.DrawGeometry(null, _upLinePen, _upLineGeo);

        if (_downAreaGeo != null) dc.DrawGeometry(_downAreaBrush, null, _downAreaGeo);
        if (_downLineGeo != null)
        {
            if (_downGlowPen != null) dc.DrawGeometry(null, _downGlowPen, _downLineGeo);
            dc.DrawGeometry(null, _downLinePen, _downLineGeo);
        }

        DrawEndpointDot(dc, _upEndPoint, _upColor, _upSolidBrush!, _secondaryRimPen!, theme.IsLight, isPrimary: false, pulse, avoidNear: _downEndPoint);
        DrawEndpointDot(dc, _downEndPoint, _downColor, _downSolidBrush!, _primaryRimPen!, theme.IsLight, isPrimary: true, pulse, avoidNear: null);
    }

    private void DrawBars(
        DrawingContext dc,
        IReadOnlyList<double> down,
        IReadOnlyList<double> up,
        double w,
        double h,
        double peak,
        double pulse)
    {
        int n = Math.Min(down.Count, up.Count);
        if (n <= 0) return;

        const double topPad = 5.5;
        const double bottomPad = 2.5;
        const double rightPad = 2.0;
        double plotW = Math.Max(4.0, w - rightPad);
        double plotH = Math.Max(4.0, h - topPad - bottomPad);
        double baselineY = h - bottomPad;

        // 右对齐固定时间轴槽位：启动初期从右侧自然生长，无左侧 35 根虚假零柱
        int totalSlots = Math.Max(TimelineSlots, n);
        int startSlot = totalSlots - n;
        double slot = plotW / totalSlots;
        double barW = Math.Max(2.0, slot - 2.2);

        WpfPoint? latestTip = null;

        for (int i = 0; i < n; i++)
        {
            double x = (startSlot + i) * slot + 1.0;
            bool isLast = i == n - 1;

            double dv = double.IsFinite(down[i]) ? down[i] : 0.0;
            double uv = double.IsFinite(up[i]) ? up[i] : 0.0;
            double dh = Math.Max(1.8, Math.Clamp(dv / peak, 0.0, 1.0) * plotH);
            double uh = Math.Clamp(uv / peak, 0.0, 1.0) * plotH;

            dc.DrawRoundedRectangle(isLast ? _latestDownBarGrad : _downBarGrad, null,
                new WpfRect(x, baselineY - dh, barW, dh), 1.1, 1.1);

            if (uh > 1.4)
            {
                double subW = Math.Max(1.3, barW * 0.42);
                dc.DrawRoundedRectangle(_upBarGrad, null,
                    new WpfRect(x + barW - subW, baselineY - uh, subW, uh), 0.9, 0.9);
            }

            if (isLast)
            {
                latestTip = new WpfPoint(x + barW * 0.5, baselineY - dh);
            }
        }

        // HUD 末端实时脉冲信标锚点
        if (latestTip.HasValue)
        {
            var tip = latestTip.Value;
            double haloR = 3.8 + pulse * 2.5;
            var haloBrush = new RadialGradientBrush(
                WpfColor.FromArgb((byte)(120 - pulse * 38), _downColor.R, _downColor.G, _downColor.B),
                WpfColor.FromArgb(0, _downColor.R, _downColor.G, _downColor.B));
            haloBrush.Freeze();
            dc.DrawEllipse(haloBrush, null, tip, haloR, haloR);
            dc.DrawEllipse(_downSolidBrush, _hudBeaconRimPen, tip, 2.05, 2.05);
        }
    }

    private static void BuildSmoothGeometries(
        IReadOnlyList<double> values,
        int totalSlots,
        double w,
        double h,
        double peak,
        out StreamGeometry? lineGeo,
        out StreamGeometry? areaGeo,
        out WpfPoint? endPoint)
    {
        lineGeo = null;
        areaGeo = null;
        endPoint = null;

        int n = values.Count;
        if (n < 1) return;

        const double leftPad = 1.0;
        const double rightPad = 6.5; // 为右侧末端脉动光晕预留干净画布，避免边缘裁切
        const double topPad = 5.0;
        const double bottomPad = 3.5;

        double plotW = Math.Max(4.0, w - leftPad - rightPad);
        double plotH = Math.Max(4.0, h - topPad - bottomPad);
        double baselineY = h - bottomPad;

        // 仅 1 个采样点时在右端直接显示实时脉动锚点，避免出现 35 个假零拉出的突兀垂直尖刺
        if (n == 1)
        {
            double v0 = double.IsFinite(values[0]) ? values[0] : 0.0;
            double norm0 = Math.Clamp(v0 / peak, 0.0, 1.0);
            endPoint = new WpfPoint(leftPad + plotW, baselineY - norm0 * plotH);
            return;
        }

        // 右对齐固定时间轴：已采样段从右侧随时间自然向左延伸至满 36 秒
        double stepX = plotW / Math.Max(1, totalSlots - 1);
        int startSlot = totalSlots - n;

        var pts = new WpfPoint[n];
        for (int i = 0; i < n; i++)
        {
            double v = double.IsFinite(values[i]) ? values[i] : 0.0;
            double norm = Math.Clamp(v / peak, 0.0, 1.0);
            pts[i] = new WpfPoint(leftPad + (startSlot + i) * stepX, baselineY - norm * plotH);
        }

        endPoint = pts[^1];

        var lg = new StreamGeometry();
        using (var lctx = lg.Open())
        {
            lctx.BeginFigure(pts[0], false, false);
            for (int i = 1; i < pts.Length; i++)
            {
                var mid = new WpfPoint((pts[i - 1].X + pts[i].X) / 2.0, (pts[i - 1].Y + pts[i].Y) / 2.0);
                lctx.QuadraticBezierTo(pts[i - 1], mid, true, true);
            }
            lctx.LineTo(pts[^1], true, true);
        }
        lg.Freeze();
        lineGeo = lg;

        var ag = new StreamGeometry();
        using (var actx = ag.Open())
        {
            actx.BeginFigure(new WpfPoint(pts[0].X, baselineY + 1.5), true, true);
            actx.LineTo(pts[0], false, false);
            for (int i = 1; i < pts.Length; i++)
            {
                var mid = new WpfPoint((pts[i - 1].X + pts[i].X) / 2.0, (pts[i - 1].Y + pts[i].Y) / 2.0);
                actx.QuadraticBezierTo(pts[i - 1], mid, false, false);
            }
            actx.LineTo(pts[^1], false, false);
            actx.LineTo(new WpfPoint(pts[^1].X, baselineY + 1.5), false, false);
        }
        ag.Freeze();
        areaGeo = ag;
    }

    private static void DrawEndpointDot(
        DrawingContext dc,
        WpfPoint? pt,
        WpfColor color,
        SolidColorBrush dotBrush,
        WpfPen rimPen,
        bool isLight,
        bool isPrimary,
        double pulse,
        WpfPoint? avoidNear)
    {
        if (!pt.HasValue) return;
        var p = pt.Value;

        // 若上传与下载末端几乎重叠，抑制次级光晕以保持末端视觉极致干净
        bool crowded = false;
        if (!isPrimary && avoidNear.HasValue)
        {
            double dx = p.X - avoidNear.Value.X;
            double dy = p.Y - avoidNear.Value.Y;
            crowded = (dx * dx + dy * dy) < 28.0;
        }

        if (isPrimary)
        {
            double outerHaloR = 4.6 + pulse * 2.9;
            byte outerAlpha = (byte)(isLight ? (86 - pulse * 30) : (112 - pulse * 40));
            var haloBrush = new RadialGradientBrush(
                WpfColor.FromArgb(outerAlpha, color.R, color.G, color.B),
                WpfColor.FromArgb(0, color.R, color.G, color.B));
            haloBrush.Freeze();
            dc.DrawEllipse(haloBrush, null, p, outerHaloR, outerHaloR);
            dc.DrawEllipse(dotBrush, rimPen, p, 2.45, 2.45);
        }
        else if (!crowded)
        {
            double haloR = 3.0 + pulse * 1.4;
            byte haloAlpha = (byte)(isLight ? (52 - pulse * 18) : (64 - pulse * 22));
            var haloBrush = new RadialGradientBrush(
                WpfColor.FromArgb(haloAlpha, color.R, color.G, color.B),
                WpfColor.FromArgb(0, color.R, color.G, color.B));
            haloBrush.Freeze();
            dc.DrawEllipse(haloBrush, null, p, haloR, haloR);
            dc.DrawEllipse(dotBrush, rimPen, p, 1.8, 1.8);
        }
    }

    private static LinearGradientBrush CreateVerticalAreaBrush(WpfColor color, byte topAlpha, byte midAlpha)
    {
        var stops = new GradientStopCollection
        {
            new GradientStop(WpfColor.FromArgb(topAlpha, color.R, color.G, color.B), 0.0),
            new GradientStop(WpfColor.FromArgb(midAlpha, color.R, color.G, color.B), 0.58),
            new GradientStop(WpfColor.FromArgb(0, color.R, color.G, color.B), 1.0)
        };
        var brush = new LinearGradientBrush(stops, new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush CreateTwoStopVerticalBrush(WpfColor top, WpfColor bottom)
    {
        var brush = new LinearGradientBrush(top, bottom, new WpfPoint(0.5, 0), new WpfPoint(0.5, 1));
        brush.Freeze();
        return brush;
    }

    private static WpfPen CreateRoundPen(WpfColor color, double thickness)
    {
        var pen = new WpfPen(CreateFrozenBrush(color), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }

    private static SolidColorBrush CreateFrozenBrush(WpfColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
