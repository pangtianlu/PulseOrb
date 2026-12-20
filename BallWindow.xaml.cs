using System.Diagnostics;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using SpeedBall.Services;
using SpeedBall.Themes;
using DrawingPoint = System.Drawing.Point;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfColors = System.Windows.Media.Colors;
using WpfEllipse = System.Windows.Shapes.Ellipse;
using WpfGrid = System.Windows.Controls.Grid;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfMenuItem = System.Windows.Controls.MenuItem;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfOrientation = System.Windows.Controls.Orientation;
using WpfPoint = System.Windows.Point;
using WpfShape = System.Windows.Shapes.Shape;
using WpfStackPanel = System.Windows.Controls.StackPanel;
using WpfStyle = System.Windows.Style;
using WpfTextBlock = System.Windows.Controls.TextBlock;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;

namespace SpeedBall;

public partial class BallWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action<int> _onMemPctChanged;
    private readonly SystemMonitorService _monitor = new();
    private readonly AutoBoostScheduler _autoBoost = new();
    private readonly DispatcherTimer _sampleTimer;
    private readonly DispatcherTimer _toastHideTimer;
    private readonly DispatcherTimer _edgeDockTimer;
    private readonly DispatcherTimer _clickTimer;
    private readonly DispatcherTimer _memRollTimer;
    private readonly SemaphoreSlim _sampleGate = new(1, 1);

    private DetailPopupWindow? _popup;
    private SystemSnapshot? _lastSnapshot;
    private bool _isDragging;
    private bool _dragMoved;
    private WpfPoint _dragStartScreen;
    private WpfPoint _windowStartPos;
    private bool _isBoosting;
    private bool _isClosing;

    // 百分比数字平滑滚动插值状态
    private bool _hasInitialSample;
    private int _displayedMemPct = 35;
    private int _memRollFrom = 35;
    private int _memRollTo = 35;
    private DateTime _memRollStartUtc;
    private double _memRollDurationMs = 260;

    // 动画代次锁与 Toast 方向自适应偏移补偿
    private int _boostSpringGen;
    private bool _boostSpringActive;
    private int _rocketAnimGen;
    private int _toastAnimGen;
    private double _topShiftForAboveToast;
    private bool _toastShownAbove;

    // 统一单击展开防重开保护
    private DateTime _popupLastHiddenUtc = DateTime.MinValue;
    private bool _popupVisibleOnMouseDown;
    private bool _popupJustHiddenOnMouseDown;

    // 贴边自动半隐藏状态
    private enum DockEdge { None, Left, Right, Top }
    private DockEdge _dockedEdge = DockEdge.None;
    private bool _isHiddenAtEdge;
    private bool _isEdgeAnimating;
    private double _unhiddenPos;
    private int _edgeAnimGen;
    private int _edgeVisualGen;

    // 主题贴边迷你徽记静态冻结矢量路径（零重复解析）
    private static readonly Geometry HexRuneDiamondGeometry = Geometry.Parse("F0 M12,1.5 L20,12 L12,22.5 L4,12 Z M12,6.2 L16.2,12 L12,17.8 L7.8,12 Z M12,9.3 L14,12 L12,14.7 L10,12 Z");
    private static readonly Geometry HogwartsStarGeometry = Geometry.Parse("M12,1.5 L14.4,9.6 L22.5,12 L14.4,14.4 L12,22.5 L9.6,14.4 L1.5,12 L9.6,9.6 Z");
    private static readonly Geometry FallbackMjolnirGeometry = Geometry.Parse("M5,4 H19 V11 H13.5 V21 H10.5 V11 H5 Z");
    private static readonly Geometry FallbackLeafGeometry = Geometry.Parse("M17,3 C10,3 5,8 5,15 C5,17.5 6,19.5 7.5,20.5 C9,16.5 12,13.5 16,11 C13,14.5 10.5,17.5 9.5,21 C11,21.5 12.8,21.5 14.5,20.5 C19,18 21,12 20,4.5 C19.8,3.6 18.5,3 17,3 Z");
    private static readonly Geometry FallbackTriforceGeometry = Geometry.Parse("M12,3 L16.5,11 H7.5 Z M7.5,11 L12,19 H3 Z M16.5,11 L21,19 H12 Z");
    private static readonly Geometry FallbackSakuraGeometry = Geometry.Parse("M12,2 C14,5 15,8 12,11 C9,8 10,5 12,2 Z M21,9 C18,11 15,12 12,11 C14,8 18,7 21,9 Z M18,20 C15,18 13,15 12,11 C15,13 18,16 18,20 Z M6,20 C6,16 9,13 12,11 C11,15 9,18 6,20 Z M3,9 C6,7 10,8 12,11 C9,12 6,11 3,9 Z");

    public BallDisplayMode CurrentDisplayMode => _settings.DisplayMode;

    public BallWindow(AppSettings settings, Action<int> onMemPctChanged)
    {
        InitializeComponent();
        _settings = settings;
        _onMemPctChanged = onMemPctChanged;

        _sampleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _sampleTimer.Tick += async (_, _) => await UpdateLiveMetricsAsync();

        _toastHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
        _toastHideTimer.Tick += (_, _) =>
        {
            _toastHideTimer.Stop();
            HideToast();
        };

        _edgeDockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _edgeDockTimer.Tick += (_, _) =>
        {
            _edgeDockTimer.Stop();
            if (!IsMouseOver && !_isDragging && !BallContextMenu.IsOpen
                && ToastBanner.Visibility != Visibility.Visible
                && (_popup == null || !_popup.IsVisible))
            {
                CollapseToEdge();
            }
        };

        // 全模式统一 220ms 单击防抖：无二次按下则展开/收起详情面板，双击直接触发内存释放
        _clickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _clickTimer.Tick += (_, _) =>
        {
            _clickTimer.Stop();
            if (!_isDragging && !_isClosing)
            {
                ToggleDetailPopup(fromClick: true);
            }
        };

        // 球内百分比整数平滑滚动插值（Cubic EaseOut）
        _memRollTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(20) };
        _memRollTimer.Tick += OnMemRollTick;

        Opacity = _settings.Opacity;
        Topmost = _settings.AlwaysOnTop;
        _autoBoost.Enabled = _settings.AutoBoostEnabled;
        _autoBoost.ThresholdPercent = _settings.AutoBoostThreshold;
        ApplyThemeVisuals(ThemeManager.Current);
        RebuildThemeMenuItems();
        SyncMenuChecks();
        ApplyDisplayMode();
        ApplyLocalization();

        ThemeManager.ThemeChanged += OnGlobalThemeChanged;
        L.LanguageChanged += OnLanguageChanged;
        Loaded += BallWindow_Loaded;
    }

    private void OnMemRollTick(object? sender, EventArgs e)
    {
        double t = (DateTime.UtcNow - _memRollStartUtc).TotalMilliseconds / _memRollDurationMs;
        if (t >= 1.0)
        {
            _displayedMemPct = _memRollTo;
            TxtMemNum.Text = _displayedMemPct.ToString();
            _memRollTimer.Stop();
            return;
        }

        double eased = 1.0 - Math.Pow(1.0 - t, 3);
        int next = (int)Math.Round(_memRollFrom + (_memRollTo - _memRollFrom) * eased);
        if (next != _displayedMemPct)
        {
            _displayedMemPct = next;
            TxtMemNum.Text = _displayedMemPct.ToString();
        }
    }

    private void AnimateMemPercentTo(int targetPct, int durationMs = 260)
    {
        targetPct = Math.Clamp(targetPct, 0, 100);
        if (!_hasInitialSample)
        {
            _hasInitialSample = true;
            _displayedMemPct = targetPct;
            _memRollFrom = targetPct;
            _memRollTo = targetPct;
            TxtMemNum.Text = targetPct.ToString();
            return;
        }

        if (_displayedMemPct == targetPct && !_memRollTimer.IsEnabled)
        {
            TxtMemNum.Text = targetPct.ToString();
            return;
        }

        _memRollFrom = _displayedMemPct;
        _memRollTo = targetPct;
        _memRollStartUtc = DateTime.UtcNow;
        _memRollDurationMs = Math.Clamp(durationMs, 140, 680);

        if (_memRollFrom == _memRollTo)
        {
            _memRollTimer.Stop();
            TxtMemNum.Text = _memRollTo.ToString();
            return;
        }

        if (!_memRollTimer.IsEnabled)
        {
            _memRollTimer.Start();
        }
    }

    private void OnGlobalThemeChanged(ThemeDescriptor theme)
    {
        if (_isClosing) return;
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.InvokeAsync(() => OnGlobalThemeChanged(theme));
            return;
        }
        ApplyThemeVisuals(theme);
        SyncMenuChecks();
    }

    private static WpfColor ParseHexColor(string? hex, WpfColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            if (WpfColorConverter.ConvertFromString(hex) is WpfColor parsed)
            {
                return parsed;
            }
        }
        catch
        {
            // 非法色值回退默认色
        }
        return fallback;
    }

    private WpfColor ResolveBoostGlowColor(ThemeDescriptor theme)
    {
        object? glowRes = TryFindResource("BoostGlowColor");
        if (glowRes is WpfColor color) return color;
        if (glowRes is SolidColorBrush brush) return brush.Color;
        return ParseHexColor(theme.SwatchHex, WpfColor.FromRgb(52, 211, 153));
    }

    private void ApplyThemeVisuals(ThemeDescriptor theme)
    {
        WpfColor glowColor = ResolveBoostGlowColor(theme);

        // 浅色主题（Frost / Sakura）移除球内文字黑影，保持柔和通透浅影，加速道具改为主题强调色以确保清晰锐利
        if (theme.IsLight)
        {
            OrbTextPanel.Effect = null;
            bool isSakura = string.Equals(theme.Id, "Sakura", StringComparison.OrdinalIgnoreCase);
            CapsuleShadow.Color = isSakura ? WpfColor.FromRgb(131, 24, 67) : WpfColor.FromRgb(15, 23, 42);
            CapsuleShadow.BlurRadius = 14;
            CapsuleShadow.ShadowDepth = 3;
            CapsuleShadow.Opacity = isSakura ? 0.14 : 0.16;
            InnerGlowBorder.Opacity = isSakura ? 0.68 : 0.65;
            RocketSvg.SetResourceReference(WpfShape.FillProperty, "BrandAccent");
        }
        else
        {
            bool isPixel = string.Equals(theme.Id, "Minecraft", StringComparison.OrdinalIgnoreCase);
            OrbTextPanel.Effect = new DropShadowEffect
            {
                Color = WpfColors.Black,
                BlurRadius = isPixel ? 0 : 4,
                ShadowDepth = isPixel ? 1.5 : 0.8,
                Opacity = isPixel ? 0.72 : 0.55
            };
            RocketSvg.Fill = WpfBrushes.White;

            if (isPixel)
            {
                // Minecraft 像素方块风：去除柔化阴影，使用利落硬朗投影
                CapsuleShadow.Color = WpfColor.FromRgb(8, 12, 8);
                CapsuleShadow.BlurRadius = 0;
                CapsuleShadow.ShadowDepth = 3;
                CapsuleShadow.Opacity = 0.42;
                InnerGlowBorder.Opacity = 0.24;
            }
            else if (theme.Id is "Cyberpunk" or "Evangelion" or "StarWars" or "Hextech" or "Marvel" or "Zelda" or "Aurora")
            {
                // 霓虹 / 金属 / 幻想高风格主题：克制主题色外微光，与主题边框形成整体气场
                CapsuleShadow.Color = glowColor;
                CapsuleShadow.BlurRadius = 18;
                CapsuleShadow.ShadowDepth = 2.5;
                CapsuleShadow.Opacity = 0.34;
                InnerGlowBorder.Opacity = 0.38;
            }
            else
            {
                bool isHud = string.Equals(theme.Id, "Hud", StringComparison.OrdinalIgnoreCase);
                CapsuleShadow.Color = WpfColors.Black;
                CapsuleShadow.BlurRadius = 14;
                CapsuleShadow.ShadowDepth = 3;
                CapsuleShadow.Opacity = isHud ? 0.30 : 0.28;
                InnerGlowBorder.Opacity = isHud ? 0.42 : 0.28;
            }
        }

        RocketGlow.Color = glowColor;
        RocketGlow.Opacity = theme.IsLight ? 0.50 : 0.82;

        if (IsLoaded)
        {
            WindowVisualHelper.SetImmersiveDarkMode(this, !theme.IsLight);
        }

        if (_isHiddenAtEdge && _dockedEdge != DockEdge.None)
        {
            UpdateEdgeDockVisuals(theme, _dockedEdge);
            StartEdgeDockPulse(theme);
        }
    }

    private void RebuildThemeMenuItems()
    {
        MenuThemeRoot.Items.Clear();
        var itemStyle = TryFindResource("ModernMenuItem") as WpfStyle;
        string activeTheme = ThemeManager.Current.Id;

        foreach (var preset in ThemeManager.Presets)
        {
            string themeId = preset.Id;
            var primaryColor = ParseHexColor(preset.SwatchHex, WpfColor.FromRgb(16, 185, 129));
            var secondaryColor = ParseHexColor(preset.SwatchSecondaryHex, primaryColor);

            var swatchBrush = new LinearGradientBrush(
                primaryColor,
                secondaryColor,
                new WpfPoint(0, 0),
                new WpfPoint(1, 1));
            swatchBrush.Freeze();

            var dot = new WpfEllipse
            {
                Width = 8,
                Height = 8,
                Fill = swatchBrush,
                StrokeThickness = 0.7,
                VerticalAlignment = WpfVerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            };
            dot.SetResourceReference(WpfShape.StrokeProperty, "BorderPrimary");

            var label = new WpfTextBlock
            {
                Text = L.Get($"Menu.Theme.{themeId}"),
                VerticalAlignment = WpfVerticalAlignment.Center
            };

            var headerPanel = new WpfStackPanel
            {
                Orientation = WpfOrientation.Horizontal,
                VerticalAlignment = WpfVerticalAlignment.Center
            };
            headerPanel.Children.Add(dot);
            headerPanel.Children.Add(label);

            var menuItem = new WpfMenuItem
            {
                Header = headerPanel,
                Tag = themeId,
                IsCheckable = true,
                IsChecked = string.Equals(activeTheme, themeId, StringComparison.OrdinalIgnoreCase)
            };
            if (itemStyle != null)
            {
                menuItem.Style = itemStyle;
            }
            menuItem.Click += (_, _) => SwitchTheme(themeId);
            MenuThemeRoot.Items.Add(menuItem);
        }
    }

    private void SyncMenuChecks()
    {
        MenuTopMost.IsChecked = _settings.AlwaysOnTop;
        MenuEdgeDock.IsChecked = _settings.AutoEdgeDock;
        MenuLockPos.IsChecked = _settings.LockPosition;
        MenuSoundFx.IsChecked = _settings.SoundFxEnabled;
        MenuAutoBoost.IsChecked = _settings.AutoBoostEnabled;
        MenuAutoStart.IsChecked = AppSettings.IsAutoStartEnabled();

        MenuModeCapsule.IsChecked = _settings.DisplayMode == BallDisplayMode.Capsule;
        MenuModeOrb.IsChecked = _settings.DisplayMode == BallDisplayMode.OrbOnly;
        MenuModePill.IsChecked = _settings.DisplayMode == BallDisplayMode.MiniPill;

        string activeTheme = ThemeManager.Current.Id;
        foreach (object item in MenuThemeRoot.Items)
        {
            if (item is WpfMenuItem mi && mi.Tag is string themeId)
            {
                mi.IsChecked = string.Equals(activeTheme, themeId, StringComparison.OrdinalIgnoreCase);
            }
        }

        string activeLang = L.ConfiguredLanguage;
        MenuLangAuto.IsChecked = string.Equals(activeLang, L.LangAuto, StringComparison.OrdinalIgnoreCase);
        MenuLangEn.IsChecked = string.Equals(activeLang, L.LangEn, StringComparison.OrdinalIgnoreCase);
        MenuLangZh.IsChecked = string.Equals(activeLang, L.LangZh, StringComparison.OrdinalIgnoreCase);

        bool isAdmin = IsProcessElevated();
        MenuRestartAdmin.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnLanguageChanged()
    {
        if (_isClosing) return;
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.InvokeAsync(OnLanguageChanged);
            return;
        }
        ApplyLocalization();
    }

    public void SwitchLanguage(string langCode)
    {
        _settings.Language = L.Normalize(langCode);
        _settings.Save();
        L.SetLanguage(_settings.Language);
        SyncMenuChecks();
    }

    public void ApplyLocalization()
    {
        Title = L.Get("App.Title");
        RootCapsule.ToolTip = L.Get("Ball.Tooltip");

        MenuBoost.Header = L.Get("Menu.Boost");
        MenuDetails.Header = L.Get("Menu.Details");
        MenuCleanCache.Header = L.Get("Menu.CleanCache");

        MenuModeRoot.Header = L.Get("Menu.Mode");
        MenuModeCapsule.Header = L.Get("Menu.Mode.Capsule");
        MenuModeOrb.Header = L.Get("Menu.Mode.Orb");
        MenuModePill.Header = L.Get("Menu.Mode.Pill");

        MenuThemeRoot.Header = L.Get("Menu.Theme");
        RebuildThemeMenuItems();

        MenuLangRoot.Header = L.Get("Menu.Language");
        MenuLangAuto.Header = L.Get("Menu.Lang.Auto");
        MenuLangEn.Header = L.Get("Menu.Lang.En");
        MenuLangZh.Header = L.Get("Menu.Lang.Zh");

        MenuTopMost.Header = L.Get("Menu.TopMost");
        MenuEdgeDock.Header = L.Get("Menu.EdgeDock");
        MenuLockPos.Header = L.Get("Menu.LockPos");
        MenuSoundFx.Header = L.Get("Menu.SoundFx");
        MenuAutoBoost.Header = L.Format("Menu.AutoBoost", _settings.AutoBoostThreshold);
        MenuAutoStart.Header = L.Get("Menu.AutoStart");
        MenuRestartAdmin.Header = L.Get("Menu.RunAsAdmin");

        MenuHide.Header = L.Get("Menu.HideToTray");
        MenuExit.Header = L.Get("Menu.Exit");

        SyncMenuChecks();
    }

    public static bool IsProcessElevated()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    private void BallWindow_Loaded(object sender, RoutedEventArgs e)
    {
        WindowVisualHelper.HideFromAltTab(this);
        WindowVisualHelper.SetImmersiveDarkMode(this, !ThemeManager.Current.IsLight);

        if (_settings.BallLeft >= 0 && _settings.BallTop >= 0)
        {
            Left = _settings.BallLeft;
            Top = _settings.BallTop;
            ClampInsideWorkArea();
        }
        else
        {
            ResetPosition();
        }

        DetectDockedEdge();
        _sampleTimer.Start();
        _ = UpdateLiveMetricsAsync();
        _ = WarmupProcessCacheAsync();
    }

    private async Task WarmupProcessCacheAsync()
    {
        try
        {
            await Task.Delay(1200).ConfigureAwait(false);
            if (_isClosing) return;
            await _monitor.CaptureProcessListsAsync(
                new HashSet<string>(_settings.WhitelistProcesses, StringComparer.OrdinalIgnoreCase)).ConfigureAwait(false);
        }
        catch
        {
            // 静默预热失败不影响主界面运行
        }
    }

    private Rect GetCurrentWorkArea()
    {
        try
        {
            var source = PresentationSource.FromVisual(this);
            double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            double cx = Left + (ActualWidth > 0 ? ActualWidth * 0.5 : 80);
            double cy = Top + (ActualHeight > 0 ? ActualHeight * 0.5 : 40);
            var screen = Forms.Screen.FromPoint(
                new DrawingPoint((int)Math.Round(cx * scaleX), (int)Math.Round(cy * scaleY)));
            var area = screen.WorkingArea;
            return new Rect(area.Left / scaleX, area.Top / scaleY, area.Width / scaleX, area.Height / scaleY);
        }
        catch
        {
            return SystemParameters.WorkArea;
        }
    }

    public void ResetPosition()
    {
        CollapseToastImmediately(keepCapsuleFixed: false);
        CancelEdgeAnimationPreservePosition();
        _isHiddenAtEdge = false;
        _dockedEdge = DockEdge.None;
        HideEdgeDockVisuals(immediate: true);
        var wa = SystemParameters.WorkArea;
        Left = Math.Max(wa.Left + 24, wa.Right - 196);
        Top = wa.Top + 96;
        _settings.BallLeft = Left;
        _settings.BallTop = Top;
        _settings.Save();
    }

    private void ClampInsideWorkArea()
    {
        var wa = GetCurrentWorkArea();
        double w = ActualWidth > 0 ? ActualWidth : 176;
        double h = ActualHeight > 0 ? ActualHeight : 82;
        Left = Math.Clamp(Left, wa.Left - 10, wa.Right - w + 10);
        Top = Math.Clamp(Top, wa.Top - 10, wa.Bottom - h + 10);
    }

    private void ApplyDisplayMode()
    {
        _clickTimer.Stop();
        CollapseToastImmediately(keepCapsuleFixed: true);
        if (_isHiddenAtEdge)
        {
            ExpandFromEdge(immediate: true);
        }

        switch (_settings.DisplayMode)
        {
            case BallDisplayMode.OrbOnly:
                OrbContainer.Width = 50;
                OrbContainer.Height = 50;
                WaterOrb.Width = 50;
                WaterOrb.Height = 50;
                TxtMemNum.FontSize = 15;
                TxtMemPct.FontSize = 9.5;
                CapsuleContentPanel.Margin = new Thickness(4);
                CapsuleDivider.Visibility = Visibility.Collapsed;
                SpeedSection.Visibility = Visibility.Collapsed;
                break;

            case BallDisplayMode.MiniPill:
                OrbContainer.Width = 36;
                OrbContainer.Height = 36;
                WaterOrb.Width = 36;
                WaterOrb.Height = 36;
                TxtMemNum.FontSize = 11.5;
                TxtMemPct.FontSize = 7.5;
                TxtDownSpeed.FontSize = 11;
                TxtDownSpeed.MinWidth = 48;
                TxtUpSpeed.FontSize = 10.5;
                TxtUpSpeed.MinWidth = 48;
                CapsuleContentPanel.Margin = new Thickness(4, 3, 4, 3);
                CapsuleDivider.Height = 18;
                CapsuleDivider.Margin = new Thickness(6, 0, 6, 0);
                CapsuleDivider.Visibility = Visibility.Visible;
                SpeedSection.Margin = new Thickness(0, 0, 1, 0);
                SpeedSection.Padding = new Thickness(0, 1, 7, 1);
                SpeedSection.Visibility = Visibility.Visible;
                break;

            default: // Capsule
                OrbContainer.Width = 46;
                OrbContainer.Height = 46;
                WaterOrb.Width = 46;
                WaterOrb.Height = 46;
                TxtMemNum.FontSize = 14;
                TxtMemPct.FontSize = 9;
                TxtDownSpeed.FontSize = 12;
                TxtDownSpeed.MinWidth = 54;
                TxtUpSpeed.FontSize = 11.5;
                TxtUpSpeed.MinWidth = 54;
                CapsuleContentPanel.Margin = new Thickness(5);
                CapsuleDivider.Height = 22;
                CapsuleDivider.Margin = new Thickness(8, 0, 8, 0);
                CapsuleDivider.Visibility = Visibility.Visible;
                SpeedSection.Margin = new Thickness(0, 0, 2, 0);
                SpeedSection.Padding = new Thickness(0, 2, 8, 2);
                SpeedSection.Visibility = Visibility.Visible;
                break;
        }

        RootCapsule.ToolTip = L.Get("Ball.Tooltip");

        SyncMenuChecks();
        if (IsLoaded)
        {
            _ = Dispatcher.InvokeAsync(() =>
            {
                if (_isClosing) return;
                ClampInsideWorkArea();
                DetectDockedEdge();
            }, DispatcherPriority.Loaded);
        }
    }

    public void SetDisplayMode(BallDisplayMode mode)
    {
        _settings.DisplayMode = mode;
        ApplyDisplayMode();
        _settings.Save();
    }

    public void CycleDisplayMode()
    {
        SetDisplayMode((BallDisplayMode)(((int)_settings.DisplayMode + 1) % 3));
    }

    public void SwitchTheme(string themeName)
    {
        ThemeManager.ApplyTheme(themeName);
        _settings.ThemeName = ThemeManager.Current.Id;
        ApplyThemeVisuals(ThemeManager.Current);
        SyncMenuChecks();
        _popup?.OnThemeApplied(_settings.ThemeName);
        _settings.Save();
    }

    private async Task UpdateLiveMetricsAsync(bool waitIfBusy = false, int rollDurationMs = 260)
    {
        if (_isClosing) return;

        bool acquired = waitIfBusy
            ? await _sampleGate.WaitAsync(TimeSpan.FromSeconds(2))
            : _sampleGate.Wait(0);
        if (!acquired) return;

        try
        {
            if (_isClosing) return;
            var snap = await Task.Run(() => _monitor.CaptureBasicSnapshot());
            if (_isClosing) return;

            _lastSnapshot = snap;
            int pct = Math.Clamp(snap.MemoryPercent, 0, 100);

            WaterOrb.Percent = pct;
            AnimateMemPercentTo(pct, rollDurationMs);
            TxtDownSpeed.Text = SystemMonitorService.FormatSpeedCompact(snap.DownBytesPerSec);
            TxtUpSpeed.Text = SystemMonitorService.FormatSpeedCompact(snap.UpBytesPerSec);

            _onMemPctChanged(pct);

            if (_popup != null && _popup.IsVisible)
            {
                _popup.UpdateHeader(snap);
            }

            if (!_isBoosting && _autoBoost.ShouldTrigger(pct, DateTime.UtcNow))
            {
                _ = TriggerBoostAsync();
            }
        }
        catch
        {
            // 忽略退出竞态或瞬时采样异常
        }
        finally
        {
            try { _sampleGate.Release(); } catch { }
        }
    }

    private DetailPopupWindow EnsurePopup()
    {
        if (_popup == null)
        {
            _popup = new DetailPopupWindow(
                _settings,
                _monitor,
                TriggerBoostAsync,
                TriggerJunkCleanAsync,
                RestartAsAdmin,
                SwitchTheme);
            _popup.IsVisibleChanged += Popup_IsVisibleChanged;
        }
        return _popup;
    }

    private void Popup_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_popup != null && !_popup.IsVisible)
        {
            _popupLastHiddenUtc = DateTime.UtcNow;
            if (!IsMouseOver && !_isDragging)
            {
                ScheduleEdgeDockIfNeeded();
            }
        }
    }

    public void ToggleDetailPopup(bool fromClick = false)
    {
        _edgeDockTimer.Stop();

        if (fromClick && _popup != null && !_popup.IsVisible
            && (_popupVisibleOnMouseDown || _popupJustHiddenOnMouseDown))
        {
            _popupVisibleOnMouseDown = false;
            _popupJustHiddenOnMouseDown = false;
            return;
        }
        _popupVisibleOnMouseDown = false;
        _popupJustHiddenOnMouseDown = false;

        var (anchorLeft, anchorTop) = EnsureExpandedAndGetAnchor();

        // 传入纯胶囊本体 RootCapsule 的真实边界框（剔除外层 Grid Margin="14" 及上方/下方 Toast 占用）
        double capsuleLeft = anchorLeft + 14.0;
        double capsuleTop = anchorTop + 14.0 + _topShiftForAboveToast;
        double capsuleW = RootCapsule.ActualWidth > 0 ? RootCapsule.ActualWidth : Math.Max(48, ActualWidth - 28.0);
        double capsuleH = RootCapsule.ActualHeight > 0 ? RootCapsule.ActualHeight : Math.Max(48, ActualHeight - 28.0);

        var popup = EnsurePopup();
        bool wasVisible = popup.IsVisible;
        popup.ToggleShow(capsuleLeft, capsuleTop, capsuleW, capsuleH);

        if (!wasVisible && popup.IsVisible && _lastSnapshot != null)
        {
            popup.UpdateHeader(_lastSnapshot);
        }
    }

    #region 贴边自动半隐藏与丝滑滑出

    private void DetectDockedEdge()
    {
        if (!_settings.AutoEdgeDock)
        {
            _dockedEdge = DockEdge.None;
            return;
        }

        var wa = GetCurrentWorkArea();
        if (Left <= wa.Left + 8)
            _dockedEdge = DockEdge.Left;
        else if (Left + ActualWidth >= wa.Right - 8)
            _dockedEdge = DockEdge.Right;
        else if (Top <= wa.Top + 8)
            _dockedEdge = DockEdge.Top;
        else
            _dockedEdge = DockEdge.None;
    }

    private void ScheduleEdgeDockIfNeeded()
    {
        if (!_settings.AutoEdgeDock || _dockedEdge == DockEdge.None || _isHiddenAtEdge || BallContextMenu.IsOpen) return;
        if (_popup != null && _popup.IsVisible) return;
        _edgeDockTimer.Stop();
        _edgeDockTimer.Start();
    }

    private void CollapseToEdge()
    {
        if (!_settings.AutoEdgeDock || _dockedEdge == DockEdge.None || _isHiddenAtEdge) return;
        var wa = GetCurrentWorkArea();
        _isHiddenAtEdge = true;

        // 结合外层 14px 阴影边距，左右贴边露出约 30px 胶囊端面，上贴边露出约 26px 胶囊底缘
        if (_dockedEdge == DockEdge.Right)
        {
            _unhiddenPos = Left;
            AnimateWindowCoord(LeftProperty, wa.Right - 44, isExpanding: false);
        }
        else if (_dockedEdge == DockEdge.Left)
        {
            _unhiddenPos = Left;
            AnimateWindowCoord(LeftProperty, wa.Left - ActualWidth + 44, isExpanding: false);
        }
        else if (_dockedEdge == DockEdge.Top)
        {
            _unhiddenPos = Top;
            AnimateWindowCoord(TopProperty, wa.Top - ActualHeight + 40, isExpanding: false);
        }

        ShowEdgeDockVisuals(_dockedEdge);
    }

    private void ExpandFromEdge(bool immediate = false)
    {
        if (!_isHiddenAtEdge) return;
        _isHiddenAtEdge = false;
        HideEdgeDockVisuals(immediate);
        if (_dockedEdge == DockEdge.Left || _dockedEdge == DockEdge.Right)
            AnimateWindowCoord(LeftProperty, _unhiddenPos, immediate, isExpanding: true);
        else if (_dockedEdge == DockEdge.Top)
            AnimateWindowCoord(TopProperty, _unhiddenPos, immediate, isExpanding: true);
    }

    private (double AnchorLeft, double AnchorTop) EnsureExpandedAndGetAnchor()
    {
        if (_isHiddenAtEdge)
        {
            ExpandFromEdge(immediate: false);
            return _dockedEdge switch
            {
                DockEdge.Left or DockEdge.Right => (_unhiddenPos, Top),
                DockEdge.Top => (Left, _unhiddenPos),
                _ => (Left, Top)
            };
        }

        if (_isEdgeAnimating && _dockedEdge != DockEdge.None)
        {
            return _dockedEdge switch
            {
                DockEdge.Left or DockEdge.Right => (_unhiddenPos, Top),
                DockEdge.Top => (Left, _unhiddenPos),
                _ => (Left, Top)
            };
        }

        return (Left, Top);
    }

    private void CancelEdgeAnimationPreservePosition()
    {
        if (!_isEdgeAnimating) return;
        _edgeAnimGen++;
        _isEdgeAnimating = false;
        double curLeft = Left;
        double curTop = Top;
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);
        Left = curLeft;
        Top = curTop;
    }

    private static (int DurationMs, IEasingFunction Easing) GetEdgeDockPhysics(string themeId, bool isExpanding)
    {
        return themeId switch
        {
            "Evangelion" => (165, new PowerEase { EasingMode = EasingMode.EaseOut, Power = 3.8 }),
            "Minecraft" => (160, new QuarticEase { EasingMode = EasingMode.EaseOut }),
            "Hud" or "Cyberpunk" => (170, new CubicEase { EasingMode = EasingMode.EaseOut }),
            "Sakura" or "Ghibli" or "Aurora" or "Hogwarts" => isExpanding
                ? (280, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.22 })
                : (250, new CubicEase { EasingMode = EasingMode.EaseInOut }),
            "StarWars" or "Marvel" or "Hextech" or "Zelda" => isExpanding
                ? (210, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.30 })
                : (195, new CubicEase { EasingMode = EasingMode.EaseOut }),
            _ => (210, new CubicEase { EasingMode = EasingMode.EaseOut })
        };
    }

    private void AnimateWindowCoord(DependencyProperty prop, double target, bool immediate = false, bool isExpanding = false)
    {
        int gen = ++_edgeAnimGen;
        if (immediate)
        {
            _isEdgeAnimating = false;
            BeginAnimation(prop, null);
            SetValue(prop, target);
            return;
        }

        _isEdgeAnimating = true;
        double current = (double)GetValue(prop);
        SetValue(prop, current);
        var (durationMs, easing) = GetEdgeDockPhysics(ThemeManager.Current.Id, isExpanding);
        var anim = new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = easing,
            FillBehavior = FillBehavior.HoldEnd
        };
        anim.Completed += (_, _) =>
        {
            if (gen != _edgeAnimGen) return;
            _isEdgeAnimating = false;
            SetValue(prop, target);
            BeginAnimation(prop, null);
        };
        BeginAnimation(prop, anim);
    }

    private static SolidColorBrush MakeSolid(WpfColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush MakeGradient(WpfColor start, WpfColor end, bool isHorizontal)
    {
        var brush = new LinearGradientBrush(
            start,
            end,
            new WpfPoint(0, 0),
            isHorizontal ? new WpfPoint(1, 0) : new WpfPoint(0, 1));
        brush.Freeze();
        return brush;
    }

    private static DropShadowEffect MakeGlow(WpfColor color, double blurRadius, double opacity)
    {
        return new DropShadowEffect
        {
            Color = color,
            BlurRadius = blurRadius,
            ShadowDepth = 0,
            Opacity = opacity
        };
    }

    private Geometry ResolveCurrentBoostIconOrFallback(Geometry fallback)
    {
        return TryFindResource("CurrentBoostIcon") is Geometry geom ? geom : fallback;
    }

    private void ConfigureEdgeGlowRim(DockEdge edge, WpfBrush brush, WpfColor glowColor, double thickness, double length)
    {
        EdgeDockGlowRim.Background = brush;
        EdgeDockGlowRim.CornerRadius = new CornerRadius(thickness * 0.5);
        EdgeDockGlowRim.Effect = MakeGlow(glowColor, 8, 0.85);
        EdgeDockGlowRim.Visibility = Visibility.Visible;

        if (edge == DockEdge.Right)
        {
            EdgeDockGlowRim.HorizontalAlignment = WpfHorizontalAlignment.Left;
            EdgeDockGlowRim.VerticalAlignment = WpfVerticalAlignment.Center;
            EdgeDockGlowRim.Width = thickness;
            EdgeDockGlowRim.Height = length;
            EdgeDockGlowRim.Margin = new Thickness(1, 0, 0, 0);
        }
        else if (edge == DockEdge.Left)
        {
            EdgeDockGlowRim.HorizontalAlignment = WpfHorizontalAlignment.Right;
            EdgeDockGlowRim.VerticalAlignment = WpfVerticalAlignment.Center;
            EdgeDockGlowRim.Width = thickness;
            EdgeDockGlowRim.Height = length;
            EdgeDockGlowRim.Margin = new Thickness(0, 0, 1, 0);
        }
        else
        {
            EdgeDockGlowRim.HorizontalAlignment = WpfHorizontalAlignment.Center;
            EdgeDockGlowRim.VerticalAlignment = WpfVerticalAlignment.Bottom;
            EdgeDockGlowRim.Width = length;
            EdgeDockGlowRim.Height = thickness;
            EdgeDockGlowRim.Margin = new Thickness(0, 0, 0, 1);
        }
    }

    private void UpdateEdgeDockVisuals(ThemeDescriptor theme, DockEdge edge)
    {
        bool isHorizontal = edge == DockEdge.Top;

        if (edge == DockEdge.Right)
        {
            EdgeDockOverlay.HorizontalAlignment = WpfHorizontalAlignment.Left;
            EdgeDockOverlay.VerticalAlignment = WpfVerticalAlignment.Stretch;
            EdgeDockOverlay.Width = 26;
            EdgeDockOverlay.Height = double.NaN;
            EdgeDockOverlay.Margin = new Thickness(2, 2, 0, 2);
        }
        else if (edge == DockEdge.Left)
        {
            EdgeDockOverlay.HorizontalAlignment = WpfHorizontalAlignment.Right;
            EdgeDockOverlay.VerticalAlignment = WpfVerticalAlignment.Stretch;
            EdgeDockOverlay.Width = 26;
            EdgeDockOverlay.Height = double.NaN;
            EdgeDockOverlay.Margin = new Thickness(0, 2, 2, 2);
        }
        else
        {
            EdgeDockOverlay.HorizontalAlignment = WpfHorizontalAlignment.Stretch;
            EdgeDockOverlay.VerticalAlignment = WpfVerticalAlignment.Bottom;
            EdgeDockOverlay.Width = double.NaN;
            EdgeDockOverlay.Height = 22;
            EdgeDockOverlay.Margin = new Thickness(2, 0, 2, 2);
        }

        // 重置各子视觉元素避免跨主题残留
        EdgeDockGlowRim.Visibility = Visibility.Collapsed;
        EdgeDockGlowRim.Effect = null;
        EdgeDockBarsPanel.Visibility = Visibility.Collapsed;
        EdgeDockBarsPanel.Orientation = isHorizontal ? WpfOrientation.Vertical : WpfOrientation.Horizontal;
        EdgeDockPrimaryBar.BorderBrush = null;
        EdgeDockPrimaryBar.BorderThickness = new Thickness(0);
        EdgeDockPrimaryBar.Margin = new Thickness(0);
        EdgeDockPrimaryBar.Effect = null;
        EdgeDockCoreBar.Visibility = Visibility.Collapsed;
        EdgeDockSecondaryBar.Visibility = Visibility.Collapsed;
        EdgeDockSecondaryBar.BorderBrush = null;
        EdgeDockSecondaryBar.BorderThickness = new Thickness(0);
        EdgeDockSecondaryBar.Margin = new Thickness(0);
        EdgeDockSecondaryBar.Effect = null;
        EdgeDockIconPanel.Visibility = Visibility.Collapsed;
        EdgeDockIconPanel.Orientation = isHorizontal ? WpfOrientation.Horizontal : WpfOrientation.Vertical;
        EdgeDockIcon.Visibility = Visibility.Collapsed;
        EdgeDockIcon.Effect = null;
        EdgeDockAccentDot.Visibility = Visibility.Collapsed;
        EdgeDockAccentDot.Margin = new Thickness(0);
        EdgeDockAccentDot.Effect = null;

        WpfColor glowColor = ResolveBoostGlowColor(theme);

        switch (theme.Id)
        {
            case "StarWars":
            {
                // 绝地光剑发光刃条：主题外发光 + 纯白炽热剑芯
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 24 : 4.5;
                EdgeDockPrimaryBar.Height = isHorizontal ? 4.5 : 24;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(2.25);
                EdgeDockPrimaryBar.Background = MakeSolid(glowColor);
                EdgeDockPrimaryBar.Effect = MakeGlow(glowColor, 11, 0.95);

                EdgeDockCoreBar.Visibility = Visibility.Visible;
                EdgeDockCoreBar.Width = isHorizontal ? 21 : 1.8;
                EdgeDockCoreBar.Height = isHorizontal ? 1.8 : 21;
                EdgeDockCoreBar.CornerRadius = new CornerRadius(0.9);
                EdgeDockCoreBar.Background = WpfBrushes.White;
                break;
            }

            case "Marvel":
            {
                // 阿斯加德雷神之锤微缩图标 + 电光蓝微呼吸发光边
                var thunderBlue = WpfColor.FromRgb(56, 189, 248);
                ConfigureEdgeGlowRim(edge, MakeSolid(thunderBlue), thunderBlue, 2.4, 18);
                EdgeDockIconPanel.Visibility = Visibility.Visible;
                EdgeDockIcon.Visibility = Visibility.Visible;
                EdgeDockIcon.Data = ResolveCurrentBoostIconOrFallback(FallbackMjolnirGeometry);
                EdgeDockIcon.Width = 13;
                EdgeDockIcon.Height = 13;
                EdgeDockIcon.Fill = MakeSolid(WpfColor.FromRgb(224, 242, 254));
                EdgeDockIcon.Effect = MakeGlow(thunderBlue, 8, 0.90);
                break;
            }

            case "Hextech":
            {
                // 古铜金海克斯符文晶菱把手 + 青金微光
                var hexCyan = WpfColor.FromRgb(10, 200, 185);
                var hexGold = WpfColor.FromRgb(200, 155, 60);
                ConfigureEdgeGlowRim(edge, MakeGradient(hexGold, hexCyan, isHorizontal), hexCyan, 2.2, 18);
                EdgeDockIconPanel.Visibility = Visibility.Visible;
                EdgeDockIcon.Visibility = Visibility.Visible;
                EdgeDockIcon.Data = HexRuneDiamondGeometry;
                EdgeDockIcon.Width = 13;
                EdgeDockIcon.Height = 13;
                EdgeDockIcon.Fill = MakeGradient(WpfColor.FromRgb(240, 208, 128), hexGold, isHorizontal);
                EdgeDockIcon.Effect = MakeGlow(hexCyan, 9, 0.88);
                break;
            }

            case "Hogwarts":
            {
                // 鎏金魔杖星芒徽记 + 暖金微光呼吸边
                var warmGold = WpfColor.FromRgb(245, 197, 66);
                ConfigureEdgeGlowRim(edge, MakeSolid(warmGold), warmGold, 2.2, 18);
                EdgeDockIconPanel.Visibility = Visibility.Visible;
                EdgeDockIcon.Visibility = Visibility.Visible;
                EdgeDockIcon.Data = HogwartsStarGeometry;
                EdgeDockIcon.Width = 13;
                EdgeDockIcon.Height = 13;
                EdgeDockIcon.Fill = MakeSolid(WpfColor.FromRgb(254, 243, 199));
                EdgeDockIcon.Effect = MakeGlow(warmGold, 9, 0.90);

                EdgeDockAccentDot.Visibility = Visibility.Visible;
                EdgeDockAccentDot.Width = 3.5;
                EdgeDockAccentDot.Height = 3.5;
                EdgeDockAccentDot.CornerRadius = new CornerRadius(2);
                EdgeDockAccentDot.Background = MakeSolid(warmGold);
                EdgeDockAccentDot.Margin = isHorizontal ? new Thickness(3, 0, 0, 0) : new Thickness(0, 2.5, 0, 0);
                EdgeDockAccentDot.Effect = MakeGlow(warmGold, 5, 0.85);
                break;
            }

            case "Evangelion":
            {
                // NERV 荧光绿 + 警戒橙双色机甲警示条
                var evaGreen = WpfColor.FromRgb(57, 255, 20);
                var nervOrange = WpfColor.FromRgb(255, 107, 0);
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 22 : 3.2;
                EdgeDockPrimaryBar.Height = isHorizontal ? 3.2 : 22;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(0.5);
                EdgeDockPrimaryBar.Background = MakeSolid(evaGreen);
                EdgeDockPrimaryBar.Effect = MakeGlow(evaGreen, 7, 0.85);

                EdgeDockSecondaryBar.Visibility = Visibility.Visible;
                EdgeDockSecondaryBar.Width = isHorizontal ? 22 : 3.2;
                EdgeDockSecondaryBar.Height = isHorizontal ? 3.2 : 22;
                EdgeDockSecondaryBar.CornerRadius = new CornerRadius(0.5);
                EdgeDockSecondaryBar.Margin = isHorizontal ? new Thickness(0, 2.5, 0, 0) : new Thickness(2.5, 0, 0, 0);
                EdgeDockSecondaryBar.Background = MakeSolid(nervOrange);
                EdgeDockSecondaryBar.Effect = MakeGlow(nervOrange, 7, 0.85);
                break;
            }

            case "Minecraft":
            {
                // 像素钻石方块拉手：零柔化硬朗直角
                var diamondBright = WpfColor.FromRgb(56, 232, 238);
                var diamondDark = WpfColor.FromRgb(14, 116, 144);
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 18 : 7;
                EdgeDockPrimaryBar.Height = isHorizontal ? 7 : 18;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(0);
                EdgeDockPrimaryBar.Background = MakeSolid(diamondBright);
                EdgeDockPrimaryBar.BorderBrush = MakeSolid(diamondDark);
                EdgeDockPrimaryBar.BorderThickness = new Thickness(1.2);

                EdgeDockCoreBar.Visibility = Visibility.Visible;
                EdgeDockCoreBar.Width = isHorizontal ? 11 : 2.4;
                EdgeDockCoreBar.Height = isHorizontal ? 2.4 : 11;
                EdgeDockCoreBar.CornerRadius = new CornerRadius(0);
                EdgeDockCoreBar.Background = MakeSolid(WpfColor.FromRgb(207, 250, 254));
                break;
            }

            case "Cyberpunk":
            {
                // 赛博亮黄 + 洋红双色错位故障霓虹细条
                var cyberYellow = WpfColor.FromRgb(252, 238, 10);
                var cyberMagenta = WpfColor.FromRgb(255, 0, 127);
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 22 : 2.8;
                EdgeDockPrimaryBar.Height = isHorizontal ? 2.8 : 22;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(0.5);
                EdgeDockPrimaryBar.Background = MakeSolid(cyberYellow);
                EdgeDockPrimaryBar.Effect = MakeGlow(cyberYellow, 8, 0.90);

                EdgeDockSecondaryBar.Visibility = Visibility.Visible;
                EdgeDockSecondaryBar.Width = isHorizontal ? 18 : 2.2;
                EdgeDockSecondaryBar.Height = isHorizontal ? 2.2 : 18;
                EdgeDockSecondaryBar.CornerRadius = new CornerRadius(0.5);
                EdgeDockSecondaryBar.Margin = isHorizontal ? new Thickness(4, 2, -4, 0) : new Thickness(2.5, 4, 0, -4);
                EdgeDockSecondaryBar.Background = MakeSolid(cyberMagenta);
                EdgeDockSecondaryBar.Effect = MakeGlow(cyberMagenta, 8, 0.90);
                break;
            }

            case "Ghibli":
            {
                // 翠绿叶片徽记 + 暖琥珀萤火微光圆点
                var leafGreen = WpfColor.FromRgb(74, 222, 128);
                var fireflyAmber = WpfColor.FromRgb(251, 191, 36);
                EdgeDockIconPanel.Visibility = Visibility.Visible;
                EdgeDockIcon.Visibility = Visibility.Visible;
                EdgeDockIcon.Data = ResolveCurrentBoostIconOrFallback(FallbackLeafGeometry);
                EdgeDockIcon.Width = 12;
                EdgeDockIcon.Height = 12;
                EdgeDockIcon.Fill = MakeSolid(leafGreen);
                EdgeDockIcon.Effect = MakeGlow(leafGreen, 6, 0.55);

                EdgeDockAccentDot.Visibility = Visibility.Visible;
                EdgeDockAccentDot.Width = 5;
                EdgeDockAccentDot.Height = 5;
                EdgeDockAccentDot.CornerRadius = new CornerRadius(2.5);
                EdgeDockAccentDot.Background = MakeSolid(fireflyAmber);
                EdgeDockAccentDot.Margin = isHorizontal ? new Thickness(4, 0, 0, 0) : new Thickness(0, 4, 0, 0);
                EdgeDockAccentDot.Effect = MakeGlow(fireflyAmber, 8, 0.95);
                break;
            }

            case "Zelda":
            {
                // 希卡圣庙发光蓝三角力量徽印
                var sheikahBlue = WpfColor.FromRgb(56, 217, 255);
                ConfigureEdgeGlowRim(edge, MakeSolid(sheikahBlue), sheikahBlue, 2.0, 16);
                EdgeDockIconPanel.Visibility = Visibility.Visible;
                EdgeDockIcon.Visibility = Visibility.Visible;
                EdgeDockIcon.Data = ResolveCurrentBoostIconOrFallback(FallbackTriforceGeometry);
                EdgeDockIcon.Width = 13;
                EdgeDockIcon.Height = 13;
                EdgeDockIcon.Fill = MakeSolid(WpfColor.FromRgb(186, 244, 255));
                EdgeDockIcon.Effect = MakeGlow(sheikahBlue, 9, 0.95);
                break;
            }

            case "Sakura":
            {
                // 樱花粉小花瓣图标 + 柔和粉白微光
                var sakuraPink = WpfColor.FromRgb(236, 72, 153);
                var sakuraBlush = WpfColor.FromRgb(249, 168, 212);
                ConfigureEdgeGlowRim(edge, MakeSolid(sakuraBlush), sakuraPink, 2.2, 18);
                EdgeDockIconPanel.Visibility = Visibility.Visible;
                EdgeDockIcon.Visibility = Visibility.Visible;
                EdgeDockIcon.Data = ResolveCurrentBoostIconOrFallback(FallbackSakuraGeometry);
                EdgeDockIcon.Width = 13;
                EdgeDockIcon.Height = 13;
                EdgeDockIcon.Fill = MakeSolid(sakuraPink);
                EdgeDockIcon.Effect = MakeGlow(sakuraBlush, 7, 0.85);
                break;
            }

            case "Hud":
            {
                // 电光青双刻度短线
                var hudCyan = WpfColor.FromRgb(34, 211, 238);
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 18 : 2;
                EdgeDockPrimaryBar.Height = isHorizontal ? 2 : 18;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(0.5);
                EdgeDockPrimaryBar.Background = MakeSolid(hudCyan);
                EdgeDockPrimaryBar.Effect = MakeGlow(hudCyan, 6, 0.80);

                EdgeDockSecondaryBar.Visibility = Visibility.Visible;
                EdgeDockSecondaryBar.Width = isHorizontal ? 12 : 2;
                EdgeDockSecondaryBar.Height = isHorizontal ? 2 : 12;
                EdgeDockSecondaryBar.CornerRadius = new CornerRadius(0.5);
                EdgeDockSecondaryBar.Margin = isHorizontal ? new Thickness(0, 3, 0, 0) : new Thickness(3, 0, 0, 0);
                EdgeDockSecondaryBar.Background = MakeSolid(WpfColor.FromRgb(103, 232, 249));
                EdgeDockSecondaryBar.Effect = MakeGlow(hudCyan, 5, 0.65);
                break;
            }

            case "Aurora":
            {
                // 紫粉渐变柔光药丸条
                var auroraViolet = WpfColor.FromRgb(167, 139, 250);
                var auroraPink = WpfColor.FromRgb(244, 114, 182);
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 22 : 4;
                EdgeDockPrimaryBar.Height = isHorizontal ? 4 : 22;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(2);
                EdgeDockPrimaryBar.Background = MakeGradient(auroraViolet, auroraPink, isHorizontal);
                EdgeDockPrimaryBar.Effect = MakeGlow(auroraViolet, 10, 0.90);
                break;
            }

            default:
            {
                // Obsidian / Frost 等经典主题：4px 动态主题微光药丸手柄条
                var pillColor = ParseHexColor(theme.SwatchHex, glowColor);
                EdgeDockBarsPanel.Visibility = Visibility.Visible;
                EdgeDockPrimaryBar.Width = isHorizontal ? 22 : 4;
                EdgeDockPrimaryBar.Height = isHorizontal ? 4 : 22;
                EdgeDockPrimaryBar.CornerRadius = new CornerRadius(2);
                EdgeDockPrimaryBar.Background = MakeSolid(pillColor);
                EdgeDockPrimaryBar.Effect = MakeGlow(glowColor, theme.IsLight ? 6 : 8, theme.IsLight ? 0.55 : 0.80);
                break;
            }
        }
    }

    private void StartEdgeDockPulse(ThemeDescriptor theme)
    {
        StopEdgeDockPulse();

        // Minecraft 保持像素硬朗稳态不柔化呼吸
        if (string.Equals(theme.Id, "Minecraft", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        double cycleSeconds = theme.Id switch
        {
            "Ghibli" => 2.3,
            "Sakura" or "Aurora" => 2.0,
            "Cyberpunk" or "Evangelion" or "Hud" => 1.15,
            _ => 1.55
        };
        double minOpacity = theme.Id switch
        {
            "Ghibli" => 0.45,
            "Cyberpunk" or "Evangelion" => 0.62,
            _ => 0.56
        };

        var pulse = new DoubleAnimation(1.0, minOpacity, TimeSpan.FromSeconds(cycleSeconds))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };

        if (string.Equals(theme.Id, "Ghibli", StringComparison.OrdinalIgnoreCase))
        {
            // 萤火虫暖点独立极柔慢呼吸
            EdgeDockAccentDot.BeginAnimation(OpacityProperty, pulse);
        }
        else
        {
            if (EdgeDockBarsPanel.Visibility == Visibility.Visible)
                EdgeDockBarsPanel.BeginAnimation(OpacityProperty, pulse);
            if (EdgeDockIconPanel.Visibility == Visibility.Visible)
                EdgeDockIconPanel.BeginAnimation(OpacityProperty, pulse.Clone());
            if (EdgeDockGlowRim.Visibility == Visibility.Visible)
                EdgeDockGlowRim.BeginAnimation(OpacityProperty, pulse.Clone());
        }
    }

    private void StopEdgeDockPulse()
    {
        EdgeDockBarsPanel.BeginAnimation(OpacityProperty, null);
        EdgeDockBarsPanel.Opacity = 1.0;
        EdgeDockIconPanel.BeginAnimation(OpacityProperty, null);
        EdgeDockIconPanel.Opacity = 1.0;
        EdgeDockGlowRim.BeginAnimation(OpacityProperty, null);
        EdgeDockGlowRim.Opacity = 1.0;
        EdgeDockAccentDot.BeginAnimation(OpacityProperty, null);
        EdgeDockAccentDot.Opacity = 1.0;
    }

    private void ShowEdgeDockVisuals(DockEdge edge)
    {
        ++_edgeVisualGen;
        UpdateEdgeDockVisuals(ThemeManager.Current, edge);
        EdgeDockOverlay.Visibility = Visibility.Visible;

        EdgeDockOverlay.BeginAnimation(OpacityProperty,
            new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        RootCapsule.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        CapsuleContentPanel.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0.20, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        StartEdgeDockPulse(ThemeManager.Current);
    }

    private void HideEdgeDockVisuals(bool immediate)
    {
        int gen = ++_edgeVisualGen;
        StopEdgeDockPulse();

        if (immediate)
        {
            EdgeDockOverlay.BeginAnimation(OpacityProperty, null);
            EdgeDockOverlay.Opacity = 0;
            EdgeDockOverlay.Visibility = Visibility.Collapsed;
            RootCapsule.BeginAnimation(OpacityProperty, null);
            RootCapsule.Opacity = 1.0;
            CapsuleContentPanel.BeginAnimation(OpacityProperty, null);
            CapsuleContentPanel.Opacity = 1.0;
            return;
        }

        var fadeOverlay = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        fadeOverlay.Completed += (_, _) =>
        {
            if (gen != _edgeVisualGen) return;
            EdgeDockOverlay.BeginAnimation(OpacityProperty, null);
            EdgeDockOverlay.Opacity = 0;
            EdgeDockOverlay.Visibility = Visibility.Collapsed;
        };
        EdgeDockOverlay.BeginAnimation(OpacityProperty, fadeOverlay);

        var restoreCapsule = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        restoreCapsule.Completed += (_, _) =>
        {
            if (gen != _edgeVisualGen) return;
            RootCapsule.BeginAnimation(OpacityProperty, null);
            RootCapsule.Opacity = 1.0;
        };
        RootCapsule.BeginAnimation(OpacityProperty, restoreCapsule);

        var restoreContent = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        restoreContent.Completed += (_, _) =>
        {
            if (gen != _edgeVisualGen) return;
            CapsuleContentPanel.BeginAnimation(OpacityProperty, null);
            CapsuleContentPanel.Opacity = 1.0;
        };
        CapsuleContentPanel.BeginAnimation(OpacityProperty, restoreContent);
    }

    #endregion

    private void Window_MouseEnter(object sender, WpfMouseEventArgs e)
    {
        _edgeDockTimer.Stop();
        ExpandFromEdge();
        AnimateScale(1.025);
    }

    private void Window_MouseLeave(object sender, WpfMouseEventArgs e)
    {
        AnimateScale(1.0);
        if (_popup == null || !_popup.IsVisible)
        {
            ScheduleEdgeDockIfNeeded();
        }
    }

    private void AnimateScale(double scale)
    {
        if (_boostSpringActive) return;
        var ax = new DoubleAnimation(scale, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        var ay = new DoubleAnimation(scale, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        CapsuleScale.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
        CapsuleScale.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
    }

    private void PlayBoostSpringAnimation()
    {
        int gen = ++_boostSpringGen;
        _boostSpringActive = true;

        static DoubleAnimationUsingKeyFrames BuildSpring()
        {
            var anim = new DoubleAnimationUsingKeyFrames();
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(75)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(195)),
                new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 }));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.00, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(390)),
                new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 5.5 }));
            return anim;
        }

        var ax = BuildSpring();
        var ay = BuildSpring();
        ax.Completed += (_, _) =>
        {
            if (gen == _boostSpringGen) _boostSpringActive = false;
        };

        CapsuleScale.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
        CapsuleScale.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
    }

    private void RootCapsule_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _edgeDockTimer.Stop();
        ExpandFromEdge();

        // 全模式统一双击（含 220ms 单击防抖窗口内二次按下）：立即取消弹框，直接触发内存释放
        if (e.ClickCount >= 2 || _clickTimer.IsEnabled)
        {
            _clickTimer.Stop();
            _isDragging = false;
            _dragMoved = false;
            _popupVisibleOnMouseDown = false;
            _popupJustHiddenOnMouseDown = false;
            e.Handled = true;
            _ = TriggerBoostAsync();
            return;
        }

        AnimateScale(0.95);

        _popupVisibleOnMouseDown = _popup != null && _popup.IsVisible;
        _popupJustHiddenOnMouseDown = _popup != null && !_popup.IsVisible
            && (DateTime.UtcNow - _popupLastHiddenUtc).TotalMilliseconds < 160;

        _isDragging = true;
        _dragMoved = false;
        _dragStartScreen = PointToScreen(e.GetPosition(this));
        _windowStartPos = new WpfPoint(Left, Top);
        RootCapsule.CaptureMouse();
    }

    private void RootCapsule_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (!_isDragging) return;
        var curScreen = PointToScreen(e.GetPosition(this));
        double dx = curScreen.X - _dragStartScreen.X;
        double dy = curScreen.Y - _dragStartScreen.Y;

        if (_settings.LockPosition)
        {
            if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4) _dragMoved = true;
            return;
        }

        if (!_dragMoved)
        {
            if (Math.Abs(dx) <= 4 && Math.Abs(dy) <= 4) return;
            _dragMoved = true;
            _clickTimer.Stop();

            CollapseToastImmediately(keepCapsuleFixed: true, adjustDragStart: true);

            if (_isEdgeAnimating)
            {
                CancelEdgeAnimationPreservePosition();
                _windowStartPos = new WpfPoint(Left, Top);
                _dragStartScreen = curScreen;
                dx = 0;
                dy = 0;
            }

            if (_popup != null && _popup.IsVisible)
            {
                _popup.FadeHide();
            }
        }

        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        Left = _windowStartPos.X + dx / scaleX;
        Top = _windowStartPos.Y + dy / scaleY;
    }

    private void RootCapsule_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        RootCapsule.ReleaseMouseCapture();

        AnimateScale(IsMouseOver ? 1.025 : 1.0);

        if (_dragMoved)
        {
            if (!_settings.LockPosition)
            {
                var wa = GetCurrentWorkArea();
                if (Math.Abs(Left - wa.Left) < 28) Left = wa.Left - 8;
                else if (Math.Abs((Left + ActualWidth) - wa.Right) < 28) Left = wa.Right - ActualWidth + 8;
                if (Math.Abs(Top - wa.Top) < 24) Top = wa.Top - 8;

                ClampInsideWorkArea();
                DetectDockedEdge();
                _settings.BallLeft = Left;
                _settings.BallTop = Top;
                _settings.Save();
            }
            return;
        }

        // 全模式统一单击防抖：220ms 内无第二次按下则展开/收起详情面板
        _clickTimer.Stop();
        _clickTimer.Start();
    }

    private void RootCapsule_LostMouseCapture(object sender, WpfMouseEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        AnimateScale(IsMouseOver ? 1.025 : 1.0);
    }

    public async Task<BoostResult?> TriggerBoostAsync()
    {
        if (_isBoosting) return null;
        _isBoosting = true;
        bool effectFinished = false;
        try
        {
            PlayBoostSpringAnimation();
            _autoBoost.RecordManualBoost(DateTime.UtcNow);
            ThemeSoundService.PlayBoostSound(ThemeManager.Current.Id, _settings.SoundFxEnabled);
            WaterOrb.StartBoostingEffect();
            PlayRocketLaunchAnimation();

            var minVisualDelay = Task.Delay(420);
            var cleanTask = MemoryCleanerService.BoostMemoryAsync();
            await Task.WhenAll(cleanTask, minVisualDelay);
            var result = cleanTask.Result;

            bool freedSignificant = result.FreedBytes > 8 * 1024 * 1024;
            WaterOrb.FinishBoostingEffect(freedSignificant);
            effectFinished = true;

            await UpdateLiveMetricsAsync(waitIfBusy: true, rollDurationMs: 560);

            int afterPct = Math.Clamp(_lastSnapshot?.MemoryPercent ?? result.AfterPercent, 0, 100);
            string msg;
            if (result.FreedBytes >= 10 * 1024 * 1024)
            {
                string freedText = FormatBytesClean(result.FreedBytes);
                string themeToastKey = $"Toast.Boost.{ThemeManager.Current.Id}";
                string themePattern = L.Get(themeToastKey);
                msg = !string.Equals(themePattern, themeToastKey, StringComparison.Ordinal)
                    ? L.Format(themeToastKey, freedText)
                    : L.Format("Toast.Freed", freedText);
            }
            else if (result.BeforePercent > afterPct)
            {
                msg = L.Format("Toast.PercentDrop", result.BeforePercent, afterPct);
            }
            else
            {
                msg = L.Format("Toast.Optimized", afterPct);
            }

            ShowToast(msg, showCheck: true);
            if (_popup != null && _popup.IsVisible)
            {
#pragma warning disable CS4014
                _popup.RefreshProcessesAsync();
#pragma warning restore CS4014
            }
            return result;
        }
        finally
        {
            if (!effectFinished)
            {
                WaterOrb.FinishBoostingEffect(false);
            }
            _isBoosting = false;
        }
    }

    public async Task<JunkCleanResult> TriggerJunkCleanAsync()
    {
        ShowToast(L.Get("Toast.CleaningCache"), showCheck: false);
        var res = await MemoryCleanerService.CleanTempJunkAsync();
        string msg = res.DeletedFiles > 0 && res.FreedBytes > 0
            ? L.Format("Toast.CacheFreed", FormatBytesClean(res.FreedBytes))
            : (res.DeletedFiles > 0
                ? L.Format("Toast.CacheDeletedFiles", res.DeletedFiles)
                : L.Get("Toast.CacheAlreadyClean"));
        ShowToast(msg, showCheck: true);
        return res;
    }

    private static string FormatBytesClean(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
            return $"{bytes / (1024.0 * 1024 * 1024):F1} GB";
        if (bytes >= 1024L * 1024)
            return $"{bytes / (1024.0 * 1024):F0} MB";
        if (bytes >= 1024L)
            return $"{bytes / 1024.0:F0} KB";
        return $"{bytes} B";
    }

    private void PlayRocketLaunchAnimation()
    {
        int gen = ++_rocketAnimGen;
        string themeId = ThemeManager.Current.Id;

        OrbTextPanel.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0.10, TimeSpan.FromMilliseconds(120)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        OrbTextScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(120)));
        OrbTextScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(120)));

        bool isSwingProp = themeId is "Marvel" or "Minecraft" or "Hogwarts";
        bool isFloatProp = themeId is "Sakura" or "Ghibli";

        var opacityAnim = new DoubleAnimationUsingKeyFrames();
        var scaleAnimX = new DoubleAnimationUsingKeyFrames();
        var flyAnim = new DoubleAnimationUsingKeyFrames();
        DoubleAnimationUsingKeyFrames? rotateAnim = null;
        DoubleAnimationUsingKeyFrames? swayAnim = null;

        if (isSwingProp)
        {
            // 雷神之锤 / 钻石剑 / 魔杖：利落 -18° -> +12° -> 0° 蓄力挥动旋转 + 冲天升空
            opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.98, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.94, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320))));
            opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(580)),
                new CubicEase { EasingMode = EasingMode.EaseIn }));

            scaleAnimX.KeyFrames.Add(new LinearDoubleKeyFrame(0.55, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(1.10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170)),
                new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.38 }));
            scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(0.78, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(580)),
                new CubicEase { EasingMode = EasingMode.EaseIn }));

            rotateAnim = new DoubleAnimationUsingKeyFrames();
            rotateAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            rotateAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-18.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            rotateAnim.KeyFrames.Add(new EasingDoubleKeyFrame(12.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(250)),
                new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }));
            rotateAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360)),
                new CubicEase { EasingMode = EasingMode.EaseInOut }));
            rotateAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(580))));

            flyAnim.KeyFrames.Add(new LinearDoubleKeyFrame(11.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(2.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-28.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(580)),
                new PowerEase { EasingMode = EasingMode.EaseIn, Power = 2.8 }));
        }
        else if (isFloatProp)
        {
            // 樱花 / 树叶：轻盈飘旋 0° -> 35° 伴微弱上浮与柔和侧摆
            opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.88, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380))));
            opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)),
                new SineEase { EasingMode = EasingMode.EaseIn }));

            scaleAnimX.KeyFrames.Add(new LinearDoubleKeyFrame(0.62, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(1.04, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200)),
                new SineEase { EasingMode = EasingMode.EaseOut }));
            scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(0.86, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)),
                new SineEase { EasingMode = EasingMode.EaseIn }));

            rotateAnim = new DoubleAnimationUsingKeyFrames();
            rotateAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            rotateAnim.KeyFrames.Add(new EasingDoubleKeyFrame(16.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280)),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
            rotateAnim.KeyFrames.Add(new EasingDoubleKeyFrame(35.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)),
                new SineEase { EasingMode = EasingMode.EaseOut }));

            flyAnim.KeyFrames.Add(new LinearDoubleKeyFrame(8.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240)),
                new SineEase { EasingMode = EasingMode.EaseOut }));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-14.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)),
                new SineEase { EasingMode = EasingMode.EaseInOut }));

            swayAnim = new DoubleAnimationUsingKeyFrames();
            swayAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            swayAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-3.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280)),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
            swayAnim.KeyFrames.Add(new EasingDoubleKeyFrame(4.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
        }
        else
        {
            // 其余主题：凌厉加速升空
            opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280))));
            opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540)),
                new CubicEase { EasingMode = EasingMode.EaseIn }));

            scaleAnimX.KeyFrames.Add(new LinearDoubleKeyFrame(0.55, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160)),
                new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }));
            scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(0.76, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540)),
                new CubicEase { EasingMode = EasingMode.EaseIn }));

            flyAnim.KeyFrames.Add(new LinearDoubleKeyFrame(13.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(2.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170)),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-26.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540)),
                new PowerEase { EasingMode = EasingMode.EaseIn, Power = 2.8 }));
        }

        var scaleAnimY = scaleAnimX.Clone();

        opacityAnim.Completed += (_, _) =>
        {
            if (gen != _rocketAnimGen) return;
            OrbTextPanel.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            var textPopX = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            var textPopY = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            OrbTextScale.BeginAnimation(ScaleTransform.ScaleXProperty, textPopX);
            OrbTextScale.BeginAnimation(ScaleTransform.ScaleYProperty, textPopY);

            RocketSvg.BeginAnimation(OpacityProperty, null);
            RocketSvg.Opacity = 0;
            RocketScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            RocketScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            RocketScale.ScaleX = 0.55;
            RocketScale.ScaleY = 0.55;
            RocketRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            RocketRotate.Angle = 0;
            RocketTransform.BeginAnimation(TranslateTransform.XProperty, null);
            RocketTransform.X = 0;
            RocketTransform.BeginAnimation(TranslateTransform.YProperty, null);
            RocketTransform.Y = 12;
        };

        RocketSvg.BeginAnimation(OpacityProperty, opacityAnim);
        RocketScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimX);
        RocketScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimY);
        RocketTransform.BeginAnimation(TranslateTransform.YProperty, flyAnim);

        if (rotateAnim != null)
        {
            RocketRotate.BeginAnimation(RotateTransform.AngleProperty, rotateAnim);
        }
        else
        {
            RocketRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            RocketRotate.Angle = 0;
        }

        if (swayAnim != null)
        {
            RocketTransform.BeginAnimation(TranslateTransform.XProperty, swayAnim);
        }
        else
        {
            RocketTransform.BeginAnimation(TranslateTransform.XProperty, null);
            RocketTransform.X = 0;
        }
    }

    public void ShowToast(string text, bool showCheck = true)
    {
        ++_toastAnimGen;
        TxtToast.Text = text;
        ToastBadge.Visibility = showCheck ? Visibility.Visible : Visibility.Collapsed;

        // 靠近屏幕底部时自动切到胶囊上方，避免气泡落入任务栏被遮挡
        var wa = GetCurrentWorkArea();
        double baseTop = Top + _topShiftForAboveToast;
        double baseHeight = RootCapsule.ActualHeight > 0 ? RootCapsule.ActualHeight + 28.0 : ActualHeight;
        bool showAbove = (baseTop + baseHeight > wa.Bottom - 90.0) && (baseTop >= wa.Top + 44.0);
        _toastShownAbove = showAbove;

        if (showAbove)
        {
            double prevShift = _topShiftForAboveToast;
            WpfGrid.SetRow(ToastBanner, 0);
            ToastBanner.Margin = new Thickness(0, 0, 0, 8);
            ToastBanner.RenderTransformOrigin = new WpfPoint(0.5, 1);
            ToastBanner.Visibility = Visibility.Visible;
            RootGrid.UpdateLayout();

            double newShift = RootGrid.RowDefinitions[0].ActualHeight;
            double delta = newShift - prevShift;
            if (Math.Abs(delta) > 0.01)
            {
                Top -= delta;
            }
            _topShiftForAboveToast = newShift;
        }
        else
        {
            if (_topShiftForAboveToast != 0)
            {
                Top += _topShiftForAboveToast;
                _topShiftForAboveToast = 0;
            }
            WpfGrid.SetRow(ToastBanner, 2);
            ToastBanner.Margin = new Thickness(0, 8, 0, 0);
            ToastBanner.RenderTransformOrigin = new WpfPoint(0.5, 0);
            ToastBanner.Visibility = Visibility.Visible;
        }

        double enterOffsetY = showAbove ? 10 : -10;
        var springY = new DoubleAnimation(enterOffsetY, 0, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.42 }
        };
        var springScaleX = new DoubleAnimation(0.86, 1.0, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
        };
        var springScaleY = new DoubleAnimation(0.86, 1.0, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
        };
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        ToastBanner.BeginAnimation(OpacityProperty, fadeIn);
        ToastTransform.BeginAnimation(TranslateTransform.YProperty, springY);
        ToastScale.BeginAnimation(ScaleTransform.ScaleXProperty, springScaleX);
        ToastScale.BeginAnimation(ScaleTransform.ScaleYProperty, springScaleY);

        _toastHideTimer.Stop();
        _toastHideTimer.Start();
    }

    private void HideToast()
    {
        int gen = ++_toastAnimGen;
        double exitOffsetY = _toastShownAbove ? 6 : -6;
        var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        var slideOut = new DoubleAnimation(exitOffsetY, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        var shrinkX = new DoubleAnimation(0.92, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        var shrinkY = new DoubleAnimation(0.92, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };

        fadeOut.Completed += (_, _) =>
        {
            if (gen != _toastAnimGen) return;
            ToastBanner.Visibility = Visibility.Collapsed;
            if (_topShiftForAboveToast != 0)
            {
                Top += _topShiftForAboveToast;
                _topShiftForAboveToast = 0;
            }
            if (!IsMouseOver && !_isDragging && (_popup == null || !_popup.IsVisible))
            {
                ScheduleEdgeDockIfNeeded();
            }
        };

        ToastBanner.BeginAnimation(OpacityProperty, fadeOut);
        ToastTransform.BeginAnimation(TranslateTransform.YProperty, slideOut);
        ToastScale.BeginAnimation(ScaleTransform.ScaleXProperty, shrinkX);
        ToastScale.BeginAnimation(ScaleTransform.ScaleYProperty, shrinkY);
    }

    private void CollapseToastImmediately(bool keepCapsuleFixed, bool adjustDragStart = false)
    {
        _toastHideTimer.Stop();
        ++_toastAnimGen;
        ToastBanner.BeginAnimation(OpacityProperty, null);
        ToastTransform.BeginAnimation(TranslateTransform.YProperty, null);
        ToastScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ToastScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        ToastBanner.Opacity = 0;
        ToastBanner.Visibility = Visibility.Collapsed;

        if (_topShiftForAboveToast != 0)
        {
            double shift = _topShiftForAboveToast;
            _topShiftForAboveToast = 0;
            if (keepCapsuleFixed)
            {
                Top += shift;
                if (adjustDragStart)
                {
                    _windowStartPos = new WpfPoint(_windowStartPos.X, _windowStartPos.Y + shift);
                }
            }
        }
    }

    public void RestartAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas"
            });
            ((App)WpfApplication.Current).ExitApp();
        }
        catch { }
    }

    public void HideBallAndPopup()
    {
        _clickTimer.Stop();
        _edgeDockTimer.Stop();
        CollapseToastImmediately(keepCapsuleFixed: true);
        if (_popup != null && _popup.IsVisible)
        {
            _popup.FadeHide();
        }
        Hide();
    }

    public void ClosePopupAndSelf()
    {
        _isClosing = true;
        _sampleTimer.Stop();
        _toastHideTimer.Stop();
        _edgeDockTimer.Stop();
        _clickTimer.Stop();
        _memRollTimer.Stop();
        StopEdgeDockPulse();
        ThemeManager.ThemeChanged -= OnGlobalThemeChanged;
        L.LanguageChanged -= OnLanguageChanged;

        if (_popup != null)
        {
            _popup.IsVisibleChanged -= Popup_IsVisibleChanged;
            _popup.Close();
            _popup = null;
        }

        _monitor.Dispose();
        Close();
    }

    // 右键菜单事件
    private async void MenuBoost_Click(object sender, RoutedEventArgs e) => await TriggerBoostAsync();
    private void MenuTogglePopup_Click(object sender, RoutedEventArgs e) => ToggleDetailPopup();
    private async void MenuCleanJunk_Click(object sender, RoutedEventArgs e) => await TriggerJunkCleanAsync();

    private void MenuModeCapsule_Click(object sender, RoutedEventArgs e) => SetDisplayMode(BallDisplayMode.Capsule);
    private void MenuModeOrb_Click(object sender, RoutedEventArgs e) => SetDisplayMode(BallDisplayMode.OrbOnly);
    private void MenuModePill_Click(object sender, RoutedEventArgs e) => SetDisplayMode(BallDisplayMode.MiniPill);

    private void MenuLangAuto_Click(object sender, RoutedEventArgs e) => SwitchLanguage(L.LangAuto);
    private void MenuLangEn_Click(object sender, RoutedEventArgs e) => SwitchLanguage(L.LangEn);
    private void MenuLangZh_Click(object sender, RoutedEventArgs e) => SwitchLanguage(L.LangZh);

    private void MenuTopMost_Click(object sender, RoutedEventArgs e)
    {
        _settings.AlwaysOnTop = MenuTopMost.IsChecked;
        Topmost = _settings.AlwaysOnTop;
        _settings.Save();
    }

    private void MenuEdgeDock_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoEdgeDock = MenuEdgeDock.IsChecked;
        if (!_settings.AutoEdgeDock) ExpandFromEdge();
        DetectDockedEdge();
        _settings.Save();
    }

    private void MenuLockPos_Click(object sender, RoutedEventArgs e)
    {
        _settings.LockPosition = MenuLockPos.IsChecked;
        _settings.Save();
    }

    private void MenuSoundFx_Click(object sender, RoutedEventArgs e)
    {
        _settings.SoundFxEnabled = MenuSoundFx.IsChecked;
        if (_settings.SoundFxEnabled)
            ThemeSoundService.PlayBoostSound(ThemeManager.Current.Id, enabled: true);
        _settings.Save();
    }

    private void MenuAutoBoost_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoBoostEnabled = MenuAutoBoost.IsChecked;
        _autoBoost.Enabled = _settings.AutoBoostEnabled;
        _autoBoost.ThresholdPercent = _settings.AutoBoostThreshold;
        ShowToast(_settings.AutoBoostEnabled
            ? L.Format("Toast.AutoBoostOn", _settings.AutoBoostThreshold)
            : L.Get("Toast.AutoBoostOff"), showCheck: true);
        _settings.Save();
    }

    private void MenuAutoStart_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.SetAutoStart(MenuAutoStart.IsChecked);
    }

    private void MenuRestartAdmin_Click(object sender, RoutedEventArgs e) => RestartAsAdmin();

    private void MenuHide_Click(object sender, RoutedEventArgs e) => HideBallAndPopup();

    private void MenuExit_Click(object sender, RoutedEventArgs e)
    {
        ((App)WpfApplication.Current).ExitApp();
    }
}
