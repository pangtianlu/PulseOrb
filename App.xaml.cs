using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using SpeedBall.Services;
using SpeedBall.Themes;
using DrawingColor = System.Drawing.Color;
using DrawingFont = System.Drawing.Font;
using DrawingFontStyle = System.Drawing.FontStyle;
using DrawingPen = System.Drawing.Pen;
using DrawingSolidBrush = System.Drawing.SolidBrush;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;

namespace SpeedBall;

public partial class App : WpfApplication
{
    private static readonly string CrashLogPath = Path.Combine(AppContext.BaseDirectory, "speedball-crash.log");
    private static readonly object CrashLogLock = new();

    private Mutex? _singleInstanceMutex;
    private Forms.NotifyIcon? _trayIcon;
    private BallWindow? _ballWindow;
    private AppSettings _settings = new();
    private bool _exceptionHandlersRegistered;
    private DateTime _uiExceptionWindowStartUtc = DateTime.MinValue;
    private int _uiExceptionCountInWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterGlobalExceptionHandlers();
        base.OnStartup(e);

        try
        {
            _singleInstanceMutex = new Mutex(true, "Local\\SpeedBallPure_SingleInstance_Mutex", out bool isNew);
            if (!isNew)
            {
                Shutdown();
                return;
            }

            _settings = AppSettings.Load();
            L.SetLanguage(_settings.Language);
            _settings.Language = L.ConfiguredLanguage;
            ThemeManager.ApplyTheme(_settings.ThemeName);
            _settings.ThemeName = ThemeManager.Current.Id;
            SetupTrayIcon();
            L.LanguageChanged += OnLanguageChanged;

            _ballWindow = new BallWindow(_settings, UpdateTrayIconPercent);
            _ballWindow.Show();
        }
        catch (Exception ex)
        {
            LogUnhandledException("OnStartup", ex, handled: false);
            throw;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        L.LanguageChanged -= OnLanguageChanged;
        UnregisterGlobalExceptionHandlers();
        base.OnExit(e);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        if (_exceptionHandlersRegistered) return;
        _exceptionHandlersRegistered = true;

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private void UnregisterGlobalExceptionHandlers()
    {
        if (!_exceptionHandlersRegistered) return;
        _exceptionHandlersRegistered = false;

        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        bool recoverable = !IsFatalException(e.Exception);
        if (recoverable)
        {
            var now = DateTime.UtcNow;
            if ((now - _uiExceptionWindowStartUtc).TotalSeconds > 5.0)
            {
                _uiExceptionWindowStartUtc = now;
                _uiExceptionCountInWindow = 1;
            }
            else
            {
                _uiExceptionCountInWindow++;
                if (_uiExceptionCountInWindow > 15)
                {
                    recoverable = false;
                }
            }
        }

        if (recoverable)
        {
            e.Handled = true;
        }

        LogUnhandledException("DispatcherUnhandledException", e.Exception, handled: e.Handled);
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        LogUnhandledException(
            $"AppDomain.UnhandledException (IsTerminating={e.IsTerminating})",
            e.ExceptionObject as Exception,
            handled: false,
            rawObject: e.ExceptionObject);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        LogUnhandledException("TaskScheduler.UnobservedTaskException", e.Exception, handled: true);
    }

    private static bool IsFatalException(Exception ex)
    {
        return ex is OutOfMemoryException
            or StackOverflowException
            or AccessViolationException
            or AppDomainUnloadedException
            or BadImageFormatException
            or InvalidProgramException;
    }

    private static void LogUnhandledException(string source, Exception? ex, bool handled, object? rawObject = null)
    {
        try
        {
            var sb = new StringBuilder(512);
            sb.AppendLine("================================================================================");
            sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{source}] Handled={handled}");

            try
            {
                int pid = Environment.ProcessId;
                bool elevated = BallWindow.IsProcessElevated();
                string themeId = ThemeManager.Current?.Id ?? "Unknown";
                sb.AppendLine($"Process: SpeedBall (PID={pid}, Elevated={elevated}, Theme={themeId})");
            }
            catch
            {
                // 避免采集元信息时二次抛错
            }

            if (ex != null)
            {
                sb.AppendLine(ex.ToString());
            }
            else if (rawObject != null)
            {
                sb.AppendLine($"Non-Exception Object: {rawObject}");
            }
            else
            {
                sb.AppendLine("Unknown exception object (null).");
            }

            sb.AppendLine();

            lock (CrashLogLock)
            {
                File.AppendAllText(CrashLogPath, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // 写崩溃日志失败时静默吞掉，绝不引发二次崩溃
        }
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Visible = true,
            Icon = CreateBallIcon(0, ThemeManager.Current),
            ContextMenuStrip = BuildTrayContextMenu()
        };
        RefreshTrayTooltip();
        ThemeManager.ThemeChanged += OnTrayThemeChanged;

        _trayIcon.DoubleClick += async (_, _) =>
        {
            if (_ballWindow != null) await _ballWindow.TriggerBoostAsync();
        };
    }

    private void OnTrayThemeChanged(ThemeDescriptor theme)
    {
        if (_trayIcon == null || Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (_trayIcon == null) return;
            try
            {
                var old = _trayIcon.Icon;
                _trayIcon.Icon = CreateBallIcon(Math.Max(0, _lastTrayPct), theme);
                old?.Dispose();
            }
            catch { }
        });
    }

    private Forms.ContextMenuStrip BuildTrayContextMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L.Get("Menu.Boost"), null, async (_, _) =>
        {
            if (_ballWindow != null) await _ballWindow.TriggerBoostAsync();
        });
        menu.Items.Add(L.Get("Menu.CleanCache"), null, async (_, _) =>
        {
            if (_ballWindow != null) await _ballWindow.TriggerJunkCleanAsync();
        });
        menu.Items.Add(L.Get("Menu.Details"), null, (_, _) =>
        {
            if (_ballWindow == null) return;
            if (!_ballWindow.IsVisible)
            {
                _ballWindow.Show();
                _ballWindow.Activate();
            }
            _ballWindow.ToggleDetailPopup();
        });
        menu.Items.Add(L.Get("Menu.ShowHide"), null, (_, _) =>
        {
            if (_ballWindow == null) return;
            if (_ballWindow.IsVisible) _ballWindow.HideBallAndPopup();
            else { _ballWindow.Show(); _ballWindow.Activate(); }
        });

        menu.Items.Add(new Forms.ToolStripSeparator());

        var modeMenu = new Forms.ToolStripMenuItem(L.Get("Menu.Mode"));
        var modeCapsule = new Forms.ToolStripMenuItem(L.Get("Menu.Mode.Capsule"), null, (_, _) => _ballWindow?.SetDisplayMode(BallDisplayMode.Capsule));
        var modeOrb = new Forms.ToolStripMenuItem(L.Get("Menu.Mode.Orb"), null, (_, _) => _ballWindow?.SetDisplayMode(BallDisplayMode.OrbOnly));
        var modePill = new Forms.ToolStripMenuItem(L.Get("Menu.Mode.Pill"), null, (_, _) => _ballWindow?.SetDisplayMode(BallDisplayMode.MiniPill));
        modeMenu.DropDownItems.AddRange(new Forms.ToolStripItem[] { modeCapsule, modeOrb, modePill });
        modeMenu.DropDownOpening += (_, _) =>
        {
            var mode = _ballWindow?.CurrentDisplayMode ?? _settings.DisplayMode;
            modeCapsule.Checked = mode == BallDisplayMode.Capsule;
            modeOrb.Checked = mode == BallDisplayMode.OrbOnly;
            modePill.Checked = mode == BallDisplayMode.MiniPill;
        };
        menu.Items.Add(modeMenu);

        var themeMenu = new Forms.ToolStripMenuItem(L.Get("Menu.Theme"));
        var themeItems = new List<(string Id, Forms.ToolStripMenuItem Item)>(ThemeManager.Presets.Count);
        foreach (var preset in ThemeManager.Presets)
        {
            string themeId = preset.Id;
            var item = new Forms.ToolStripMenuItem(
                L.Get($"Menu.Theme.{themeId}"),
                null,
                (_, _) => _ballWindow?.SwitchTheme(themeId))
            {
                Checked = string.Equals(ThemeManager.Current.Id, themeId, StringComparison.OrdinalIgnoreCase)
            };
            themeMenu.DropDownItems.Add(item);
            themeItems.Add((themeId, item));
        }
        themeMenu.DropDownOpening += (_, _) =>
        {
            string active = ThemeManager.Current.Id;
            foreach (var (id, item) in themeItems)
            {
                item.Checked = string.Equals(active, id, StringComparison.OrdinalIgnoreCase);
            }
        };
        menu.Items.Add(themeMenu);

        var langMenu = new Forms.ToolStripMenuItem(L.Get("Menu.Language"));
        var langAuto = new Forms.ToolStripMenuItem(L.Get("Menu.Lang.Auto"), null, (_, _) => _ballWindow?.SwitchLanguage(L.LangAuto));
        var langEn = new Forms.ToolStripMenuItem(L.Get("Menu.Lang.En"), null, (_, _) => _ballWindow?.SwitchLanguage(L.LangEn));
        var langZh = new Forms.ToolStripMenuItem(L.Get("Menu.Lang.Zh"), null, (_, _) => _ballWindow?.SwitchLanguage(L.LangZh));
        langMenu.DropDownItems.AddRange(new Forms.ToolStripItem[] { langAuto, langEn, langZh });
        void SyncLangChecks()
        {
            string activeLang = L.ConfiguredLanguage;
            langAuto.Checked = string.Equals(activeLang, L.LangAuto, StringComparison.OrdinalIgnoreCase);
            langEn.Checked = string.Equals(activeLang, L.LangEn, StringComparison.OrdinalIgnoreCase);
            langZh.Checked = string.Equals(activeLang, L.LangZh, StringComparison.OrdinalIgnoreCase);
        }
        SyncLangChecks();
        langMenu.DropDownOpening += (_, _) => SyncLangChecks();
        menu.Items.Add(langMenu);

        menu.Items.Add(L.Get("Menu.ResetPos"), null, (_, _) => _ballWindow?.ResetPosition());

        var autoStartItem = new Forms.ToolStripMenuItem(L.Get("Menu.AutoStart"))
        {
            CheckOnClick = true,
            Checked = AppSettings.IsAutoStartEnabled()
        };
        autoStartItem.Click += (_, _) => AppSettings.SetAutoStart(autoStartItem.Checked);
        menu.Items.Add(autoStartItem);

        var adminItem = new Forms.ToolStripMenuItem(L.Get("Menu.RunAsAdmin"), null, (_, _) => _ballWindow?.RestartAsAdmin());
        menu.Items.Add(adminItem);

        menu.Opening += (_, _) =>
        {
            autoStartItem.Checked = AppSettings.IsAutoStartEnabled();
            adminItem.Visible = !BallWindow.IsProcessElevated();
        };

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.Get("Menu.Exit"), null, (_, _) => ExitApp());

        return menu;
    }

    private void OnLanguageChanged()
    {
        if (_trayIcon == null || Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.InvokeAsync(RefreshTrayForLanguage, DispatcherPriority.Normal);
    }

    private void RefreshTrayForLanguage()
    {
        if (_trayIcon == null) return;
        var oldMenu = _trayIcon.ContextMenuStrip;
        _trayIcon.ContextMenuStrip = BuildTrayContextMenu();
        oldMenu?.Dispose();
        RefreshTrayTooltip();
    }

    private void RefreshTrayTooltip()
    {
        if (_trayIcon == null) return;
        try
        {
            string tooltip = _lastTrayPct >= 0
                ? L.Format("Tray.TooltipMem", _lastTrayPct)
                : L.Get("Tray.TooltipIdle");
            _trayIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        }
        catch { }
    }

    private int _lastTrayPct = -1;
    private void UpdateTrayIconPercent(int memPct)
    {
        if (_trayIcon == null || Math.Abs(memPct - _lastTrayPct) < 2) return;
        _lastTrayPct = memPct;
        try
        {
            var old = _trayIcon.Icon;
            _trayIcon.Icon = CreateBallIcon(memPct, ThemeManager.Current);
            RefreshTrayTooltip();
            old?.Dispose();
        }
        catch { }
    }

    private static DrawingColor ParseHexDrawingColor(string hex, DrawingColor fallback)
    {
        try
        {
            return ColorTranslator.FromHtml(hex);
        }
        catch { return fallback; }
    }

    private static Icon CreateBallIcon(int pct, ThemeDescriptor? theme = null)
    {
        theme ??= ThemeManager.Current;
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(DrawingColor.Transparent);

        DrawingColor themeAccent = ParseHexDrawingColor(theme.SwatchHex, DrawingColor.FromArgb(16, 185, 129));
        DrawingColor ringColor = pct >= 85 ? DrawingColor.FromArgb(239, 68, 68)
                               : pct >= 70 ? DrawingColor.FromArgb(245, 158, 11)
                               : themeAccent;

        DrawingColor bgColor = theme.IsLight
            ? (theme.Id == "Sakura" ? DrawingColor.FromArgb(255, 255, 240, 245) : DrawingColor.FromArgb(255, 241, 245, 249))
            : DrawingColor.FromArgb(255, 18, 22, 30);
        DrawingColor textColor = theme.IsLight ? DrawingColor.FromArgb(255, 24, 30, 42) : DrawingColor.White;

        bool isPixelSquare = string.Equals(theme.Id, "Minecraft", StringComparison.OrdinalIgnoreCase);
        bool isTechRect = theme.Id is "Cyberpunk" or "Evangelion" or "Hud";

        if (isPixelSquare)
        {
            using (var bg = new DrawingSolidBrush(bgColor))
                g.FillRectangle(bg, 2, 2, 28, 28);
            using (var pen = new DrawingPen(ringColor, 3f))
                g.DrawRectangle(pen, 3, 3, 25, 25);
        }
        else if (isTechRect)
        {
            using var path = new GraphicsPath();
            int r = 7;
            path.AddArc(2, 2, r * 2, r * 2, 180, 90);
            path.AddArc(30 - r * 2, 2, r * 2, r * 2, 270, 90);
            path.AddArc(30 - r * 2, 30 - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(2, 30 - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            using (var bg = new DrawingSolidBrush(bgColor))
                g.FillPath(bg, path);
            using (var pen = new DrawingPen(ringColor, 2.8f))
                g.DrawPath(pen, path);
        }
        else
        {
            using (var bg = new DrawingSolidBrush(bgColor))
                g.FillEllipse(bg, 1, 1, 30, 30);
            using (var pen = new DrawingPen(ringColor, 3f))
                g.DrawEllipse(pen, 3, 3, 26, 26);
        }

        string text = pct > 0 ? pct.ToString() : "P";
        string fontName = isPixelSquare || isTechRect ? "Consolas" : "Segoe UI";
        using var font = new DrawingFont(fontName, text.Length >= 2 ? 9.5f : 11f, DrawingFontStyle.Bold, GraphicsUnit.Point);
        using var brush = new DrawingSolidBrush(textColor);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, brush, new RectangleF(0, 1, 32, 31), sf);

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    public void ExitApp()
    {
        ThemeManager.ThemeChanged -= OnTrayThemeChanged;
        L.LanguageChanged -= OnLanguageChanged;
        _settings.Save();
        _ballWindow?.ClosePopupAndSelf();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            var oldMenu = _trayIcon.ContextMenuStrip;
            _trayIcon.ContextMenuStrip = null;
            oldMenu?.Dispose();
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
