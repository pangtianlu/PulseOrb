using System.Windows;
using System.Windows.Media;
using WpfApplication = System.Windows.Application;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfFontWeight = System.Windows.FontWeight;
using WpfGeometry = System.Windows.Media.Geometry;

namespace SpeedBall.Themes;

public enum OrbVisualStyle
{
    LiquidGlass = 0, // 双层液态正弦水波 + 镜面月牙高光（暗夜黑曜石）
    MinimalRing = 1, // Apple 瓷白玻璃盘 + 超细刻度轨渐变圆弧（冰川极简白）
    HudRadar = 2,    // 极客 24 段高精刻度 + 实时旋转微光雷达（赛博仪表盘）
    AuroraGlow = 3,  // 深空紫黑底 + 柔雾呼吸极光双流光弧（深空极光紫）
    Hextech = 4,     // LoL 海克斯科技：古铜金符文环 + 电光青水晶核心
    StarWars = 5,    // 星球大战：绝地蓝 / 西斯红光剑对撞弧 + 银河刻度
    Marvel = 6,      // 漫威阿斯加德：雷神闪电电弧 + 英雄赤金微光
    Hogwarts = 7,    // 哈利波特霍格沃茨：鎏金魔法星盘 + 烛火暖光微粒
    Evangelion = 8,  // EVA 初号机：NERV 机甲六边形力场 + 荧光绿警戒刻度
    Minecraft = 9,   // 我的世界：像素方块阶梯环 + 附魔钻石青紫微光
    Cyberpunk = 10,  // 赛博朋克 2077：夜之城故障切割 HUD + 赛博黄洋红
    Ghibli = 11,     // 宫崎骏幽林秘境：晨露翠绿柔波 + 森林萤火虫微光
    Zelda = 12,      // 塞尔达希卡之石：圣庙发光蓝符文轨 + 海拉鲁王室金
    Sakura = 13      // 京都樱花：清透和纸粉盘 + 樱花渐变柔弧
}

public enum SparklineStyle
{
    SmoothArea = 0,  // 平滑贝塞尔多层渐变填充曲线
    CrispLine = 1,   // Apple 股市 / iStat 极简清爽双细线
    SteppedBar = 2   // 极客等宽柱状脉冲频谱
}

public sealed class ThemeDescriptor
{
    public string Id { get; init; } = "Obsidian";
    public string DisplayName { get; init; } = "Obsidian";
    public string SwatchHex { get; init; } = "#10B981";
    public string SwatchSecondaryHex { get; init; } = "#38BDF8";
    public string BoostIconKey { get; init; } = "IconRocket";
    public string ParticleStyle { get; init; } = "Spark";
    public OrbVisualStyle OrbStyle { get; init; } = OrbVisualStyle.LiquidGlass;
    public SparklineStyle ChartStyle { get; init; } = SparklineStyle.SmoothArea;
    public bool IsLight { get; init; }
}

public static class ThemeManager
{
    public static readonly IReadOnlyList<ThemeDescriptor> Presets = new[]
    {
        new ThemeDescriptor { Id = "Obsidian",   DisplayName = "暗夜黑曜石 · Liquid", SwatchHex = "#10B981", SwatchSecondaryHex = "#38BDF8", BoostIconKey = "IconRocket",       ParticleStyle = "Spark",     OrbStyle = OrbVisualStyle.LiquidGlass, ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "Frost",      DisplayName = "冰川极简白 · Ring",   SwatchHex = "#0284C7", SwatchSecondaryHex = "#38BDF8", BoostIconKey = "IconRocket",       ParticleStyle = "Spark",     OrbStyle = OrbVisualStyle.MinimalRing, ChartStyle = SparklineStyle.CrispLine,  IsLight = true  },
        new ThemeDescriptor { Id = "Hud",        DisplayName = "赛博仪表盘 · HUD",    SwatchHex = "#22D3EE", SwatchSecondaryHex = "#38E8B5", BoostIconKey = "IconRocket",       ParticleStyle = "Spark",     OrbStyle = OrbVisualStyle.HudRadar,    ChartStyle = SparklineStyle.SteppedBar, IsLight = false },
        new ThemeDescriptor { Id = "Aurora",     DisplayName = "深空极光紫 · Aurora", SwatchHex = "#A78BFA", SwatchSecondaryHex = "#EC4899", BoostIconKey = "IconRocket",       ParticleStyle = "Spark",     OrbStyle = OrbVisualStyle.AuroraGlow,  ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "Hextech",    DisplayName = "LoL · 海克斯科技",    SwatchHex = "#C89B3C", SwatchSecondaryHex = "#0AC8B9", BoostIconKey = "IconHextech",      ParticleStyle = "Hex",       OrbStyle = OrbVisualStyle.Hextech,     ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "StarWars",   DisplayName = "星球大战 · 光剑",     SwatchHex = "#38BDF8", SwatchSecondaryHex = "#EF4444", BoostIconKey = "IconLightsaber",   ParticleStyle = "Plasma",    OrbStyle = OrbVisualStyle.StarWars,    ChartStyle = SparklineStyle.CrispLine,  IsLight = false },
        new ThemeDescriptor { Id = "Marvel",     DisplayName = "漫威 · 阿斯加德",     SwatchHex = "#E11D48", SwatchSecondaryHex = "#38BDF8", BoostIconKey = "IconMjolnir",      ParticleStyle = "Lightning", OrbStyle = OrbVisualStyle.Marvel,      ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "Hogwarts",   DisplayName = "哈利波特 · 霍格沃茨", SwatchHex = "#D97706", SwatchSecondaryHex = "#991B1B", BoostIconKey = "IconWand",         ParticleStyle = "Star",      OrbStyle = OrbVisualStyle.Hogwarts,    ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "Evangelion", DisplayName = "EVA · 初号机",        SwatchHex = "#9333EA", SwatchSecondaryHex = "#84CC16", BoostIconKey = "IconLonginus",     ParticleStyle = "Hex",       OrbStyle = OrbVisualStyle.Evangelion,  ChartStyle = SparklineStyle.SteppedBar, IsLight = false },
        new ThemeDescriptor { Id = "Minecraft",  DisplayName = "我的世界 · 钻石",     SwatchHex = "#2DD4BF", SwatchSecondaryHex = "#22C55E", BoostIconKey = "IconDiamondSword", ParticleStyle = "Pixel",     OrbStyle = OrbVisualStyle.Minecraft,   ChartStyle = SparklineStyle.SteppedBar, IsLight = false },
        new ThemeDescriptor { Id = "Cyberpunk",  DisplayName = "赛博朋克 · 2077",     SwatchHex = "#FACC15", SwatchSecondaryHex = "#F43F5E", BoostIconKey = "IconKatana",       ParticleStyle = "Glitch",    OrbStyle = OrbVisualStyle.Cyberpunk,   ChartStyle = SparklineStyle.SteppedBar, IsLight = false },
        new ThemeDescriptor { Id = "Ghibli",     DisplayName = "宫崎骏 · 幽林秘境",   SwatchHex = "#4ADE80", SwatchSecondaryHex = "#FBBF24", BoostIconKey = "IconLeaf",         ParticleStyle = "Firefly",   OrbStyle = OrbVisualStyle.Ghibli,      ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "Zelda",      DisplayName = "塞尔达 · 希卡之石",   SwatchHex = "#38BDF8", SwatchSecondaryHex = "#EAB308", BoostIconKey = "IconTriforce",     ParticleStyle = "Rune",      OrbStyle = OrbVisualStyle.Zelda,       ChartStyle = SparklineStyle.CrispLine,  IsLight = false },
        new ThemeDescriptor { Id = "Sakura",     DisplayName = "京都樱花 · 和风",     SwatchHex = "#EC4899", SwatchSecondaryHex = "#F43F5E", BoostIconKey = "IconSakura",       ParticleStyle = "Petal",     OrbStyle = OrbVisualStyle.Sakura,      ChartStyle = SparklineStyle.CrispLine,  IsLight = true  }
    };

    public static ThemeDescriptor Current { get; private set; } = Presets[0];
    public static event Action<ThemeDescriptor>? ThemeChanged;

    public static void ApplyTheme(string themeId)
    {
        var desc = Presets.FirstOrDefault(p => string.Equals(p.Id, themeId, StringComparison.OrdinalIgnoreCase)) ?? Presets[0];
        Current = desc;
        var app = WpfApplication.Current;
        if (app == null) return;
        var res = app.Resources;

        switch (desc.Id)
        {
            case "Frost":
                // macOS Sonoma / iStat Light：清透冷瓷白底座 + 纯白浮起卡片 + 1px 细腻冷灰描边 + WCAG AA+ 对比度
                SetBrush(res, "SurfaceGlass", "#F5FFFFFF");
                SetBrush(res, "SurfacePanel", "#F8F1F4F9");
                SetBrush(res, "SurfaceCard", "#FFFFFFFF");
                SetBrush(res, "SurfaceCardAlt", "#FFEBF0F7");
                SetBrush(res, "SurfaceHover", "#FFE0E8F3");
                SetBrush(res, "BorderPrimary", "#2B0F172A");
                SetBrush(res, "BorderSubtle", "#1C0F172A");
                SetBrush(res, "BorderInnerGlow", "#EBFFFFFF");
                SetBrush(res, "TextPrimary", "#FF0B1220");
                SetBrush(res, "TextSecondary", "#FF475569");
                SetBrush(res, "TextMuted", "#FF64748B");
                SetBrush(res, "OrbCoreBg", "#FFF6F9FC");
                SetBrush(res, "OrbTextBrush", "#FF0B1220");
                SetBrush(res, "MenuBg", "#FDFFFFFF");
                SetBrush(res, "MenuHover", "#140F172A");
                SetBrush(res, "DownAccent", "#FF0277BD");
                SetBrush(res, "UpAccent", "#FF047857");
                SetBrush(res, "BrandAccent", "#FF0284C7");
                SetBrush(res, "BrandAccentSoft", "#160284C7");
                SetBrush(res, "AccentGlowBrush", "#440284C7");
                SetBrush(res, "ToastBg", "#F50F172A");
                SetBrush(res, "ToastText", "#FFF8FAFC");
                SetBrush(res, "BarTrack", "#180F172A");
                SetBrush(res, "ActionDanger", "#FFDC2626");
                SetBrush(res, "ActionDangerBg", "#18DC2626");
                SetGradient(res, "CapsuleBg", "#F8FFFFFF", "#F1EDF2F8");
                SetGradient(res, "BoostBtnBg", "#FF0F172A", "#FF1E293B");
                SetFont(res, "UiFont", "Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Segoe UI Variable Display, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.SemiBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Medium);
                SetRadius(res, "CapsuleRadius", 26);
                SetRadius(res, "PanelRadius", 18);
                SetRadius(res, "CardRadius", 12);
                SetThickness(res, "CapsuleBorderWidth", 1);
                SetThickness(res, "PanelBorderThickness", 1);
                break;

            case "Hud":
                // 极客航空终端 HUD：深邃冷碳底 + 电光青-翡翠双色战术渐变框 + 精密等宽字体
                SetBrush(res, "SurfaceGlass", "#F0090E17");
                SetBrush(res, "SurfacePanel", "#F8070B12");
                SetBrush(res, "SurfaceCard", "#FF0D1420");
                SetBrush(res, "SurfaceCardAlt", "#FF141E30");
                SetBrush(res, "SurfaceHover", "#FF1B2940");
                SetGradient(res, "BorderPrimary", "#7822D3EE", "#5838E8B5");
                SetBrush(res, "BorderSubtle", "#1E38BDF8");
                SetBrush(res, "BorderInnerGlow", "#4067E8F9");
                SetBrush(res, "TextPrimary", "#FFF0F9FF");
                SetBrush(res, "TextSecondary", "#FF94B4C9");
                SetBrush(res, "TextMuted", "#FF5D788E");
                SetBrush(res, "OrbCoreBg", "#FF060A11");
                SetBrush(res, "OrbTextBrush", "#FFF0F9FF");
                SetBrush(res, "MenuBg", "#FC090F1A");
                SetBrush(res, "MenuHover", "#1E22D3EE");
                SetBrush(res, "DownAccent", "#FF22D3EE");
                SetBrush(res, "UpAccent", "#FF38E8B5");
                SetBrush(res, "BrandAccent", "#FF22D3EE");
                SetBrush(res, "BrandAccentSoft", "#1C22D3EE");
                SetBrush(res, "AccentGlowBrush", "#7022D3EE");
                SetBrush(res, "ToastBg", "#F8080D16");
                SetBrush(res, "ToastText", "#FFA5F3FC");
                SetBrush(res, "BarTrack", "#2022D3EE");
                SetBrush(res, "ActionDanger", "#FFFB7185");
                SetBrush(res, "ActionDangerBg", "#24FB7185");
                SetGradient(res, "CapsuleBg", "#F40B121F", "#F0070B12");
                SetGradient(res, "BoostBtnBg", "#FF0E7490", "#FF0891B2");
                SetFont(res, "UiFont", "Bahnschrift, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Cascadia Mono, Bahnschrift");
                SetFont(res, "MonoFont", "Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.Bold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Bold);
                SetRadius(res, "CapsuleRadius", 12);
                SetRadius(res, "PanelRadius", 10);
                SetRadius(res, "CardRadius", 7);
                SetThickness(res, "CapsuleBorderWidth", 1.2);
                SetThickness(res, "PanelBorderThickness", 1.1);
                break;

            case "Aurora":
                // 深空极光液态：丝绒深空紫黑层次 + 薰衣草-极光粉柔光渐变边框 + 柔润大圆角
                SetBrush(res, "SurfaceGlass", "#EE130F24");
                SetBrush(res, "SurfacePanel", "#F70F0C1D");
                SetBrush(res, "SurfaceCard", "#FF17132A");
                SetBrush(res, "SurfaceCardAlt", "#FF211B3B");
                SetBrush(res, "SurfaceHover", "#FF2B234D");
                SetGradient(res, "BorderPrimary", "#6EA78BFA", "#5EF472B6");
                SetBrush(res, "BorderSubtle", "#20C4B5FD");
                SetBrush(res, "BorderInnerGlow", "#52DDD6FE");
                SetBrush(res, "TextPrimary", "#FFF6F4FF");
                SetBrush(res, "TextSecondary", "#FFB4A9D6");
                SetBrush(res, "TextMuted", "#FF7F73A4");
                SetBrush(res, "OrbCoreBg", "#FF0B0817");
                SetBrush(res, "OrbTextBrush", "#FFFFFFFF");
                SetBrush(res, "MenuBg", "#FC141026");
                SetBrush(res, "MenuHover", "#24A78BFA");
                SetBrush(res, "DownAccent", "#FF818CF8");
                SetBrush(res, "UpAccent", "#FF34D399");
                SetBrush(res, "BrandAccent", "#FFA78BFA");
                SetBrush(res, "BrandAccentSoft", "#248B5CF6");
                SetBrush(res, "AccentGlowBrush", "#6EA78BFA");
                SetBrush(res, "ToastBg", "#F7130F26");
                SetBrush(res, "ToastText", "#FFE9D5FF");
                SetBrush(res, "BarTrack", "#22A78BFA");
                SetBrush(res, "ActionDanger", "#FFFB7185");
                SetBrush(res, "ActionDangerBg", "#24FB7185");
                SetGradient(res, "CapsuleBg", "#F2191430", "#EE0E0B1C");
                SetGradient(res, "BoostBtnBg", "#FF6D28D9", "#FFDB2777");
                SetFont(res, "UiFont", "Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.SemiBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.SemiBold);
                SetRadius(res, "CapsuleRadius", 30);
                SetRadius(res, "PanelRadius", 20);
                SetRadius(res, "CardRadius", 14);
                SetThickness(res, "CapsuleBorderWidth", 1.2);
                SetThickness(res, "PanelBorderThickness", 1.1);
                break;

            case "Hextech":
                // LoL 海克斯科技：深皮尔特沃夫蓝黑底 + 古铜金→香槟金→海克斯青金属渐变框 + 华贵古典魔导字族
                SetBrush(res, "SurfaceGlass", "#F00B1628");
                SetBrush(res, "SurfacePanel", "#F8091322");
                SetBrush(res, "SurfaceCard", "#FF101E33");
                SetBrush(res, "SurfaceCardAlt", "#FF172942");
                SetBrush(res, "SurfaceHover", "#FF1E3554");
                SetGradient3(res, "BorderPrimary", "#C8C89B3C", "#E0F3DF9B", "#BA0AC8B9");
                SetBrush(res, "BorderSubtle", "#30C89B3C");
                SetBrush(res, "BorderInnerGlow", "#580AC8B9");
                SetBrush(res, "TextPrimary", "#FFF0E6D2");
                SetBrush(res, "TextSecondary", "#FFA8B4C6");
                SetBrush(res, "TextMuted", "#FF6D7E96");
                SetBrush(res, "OrbCoreBg", "#FF060D18");
                SetBrush(res, "OrbTextBrush", "#FFF5ECDA");
                SetBrush(res, "MenuBg", "#FC0A1526");
                SetBrush(res, "MenuHover", "#24C89B3C");
                SetBrush(res, "DownAccent", "#FF0AC8B9");
                SetBrush(res, "UpAccent", "#FFD4A94E");
                SetBrush(res, "BrandAccent", "#FFC89B3C");
                SetBrush(res, "BrandAccentSoft", "#24C89B3C");
                SetBrush(res, "AccentGlowBrush", "#88C89B3C");
                SetBrush(res, "ToastBg", "#F8091322");
                SetBrush(res, "ToastText", "#FF5EEAD4");
                SetBrush(res, "BarTrack", "#220AC8B9");
                SetBrush(res, "ActionDanger", "#FFF87171");
                SetBrush(res, "ActionDangerBg", "#24EF4444");
                SetGradient(res, "CapsuleBg", "#F40E1C31", "#F0081120");
                SetGradient(res, "BoostBtnBg", "#FF8F6A20", "#FFB3862D");
                SetFont(res, "UiFont", "Cambria, Georgia, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Cambria, Georgia, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Bahnschrift, Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.Bold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.SemiBold);
                SetRadius(res, "CapsuleRadius", 14);
                SetRadius(res, "PanelRadius", 10);
                SetRadius(res, "CardRadius", 7);
                SetThickness(res, "CapsuleBorderWidth", 1.6);
                SetThickness(res, "PanelBorderThickness", 1.4);
                break;

            case "StarWars":
                // 星球大战 · 光剑：银河深炭黑 + 冷冽钛银→绝地光剑蓝渐变细框 + 科幻精密等宽数字
                SetBrush(res, "SurfaceGlass", "#F00A0D14");
                SetBrush(res, "SurfacePanel", "#F8080A0F");
                SetBrush(res, "SurfaceCard", "#FF10141E");
                SetBrush(res, "SurfaceCardAlt", "#FF181E2C");
                SetBrush(res, "SurfaceHover", "#FF21293B");
                SetGradient(res, "BorderPrimary", "#88CBD5E1", "#C038BDF8");
                SetBrush(res, "BorderSubtle", "#2294A3B8");
                SetBrush(res, "BorderInnerGlow", "#5838BDF8");
                SetBrush(res, "TextPrimary", "#FFF1F5F9");
                SetBrush(res, "TextSecondary", "#FF94A3B8");
                SetBrush(res, "TextMuted", "#FF64748B");
                SetBrush(res, "OrbCoreBg", "#FF05070B");
                SetBrush(res, "OrbTextBrush", "#FFF8FAFC");
                SetBrush(res, "MenuBg", "#FC0B0E16");
                SetBrush(res, "MenuHover", "#2238BDF8");
                SetBrush(res, "DownAccent", "#FF38BDF8");
                SetBrush(res, "UpAccent", "#FFEF4444");
                SetBrush(res, "BrandAccent", "#FF38BDF8");
                SetBrush(res, "BrandAccentSoft", "#2238BDF8");
                SetBrush(res, "AccentGlowBrush", "#7A38BDF8");
                SetBrush(res, "ToastBg", "#F8080A0F");
                SetBrush(res, "ToastText", "#FF7DD3FC");
                SetBrush(res, "BarTrack", "#20CBD5E1");
                SetBrush(res, "ActionDanger", "#FFEF4444");
                SetBrush(res, "ActionDangerBg", "#26EF4444");
                SetGradient(res, "CapsuleBg", "#F40E131D", "#F007090E");
                SetGradient(res, "BoostBtnBg", "#FF0369A1", "#FF0284C7");
                SetFont(res, "UiFont", "Bahnschrift, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Cascadia Mono, Bahnschrift");
                SetFont(res, "MonoFont", "Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.Bold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Bold);
                SetRadius(res, "CapsuleRadius", 14);
                SetRadius(res, "PanelRadius", 10);
                SetRadius(res, "CardRadius", 7);
                SetThickness(res, "CapsuleBorderWidth", 1.2);
                SetThickness(res, "PanelBorderThickness", 1.1);
                break;

            case "Marvel":
                // 漫威 · 阿斯加德：深钢蓝黑 + 阿斯加德赤金→雷神电光蓝金属雷霆渐变框 + 硬朗宽肩 Bahnschrift
                SetBrush(res, "SurfaceGlass", "#F0101626");
                SetBrush(res, "SurfacePanel", "#F80E1320");
                SetBrush(res, "SurfaceCard", "#FF151C2F");
                SetBrush(res, "SurfaceCardAlt", "#FF1D263E");
                SetBrush(res, "SurfaceHover", "#FF263250");
                SetGradient3(res, "BorderPrimary", "#C0E11D48", "#CCF59E0B", "#C838BDF8");
                SetBrush(res, "BorderSubtle", "#2838BDF8");
                SetBrush(res, "BorderInnerGlow", "#5638BDF8");
                SetBrush(res, "TextPrimary", "#FFF5F7FC");
                SetBrush(res, "TextSecondary", "#FFA0AEC5");
                SetBrush(res, "TextMuted", "#FF6B7A96");
                SetBrush(res, "OrbCoreBg", "#FF090D17");
                SetBrush(res, "OrbTextBrush", "#FFFFFFFF");
                SetBrush(res, "MenuBg", "#FC111728");
                SetBrush(res, "MenuHover", "#22E11D48");
                SetBrush(res, "DownAccent", "#FF38BDF8");
                SetBrush(res, "UpAccent", "#FFF59E0B");
                SetBrush(res, "BrandAccent", "#FFE11D48");
                SetBrush(res, "BrandAccentSoft", "#24E11D48");
                SetBrush(res, "AccentGlowBrush", "#7EE11D48");
                SetBrush(res, "ToastBg", "#F80E1320");
                SetBrush(res, "ToastText", "#FF7DD3FC");
                SetBrush(res, "BarTrack", "#2238BDF8");
                SetBrush(res, "ActionDanger", "#FFFB7185");
                SetBrush(res, "ActionDangerBg", "#26E11D48");
                SetGradient(res, "CapsuleBg", "#F4151D30", "#F00B101C");
                SetGradient(res, "BoostBtnBg", "#FFBE123C", "#FFE11D48");
                SetFont(res, "UiFont", "Bahnschrift, Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Bahnschrift, Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Bahnschrift, Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.ExtraBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Bold);
                SetRadius(res, "CapsuleRadius", 16);
                SetRadius(res, "PanelRadius", 12);
                SetRadius(res, "CardRadius", 8);
                SetThickness(res, "CapsuleBorderWidth", 1.5);
                SetThickness(res, "PanelBorderThickness", 1.4);
                break;

            case "Hogwarts":
                // 哈利波特 · 霍格沃茨：礼堂夜幕暖棕黑 + 鎏金→暗古铜魔法卷轴渐变金框 + 古典衬线书页数字
                SetBrush(res, "SurfaceGlass", "#F01B1416");
                SetBrush(res, "SurfacePanel", "#F8161012");
                SetBrush(res, "SurfaceCard", "#FF21181B");
                SetBrush(res, "SurfaceCardAlt", "#FF2C2024");
                SetBrush(res, "SurfaceHover", "#FF38292E");
                SetGradient(res, "BorderPrimary", "#D4EAB308", "#A6854D0E");
                SetBrush(res, "BorderSubtle", "#2AD97706");
                SetBrush(res, "BorderInnerGlow", "#4AFDE047");
                SetBrush(res, "TextPrimary", "#FFFAF5E8");
                SetBrush(res, "TextSecondary", "#FFC9BA9E");
                SetBrush(res, "TextMuted", "#FF8E7E66");
                SetBrush(res, "OrbCoreBg", "#FF100B0D");
                SetBrush(res, "OrbTextBrush", "#FFFAF5E8");
                SetBrush(res, "MenuBg", "#FC1A1315");
                SetBrush(res, "MenuHover", "#24D97706");
                SetBrush(res, "DownAccent", "#FFEAB308");
                SetBrush(res, "UpAccent", "#FFE05252");
                SetBrush(res, "BrandAccent", "#FFD97706");
                SetBrush(res, "BrandAccentSoft", "#26D97706");
                SetBrush(res, "AccentGlowBrush", "#7CEAB308");
                SetBrush(res, "ToastBg", "#F8181113");
                SetBrush(res, "ToastText", "#FFFDE68A");
                SetBrush(res, "BarTrack", "#22EAB308");
                SetBrush(res, "ActionDanger", "#FFF87171");
                SetBrush(res, "ActionDangerBg", "#26B91C1C");
                SetGradient(res, "CapsuleBg", "#F420171A", "#F0130D0F");
                SetGradient(res, "BoostBtnBg", "#FF991B1B", "#FFB45309");
                SetFont(res, "UiFont", "Georgia, Cambria, KaiTi, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Georgia, Cambria, KaiTi, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Georgia, Cambria, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.Bold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.SemiBold);
                SetRadius(res, "CapsuleRadius", 22);
                SetRadius(res, "PanelRadius", 15);
                SetRadius(res, "CardRadius", 10);
                SetThickness(res, "CapsuleBorderWidth", 1.5);
                SetThickness(res, "PanelBorderThickness", 1.4);
                break;

            case "Evangelion":
                // EVA 初号机 · NERV：深紫黑装甲底 + 初号机紫→荧光绿→警戒橙三色机甲渐变粗框 + 硬核 Bahnschrift 机械数字
                SetBrush(res, "SurfaceGlass", "#F0160D26");
                SetBrush(res, "SurfacePanel", "#F8120A1E");
                SetBrush(res, "SurfaceCard", "#FF1B102D");
                SetBrush(res, "SurfaceCardAlt", "#FF25163D");
                SetBrush(res, "SurfaceHover", "#FF301D4F");
                SetGradient3(res, "BorderPrimary", "#CC9333EA", "#DC84CC16", "#CCF97316");
                SetBrush(res, "BorderSubtle", "#2E9333EA");
                SetBrush(res, "BorderInnerGlow", "#54A3E635");
                SetBrush(res, "TextPrimary", "#FFF5F3FF");
                SetBrush(res, "TextSecondary", "#FFB8A6D4");
                SetBrush(res, "TextMuted", "#FF7E6A9E");
                SetBrush(res, "OrbCoreBg", "#FF0C0615");
                SetBrush(res, "OrbTextBrush", "#FFF5F3FF");
                SetBrush(res, "MenuBg", "#FC150C24");
                SetBrush(res, "MenuHover", "#2484CC16");
                SetBrush(res, "DownAccent", "#FF84CC16");
                SetBrush(res, "UpAccent", "#FFF97316");
                SetBrush(res, "BrandAccent", "#FFA855F7");
                SetBrush(res, "BrandAccentSoft", "#289333EA");
                SetBrush(res, "AccentGlowBrush", "#8884CC16");
                SetBrush(res, "ToastBg", "#F8120A1E");
                SetBrush(res, "ToastText", "#FFBEF264");
                SetBrush(res, "BarTrack", "#2484CC16");
                SetBrush(res, "ActionDanger", "#FFF97316");
                SetBrush(res, "ActionDangerBg", "#28F97316");
                SetGradient(res, "CapsuleBg", "#F41A0F2C", "#F010081B");
                SetGradient(res, "BoostBtnBg", "#FF6B21A8", "#FF7E22CE");
                SetFont(res, "UiFont", "Bahnschrift, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Bahnschrift, Cascadia Mono, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Bahnschrift, Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.ExtraBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Bold);
                SetRadius(res, "CapsuleRadius", 8);
                SetRadius(res, "PanelRadius", 8);
                SetRadius(res, "CardRadius", 5);
                SetThickness(res, "CapsuleBorderWidth", 1.8);
                SetThickness(res, "PanelBorderThickness", 1.6);
                break;

            case "Minecraft":
                // 我的世界 · 附魔钻石：深板岩黑 + 硬朗像素 2px 钻石青-绿宝石双阶边框 + 全程粗等宽像素感字体
                SetBrush(res, "SurfaceGlass", "#F2171B20");
                SetBrush(res, "SurfacePanel", "#F813161A");
                SetBrush(res, "SurfaceCard", "#FF1B2026");
                SetBrush(res, "SurfaceCardAlt", "#FF242B33");
                SetBrush(res, "SurfaceHover", "#FF2D3640");
                SetGradient(res, "BorderPrimary", "#D82DD4BF", "#CC22C55E");
                SetBrush(res, "BorderSubtle", "#2EA855F7");
                SetBrush(res, "BorderInnerGlow", "#4AA855F7");
                SetBrush(res, "TextPrimary", "#FFF1F5F9");
                SetBrush(res, "TextSecondary", "#FFA0AEC0");
                SetBrush(res, "TextMuted", "#FF6B7787");
                SetBrush(res, "OrbCoreBg", "#FF0D1014");
                SetBrush(res, "OrbTextBrush", "#FFF8FAFC");
                SetBrush(res, "MenuBg", "#FC161A1F");
                SetBrush(res, "MenuHover", "#222DD4BF");
                SetBrush(res, "DownAccent", "#FF2DD4BF");
                SetBrush(res, "UpAccent", "#FF22C55E");
                SetBrush(res, "BrandAccent", "#FF2DD4BF");
                SetBrush(res, "BrandAccentSoft", "#222DD4BF");
                SetBrush(res, "AccentGlowBrush", "#822DD4BF");
                SetBrush(res, "ToastBg", "#F813161A");
                SetBrush(res, "ToastText", "#FF99F6E4");
                SetBrush(res, "BarTrack", "#222DD4BF");
                SetBrush(res, "ActionDanger", "#FFF87171");
                SetBrush(res, "ActionDangerBg", "#24EF4444");
                SetGradient(res, "CapsuleBg", "#F41B2027", "#F0111418");
                SetGradient(res, "BoostBtnBg", "#FF0F766E", "#FF15803D");
                SetFont(res, "UiFont", "Consolas, Cascadia Mono, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Consolas, Cascadia Mono, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Consolas, Cascadia Mono");
                SetFontWeight(res, "OrbNumWeight", FontWeights.ExtraBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Bold);
                SetRadius(res, "CapsuleRadius", 4);
                SetRadius(res, "PanelRadius", 4);
                SetRadius(res, "CardRadius", 3);
                SetThickness(res, "CapsuleBorderWidth", 2.0);
                SetThickness(res, "PanelBorderThickness", 2.0);
                break;

            case "Cyberpunk":
                // 赛博朋克 2077 · 夜之城：暗夜底 + 招牌赛博亮黄→霓虹洋红高对比渐变粗框 + 锋利小倒角
                SetBrush(res, "SurfaceGlass", "#F0110E1B");
                SetBrush(res, "SurfacePanel", "#F80D0B14");
                SetBrush(res, "SurfaceCard", "#FF161222");
                SetBrush(res, "SurfaceCardAlt", "#FF201A31");
                SetBrush(res, "SurfaceHover", "#FF2B2342");
                SetGradient(res, "BorderPrimary", "#E4FACC15", "#DCF43F5E");
                SetBrush(res, "BorderSubtle", "#2CF43F5E");
                SetBrush(res, "BorderInnerGlow", "#5006B6D4");
                SetBrush(res, "TextPrimary", "#FFFEFCE8");
                SetBrush(res, "TextSecondary", "#FFB4ACC9");
                SetBrush(res, "TextMuted", "#FF7A7194");
                SetBrush(res, "OrbCoreBg", "#FF08060E");
                SetBrush(res, "OrbTextBrush", "#FFFEF08A");
                SetBrush(res, "MenuBg", "#FC110E1B");
                SetBrush(res, "MenuHover", "#24FACC15");
                SetBrush(res, "DownAccent", "#FF06B6D4");
                SetBrush(res, "UpAccent", "#FFFACC15");
                SetBrush(res, "BrandAccent", "#FFFACC15");
                SetBrush(res, "BrandAccentSoft", "#24FACC15");
                SetBrush(res, "AccentGlowBrush", "#90FACC15");
                SetBrush(res, "ToastBg", "#F80D0B14");
                SetBrush(res, "ToastText", "#FFFDE047");
                SetBrush(res, "BarTrack", "#24F43F5E");
                SetBrush(res, "ActionDanger", "#FFF43F5E");
                SetBrush(res, "ActionDangerBg", "#28F43F5E");
                SetGradient(res, "CapsuleBg", "#F4151121", "#F00B0912");
                SetGradient(res, "BoostBtnBg", "#FFBE123C", "#FFE11D48");
                SetFont(res, "UiFont", "Bahnschrift, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Bahnschrift, Cascadia Mono, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Cascadia Mono, Bahnschrift, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.ExtraBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Bold);
                SetRadius(res, "CapsuleRadius", 8);
                SetRadius(res, "PanelRadius", 8);
                SetRadius(res, "CardRadius", 5);
                SetThickness(res, "CapsuleBorderWidth", 1.8);
                SetThickness(res, "PanelBorderThickness", 1.6);
                break;

            case "Ghibli":
                // 宫崎骏 · 幽林秘境：松影暖深绿 + 温润晨露翠绿→暖羊皮金细框 + 温和圆润 Trebuchet MS 字体
                SetBrush(res, "SurfaceGlass", "#EE14211C");
                SetBrush(res, "SurfacePanel", "#F7111B17");
                SetBrush(res, "SurfaceCard", "#FF182620");
                SetBrush(res, "SurfaceCardAlt", "#FF20322A");
                SetBrush(res, "SurfaceHover", "#FF294036");
                SetGradient(res, "BorderPrimary", "#7E4ADE80", "#6EFBBF24");
                SetBrush(res, "BorderSubtle", "#1E86EFAC");
                SetBrush(res, "BorderInnerGlow", "#48FDE68A");
                SetBrush(res, "TextPrimary", "#FFF5F2E8");
                SetBrush(res, "TextSecondary", "#FFA9BEB1");
                SetBrush(res, "TextMuted", "#FF708B7B");
                SetBrush(res, "OrbCoreBg", "#FF0B1310");
                SetBrush(res, "OrbTextBrush", "#FFF5F2E8");
                SetBrush(res, "MenuBg", "#FC14201B");
                SetBrush(res, "MenuHover", "#204ADE80");
                SetBrush(res, "DownAccent", "#FF4ADE80");
                SetBrush(res, "UpAccent", "#FFFBBF24");
                SetBrush(res, "BrandAccent", "#FF4ADE80");
                SetBrush(res, "BrandAccentSoft", "#224ADE80");
                SetBrush(res, "AccentGlowBrush", "#684ADE80");
                SetBrush(res, "ToastBg", "#F7111B17");
                SetBrush(res, "ToastText", "#FFBBF7D0");
                SetBrush(res, "BarTrack", "#204ADE80");
                SetBrush(res, "ActionDanger", "#FFFB923C");
                SetBrush(res, "ActionDangerBg", "#24FB923C");
                SetGradient(res, "CapsuleBg", "#F2182620", "#EE0F1915");
                SetGradient(res, "BoostBtnBg", "#FF15803D", "#FF16A34A");
                SetFont(res, "UiFont", "Trebuchet MS, Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Trebuchet MS, Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Trebuchet MS, Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.SemiBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Medium);
                SetRadius(res, "CapsuleRadius", 28);
                SetRadius(res, "PanelRadius", 20);
                SetRadius(res, "CardRadius", 14);
                SetThickness(res, "CapsuleBorderWidth", 1.2);
                SetThickness(res, "PanelBorderThickness", 1.1);
                break;

            case "Zelda":
                // 塞尔达 · 希卡之石：古老石板深蓝灰 + 希卡圣庙蓝→海拉鲁王室金古遗迹渐变细框 + 典雅 Cambria 字体
                SetBrush(res, "SurfaceGlass", "#F0131A26");
                SetBrush(res, "SurfacePanel", "#F8101620");
                SetBrush(res, "SurfaceCard", "#FF17202E");
                SetBrush(res, "SurfaceCardAlt", "#FF1F2B3D");
                SetBrush(res, "SurfaceHover", "#FF28374E");
                SetGradient(res, "BorderPrimary", "#C438BDF8", "#B8EAB308");
                SetBrush(res, "BorderSubtle", "#28EAB308");
                SetBrush(res, "BorderInnerGlow", "#4E7DD3FC");
                SetBrush(res, "TextPrimary", "#FFF3F6FB");
                SetBrush(res, "TextSecondary", "#FFA2B3C8");
                SetBrush(res, "TextMuted", "#FF6B7F97");
                SetBrush(res, "OrbCoreBg", "#FF0A0F17");
                SetBrush(res, "OrbTextBrush", "#FFF5F9FF");
                SetBrush(res, "MenuBg", "#FC121924");
                SetBrush(res, "MenuHover", "#2238BDF8");
                SetBrush(res, "DownAccent", "#FF38BDF8");
                SetBrush(res, "UpAccent", "#FFEAB308");
                SetBrush(res, "BrandAccent", "#FF38BDF8");
                SetBrush(res, "BrandAccentSoft", "#2238BDF8");
                SetBrush(res, "AccentGlowBrush", "#7838BDF8");
                SetBrush(res, "ToastBg", "#F8101620");
                SetBrush(res, "ToastText", "#FFBAE6FD");
                SetBrush(res, "BarTrack", "#2038BDF8");
                SetBrush(res, "ActionDanger", "#FFFB7185");
                SetBrush(res, "ActionDangerBg", "#24FB7185");
                SetGradient(res, "CapsuleBg", "#F4161F2D", "#F00E141D");
                SetGradient(res, "BoostBtnBg", "#FF0369A1", "#FF0284C7");
                SetFont(res, "UiFont", "Cambria, Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Cambria, Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Cascadia Mono, Cambria, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.Bold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.SemiBold);
                SetRadius(res, "CapsuleRadius", 16);
                SetRadius(res, "PanelRadius", 13);
                SetRadius(res, "CardRadius", 9);
                SetThickness(res, "CapsuleBorderWidth", 1.5);
                SetThickness(res, "PanelBorderThickness", 1.4);
                break;

            case "Sakura":
                // 京都樱花 · 和风浅粉：通透樱花和纸浅色主题 + 樱花粉→浅绯红极细柔光渐变边框 + 优雅轻盈衬线
                SetBrush(res, "SurfaceGlass", "#F4FFF7F9");
                SetBrush(res, "SurfacePanel", "#FBFDF4F7");
                SetBrush(res, "SurfaceCard", "#FFFFFFFF");
                SetBrush(res, "SurfaceCardAlt", "#FFFCECF2");
                SetBrush(res, "SurfaceHover", "#FFF7DCE7");
                SetGradient(res, "BorderPrimary", "#68EC4899", "#5CF43F5E");
                SetBrush(res, "BorderSubtle", "#1E9D174D");
                SetBrush(res, "BorderInnerGlow", "#EEFFFFFF");
                SetBrush(res, "TextPrimary", "#FF241620");
                SetBrush(res, "TextSecondary", "#FF7B5B6E");
                SetBrush(res, "TextMuted", "#FF8F7082");
                SetBrush(res, "OrbCoreBg", "#FFFFF0F5");
                SetBrush(res, "OrbTextBrush", "#FF241620");
                SetBrush(res, "MenuBg", "#FDFFFAFC");
                SetBrush(res, "MenuHover", "#1AEC4899");
                SetBrush(res, "DownAccent", "#FFDB2777");
                SetBrush(res, "UpAccent", "#FFE11D48");
                SetBrush(res, "BrandAccent", "#FFDB2777");
                SetBrush(res, "BrandAccentSoft", "#1AEC4899");
                SetBrush(res, "AccentGlowBrush", "#52EC4899");
                SetBrush(res, "ToastBg", "#F5241620");
                SetBrush(res, "ToastText", "#FFFFF1F5");
                SetBrush(res, "BarTrack", "#1EBE185D");
                SetBrush(res, "ActionDanger", "#FFE11D48");
                SetBrush(res, "ActionDangerBg", "#18E11D48");
                SetGradient(res, "CapsuleBg", "#F8FFFBFD", "#F2FCECF2");
                SetGradient(res, "BoostBtnBg", "#FFBE185D", "#FFDB2777");
                SetFont(res, "UiFont", "Georgia, Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Georgia, Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Georgia, Segoe UI Variable Display, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.SemiBold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.Medium);
                SetRadius(res, "CapsuleRadius", 28);
                SetRadius(res, "PanelRadius", 20);
                SetRadius(res, "CardRadius", 12);
                SetThickness(res, "CapsuleBorderWidth", 1.2);
                SetThickness(res, "PanelBorderThickness", 1.1);
                break;

            default:
                // 默认 Obsidian：Linear / Raycast 高级中性冷曜石灰黑，严格拉开四级表面深度与精致翡翠点缀
                SetBrush(res, "SurfaceGlass", "#EE11141B");
                SetBrush(res, "SurfacePanel", "#F70E1015");
                SetBrush(res, "SurfaceCard", "#FF161922");
                SetBrush(res, "SurfaceCardAlt", "#FF1E2330");
                SetBrush(res, "SurfaceHover", "#FF262C3B");
                SetBrush(res, "BorderPrimary", "#28FFFFFF");
                SetBrush(res, "BorderSubtle", "#13FFFFFF");
                SetBrush(res, "BorderInnerGlow", "#3CFFFFFF");
                SetBrush(res, "TextPrimary", "#FFF4F6FA");
                SetBrush(res, "TextSecondary", "#FF9BA3B5");
                SetBrush(res, "TextMuted", "#FF6C7588");
                SetBrush(res, "OrbCoreBg", "#FF0A0D12");
                SetBrush(res, "OrbTextBrush", "#FFFFFFFF");
                SetBrush(res, "MenuBg", "#FC141821");
                SetBrush(res, "MenuHover", "#1AFFFFFF");
                SetBrush(res, "DownAccent", "#FF38BDF8");
                SetBrush(res, "UpAccent", "#FF34D399");
                SetBrush(res, "BrandAccent", "#FF10B981");
                SetBrush(res, "BrandAccentSoft", "#2210B981");
                SetBrush(res, "AccentGlowBrush", "#6610B981");
                SetBrush(res, "ToastBg", "#F8121620");
                SetBrush(res, "ToastText", "#FF6EE7B7");
                SetBrush(res, "BarTrack", "#16FFFFFF");
                SetBrush(res, "ActionDanger", "#FFF87171");
                SetBrush(res, "ActionDangerBg", "#20EF4444");
                SetGradient(res, "CapsuleBg", "#F2181C26", "#EE10131A");
                SetGradient(res, "BoostBtnBg", "#FF059669", "#FF10B981");
                SetFont(res, "UiFont", "Segoe UI Variable Text, Microsoft YaHei UI");
                SetFont(res, "DisplayFont", "Segoe UI Variable Display, Microsoft YaHei UI");
                SetFont(res, "MonoFont", "Cascadia Mono, Consolas");
                SetFontWeight(res, "OrbNumWeight", FontWeights.Bold);
                SetFontWeight(res, "SpeedNumWeight", FontWeights.SemiBold);
                SetRadius(res, "CapsuleRadius", 26);
                SetRadius(res, "PanelRadius", 16);
                SetRadius(res, "CardRadius", 11);
                SetThickness(res, "CapsuleBorderWidth", 1);
                SetThickness(res, "PanelBorderThickness", 1);
                break;
        }

        // 同步主题专属加速图标与辉光色
        if (res[desc.BoostIconKey] is WpfGeometry boostIcon)
            res["CurrentBoostIcon"] = boostIcon;
        else if (res["IconRocket"] is WpfGeometry fallbackIcon)
            res["CurrentBoostIcon"] = fallbackIcon;

        var glowColor = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(desc.SwatchHex);
        res["BoostGlowColor"] = glowColor;

        ThemeChanged?.Invoke(desc);
    }

    public static string NextThemeId(string currentId)
    {
        for (int i = 0; i < Presets.Count; i++)
        {
            if (string.Equals(Presets[i].Id, currentId, StringComparison.OrdinalIgnoreCase))
                return Presets[(i + 1) % Presets.Count].Id;
        }
        return Presets[0].Id;
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }

    private static void SetGradient(ResourceDictionary res, string key, string hexStart, string hexEnd)
    {
        var c1 = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hexStart);
        var c2 = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hexEnd);
        var brush = new LinearGradientBrush(c1, c2, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        brush.Freeze();
        res[key] = brush;
    }

    private static void SetGradient3(ResourceDictionary res, string key, string hex0, string hexMid, string hex1)
    {
        var c0 = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex0);
        var cm = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hexMid);
        var c1 = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex1);
        var stops = new GradientStopCollection
        {
            new GradientStop(c0, 0.0),
            new GradientStop(cm, 0.5),
            new GradientStop(c1, 1.0)
        };
        var brush = new LinearGradientBrush(stops, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        brush.Freeze();
        res[key] = brush;
    }

    private static void SetFont(ResourceDictionary res, string key, string fontSpec)
    {
        res[key] = new WpfFontFamily(fontSpec);
    }

    private static void SetFontWeight(ResourceDictionary res, string key, WpfFontWeight weight)
    {
        res[key] = weight;
    }

    private static void SetRadius(ResourceDictionary res, string key, double r)
    {
        res[key] = new CornerRadius(r);
    }

    private static void SetThickness(ResourceDictionary res, string key, double t)
    {
        res[key] = new Thickness(t);
    }
}
