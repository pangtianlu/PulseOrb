using System.Runtime.InteropServices;
using System.Windows.Interop;
using WpfBitmapSource = System.Windows.Media.Imaging.BitmapSource;
using WpfColor = System.Windows.Media.Color;
using WpfDrawingContext = System.Windows.Media.DrawingContext;
using WpfDrawingVisual = System.Windows.Media.DrawingVisual;
using WpfEllipseGeometry = System.Windows.Media.EllipseGeometry;
using WpfGradientStop = System.Windows.Media.GradientStop;
using WpfLinearGradientBrush = System.Windows.Media.LinearGradientBrush;
using WpfPen = System.Windows.Media.Pen;
using WpfPenLineCap = System.Windows.Media.PenLineCap;
using WpfPenLineJoin = System.Windows.Media.PenLineJoin;
using WpfPixelFormats = System.Windows.Media.PixelFormats;
using WpfPoint = System.Windows.Point;
using WpfRadialGradientBrush = System.Windows.Media.RadialGradientBrush;
using WpfRenderTargetBitmap = System.Windows.Media.Imaging.RenderTargetBitmap;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfStreamGeometry = System.Windows.Media.StreamGeometry;
using WpfWindow = System.Windows.Window;

namespace SpeedBall.Services;

/// <summary>
/// Windows 11 DWM 与窗口外观辅助工具：
/// 统一封装 Alt+Tab 隐藏、Win11 原生圆角偏好、沉浸式深色模式与矢量高分图标生成，
/// 严格保护 AllowsTransparency=True 分层透明窗口，并在旧版 Windows 或异常场景下静默降级。
/// </summary>
public static class WindowVisualHelper
{
    private const int WsExAppWindow = 0x00040000;

    private const int DwmwaUseImmersiveDarkModeLegacy = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;

    private const int DwmwcpRound = 2;
    private const int DwmwcpRoundSmall = 3;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int dwAttribute,
        ref int pvAttribute,
        int cbAttribute);

    /// <summary>
    /// 统一为窗口附加 WS_EX_TOOLWINDOW（同时移除 WS_EX_APPWINDOW），将其从 Alt+Tab 与任务切换器隐藏，
    /// 不修改 WS_EX_LAYERED 等透明分层窗口标志。
    /// </summary>
    public static void HideFromAltTab(WpfWindow window)
    {
        ExecuteWithHwnd(window, static hwnd =>
        {
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            int updatedStyle = (exStyle | NativeMethods.WS_EX_TOOLWINDOW) & ~WsExAppWindow;
            if (updatedStyle != exStyle)
            {
                NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, updatedStyle);
            }
        });
    }

    /// <summary>
    /// 在 Windows 11 上为非透明分层窗口应用 DWM 原生圆角偏好（DWMWA_WINDOW_CORNER_PREFERENCE = 33）。
    /// 对 AllowsTransparency=True 的分层透明窗口自动跳过，避免 DWM 在透明阴影外边距上绘制异常方框；
    /// 在旧版 Windows 或调用失败时静默忽略。
    /// </summary>
    public static void ApplyWin11CornerPreference(WpfWindow window, bool smallCorner = false)
    {
        if (window == null) return;
        if (window.AllowsTransparency) return;
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;

        int preference = smallCorner ? DwmwcpRoundSmall : DwmwcpRound;
        ExecuteWithHwnd(window, hwnd =>
        {
            int value = preference;
            _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref value, sizeof(int));
        });
    }

    /// <summary>
    /// 为窗口设置 DWM 沉浸式深色/浅色模式属性（DWMWA_USE_IMMERSIVE_DARK_MODE = 20，自动兼容 Win10 属性 19），
    /// 让原生滚动条、系统提示与标题栏跟随应用主题，且不破坏 AllowsTransparency=True 分层透明窗口。
    /// </summary>
    public static void SetImmersiveDarkMode(WpfWindow window, bool dark)
    {
        if (window == null) return;
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;

        int useDark = dark ? 1 : 0;
        ExecuteWithHwnd(window, hwnd =>
        {
            int val = useDark;
            int hr = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref val, sizeof(int));
            if (hr != 0)
            {
                int legacyVal = useDark;
                _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeLegacy, ref legacyVal, sizeof(int));
            }
        });
    }

    /// <summary>
    /// 使用纯 WPF 矢量绘制生成默认 128x128 高分辨率 SpeedBall 应用图标（已 Freeze，可直接绑定 Window.Icon）。
    /// </summary>
    public static WpfBitmapSource? CreateHighResAppIcon() => CreateHighResAppIcon(128);

    /// <summary>
    /// 使用纯 WPF 矢量绘制生成指定像素尺寸（16..512）的高分辨率 SpeedBall 应用图标。
    /// </summary>
    public static WpfBitmapSource? CreateHighResAppIcon(int pixelSize)
    {
        try
        {
            int size = Math.Clamp(pixelSize, 16, 512);
            double s = size;
            double cx = s * 0.5;
            double cy = s * 0.5;
            double outerRadius = s * 0.46;
            double innerRadius = s * 0.42;

            var visual = new WpfDrawingVisual();
            using (WpfDrawingContext dc = visual.RenderOpen())
            {
                // 1. 深邃黑曜石球体底座
                var bgBrush = new WpfRadialGradientBrush
                {
                    Center = new WpfPoint(0.35, 0.28),
                    GradientOrigin = new WpfPoint(0.35, 0.28),
                    RadiusX = 0.72,
                    RadiusY = 0.72
                };
                bgBrush.GradientStops.Add(new WpfGradientStop(WpfColor.FromRgb(30, 41, 59), 0.0));
                bgBrush.GradientStops.Add(new WpfGradientStop(WpfColor.FromRgb(15, 23, 42), 0.65));
                bgBrush.GradientStops.Add(new WpfGradientStop(WpfColor.FromRgb(8, 13, 24), 1.0));
                bgBrush.Freeze();
                dc.DrawEllipse(bgBrush, null, new WpfPoint(cx, cy), outerRadius, outerRadius);

                // 2. 球体内部液态双波浪与玻璃高光（裁剪在 innerRadius 内）
                var innerClip = new WpfEllipseGeometry(new WpfPoint(cx, cy), innerRadius, innerRadius);
                innerClip.Freeze();
                dc.PushClip(innerClip);

                double waveY = cy + innerRadius * 0.06;

                var backWaveGeo = new WpfStreamGeometry();
                using (var g = backWaveGeo.Open())
                {
                    g.BeginFigure(new WpfPoint(cx - innerRadius - 2, waveY + s * 0.03), isFilled: true, isClosed: true);
                    g.BezierTo(
                        new WpfPoint(cx - innerRadius * 0.35, waveY - s * 0.09),
                        new WpfPoint(cx + innerRadius * 0.35, waveY + s * 0.11),
                        new WpfPoint(cx + innerRadius + 2, waveY - s * 0.01),
                        isStroked: false,
                        isSmoothJoin: true);
                    g.LineTo(new WpfPoint(cx + innerRadius + 2, cy + innerRadius + 4), isStroked: false, isSmoothJoin: false);
                    g.LineTo(new WpfPoint(cx - innerRadius - 2, cy + innerRadius + 4), isStroked: false, isSmoothJoin: false);
                }
                backWaveGeo.Freeze();
                var backWaveBrush = new WpfSolidColorBrush(WpfColor.FromArgb(115, 6, 182, 212));
                backWaveBrush.Freeze();
                dc.DrawGeometry(backWaveBrush, null, backWaveGeo);

                var frontWaveGeo = new WpfStreamGeometry();
                using (var g = frontWaveGeo.Open())
                {
                    g.BeginFigure(new WpfPoint(cx - innerRadius - 2, waveY), isFilled: true, isClosed: true);
                    g.BezierTo(
                        new WpfPoint(cx - innerRadius * 0.30, waveY + s * 0.11),
                        new WpfPoint(cx + innerRadius * 0.30, waveY - s * 0.10),
                        new WpfPoint(cx + innerRadius + 2, waveY + s * 0.03),
                        isStroked: false,
                        isSmoothJoin: true);
                    g.LineTo(new WpfPoint(cx + innerRadius + 2, cy + innerRadius + 4), isStroked: false, isSmoothJoin: false);
                    g.LineTo(new WpfPoint(cx - innerRadius - 2, cy + innerRadius + 4), isStroked: false, isSmoothJoin: false);
                }
                frontWaveGeo.Freeze();
                var frontWaveBrush = new WpfLinearGradientBrush(
                    WpfColor.FromRgb(52, 211, 153),
                    WpfColor.FromRgb(14, 165, 233),
                    new WpfPoint(0, 0),
                    new WpfPoint(1, 1));
                frontWaveBrush.Freeze();
                dc.DrawGeometry(frontWaveBrush, null, frontWaveGeo);

                var highlightBrush = new WpfRadialGradientBrush
                {
                    Center = new WpfPoint(0.5, 0.5),
                    GradientOrigin = new WpfPoint(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5
                };
                highlightBrush.GradientStops.Add(new WpfGradientStop(WpfColor.FromArgb(105, 255, 255, 255), 0.0));
                highlightBrush.GradientStops.Add(new WpfGradientStop(WpfColor.FromArgb(0, 255, 255, 255), 1.0));
                highlightBrush.Freeze();
                dc.DrawEllipse(
                    highlightBrush,
                    null,
                    new WpfPoint(cx - innerRadius * 0.24, cy - innerRadius * 0.36),
                    innerRadius * 0.55,
                    innerRadius * 0.32);

                dc.Pop();

                // 3. 居中极简向上双加速箭头徽标
                double strokeW = Math.Max(1.6, s * 0.072);
                var primaryChevronBrush = new WpfSolidColorBrush(WpfColor.FromRgb(248, 250, 252));
                primaryChevronBrush.Freeze();
                var primaryChevronPen = new WpfPen(primaryChevronBrush, strokeW)
                {
                    StartLineCap = WpfPenLineCap.Round,
                    EndLineCap = WpfPenLineCap.Round,
                    LineJoin = WpfPenLineJoin.Round
                };
                primaryChevronPen.Freeze();

                double armX = s * 0.165;
                double liftY = s * 0.11;
                DrawChevron(dc, primaryChevronPen, cx, cy - s * 0.095, armX, liftY);

                var secondaryChevronBrush = new WpfSolidColorBrush(WpfColor.FromArgb(205, 224, 242, 254));
                secondaryChevronBrush.Freeze();
                var secondaryChevronPen = new WpfPen(secondaryChevronBrush, strokeW * 0.88)
                {
                    StartLineCap = WpfPenLineCap.Round,
                    EndLineCap = WpfPenLineCap.Round,
                    LineJoin = WpfPenLineJoin.Round
                };
                secondaryChevronPen.Freeze();
                DrawChevron(dc, secondaryChevronPen, cx, cy + s * 0.085, armX * 0.88, liftY * 0.88);

                // 4. 外圈渐变光环（兼顾深/浅任务栏高对比识别）
                var ringBrush = new WpfLinearGradientBrush(
                    WpfColor.FromRgb(52, 211, 153),
                    WpfColor.FromRgb(56, 189, 248),
                    new WpfPoint(0, 0),
                    new WpfPoint(1, 1));
                ringBrush.Freeze();
                var ringPen = new WpfPen(ringBrush, Math.Max(1.2, s * 0.042));
                ringPen.Freeze();
                dc.DrawEllipse(null, ringPen, new WpfPoint(cx, cy), outerRadius - s * 0.015, outerRadius - s * 0.015);
            }

            var rtb = new WpfRenderTargetBitmap(size, size, 96, 96, WpfPixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }
        catch
        {
            return null;
        }
    }

    private static void DrawChevron(
        WpfDrawingContext dc,
        WpfPen pen,
        double centerX,
        double peakY,
        double halfWidth,
        double dropHeight)
    {
        var geo = new WpfStreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new WpfPoint(centerX - halfWidth, peakY + dropHeight), isFilled: false, isClosed: false);
            g.LineTo(new WpfPoint(centerX, peakY), isStroked: true, isSmoothJoin: true);
            g.LineTo(new WpfPoint(centerX + halfWidth, peakY + dropHeight), isStroked: true, isSmoothJoin: false);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }

    private static void ExecuteWithHwnd(WpfWindow window, Action<IntPtr> action)
    {
        if (window == null) return;

        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd != IntPtr.Zero)
            {
                action(hwnd);
                return;
            }

            EventHandler? onSourceInitialized = null;
            onSourceInitialized = (_, _) =>
            {
                window.SourceInitialized -= onSourceInitialized;
                try
                {
                    IntPtr readyHwnd = new WindowInteropHelper(window).Handle;
                    if (readyHwnd != IntPtr.Zero)
                    {
                        action(readyHwnd);
                    }
                }
                catch
                {
                    // 静默忽略窗口已关闭或系统不支持场景
                }
            };
            window.SourceInitialized += onSourceInitialized;
        }
        catch
        {
            // 静默忽略
        }
    }
}
