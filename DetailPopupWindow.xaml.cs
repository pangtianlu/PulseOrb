using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SpeedBall.Services;
using SpeedBall.Themes;
using WpfApplication = System.Windows.Application;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfColors = System.Windows.Media.Colors;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;

namespace SpeedBall;

public sealed class ProcessRowVm : INotifyPropertyChanged
{
    private static readonly Dictionary<string, WpfBrush> AvatarBrushCache = new(StringComparer.OrdinalIgnoreCase);

    private ProcessItemModel _raw = new();
    private ImageSource? _icon;
    private bool _hasIcon;
    private string _monogram = "•";
    private WpfBrush _avatarBrush = WpfBrushes.SlateGray;
    private string _displayName = "";
    private string _countBadgeText = "";
    private Visibility _countBadgeVisibility = Visibility.Collapsed;
    private string _subLineText = "";
    private string _primaryMetric = "";
    private string _secondaryMetric = "";
    private Visibility _secondaryMetricVisibility = Visibility.Collapsed;
    private double _barRatio;
    private bool _isNetMode;
    private bool _isPrimaryActive = true;
    private bool _isSecondaryActive;
    private Visibility _locateVisibility = Visibility.Collapsed;
    private Visibility _killIconVisibility = Visibility.Visible;
    private Visibility _shieldVisibility = Visibility.Collapsed;
    private string _locateTip = "";
    private string _killTip = "";
    private string _confirmKillText = "";
    private string _protectedTip = "";
    private bool _isArmed;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ProcessItemModel Raw => _raw;
    public string ProcessName => _raw.Name ?? "";
    public bool CanKill => _raw.CanKill;

    public ImageSource? Icon { get => _icon; private set => SetField(ref _icon, value); }
    public bool HasIcon { get => _hasIcon; private set => SetField(ref _hasIcon, value); }
    public string Monogram { get => _monogram; private set => SetField(ref _monogram, value); }
    public WpfBrush AvatarBrush { get => _avatarBrush; private set => SetField(ref _avatarBrush, value); }
    public string DisplayName { get => _displayName; private set => SetField(ref _displayName, value); }
    public string CountBadgeText { get => _countBadgeText; private set => SetField(ref _countBadgeText, value); }
    public Visibility CountBadgeVisibility { get => _countBadgeVisibility; private set => SetField(ref _countBadgeVisibility, value); }
    public string SubLineText { get => _subLineText; private set => SetField(ref _subLineText, value); }
    public string PrimaryMetric { get => _primaryMetric; private set => SetField(ref _primaryMetric, value); }
    public string SecondaryMetric { get => _secondaryMetric; private set => SetField(ref _secondaryMetric, value); }
    public Visibility SecondaryMetricVisibility { get => _secondaryMetricVisibility; private set => SetField(ref _secondaryMetricVisibility, value); }
    public double BarRatio { get => _barRatio; private set => SetField(ref _barRatio, value); }
    public bool IsNetMode { get => _isNetMode; private set => SetField(ref _isNetMode, value); }
    public bool IsPrimaryActive { get => _isPrimaryActive; private set => SetField(ref _isPrimaryActive, value); }
    public bool IsSecondaryActive { get => _isSecondaryActive; private set => SetField(ref _isSecondaryActive, value); }
    public Visibility LocateVisibility { get => _locateVisibility; private set => SetField(ref _locateVisibility, value); }
    public Visibility KillIconVisibility { get => _killIconVisibility; private set => SetField(ref _killIconVisibility, value); }
    public Visibility ShieldVisibility { get => _shieldVisibility; private set => SetField(ref _shieldVisibility, value); }
    public string LocateTip { get => _locateTip; private set => SetField(ref _locateTip, value); }
    public string KillTip { get => _killTip; private set => SetField(ref _killTip, value); }
    public string ConfirmKillText { get => _confirmKillText; private set => SetField(ref _confirmKillText, value); }
    public string ProtectedTip { get => _protectedTip; private set => SetField(ref _protectedTip, value); }

    public bool IsArmed
    {
        get => _isArmed;
        set => SetField(ref _isArmed, value);
    }

    public void ApplyFrom(ProcessItemModel item, bool isNetTab, bool isArmed)
    {
        if (item == null) return;

        _raw = item;
        Icon = item.Icon;
        HasIcon = item.HasIcon;
        Monogram = string.IsNullOrWhiteSpace(item.Monogram) ? "•" : item.Monogram;
        AvatarBrush = GetFrozenAvatarBrush(item.AvatarBgHex);
        DisplayName = !string.IsNullOrWhiteSpace(item.DisplayName)
            ? item.DisplayName
            : (!string.IsNullOrWhiteSpace(item.Name) ? item.Name : L.Get("Net.Unknown"));
        CountBadgeText = item.InstanceCount > 1 ? $"×{item.InstanceCount}" : "";
        CountBadgeVisibility = item.InstanceCount > 1 ? Visibility.Visible : Visibility.Collapsed;
        BarRatio = double.IsFinite(item.MemoryRatio) ? Math.Clamp(item.MemoryRatio, 0.0, 1.0) : 0.0;
        IsNetMode = isNetTab;

        LocateVisibility = item.HasFilePath ? Visibility.Visible : Visibility.Collapsed;
        KillIconVisibility = item.CanKill ? Visibility.Visible : Visibility.Collapsed;
        ShieldVisibility = item.CanKill ? Visibility.Collapsed : Visibility.Visible;
        LocateTip = L.Get("Proc.LocateTip");
        KillTip = L.Get("Proc.KillTip");
        ConfirmKillText = L.Get("Proc.ConfirmKill");
        ProtectedTip = L.Get("Proc.ProtectedTip");
        IsArmed = item.CanKill && isArmed;

        string connText = item.ConnectionCount > 0
            ? L.Format("Proc.ConnCount", item.ConnectionCount)
            : L.Get("Proc.Local");

        if (isNetTab)
        {
            if (item.HasLiveNetSpeed)
            {
                PrimaryMetric = item.NetDownText;
                SecondaryMetric = item.NetUpText;
                SecondaryMetricVisibility = Visibility.Visible;
                IsPrimaryActive = item.DownBytesPerSec >= 1.0;
                IsSecondaryActive = item.UpBytesPerSec >= 1.0;
                SubLineText = $"{connText}  ·  {item.MemoryText}";
            }
            else
            {
                PrimaryMetric = connText;
                SecondaryMetric = "";
                SecondaryMetricVisibility = Visibility.Collapsed;
                IsPrimaryActive = item.ConnectionCount > 0;
                IsSecondaryActive = false;
                SubLineText = $"{item.MemoryText}  ·  CPU {item.CpuText}";
            }
        }
        else
        {
            PrimaryMetric = item.MemoryText;
            SecondaryMetric = "";
            SecondaryMetricVisibility = Visibility.Collapsed;
            IsPrimaryActive = true;
            IsSecondaryActive = false;
            SubLineText = item.HasLiveNetSpeed && item.TotalNetBytesPerSec >= 1024
                ? $"CPU {item.CpuText}  ·  ↓{SystemMonitorService.FormatSpeedCompact(item.DownBytesPerSec)} ↑{SystemMonitorService.FormatSpeedCompact(item.UpBytesPerSec)}"
                : $"CPU {item.CpuText}  ·  {connText}";
        }
    }

    private static WpfBrush GetFrozenAvatarBrush(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return WpfBrushes.SlateGray;

        if (AvatarBrushCache.TryGetValue(hex, out var cached))
            return cached;

        try
        {
            var color = (WpfColor)WpfColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            AvatarBrushCache[hex] = brush;
            return brush;
        }
        catch
        {
            return WpfBrushes.SlateGray;
        }
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
    }
}

public sealed class ThemeOptionVm : INotifyPropertyChanged
{
    private string _id = "";
    private string _displayName = "";
    private WpfBrush _swatchBrush = WpfBrushes.MediumSeaGreen;
    private WpfBrush _swatchStrokeBrush = WpfBrushes.Transparent;
    private bool _isSelected;
    private bool _isLight;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id
    {
        get => _id;
        set => SetField(ref _id, value);
    }

    public string DisplayName
    {
        get => _displayName;
        set => SetField(ref _displayName, value);
    }

    public WpfBrush SwatchBrush
    {
        get => _swatchBrush;
        set => SetField(ref _swatchBrush, value);
    }

    public WpfBrush SwatchStrokeBrush
    {
        get => _swatchStrokeBrush;
        set => SetField(ref _swatchStrokeBrush, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public bool IsLight
    {
        get => _isLight;
        set => SetField(ref _isLight, value);
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
    }
}

public partial class DetailPopupWindow : Window
{
    private const double ShadowMargin = 10.0;
    private const double CapsuleGap = 8.0;
    private const double DefaultWindowWidth = 388.0;
    private const double DefaultWindowHeight = 468.0;

    private static readonly SolidColorBrush MemWarnBrush = CreateFrozenBrush(245, 158, 11);
    private static readonly SolidColorBrush MemDangerBrush = CreateFrozenBrush(239, 68, 68);
    private static readonly SolidColorBrush BoostDoneBrush = CreateFrozenBrush(16, 185, 129);
    private static readonly SolidColorBrush LightSwatchStrokeBrush = CreateFrozenBrush(118, 100, 116, 139);
    private static readonly SolidColorBrush DarkSwatchStrokeBrush = CreateFrozenBrush(76, 255, 255, 255);
    private static readonly LinearGradientBrush DarkGalleryScrimBrush = CreateGalleryScrimBrush(
        WpfColor.FromArgb(6, 0, 0, 0),
        WpfColor.FromArgb(128, 5, 8, 15),
        WpfColor.FromArgb(152, 5, 8, 15));
    private static readonly LinearGradientBrush LightGalleryScrimBrush = CreateGalleryScrimBrush(
        WpfColor.FromArgb(4, 0, 0, 0),
        WpfColor.FromArgb(68, 15, 23, 42),
        WpfColor.FromArgb(90, 15, 23, 42));

    private readonly AppSettings _settings;
    private readonly SystemMonitorService _monitor;
    private readonly Func<Task<BoostResult?>> _onBoost;
    private readonly Func<Task<JunkCleanResult>> _onCleanJunk;
    private readonly Action _onRestartAdmin;
    private readonly Action<string> _onSwitchTheme;

    private readonly ObservableCollection<ProcessRowVm> _rows = new();
    private readonly ObservableCollection<ThemeOptionVm> _themeOptions = new();
    private readonly DispatcherTimer _procTimer;
    private readonly DispatcherTimer _armedResetTimer;

    private bool _showNetTab;
    private bool _hasLoadedOnce;
    private bool _isClosed;
    private bool _isThemeGalleryOpen;
    private int _themeGalleryAnimVersion;
    private string _activeThemeId = "Obsidian";
    private List<ProcessItemModel> _topMem = new();
    private List<ProcessItemModel> _topNet = new();

    // 防误触就地确认状态（3.5 秒未点或移开行自动缩回）
    private string? _armedKillProcessName;
    private DateTime _armedAtUtc = DateTime.MinValue;

    // 丝滑显示/隐藏与四向展开方向状态控制（含 Deactivated 点击悬浮球防重开保护）
    private bool _openUpward;
    private bool _isHiding;
    private int _hideVersion;
    private DateTime _lastAutoHideUtc = DateTime.MinValue;
    private int _lastMemPct;
    private SystemSnapshot? _lastSnapshot;

    public bool IsPinned { get; private set; }

    public DetailPopupWindow(
        AppSettings settings,
        SystemMonitorService monitor,
        Func<Task<BoostResult?>> onBoost,
        Func<Task<JunkCleanResult>> onCleanJunk,
        Action onRestartAdmin,
        Action<string> onSwitchTheme)
    {
        InitializeComponent();
        _settings = settings;
        _monitor = monitor;
        _onBoost = onBoost;
        _onCleanJunk = onCleanJunk;
        _onRestartAdmin = onRestartAdmin;
        _onSwitchTheme = onSwitchTheme;

        ProcItemsControl.ItemsSource = _rows;
        ThemeGalleryItemsControl.ItemsSource = _themeOptions;
        BuildThemeOptions();

        Loaded += DetailPopupWindow_Loaded;
        Closed += DetailPopupWindow_Closed;
        Deactivated += DetailPopupWindow_Deactivated;
        PreviewKeyDown += DetailPopupWindow_PreviewKeyDown;

        _procTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _procTimer.Tick += (_, _) =>
        {
            if (!_isClosed && IsVisible && !_isHiding)
                RefreshProcessesAsync();
        };

        _armedResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _armedResetTimer.Tick += (_, _) => DisarmKill();

        IsVisibleChanged += (_, _) =>
        {
            if (_isClosed) return;
            if (IsVisible)
            {
                _procTimer.Start();
            }
            else
            {
                _procTimer.Stop();
                DisarmKill();
                CloseThemeGallery(immediate: true);
            }
        };

        try { OnThemeApplied(_settings.ThemeName); } catch { }
        try { ApplyCachedListsIfAvailable(); } catch { }
        try { ApplyLocalization(); } catch { }
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(WpfColor.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(WpfColor.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush CreateGalleryScrimBrush(WpfColor headerClear, WpfColor bodyTop, WpfColor bodyBottom)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new WpfPoint(0, 0),
            EndPoint = new WpfPoint(0, 1)
        };
        brush.GradientStops.Add(new GradientStop(headerClear, 0.0));
        brush.GradientStops.Add(new GradientStop(headerClear, 0.112));
        brush.GradientStops.Add(new GradientStop(bodyTop, 0.125));
        brush.GradientStops.Add(new GradientStop(bodyBottom, 1.0));
        brush.Freeze();
        return brush;
    }

    private static WpfColor ParseColorOrFallback(string? hex, WpfColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            if (WpfColorConverter.ConvertFromString(hex) is WpfColor c)
                return c;
        }
        catch { }
        return fallback;
    }

    private static WpfColor BlendColor(WpfColor a, WpfColor b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        byte r = (byte)Math.Round(a.R + (b.R - a.R) * t);
        byte g = (byte)Math.Round(a.G + (b.G - a.G) * t);
        byte bl = (byte)Math.Round(a.B + (b.B - a.B) * t);
        return WpfColor.FromRgb(r, g, bl);
    }

    private static WpfBrush CreateDualToneSwatchBrush(string? primaryHex, string? secondaryHex)
    {
        var c1 = ParseColorOrFallback(primaryHex, WpfColor.FromRgb(16, 185, 129));
        var c2 = string.IsNullOrWhiteSpace(secondaryHex)
            ? c1
            : ParseColorOrFallback(secondaryHex, c1);

        var brush = new LinearGradientBrush(c1, c2, new WpfPoint(0, 0), new WpfPoint(1, 1));
        brush.Freeze();
        return brush;
    }

    private static string GetLocalizedThemeName(ThemeDescriptor preset)
    {
        string key = $"Menu.Theme.{preset.Id}";
        string localized = L.Get(key);
        if (!string.IsNullOrWhiteSpace(localized) && !string.Equals(localized, key, StringComparison.Ordinal))
            return localized;
        return !string.IsNullOrWhiteSpace(preset.DisplayName) ? preset.DisplayName : preset.Id;
    }

    private void BuildThemeOptions()
    {
        _themeOptions.Clear();
        foreach (var preset in ThemeManager.Presets)
        {
            _themeOptions.Add(new ThemeOptionVm
            {
                Id = preset.Id,
                DisplayName = GetLocalizedThemeName(preset),
                SwatchBrush = CreateDualToneSwatchBrush(preset.SwatchHex, preset.SwatchSecondaryHex),
                SwatchStrokeBrush = preset.IsLight ? LightSwatchStrokeBrush : DarkSwatchStrokeBrush,
                IsLight = preset.IsLight,
                IsSelected = string.Equals(preset.Id, _activeThemeId, StringComparison.OrdinalIgnoreCase)
            });
        }
        TxtThemeGalleryCount.Text = _themeOptions.Count.ToString(CultureInfo.InvariantCulture);
    }

    private void RefreshThemeOptionsLocalization()
    {
        BtnThemeGallery.ToolTip = L.Get("Popup.ThemesTip");
        TxtThemeGalleryTitle.Text = L.Get("Popup.ThemesTitle");

        var presets = ThemeManager.Presets;
        if (_themeOptions.Count != presets.Count)
        {
            BuildThemeOptions();
            return;
        }

        for (int i = 0; i < presets.Count; i++)
        {
            var preset = presets[i];
            var vm = _themeOptions[i];
            if (!string.Equals(vm.Id, preset.Id, StringComparison.OrdinalIgnoreCase))
            {
                BuildThemeOptions();
                return;
            }
            vm.DisplayName = GetLocalizedThemeName(preset);
        }
    }

    private void DetailPopupWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_TOOLWINDOW);
            }
        }
        catch { }

        ThemeManager.ThemeChanged -= HandleGlobalThemeChanged;
        ThemeManager.ThemeChanged += HandleGlobalThemeChanged;
        L.LanguageChanged -= HandleLanguageChanged;
        L.LanguageChanged += HandleLanguageChanged;
        try { ApplyLocalization(); } catch { }
    }

    private void DetailPopupWindow_Closed(object? sender, EventArgs e)
    {
        _isClosed = true;
        ThemeManager.ThemeChanged -= HandleGlobalThemeChanged;
        L.LanguageChanged -= HandleLanguageChanged;
        _procTimer.Stop();
        _armedResetTimer.Stop();
    }

    private void HandleLanguageChanged()
    {
        if (_isClosed) return;
        try
        {
            if (Dispatcher.CheckAccess())
            {
                if (!_isClosed)
                    ApplyLocalization();
            }
            else
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (!_isClosed)
                        ApplyLocalization();
                });
            }
        }
        catch { }
    }

    public void ApplyLocalization()
    {
        if (_isClosed) return;
        try
        {
            Title = L.Get("Menu.Details");

            RefreshThemeOptionsLocalization();
            UpdatePinVisual();
            if (BtnBoostNow.IsEnabled)
                TxtBoostBtnLabel.Text = L.Get("Popup.BoostBtn");

            TxtLabelDown.Text = L.Get("Popup.Download");
            TxtLabelUp.Text = L.Get("Popup.Upload");

            TabMemText.Text = L.Get("Tab.Memory");
            TabNetText.Text = L.Get("Tab.Network");

            TxtBannerNeedAdmin.Text = L.Get("Banner.NeedAdmin");
            BtnElevateForNet.Content = L.Get("Banner.Enable");

            TxtSkeletonLoading.Text = L.Get("Proc.Loading");
            TxtEmptyHint.Text = _showNetTab ? L.Get("Proc.EmptyNet") : L.Get("Proc.EmptyMem");

            if (BtnCleanJunk.IsEnabled)
                TxtCleanJunkLabel.Text = L.Get("Footer.ClearCache");
            TxtTaskMgr.Text = L.Get("Footer.TaskMgr");
            BtnRefresh.ToolTip = L.Get("Footer.RefreshTip");

            if (_lastSnapshot != null)
            {
                UpdateHeader(_lastSnapshot);
            }
            else
            {
                TxtMemPct.Text = L.Format("Popup.MemoryTitle", _lastMemPct);
                TxtSubStats.Text = L.Format("Popup.SubStats", "0.0", "0.0", "0.0");
                TxtProcCount.Text = L.Format("Popup.ProcCount", 0);
            }

            BindCurrentList();
        }
        catch { }
    }

    private void HandleGlobalThemeChanged(ThemeDescriptor desc)
    {
        if (_isClosed) return;
        try
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (!_isClosed)
                    OnThemeApplied(desc.Id);
            });
        }
        catch { }
    }

    private void DetailPopupWindow_Deactivated(object? sender, EventArgs e)
    {
        if (!_isClosed && !IsPinned && IsVisible && !_isHiding)
        {
            _lastAutoHideUtc = DateTime.UtcNow;
            FadeHide();
        }
    }

    private void DetailPopupWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;

        if (_isThemeGalleryOpen || ThemeGalleryOverlay.Visibility == Visibility.Visible)
        {
            CloseThemeGallery();
            e.Handled = true;
            return;
        }

        if (_armedKillProcessName != null)
        {
            DisarmKill();
            e.Handled = true;
            return;
        }

        if (!IsPinned && IsVisible)
        {
            FadeHide();
            e.Handled = true;
        }
    }

    /// <summary>
    /// 四向智能自适应定位：支持多显示器 + 125%/150%/175%/200% DPI 精确换算，
    /// 根据胶囊所在象限与可用空间自动选择向上/向下及左对齐/右对齐，严格保证完整留在工作区内。
    /// </summary>
    public void PositionNearBall(double capsuleLeft, double capsuleTop, double capsuleWidth, double capsuleHeight)
    {
        try
        {
            double winW = double.IsFinite(Width) && Width > 0 ? Width : DefaultWindowWidth;
            double winH = double.IsFinite(Height) && Height > 0 ? Height : DefaultWindowHeight;
            double panelW = Math.Max(1.0, winW - ShadowMargin * 2.0);
            double panelH = Math.Max(1.0, winH - ShadowMargin * 2.0);

            if (!double.IsFinite(capsuleWidth) || capsuleWidth < 0) capsuleWidth = 0;
            if (!double.IsFinite(capsuleHeight) || capsuleHeight < 0) capsuleHeight = 0;
            if (!double.IsFinite(capsuleLeft) || !double.IsFinite(capsuleTop))
            {
                var fallback = SystemParameters.WorkArea;
                capsuleLeft = fallback.Right - 140;
                capsuleTop = fallback.Bottom - 80;
            }

            double capsuleCenterX = capsuleLeft + capsuleWidth * 0.5;
            double capsuleCenterY = capsuleTop + capsuleHeight * 0.5;
            var wa = GetWorkAreaNear(capsuleCenterX, capsuleCenterY);

            double spaceAbove = capsuleTop - wa.Top;
            double spaceBelow = wa.Bottom - (capsuleTop + capsuleHeight);

            // 垂直方向决策（可视面板边缘内缩 ShadowMargin=10px，与胶囊保持 CapsuleGap=8px 呼吸间距）
            double y;
            if (spaceBelow >= panelH + 14.0 && spaceBelow >= spaceAbove * 0.75)
            {
                // 球在屏幕上半区且下方完全放得下 → 向下弹出
                _openUpward = false;
                y = capsuleTop + capsuleHeight + CapsuleGap - ShadowMargin;
            }
            else if (spaceAbove >= panelH + 14.0 || spaceAbove >= spaceBelow)
            {
                // 球在屏幕下半区或下方放不下 → 严格向上弹出
                _openUpward = true;
                y = capsuleTop - CapsuleGap - panelH - ShadowMargin;
            }
            else
            {
                // 极矮屏幕且下方相对更宽裕 → 向下弹出并钳位
                _openUpward = false;
                y = capsuleTop + capsuleHeight + CapsuleGap - ShadowMargin;
            }

            // 严格垂直边界钳位，确保可视面板（含底部工具栏）100% 永远完整留在工作区内，绝不侵入任务栏
            double minY = wa.Top - 4.0;
            double maxY = wa.Bottom - winH + 4.0;
            y = minY <= maxY ? Math.Clamp(y, minY, maxY) : minY;

            // 水平方向决策：偏向屏幕右半边则右对齐胶囊右边缘，偏向左半边则左对齐胶囊左边缘
            double waCenterX = wa.Left + wa.Width * 0.5;
            double x = capsuleCenterX >= waCenterX
                ? (capsuleLeft + capsuleWidth) - panelW - ShadowMargin
                : capsuleLeft - ShadowMargin;

            // 严格水平边界钳位
            double minX = wa.Left - 2.0;
            double maxX = wa.Right - winW + 2.0;
            x = minX <= maxX ? Math.Clamp(x, minX, maxX) : minX;

            Left = x;
            Top = y;
            PanelRoot.RenderTransformOrigin = _openUpward
                ? new WpfPoint(0.5, 1.0)
                : new WpfPoint(0.5, 0.0);
        }
        catch
        {
            try
            {
                var wa = SystemParameters.WorkArea;
                double winW = double.IsFinite(Width) && Width > 0 ? Width : DefaultWindowWidth;
                double winH = double.IsFinite(Height) && Height > 0 ? Height : DefaultWindowHeight;
                _openUpward = true;
                Left = Math.Max(wa.Left - 2.0, wa.Right - winW + 2.0);
                Top = Math.Max(wa.Top - 4.0, wa.Bottom - winH + 4.0);
            }
            catch { }
        }
    }

    private (double ScaleX, double ScaleY) GetCurrentDpiScale()
    {
        try
        {
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
            {
                var m = source.CompositionTarget.TransformToDevice;
                if (double.IsFinite(m.M11) && m.M11 > 0.1 && double.IsFinite(m.M22) && m.M22 > 0.1)
                    return (m.M11, m.M22);
            }

            // 首次尚未 Show() 加载 HWND 时，优先用 VisualTreeHelper.GetDpi(this)
            var dpi = VisualTreeHelper.GetDpi(this);
            bool validVisualDpi = double.IsFinite(dpi.DpiScaleX) && dpi.DpiScaleX > 0.1
                                  && double.IsFinite(dpi.DpiScaleY) && dpi.DpiScaleY > 0.1;
            if (validVisualDpi && (Math.Abs(dpi.DpiScaleX - 1.0) > 0.001 || Math.Abs(dpi.DpiScaleY - 1.0) > 0.001))
                return (dpi.DpiScaleX, dpi.DpiScaleY);

            // 若未加载窗口返回默认 1.0 或无效，再用主屏 Graphics DPI 复核兜底（防首次高 DPI 125%-200% 误判为 1.0）
            var gDpi = GetPrimaryGraphicsDpiScale();
            if (gDpi.HasValue)
                return gDpi.Value;

            if (validVisualDpi)
                return (dpi.DpiScaleX, dpi.DpiScaleY);
        }
        catch
        {
            var gDpi = GetPrimaryGraphicsDpiScale();
            if (gDpi.HasValue)
                return gDpi.Value;
        }

        return (1.0, 1.0);
    }

    private static (double ScaleX, double ScaleY)? GetPrimaryGraphicsDpiScale()
    {
        try
        {
            using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
            double sx = g.DpiX / 96.0;
            double sy = g.DpiY / 96.0;
            if (double.IsFinite(sx) && sx > 0.1 && double.IsFinite(sy) && sy > 0.1)
                return (sx, sy);
        }
        catch { }
        return null;
    }

    private Rect GetWorkAreaNear(double dipX, double dipY)
    {
        try
        {
            var (scaleX, scaleY) = GetCurrentDpiScale();
            int px = (int)Math.Round(dipX * scaleX);
            int py = (int)Math.Round(dipY * scaleY);
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(px, py));
            var area = screen.WorkingArea;
            if (area.Width > 0 && area.Height > 0)
            {
                // 若主屏 WorkingArea 尺寸与 SystemParameters.WorkArea 接近，说明 Forms 已是逻辑坐标而非物理像素，避免二次除以 scaleX
                var primaryDip = SystemParameters.WorkArea;
                if (screen.Primary && primaryDip.Width > 0 && Math.Abs(area.Width - primaryDip.Width) < 20)
                {
                    return primaryDip;
                }

                return new Rect(
                    area.Left / scaleX,
                    area.Top / scaleY,
                    area.Width / scaleX,
                    area.Height / scaleY);
            }
        }
        catch { }

        return SystemParameters.WorkArea;
    }

    public void ToggleShow(double capsuleLeft, double capsuleTop, double capsuleWidth, double capsuleHeight)
    {
        if (_isClosed) return;
        try
        {
            if (IsVisible && !_isHiding)
            {
                FadeHide();
                return;
            }

            // 若刚刚因点击悬浮球触发 Deactivated 自动收起，则本次点击视为关闭而非重开
            if ((DateTime.UtcNow - _lastAutoHideUtc).TotalMilliseconds < 240)
            {
                _lastAutoHideUtc = DateTime.MinValue;
                return;
            }

            PositionNearBall(capsuleLeft, capsuleTop, capsuleWidth, capsuleHeight);
            FadeShow();
            RefreshProcessesAsync();
        }
        catch { }
    }

    public void FadeShow()
    {
        if (_isClosed) return;
        try
        {
            _isHiding = false;
            _hideVersion++;

            // 0ms 直接绑定缓存数据；首次尚无缓存时呈现极简骨架文案，绝不在 UI 线程枚举进程
            bool hasCache = ApplyCachedListsIfAvailable();
            LoadingOverlay.Visibility = (!hasCache && !_hasLoadedOnce) ? Visibility.Visible : Visibility.Collapsed;
            if (!hasCache)
                RefreshProcessesAsync();

            PanelRoot.BeginAnimation(OpacityProperty, null);
            PanelSlide.BeginAnimation(TranslateTransform.YProperty, null);
            PanelScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            PanelScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);

            // 方向匹配的入场原点与位移动效：向上弹出从底部生长 (+10 → 0)，向下弹出从顶部展开 (-10 → 0)
            PanelRoot.RenderTransformOrigin = _openUpward
                ? new WpfPoint(0.5, 1.0)
                : new WpfPoint(0.5, 0.0);
            double startY = _openUpward ? 10.0 : -10.0;

            Opacity = 1;
            PanelRoot.Opacity = 0;
            PanelSlide.Y = startY;
            PanelScale.ScaleX = 0.97;
            PanelScale.ScaleY = 0.97;

            Show();
            Activate();

            var dur = TimeSpan.FromMilliseconds(170);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            PanelRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            PanelSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(startY, 0, dur) { EasingFunction = ease });
            PanelScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, 1.0, dur) { EasingFunction = ease });
            PanelScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, 1.0, dur) { EasingFunction = ease });
        }
        catch { }
    }

    public void FadeHide()
    {
        if (_isClosed || !IsVisible || _isHiding) return;

        try
        {
            _isHiding = true;
            int ver = ++_hideVersion;
            DisarmKill();

            PanelRoot.RenderTransformOrigin = _openUpward
                ? new WpfPoint(0.5, 1.0)
                : new WpfPoint(0.5, 0.0);
            double exitY = _openUpward ? 8.0 : -8.0;

            var dur = TimeSpan.FromMilliseconds(135);
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };

            var fade = new DoubleAnimation(0, dur) { EasingFunction = ease };
            fade.Completed += (_, _) =>
            {
                if (ver != _hideVersion || _isClosed) return;
                _isHiding = false;
                try { Hide(); } catch { }
            };

            PanelRoot.BeginAnimation(OpacityProperty, fade);
            PanelSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(exitY, dur) { EasingFunction = ease });
            PanelScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, dur) { EasingFunction = ease });
            PanelScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, dur) { EasingFunction = ease });
        }
        catch
        {
            _isHiding = false;
            try { Hide(); } catch { }
        }
    }

    public void UpdateHeader(SystemSnapshot snap)
    {
        if (_isClosed || snap == null) return;
        try
        {
            _lastSnapshot = snap;
            _lastMemPct = Math.Clamp(snap.MemoryPercent, 0, 100);
            double usedGb = snap.UsedMemBytes / (1024.0 * 1024 * 1024);
            double totalGb = snap.TotalMemBytes / (1024.0 * 1024 * 1024);
            double cpuPct = double.IsFinite(snap.CpuPercent) ? Math.Clamp(snap.CpuPercent, 0.0, 100.0) : 0.0;

            TxtMemPct.Text = L.Format("Popup.MemoryTitle", _lastMemPct);
            TxtSubStats.Text = L.Format(
                "Popup.SubStats",
                usedGb.ToString("F1", CultureInfo.InvariantCulture),
                totalGb.ToString("F1", CultureInfo.InvariantCulture),
                cpuPct.ToString("F1", CultureInfo.InvariantCulture));
            UpdateMemStatusDot(_lastMemPct);

            TxtPanelDown.Text = SystemMonitorService.FormatSpeed(snap.DownBytesPerSec);
            TxtPanelUp.Text = SystemMonitorService.FormatSpeed(snap.UpBytesPerSec);
            TxtAdapter.Text = string.IsNullOrWhiteSpace(snap.ActiveAdapterName) ? L.Get("Tab.Network") : snap.ActiveAdapterName;
            TxtProcCount.Text = L.Format("Popup.ProcCount", Math.Max(0, snap.ProcessCount));
            NetSparkline.UpdateData(
                snap.DownHistory ?? Array.Empty<double>(),
                snap.UpHistory ?? Array.Empty<double>());
        }
        catch { }
    }

    private void UpdateMemStatusDot(int pct)
    {
        if (pct >= 85)
        {
            MemStatusDot.ClearValue(System.Windows.Shapes.Shape.FillProperty);
            MemStatusDot.Fill = MemDangerBrush;
        }
        else if (pct >= 70)
        {
            MemStatusDot.ClearValue(System.Windows.Shapes.Shape.FillProperty);
            MemStatusDot.Fill = MemWarnBrush;
        }
        else
        {
            MemStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "BrandAccent");
        }
    }

    public void RefreshProcessesAsync()
    {
        if (_isClosed) return;
        _ = RefreshProcessesCoreAsync(forceRebind: false);
    }

    private async Task RefreshProcessesCoreAsync(bool forceRebind)
    {
        if (_isClosed) return;
        try
        {
            var whitelistSource = _settings.WhitelistProcesses ?? new List<string>();
            var wl = new HashSet<string>(whitelistSource, StringComparer.OrdinalIgnoreCase);
            var (memList, netList) = await _monitor.CaptureProcessListsAsync(wl);

            if (_isClosed) return;

            _topMem = memList ?? new List<ProcessItemModel>();
            _topNet = netList ?? new List<ProcessItemModel>();
            _hasLoadedOnce = true;

            LoadingOverlay.Visibility = Visibility.Collapsed;

            // 若某一行正处于「确认结束」展开态且为定时刷新，则暂缓列表重排，防止行位跳动导致误点
            if (!forceRebind && _armedKillProcessName != null)
                return;

            BindCurrentList();
        }
        catch { }
    }

    private bool ApplyCachedListsIfAvailable()
    {
        try
        {
            var cached = _monitor.LastCachedLists;
            if (cached == null) return false;

            _topMem = cached.Value.TopMem ?? new List<ProcessItemModel>();
            _topNet = cached.Value.TopNet ?? new List<ProcessItemModel>();
            _hasLoadedOnce = true;
            BindCurrentList();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void BindCurrentList()
    {
        if (_isClosed) return;
        try
        {
            ElevationBanner.Visibility = (_showNetTab && !_monitor.IsPerProcessNetActive)
                ? Visibility.Visible
                : Visibility.Collapsed;

            var source = _showNetTab ? _topNet : _topMem;

            if (source == null || source.Count == 0)
            {
                _rows.Clear();
                EmptyStateOverlay.Visibility = _hasLoadedOnce ? Visibility.Visible : Visibility.Collapsed;
                TxtEmptyHint.Text = _showNetTab ? L.Get("Proc.EmptyNet") : L.Get("Proc.EmptyMem");
                return;
            }

            EmptyStateOverlay.Visibility = Visibility.Collapsed;

            // 就地更新 ObservableCollection，避免重建视觉树导致悬停闪烁
            int validIndex = 0;
            for (int i = 0; i < source.Count; i++)
            {
                var item = source[i];
                if (item == null) continue;

                bool isArmed = _armedKillProcessName != null
                               && string.Equals(_armedKillProcessName, item.Name, StringComparison.OrdinalIgnoreCase);

                if (validIndex < _rows.Count)
                {
                    _rows[validIndex].ApplyFrom(item, _showNetTab, isArmed);
                }
                else
                {
                    var vm = new ProcessRowVm();
                    vm.ApplyFrom(item, _showNetTab, isArmed);
                    _rows.Add(vm);
                }

                validIndex++;
            }

            while (_rows.Count > validIndex)
                _rows.RemoveAt(_rows.Count - 1);
        }
        catch { }
    }

    public void OnThemeApplied(string themeId)
    {
        if (_isClosed) return;
        try
        {
            var preset = FindPreset(themeId);
            UpdateThemeGallerySelection(preset);
            UpdateThemeGalleryBackdropVisual(preset.IsLight);
            UpdateTabVisuals();
            UpdatePinVisual();
            UpdateConcentricRadii(preset.Id);
            UpdatePanelShadow(preset);
            UpdateMemStatusDot(_lastMemPct);
            NetSparkline.InvalidateVisual();
        }
        catch { }
    }

    private static ThemeDescriptor FindPreset(string? themeId)
    {
        if (!string.IsNullOrWhiteSpace(themeId))
        {
            foreach (var preset in ThemeManager.Presets)
            {
                if (string.Equals(preset.Id, themeId, StringComparison.OrdinalIgnoreCase))
                    return preset;
            }
        }
        return ThemeManager.Current ?? ThemeManager.Presets[0];
    }

    private void UpdatePanelShadow(ThemeDescriptor preset)
    {
        if (string.Equals(preset.Id, "Minecraft", StringComparison.OrdinalIgnoreCase))
        {
            // Minecraft 像素主题：硬朗零模糊方块投影
            var pixelShadow = WpfColor.FromRgb(10, 14, 10);
            PanelShadow.Color = pixelShadow;
            PanelShadow.BlurRadius = 0;
            PanelShadow.ShadowDepth = 4;
            PanelShadow.Direction = 315;
            PanelShadow.Opacity = 0.72;

            ThemeGalleryShadow.Color = pixelShadow;
            ThemeGalleryShadow.BlurRadius = 0;
            ThemeGalleryShadow.ShadowDepth = 4;
            ThemeGalleryShadow.Direction = 315;
            ThemeGalleryShadow.Opacity = 0.76;
            return;
        }

        var accent = ParseColorOrFallback(preset.SwatchHex, WpfColors.Black);
        if (preset.IsLight)
        {
            // Frost / Sakura 等浅色主题：通透柔和轻影
            var lightShadow = BlendColor(WpfColor.FromRgb(15, 23, 42), accent, 0.16);
            PanelShadow.Color = lightShadow;
            PanelShadow.BlurRadius = 16;
            PanelShadow.ShadowDepth = 3;
            PanelShadow.Direction = 315;
            PanelShadow.Opacity = 0.16;

            ThemeGalleryShadow.Color = lightShadow;
            ThemeGalleryShadow.BlurRadius = 18;
            ThemeGalleryShadow.ShadowDepth = 5;
            ThemeGalleryShadow.Direction = 315;
            ThemeGalleryShadow.Opacity = 0.22;
        }
        else
        {
            // 暗色主题：柔和融入主题微光色
            var glowShadow = BlendColor(WpfColors.Black, accent, 0.28);
            PanelShadow.Color = glowShadow;
            PanelShadow.BlurRadius = 19;
            PanelShadow.ShadowDepth = 3;
            PanelShadow.Direction = 315;
            PanelShadow.Opacity = 0.44;

            ThemeGalleryShadow.Color = BlendColor(WpfColors.Black, accent, 0.22);
            ThemeGalleryShadow.BlurRadius = 20;
            ThemeGalleryShadow.ShadowDepth = 6;
            ThemeGalleryShadow.Direction = 315;
            ThemeGalleryShadow.Opacity = 0.48;
        }
    }

    private void UpdateThemeGalleryBackdropVisual(bool isLight)
    {
        ThemeGalleryBackdrop.Background = isLight ? LightGalleryScrimBrush : DarkGalleryScrimBrush;
    }

    private void UpdateThemeGallerySelection(ThemeDescriptor activePreset)
    {
        _activeThemeId = activePreset.Id;

        ActiveThemeSwatchOrb.Fill = CreateDualToneSwatchBrush(activePreset.SwatchHex, activePreset.SwatchSecondaryHex);
        ActiveThemeSwatchOrb.Stroke = activePreset.IsLight ? LightSwatchStrokeBrush : DarkSwatchStrokeBrush;

        if (_themeOptions.Count != ThemeManager.Presets.Count)
        {
            BuildThemeOptions();
        }
        else
        {
            foreach (var option in _themeOptions)
            {
                option.IsSelected = string.Equals(option.Id, activePreset.Id, StringComparison.OrdinalIgnoreCase);
            }
        }

        UpdateThemeGalleryTriggerVisual();
    }

    private void UpdateThemeGalleryTriggerVisual()
    {
        if (_isThemeGalleryOpen)
        {
            BtnThemeGallery.SetResourceReference(WpfButton.BackgroundProperty, "BrandAccentSoft");
            BtnThemeGallery.SetResourceReference(WpfButton.BorderBrushProperty, "BrandAccent");
            ActiveThemeHaloRing.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "BrandAccent");
        }
        else
        {
            BtnThemeGallery.ClearValue(WpfButton.BackgroundProperty);
            BtnThemeGallery.Background = WpfBrushes.Transparent;
            BtnThemeGallery.ClearValue(WpfButton.BorderBrushProperty);
            BtnThemeGallery.BorderBrush = WpfBrushes.Transparent;
            ActiveThemeHaloRing.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "BorderPrimary");
        }
    }

    private void OpenThemeGallery()
    {
        if (_isClosed || _isThemeGalleryOpen) return;
        try
        {
            DisarmKill();
            UpdateThemeGallerySelection(FindPreset(_activeThemeId));

            _isThemeGalleryOpen = true;
            _themeGalleryAnimVersion++;
            UpdateThemeGalleryTriggerVisual();

            ThemeGalleryOverlay.BeginAnimation(OpacityProperty, null);
            ThemeGalleryCard.BeginAnimation(OpacityProperty, null);
            ThemeGallerySlide.BeginAnimation(TranslateTransform.YProperty, null);
            ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);

            ThemeGalleryOverlay.Visibility = Visibility.Visible;
            ThemeGalleryOverlay.Opacity = 0;
            ThemeGalleryCard.Opacity = 0;
            ThemeGallerySlide.Y = -10;
            ThemeGalleryScale.ScaleX = 0.97;
            ThemeGalleryScale.ScaleY = 0.97;

            var dur = TimeSpan.FromMilliseconds(165);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            ThemeGalleryOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            ThemeGalleryCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            ThemeGallerySlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, 0, dur) { EasingFunction = ease });
            ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, 1.0, dur) { EasingFunction = ease });
            ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, 1.0, dur) { EasingFunction = ease });
        }
        catch { }
    }

    private void CloseThemeGallery(bool immediate = false)
    {
        if (_isClosed) return;
        if (!_isThemeGalleryOpen && ThemeGalleryOverlay.Visibility != Visibility.Visible) return;

        try
        {
            _isThemeGalleryOpen = false;
            int ver = ++_themeGalleryAnimVersion;
            UpdateThemeGalleryTriggerVisual();

            if (immediate)
            {
                ThemeGalleryOverlay.BeginAnimation(OpacityProperty, null);
                ThemeGalleryCard.BeginAnimation(OpacityProperty, null);
                ThemeGallerySlide.BeginAnimation(TranslateTransform.YProperty, null);
                ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                ThemeGalleryOverlay.Opacity = 1;
                ThemeGalleryCard.Opacity = 1;
                ThemeGallerySlide.Y = 0;
                ThemeGalleryScale.ScaleX = 1;
                ThemeGalleryScale.ScaleY = 1;
                ThemeGalleryOverlay.Visibility = Visibility.Collapsed;
                return;
            }

            var dur = TimeSpan.FromMilliseconds(125);
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };

            var fade = new DoubleAnimation(0, dur) { EasingFunction = ease };
            fade.Completed += (_, _) =>
            {
                if (ver != _themeGalleryAnimVersion || _isThemeGalleryOpen || _isClosed) return;
                try { ThemeGalleryOverlay.Visibility = Visibility.Collapsed; } catch { }
            };

            ThemeGalleryOverlay.BeginAnimation(OpacityProperty, fade);
            ThemeGalleryCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, dur) { EasingFunction = ease });
            ThemeGallerySlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-8, dur) { EasingFunction = ease });
            ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, dur) { EasingFunction = ease });
            ThemeGalleryScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, dur) { EasingFunction = ease });
        }
        catch
        {
            try { ThemeGalleryOverlay.Visibility = Visibility.Collapsed; } catch { }
        }
    }

    private void UpdateConcentricRadii(string activeId)
    {
        double cardR = 11.0;
        try
        {
            if (WpfApplication.Current?.TryFindResource("CardRadius") is CornerRadius cr && double.IsFinite(cr.TopLeft))
                cardR = cr.TopLeft;
        }
        catch { }

        double tabPillRadius = cardR <= 0.5
            ? 0.0
            : Math.Max(2.0, cardR - 3.0);
        var r = new CornerRadius(tabPillRadius);
        TabMemIndicator.CornerRadius = r;
        TabNetIndicator.CornerRadius = r;

        double tileRadius = cardR <= 0.5
            ? 0.0
            : Math.Max(2.0, cardR - 2.5);
        Resources["ThemeTileRadius"] = new CornerRadius(tileRadius);
    }

    private void UpdateTabVisuals()
    {
        if (_showNetTab)
        {
            TabMemIndicator.ClearValue(Border.BackgroundProperty);
            TabMemIndicator.Background = WpfBrushes.Transparent;
            TabMemIndicator.ClearValue(Border.BorderBrushProperty);
            TabMemIndicator.BorderBrush = WpfBrushes.Transparent;
            TabMemText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            TabMemIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextSecondary");

            TabNetIndicator.SetResourceReference(Border.BackgroundProperty, "SurfaceCardAlt");
            TabNetIndicator.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            TabNetText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            TabNetIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextPrimary");
        }
        else
        {
            TabMemIndicator.SetResourceReference(Border.BackgroundProperty, "SurfaceCardAlt");
            TabMemIndicator.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            TabMemText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            TabMemIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextPrimary");

            TabNetIndicator.ClearValue(Border.BackgroundProperty);
            TabNetIndicator.Background = WpfBrushes.Transparent;
            TabNetIndicator.ClearValue(Border.BorderBrushProperty);
            TabNetIndicator.BorderBrush = WpfBrushes.Transparent;
            TabNetText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            TabNetIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextSecondary");
        }
    }

    private void UpdatePinVisual()
    {
        if (IsPinned)
        {
            BtnPin.SetResourceReference(WpfButton.BackgroundProperty, "BrandAccentSoft");
            PinIcon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "BrandAccent");
        }
        else
        {
            BtnPin.ClearValue(WpfButton.BackgroundProperty);
            BtnPin.Background = WpfBrushes.Transparent;
            PinIcon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextSecondary");
        }
        BtnPin.ToolTip = L.Get("Popup.PinTooltip");
    }

    private void DisarmKill()
    {
        _armedResetTimer.Stop();
        if (_armedKillProcessName == null) return;

        _armedKillProcessName = null;
        foreach (var row in _rows)
        {
            if (row.IsArmed) row.IsArmed = false;
        }
    }

    private void TabMem_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_showNetTab) return;
        _showNetTab = false;
        DisarmKill();
        UpdateTabVisuals();
        BindCurrentList();
    }

    private void TabNet_Click(object sender, MouseButtonEventArgs e)
    {
        if (_showNetTab) return;
        _showNetTab = true;
        DisarmKill();
        UpdateTabVisuals();
        BindCurrentList();
    }

    private void BtnPin_Click(object sender, RoutedEventArgs e)
    {
        IsPinned = !IsPinned;
        UpdatePinVisual();
    }

    private void BtnThemeGallery_Click(object sender, RoutedEventArgs e)
    {
        if (_isClosed) return;
        if (_isThemeGalleryOpen)
            CloseThemeGallery();
        else
            OpenThemeGallery();
    }

    private void BtnCloseThemeGallery_Click(object sender, RoutedEventArgs e)
    {
        CloseThemeGallery();
    }

    private void ThemeGalleryBackdrop_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        CloseThemeGallery();
        e.Handled = true;
    }

    private void BtnThemeCard_Click(object sender, RoutedEventArgs e)
    {
        if (_isClosed || sender is not WpfButton btn || btn.Tag is not string themeId || string.IsNullOrWhiteSpace(themeId))
            return;

        try
        {
            _onSwitchTheme(themeId);
            OnThemeApplied(themeId);
        }
        catch { }
    }

    private async void BtnBoostNow_Click(object sender, RoutedEventArgs e)
    {
        if (_isClosed || !BtnBoostNow.IsEnabled) return;
        BtnBoostNow.IsEnabled = false;
        TxtBoostBtnLabel.Text = L.Get("Popup.BoostingBtn");

        BoostResult? result = null;
        try
        {
            result = await _onBoost();
            if (_isClosed) return;

            await RefreshProcessesCoreAsync(forceRebind: true);
            if (_isClosed) return;

            // 完成后绿光闪烁显示释放量（如 ✓ -1.4 GB），保持 1.6 秒后柔和恢复
            BoostBtnIcon.Visibility = Visibility.Collapsed;
            BtnBoostNow.Background = BoostDoneBrush;
            TxtBoostBtnLabel.Text = result != null && result.FreedBytes >= 10 * 1024 * 1024
                ? L.Format("Popup.BoostDoneFreed", FormatFreedCompact(result.FreedBytes))
                : L.Get("Popup.BoostDoneOpt");

            var pulse = new DoubleAnimation(0.72, 1.0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BtnBoostNow.BeginAnimation(OpacityProperty, pulse);

            await Task.Delay(1600);
        }
        catch { }
        finally
        {
            if (!_isClosed)
            {
                try
                {
                    BtnBoostNow.BeginAnimation(OpacityProperty, null);
                    BtnBoostNow.Opacity = 1;
                    BtnBoostNow.SetResourceReference(WpfButton.BackgroundProperty, "BoostBtnBg");
                    BoostBtnIcon.Visibility = Visibility.Visible;
                    TxtBoostBtnLabel.Text = L.Get("Popup.BoostBtn");
                    BtnBoostNow.IsEnabled = true;
                }
                catch { }
            }
        }
    }

    private static string FormatFreedCompact(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
            return $"{(bytes / (1024.0 * 1024 * 1024)).ToString("F1", CultureInfo.InvariantCulture)} GB";
        return $"{(bytes / (1024.0 * 1024)).ToString("F0", CultureInfo.InvariantCulture)} MB";
    }

    private async void BtnCleanJunk_Click(object sender, RoutedEventArgs e)
    {
        if (_isClosed || !BtnCleanJunk.IsEnabled) return;
        BtnCleanJunk.IsEnabled = false;
        TxtCleanJunkLabel.Text = L.Get("Toast.CleaningCache");
        try
        {
            var res = await _onCleanJunk();
            if (_isClosed) return;

            TxtCleanJunkLabel.Text = res != null && res.FreedBytes >= 1024 * 1024
                ? L.Format("Popup.BoostDoneFreed", FormatFreedCompact(res.FreedBytes))
                : L.Get("Popup.BoostDoneOpt");
            await Task.Delay(1200);
        }
        catch { }
        finally
        {
            if (!_isClosed)
            {
                try
                {
                    TxtCleanJunkLabel.Text = L.Get("Footer.ClearCache");
                    BtnCleanJunk.IsEnabled = true;
                }
                catch { }
            }
        }
    }

    private void BtnTaskMgr_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch { }
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        if (_isClosed) return;
        try
        {
            DisarmKill();
            RefreshRotate.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(420))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            _ = RefreshProcessesCoreAsync(forceRebind: true);
        }
        catch { }
    }

    private void BtnElevateForNet_Click(object sender, RoutedEventArgs e)
    {
        try { _onRestartAdmin(); } catch { }
    }

    private void BtnLocateFile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton btn || btn.Tag is not ProcessRowVm vm) return;
        string path = vm.Raw.FilePath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch { }
    }

    private void BtnArmKill_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton btn || btn.Tag is not ProcessRowVm vm || !vm.CanKill) return;

        // 先复位其它行，再就地展开当前行的红色「确认结束」胶囊
        foreach (var row in _rows)
        {
            row.IsArmed = ReferenceEquals(row, vm);
        }

        _armedKillProcessName = vm.ProcessName;
        _armedAtUtc = DateTime.UtcNow;
        _armedResetTimer.Stop();
        _armedResetTimer.Start();
    }

    private async void BtnConfirmKill_Click(object sender, RoutedEventArgs e)
    {
        if (_isClosed || sender is not WpfButton btn || btn.Tag is not ProcessRowVm vm || !vm.CanKill) return;

        string targetName = vm.ProcessName;
        if (string.IsNullOrWhiteSpace(targetName)
            || !string.Equals(_armedKillProcessName, targetName, StringComparison.OrdinalIgnoreCase))
            return;

        DisarmKill();
        try
        {
            await Task.Run(() => MemoryCleanerService.KillProcessGroup(targetName));
            if (!_isClosed)
                await RefreshProcessesCoreAsync(forceRebind: true);
        }
        catch { }
    }

    private void RowCard_MouseLeave(object sender, WpfMouseEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ProcessRowVm vm || !vm.IsArmed)
            return;

        // 防止点击 × 切换为确认胶囊的瞬间布局重排触发误缩回
        if ((DateTime.UtcNow - _armedAtUtc).TotalMilliseconds < 180)
            return;

        if (!fe.IsMouseOver)
            DisarmKill();
    }
}
