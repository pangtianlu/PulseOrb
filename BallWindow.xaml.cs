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
using WpfColor = System.Windows.Media.Color;
using WpfColors = System.Windows.Media.Colors;
using WpfGrid = System.Windows.Controls.Grid;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;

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

    private void ApplyThemeVisuals(ThemeDescriptor theme)
    {
        // 冰川白浅色主题移除球内文字黑影，深色主题保留克制柔和阴影
        if (theme.IsLight)
        {
            OrbTextPanel.Effect = null;
            CapsuleShadow.Color = WpfColor.FromRgb(15, 23, 42);
            CapsuleShadow.BlurRadius = 14;
            CapsuleShadow.ShadowDepth = 3;
            CapsuleShadow.Opacity = 0.16;
            InnerGlowBorder.Opacity = 0.65;
        }
        else
        {
            OrbTextPanel.Effect = new DropShadowEffect
            {
                Color = WpfColors.Black,
                BlurRadius = 4,
                ShadowDepth = 0.8,
                Opacity = 0.55
            };
            CapsuleShadow.Color = WpfColors.Black;
            CapsuleShadow.BlurRadius = 14;
            CapsuleShadow.ShadowDepth = 3;
            CapsuleShadow.Opacity = theme.Id == "Hud" ? 0.30 : 0.28;
            InnerGlowBorder.Opacity = theme.Id == "Hud" ? 0.42 : 0.28;
        }

        RocketGlow.Color = theme.Id switch
        {
            "Frost" => WpfColor.FromRgb(14, 165, 233),
            "Hud" => WpfColor.FromRgb(34, 211, 238),
            "Aurora" => WpfColor.FromRgb(167, 139, 250),
            _ => WpfColor.FromRgb(52, 211, 153)
        };
        RocketGlow.Opacity = theme.IsLight ? 0.55 : 0.82;
    }

    private void SyncMenuChecks()
    {
        MenuTopMost.IsChecked = _settings.AlwaysOnTop;
        MenuEdgeDock.IsChecked = _settings.AutoEdgeDock;
        MenuLockPos.IsChecked = _settings.LockPosition;
        MenuAutoBoost.IsChecked = _settings.AutoBoostEnabled;
        MenuAutoStart.IsChecked = AppSettings.IsAutoStartEnabled();

        MenuModeCapsule.IsChecked = _settings.DisplayMode == BallDisplayMode.Capsule;
        MenuModeOrb.IsChecked = _settings.DisplayMode == BallDisplayMode.OrbOnly;
        MenuModePill.IsChecked = _settings.DisplayMode == BallDisplayMode.MiniPill;

        string activeTheme = ThemeManager.Current.Id;
        MenuThemeObsidian.IsChecked = string.Equals(activeTheme, "Obsidian", StringComparison.OrdinalIgnoreCase);
        MenuThemeFrost.IsChecked = string.Equals(activeTheme, "Frost", StringComparison.OrdinalIgnoreCase);
        MenuThemeHud.IsChecked = string.Equals(activeTheme, "Hud", StringComparison.OrdinalIgnoreCase);
        MenuThemeAurora.IsChecked = string.Equals(activeTheme, "Aurora", StringComparison.OrdinalIgnoreCase);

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
        MenuThemeObsidian.Header = L.Get("Menu.Theme.Obsidian");
        MenuThemeFrost.Header = L.Get("Menu.Theme.Frost");
        MenuThemeHud.Header = L.Get("Menu.Theme.Hud");
        MenuThemeAurora.Header = L.Get("Menu.Theme.Aurora");

        MenuLangRoot.Header = L.Get("Menu.Language");
        MenuLangAuto.Header = L.Get("Menu.Lang.Auto");
        MenuLangEn.Header = L.Get("Menu.Lang.En");
        MenuLangZh.Header = L.Get("Menu.Lang.Zh");

        MenuTopMost.Header = L.Get("Menu.TopMost");
        MenuEdgeDock.Header = L.Get("Menu.EdgeDock");
        MenuLockPos.Header = L.Get("Menu.LockPos");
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

        if (_dockedEdge == DockEdge.Right)
        {
            _unhiddenPos = Left;
            AnimateWindowCoord(LeftProperty, wa.Right - 36);
        }
        else if (_dockedEdge == DockEdge.Left)
        {
            _unhiddenPos = Left;
            AnimateWindowCoord(LeftProperty, wa.Left - ActualWidth + 36);
        }
        else if (_dockedEdge == DockEdge.Top)
        {
            _unhiddenPos = Top;
            AnimateWindowCoord(TopProperty, wa.Top - ActualHeight + 30);
        }
    }

    private void ExpandFromEdge(bool immediate = false)
    {
        if (!_isHiddenAtEdge) return;
        _isHiddenAtEdge = false;
        if (_dockedEdge == DockEdge.Left || _dockedEdge == DockEdge.Right)
            AnimateWindowCoord(LeftProperty, _unhiddenPos, immediate);
        else if (_dockedEdge == DockEdge.Top)
            AnimateWindowCoord(TopProperty, _unhiddenPos, immediate);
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

    private void AnimateWindowCoord(DependencyProperty prop, double target, bool immediate = false)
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
        var anim = new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(210))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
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
            string msg = result.FreedBytes >= 10 * 1024 * 1024
                ? L.Format("Toast.Freed", FormatBytesClean(result.FreedBytes))
                : (result.BeforePercent > afterPct
                    ? L.Format("Toast.PercentDrop", result.BeforePercent, afterPct)
                    : L.Format("Toast.Optimized", afterPct));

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

        OrbTextPanel.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0.10, TimeSpan.FromMilliseconds(120)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        OrbTextScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(120)));
        OrbTextScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(120)));

        var opacityAnim = new DoubleAnimationUsingKeyFrames();
        opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280))));
        opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540)),
            new CubicEase { EasingMode = EasingMode.EaseIn }));

        var scaleAnimX = new DoubleAnimationUsingKeyFrames();
        scaleAnimX.KeyFrames.Add(new LinearDoubleKeyFrame(0.55, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160)),
            new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }));
        scaleAnimX.KeyFrames.Add(new EasingDoubleKeyFrame(0.76, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540)),
            new CubicEase { EasingMode = EasingMode.EaseIn }));
        var scaleAnimY = scaleAnimX.Clone();

        var flyAnim = new DoubleAnimationUsingKeyFrames();
        flyAnim.KeyFrames.Add(new LinearDoubleKeyFrame(13.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(2.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170)),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        flyAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-26.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540)),
            new PowerEase { EasingMode = EasingMode.EaseIn, Power = 2.8 }));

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
            RocketTransform.BeginAnimation(TranslateTransform.YProperty, null);
            RocketTransform.Y = 12;
        };

        RocketSvg.BeginAnimation(OpacityProperty, opacityAnim);
        RocketScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimX);
        RocketScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimY);
        RocketTransform.BeginAnimation(TranslateTransform.YProperty, flyAnim);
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

    private void MenuThemeObsidian_Click(object sender, RoutedEventArgs e) => SwitchTheme("Obsidian");
    private void MenuThemeFrost_Click(object sender, RoutedEventArgs e) => SwitchTheme("Frost");
    private void MenuThemeHud_Click(object sender, RoutedEventArgs e) => SwitchTheme("Hud");
    private void MenuThemeAurora_Click(object sender, RoutedEventArgs e) => SwitchTheme("Aurora");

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
