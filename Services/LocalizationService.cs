using System.Globalization;

namespace SpeedBall.Services;

/// <summary>
/// 零依赖轻量级中英双语本地化引擎（支持跟随系统自动检测 + 运行时零重启热切换）。
/// </summary>
public static class L
{
    public const string LangAuto = "auto";
    public const string LangEn = "en";
    public const string LangZh = "zh-CN";

    private static string _configuredLanguage = LangAuto;
    private static bool _isChinese = DetectSystemChinese();

    public static string ConfiguredLanguage => _configuredLanguage;
    public static bool IsChinese => _isChinese;
    public static string EffectiveLanguage => _isChinese ? LangZh : LangEn;

    public static event Action? LanguageChanged;

    public static void SetLanguage(string? languageCode)
    {
        string normalized = Normalize(languageCode);
        bool nextChinese = normalized switch
        {
            LangZh => true,
            LangEn => false,
            _ => DetectSystemChinese()
        };

        bool changed = !string.Equals(_configuredLanguage, normalized, StringComparison.OrdinalIgnoreCase)
                       || _isChinese != nextChinese;
        _configuredLanguage = normalized;
        _isChinese = nextChinese;

        if (changed)
        {
            LanguageChanged?.Invoke();
        }
    }

    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return LangAuto;
        string c = code.Trim().ToLowerInvariant();
        if (c == "en" || c.StartsWith("en-")) return LangEn;
        if (c == "zh" || c.StartsWith("zh-")) return LangZh;
        return LangAuto;
    }

    private static bool DetectSystemChinese()
    {
        try
        {
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    public static string Get(string key)
    {
        var dict = _isChinese ? Zh : En;
        if (dict.TryGetValue(key, out var val)) return val;
        if (En.TryGetValue(key, out var fallback)) return fallback;
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        try
        {
            return string.Format(CultureInfo.InvariantCulture, Get(key), args);
        }
        catch
        {
            return Get(key);
        }
    }

    private static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        // App & Tray
        ["App.Title"] = "PulseOrb",
        ["Tray.TooltipIdle"] = "PulseOrb — Double-click to free memory",
        ["Tray.TooltipMem"] = "PulseOrb — RAM {0}% (Double-click to boost)",
        ["Ball.Tooltip"] = "Click for details · Double-click to free RAM",

        // Context / Tray Menu
        ["Menu.Boost"] = "Free Memory",
        ["Menu.Details"] = "Details Panel",
        ["Menu.ShowHide"] = "Show / Hide Orb",
        ["Menu.CleanCache"] = "Clear Temp Cache",
        ["Menu.Mode"] = "Style",
        ["Menu.Mode.Capsule"] = "Dual Capsule",
        ["Menu.Mode.Orb"] = "Floating Orb",
        ["Menu.Mode.Pill"] = "Compact Pill",
        ["Menu.Theme"] = "Theme",
        ["Menu.Theme.Obsidian"] = "Obsidian",
        ["Menu.Theme.Frost"] = "Frost",
        ["Menu.Theme.Hud"] = "Cyber HUD",
        ["Menu.Theme.Aurora"] = "Aurora",
        ["Menu.Theme.Hextech"] = "LoL · Hextech",
        ["Menu.Theme.StarWars"] = "Star Wars · Saber",
        ["Menu.Theme.Marvel"] = "Marvel · Mjölnir",
        ["Menu.Theme.Hogwarts"] = "Harry Potter · Magic",
        ["Menu.Theme.Evangelion"] = "EVA · Unit-01",
        ["Menu.Theme.Minecraft"] = "Minecraft · Diamond",
        ["Menu.Theme.Cyberpunk"] = "Cyberpunk · 2077",
        ["Menu.Theme.Ghibli"] = "Ghibli · Forest",
        ["Menu.Theme.Zelda"] = "Zelda · Sheikah",
        ["Menu.Theme.Sakura"] = "Kyoto · Sakura",
        ["Menu.Language"] = "Language",
        ["Menu.Lang.Auto"] = "Auto (System)",
        ["Menu.Lang.En"] = "English",
        ["Menu.Lang.Zh"] = "简体中文",
        ["Menu.TopMost"] = "Always on Top",
        ["Menu.EdgeDock"] = "Edge Auto-Hide",
        ["Menu.LockPos"] = "Lock Position",
        ["Menu.AutoBoost"] = "Auto Free RAM (≥{0}%)",
        ["Menu.AutoStart"] = "Start with Windows",
        ["Menu.SoundFx"] = "Theme Sound FX",
        ["Menu.RunAsAdmin"] = "Restart as Admin",
        ["Menu.ResetPos"] = "Reset Position",
        ["Menu.HideToTray"] = "Hide to Tray",
        ["Menu.Exit"] = "Exit",

        // Toast notifications
        ["Toast.Freed"] = "Freed {0}",
        ["Toast.PercentDrop"] = "{0}% → {1}%",
        ["Toast.Optimized"] = "Optimized · {0}%",
        ["Toast.CleaningCache"] = "Clearing temp cache...",
        ["Toast.CacheFreed"] = "Cleared {0} cache",
        ["Toast.CacheDeletedFiles"] = "Cleared {0} temp files",
        ["Toast.CacheAlreadyClean"] = "Cache is already clean",
        ["Toast.AutoBoostOn"] = "Auto free enabled (≥{0}%)",
        ["Toast.AutoBoostOff"] = "Auto free disabled",
        ["Toast.Boost.Hextech"] = "Hextech Surge · -{0}",
        ["Toast.Boost.StarWars"] = "Force Cleared · -{0}",
        ["Toast.Boost.Marvel"] = "Mjölnir Strike · -{0}",
        ["Toast.Boost.Hogwarts"] = "Scourgify! · -{0}",
        ["Toast.Boost.Evangelion"] = "Sync Restored · -{0}",
        ["Toast.Boost.Minecraft"] = "XP+ Freed · -{0}",
        ["Toast.Boost.Cyberpunk"] = "Netrun Purged · -{0}",
        ["Toast.Boost.Ghibli"] = "Forest Breeze · -{0}",
        ["Toast.Boost.Zelda"] = "Sheikah Pulse · -{0}",
        ["Toast.Boost.Sakura"] = "Sakura Drift · -{0}",

        // Detail Popup Header & Chart
        ["Popup.MemoryTitle"] = "RAM {0}%",
        ["Popup.SubStats"] = "{0} / {1} GB  ·  CPU {2}%",
        ["Popup.BoostBtn"] = "Free",
        ["Popup.BoostingBtn"] = "Freeing…",
        ["Popup.BoostDoneFreed"] = "✓ -{0}",
        ["Popup.BoostDoneOpt"] = "✓ Clean",
        ["Popup.Download"] = "Download",
        ["Popup.Upload"] = "Upload",
        ["Popup.ProcCount"] = "{0} procs",
        ["Popup.PinTooltip"] = "Pin panel open",
        ["Popup.ThemesTip"] = "Switch Theme",
        ["Popup.ThemesTitle"] = "Themes (14)",
        ["Popup.ThemeTip.Obsidian"] = "Obsidian",
        ["Popup.ThemeTip.Frost"] = "Frost",
        ["Popup.ThemeTip.Hud"] = "Cyber HUD",
        ["Popup.ThemeTip.Aurora"] = "Aurora",
        ["Popup.ThemeTip.Hextech"] = "LoL · Hextech",
        ["Popup.ThemeTip.StarWars"] = "Star Wars · Saber",
        ["Popup.ThemeTip.Marvel"] = "Marvel · Mjölnir",
        ["Popup.ThemeTip.Hogwarts"] = "Harry Potter · Magic",
        ["Popup.ThemeTip.Evangelion"] = "EVA · Unit-01",
        ["Popup.ThemeTip.Minecraft"] = "Minecraft · Diamond",
        ["Popup.ThemeTip.Cyberpunk"] = "Cyberpunk · 2077",
        ["Popup.ThemeTip.Ghibli"] = "Ghibli · Forest",
        ["Popup.ThemeTip.Zelda"] = "Zelda · Sheikah",
        ["Popup.ThemeTip.Sakura"] = "Kyoto · Sakura",

        // Tabs & Elevation Banner
        ["Tab.Memory"] = "Memory",
        ["Tab.Network"] = "Network",
        ["Banner.NeedAdmin"] = "Run as Admin to enable per-process live speed",
        ["Banner.Enable"] = "Enable",

        // Process Rows & Actions
        ["Proc.Loading"] = "Sampling processes & network…",
        ["Proc.EmptyNet"] = "No active network processes",
        ["Proc.EmptyMem"] = "No process data available",
        ["Proc.ConnCount"] = "{0} conns",
        ["Proc.Local"] = "Local",
        ["Proc.ActiveConns"] = "{0} active conns",
        ["Proc.NoActiveConns"] = "Idle",
        ["Proc.LocateTip"] = "Open file location",
        ["Proc.KillTip"] = "End process",
        ["Proc.ConfirmKill"] = "End?",
        ["Proc.ProtectedTip"] = "Protected core process",

        // Footer
        ["Footer.ClearCache"] = "Clear Cache",
        ["Footer.TaskMgr"] = "Task Manager",
        ["Footer.RefreshTip"] = "Refresh now",

        // Monitor / ETW status
        ["Net.Disconnected"] = "Offline",
        ["Net.Unknown"] = "Unknown",
        ["Etw.NotStarted"] = "Not started",
        ["Etw.NeedAdmin"] = "Admin required for per-process speed",
        ["Etw.Active"] = "ETW live per-process speed active",
        ["Etw.StartFailed"] = "ETW start failed ({0})",
        ["Etw.ProviderFailed"] = "ETW provider failed ({0})",
        ["Etw.OpenFailed"] = "ETW OpenTrace failed"
    };

    private static readonly Dictionary<string, string> Zh = new(StringComparer.Ordinal)
    {
        // App & Tray
        ["App.Title"] = "PulseOrb",
        ["Tray.TooltipIdle"] = "PulseOrb — 双击立即释放内存",
        ["Tray.TooltipMem"] = "PulseOrb — 内存 {0}%（双击释放）",
        ["Ball.Tooltip"] = "单击查看详情 · 双击释放内存",

        // Context / Tray Menu
        ["Menu.Boost"] = "释放内存",
        ["Menu.Details"] = "详情面板",
        ["Menu.ShowHide"] = "显示 / 隐藏悬浮球",
        ["Menu.CleanCache"] = "清理缓存",
        ["Menu.Mode"] = "形态",
        ["Menu.Mode.Capsule"] = "双联胶囊",
        ["Menu.Mode.Orb"] = "独立圆球",
        ["Menu.Mode.Pill"] = "极简条",
        ["Menu.Theme"] = "主题",
        ["Menu.Theme.Obsidian"] = "黑曜石",
        ["Menu.Theme.Frost"] = "冰川白",
        ["Menu.Theme.Hud"] = "仪表盘",
        ["Menu.Theme.Aurora"] = "极光",
        ["Menu.Theme.Hextech"] = "LoL · 海克斯",
        ["Menu.Theme.StarWars"] = "星战 · 光剑",
        ["Menu.Theme.Marvel"] = "漫威 · 雷神",
        ["Menu.Theme.Hogwarts"] = "哈利波特 · 魔法",
        ["Menu.Theme.Evangelion"] = "EVA · 初号机",
        ["Menu.Theme.Minecraft"] = "我的世界 · 钻石",
        ["Menu.Theme.Cyberpunk"] = "赛博朋克 · 2077",
        ["Menu.Theme.Ghibli"] = "宫崎骏 · 森林",
        ["Menu.Theme.Zelda"] = "塞尔达 · 希卡",
        ["Menu.Theme.Sakura"] = "京都 · 樱花",
        ["Menu.Language"] = "语言 / Language",
        ["Menu.Lang.Auto"] = "跟随系统",
        ["Menu.Lang.En"] = "English",
        ["Menu.Lang.Zh"] = "简体中文",
        ["Menu.TopMost"] = "始终置顶",
        ["Menu.EdgeDock"] = "贴边隐藏",
        ["Menu.LockPos"] = "锁定位置",
        ["Menu.AutoBoost"] = "高负载自动释放 (≥{0}%)",
        ["Menu.AutoStart"] = "开机启动",
        ["Menu.SoundFx"] = "主题音效",
        ["Menu.RunAsAdmin"] = "管理员模式",
        ["Menu.ResetPos"] = "重置位置",
        ["Menu.HideToTray"] = "收起到托盘",
        ["Menu.Exit"] = "退出",

        // Toast notifications
        ["Toast.Freed"] = "已释放 {0}",
        ["Toast.PercentDrop"] = "{0}% → {1}%",
        ["Toast.Optimized"] = "内存已优化 · {0}%",
        ["Toast.CleaningCache"] = "正在清理缓存...",
        ["Toast.CacheFreed"] = "已清理 {0} 缓存",
        ["Toast.CacheDeletedFiles"] = "已清理 {0} 项缓存",
        ["Toast.CacheAlreadyClean"] = "缓存已清空",
        ["Toast.AutoBoostOn"] = "≥{0}% 自动释放已启用",
        ["Toast.AutoBoostOff"] = "自动释放已关闭",
        ["Toast.Boost.Hextech"] = "海克斯超载 · -{0}",
        ["Toast.Boost.StarWars"] = "原力释放 · -{0}",
        ["Toast.Boost.Marvel"] = "雷霆释放 · -{0}",
        ["Toast.Boost.Hogwarts"] = "清理一新 · -{0}",
        ["Toast.Boost.Evangelion"] = "同步率提升 · -{0}",
        ["Toast.Boost.Minecraft"] = "附魔净化 · -{0}",
        ["Toast.Boost.Cyberpunk"] = "黑墙净化 · -{0}",
        ["Toast.Boost.Ghibli"] = "林风轻拂 · -{0}",
        ["Toast.Boost.Zelda"] = "希卡净化 · -{0}",
        ["Toast.Boost.Sakura"] = "樱落清风 · -{0}",

        // Detail Popup Header & Chart
        ["Popup.MemoryTitle"] = "内存 {0}%",
        ["Popup.SubStats"] = "{0} / {1} GB  ·  CPU {2}%",
        ["Popup.BoostBtn"] = "释放",
        ["Popup.BoostingBtn"] = "释放中…",
        ["Popup.BoostDoneFreed"] = "✓ -{0}",
        ["Popup.BoostDoneOpt"] = "✓ 已优化",
        ["Popup.Download"] = "下载",
        ["Popup.Upload"] = "上传",
        ["Popup.ProcCount"] = "{0} 进程",
        ["Popup.PinTooltip"] = "固定面板",
        ["Popup.ThemesTip"] = "切换主题",
        ["Popup.ThemesTitle"] = "主题皮肤 (14)",
        ["Popup.ThemeTip.Obsidian"] = "黑曜石",
        ["Popup.ThemeTip.Frost"] = "冰川白",
        ["Popup.ThemeTip.Hud"] = "仪表盘",
        ["Popup.ThemeTip.Aurora"] = "极光",
        ["Popup.ThemeTip.Hextech"] = "LoL · 海克斯",
        ["Popup.ThemeTip.StarWars"] = "星战 · 光剑",
        ["Popup.ThemeTip.Marvel"] = "漫威 · 雷神",
        ["Popup.ThemeTip.Hogwarts"] = "哈利波特 · 魔法",
        ["Popup.ThemeTip.Evangelion"] = "EVA · 初号机",
        ["Popup.ThemeTip.Minecraft"] = "我的世界 · 钻石",
        ["Popup.ThemeTip.Cyberpunk"] = "赛博朋克 · 2077",
        ["Popup.ThemeTip.Ghibli"] = "宫崎骏 · 森林",
        ["Popup.ThemeTip.Zelda"] = "塞尔达 · 希卡",
        ["Popup.ThemeTip.Sakura"] = "京都 · 樱花",

        // Tabs & Elevation Banner
        ["Tab.Memory"] = "内存",
        ["Tab.Network"] = "网络",
        ["Banner.NeedAdmin"] = "需管理员权限以显示单进程网速",
        ["Banner.Enable"] = "开启",

        // Process Rows & Actions
        ["Proc.Loading"] = "正在采集进程与网速…",
        ["Proc.EmptyNet"] = "暂无活跃联网进程",
        ["Proc.EmptyMem"] = "暂无进程数据",
        ["Proc.ConnCount"] = "{0} 连接",
        ["Proc.Local"] = "本地",
        ["Proc.ActiveConns"] = "{0} 个活跃连接",
        ["Proc.NoActiveConns"] = "无活跃连接",
        ["Proc.LocateTip"] = "打开文件所在位置",
        ["Proc.KillTip"] = "结束进程",
        ["Proc.ConfirmKill"] = "确认结束",
        ["Proc.ProtectedTip"] = "核心进程已受保护",

        // Footer
        ["Footer.ClearCache"] = "清缓存",
        ["Footer.TaskMgr"] = "任务管理器",
        ["Footer.RefreshTip"] = "刷新",

        // Monitor / ETW status
        ["Net.Disconnected"] = "未连接",
        ["Net.Unknown"] = "未知",
        ["Etw.NotStarted"] = "未启动",
        ["Etw.NeedAdmin"] = "需要管理员权限开启单进程网速",
        ["Etw.Active"] = "ETW 实时单进程网速已开启",
        ["Etw.StartFailed"] = "ETW 启动失败({0})",
        ["Etw.ProviderFailed"] = "ETW Provider 启用失败({0})",
        ["Etw.OpenFailed"] = "ETW OpenTrace 失败"
    };
}
