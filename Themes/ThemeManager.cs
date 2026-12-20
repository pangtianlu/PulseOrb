using System.Windows;
using System.Windows.Media;
using WpfApplication = System.Windows.Application;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace SpeedBall.Themes;

public enum OrbVisualStyle
{
    LiquidGlass = 0, // 双层液态正弦水波 + 镜面月牙高光（暗夜黑曜石）
    MinimalRing = 1, // Apple 瓷白玻璃盘 + 超细刻度轨渐变圆弧（冰川极简白）
    HudRadar = 2,    // 极客 24 段高精刻度 + 实时旋转微光雷达（赛博仪表盘）
    AuroraGlow = 3   // 深空紫黑底 + 柔雾呼吸极光双流光弧（深空极光紫）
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
    public string DisplayName { get; init; } = "暗夜黑曜石";
    public OrbVisualStyle OrbStyle { get; init; } = OrbVisualStyle.LiquidGlass;
    public SparklineStyle ChartStyle { get; init; } = SparklineStyle.SmoothArea;
    public bool IsLight { get; init; }
}

public static class ThemeManager
{
    public static readonly IReadOnlyList<ThemeDescriptor> Presets = new[]
    {
        new ThemeDescriptor { Id = "Obsidian", DisplayName = "暗夜黑曜石 · Liquid", OrbStyle = OrbVisualStyle.LiquidGlass, ChartStyle = SparklineStyle.SmoothArea, IsLight = false },
        new ThemeDescriptor { Id = "Frost",    DisplayName = "冰川极简白 · Ring",   OrbStyle = OrbVisualStyle.MinimalRing, ChartStyle = SparklineStyle.CrispLine,  IsLight = true  },
        new ThemeDescriptor { Id = "Hud",      DisplayName = "赛博仪表盘 · HUD",    OrbStyle = OrbVisualStyle.HudRadar,    ChartStyle = SparklineStyle.SteppedBar, IsLight = false },
        new ThemeDescriptor { Id = "Aurora",   DisplayName = "深空极光紫 · Aurora", OrbStyle = OrbVisualStyle.AuroraGlow,  ChartStyle = SparklineStyle.SmoothArea, IsLight = false }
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
                SetRadius(res, "CapsuleRadius", 26);
                SetRadius(res, "PanelRadius", 18);
                SetRadius(res, "CardRadius", 12);
                SetThickness(res, "CapsuleBorderWidth", 1);
                break;

            case "Hud":
                // 极客航空终端 HUD：深邃冷碳底 + 克制锐利电光青 1px 描边 + 清白主文与冷银青辅文，绝不刺眼发糊
                SetBrush(res, "SurfaceGlass", "#F0090E17");
                SetBrush(res, "SurfacePanel", "#F8070B12");
                SetBrush(res, "SurfaceCard", "#FF0D1420");
                SetBrush(res, "SurfaceCardAlt", "#FF141E30");
                SetBrush(res, "SurfaceHover", "#FF1B2940");
                SetBrush(res, "BorderPrimary", "#4822D3EE");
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
                SetRadius(res, "CapsuleRadius", 12);
                SetRadius(res, "PanelRadius", 10);
                SetRadius(res, "CardRadius", 7);
                SetThickness(res, "CapsuleBorderWidth", 1.1);
                break;

            case "Aurora":
                // 深空极光液态：丝绒深空紫黑层次 + 柔雾薰衣草微光描边 + 星白主文与冷银紫辅文
                SetBrush(res, "SurfaceGlass", "#EE130F24");
                SetBrush(res, "SurfacePanel", "#F70F0C1D");
                SetBrush(res, "SurfaceCard", "#FF17132A");
                SetBrush(res, "SurfaceCardAlt", "#FF211B3B");
                SetBrush(res, "SurfaceHover", "#FF2B234D");
                SetBrush(res, "BorderPrimary", "#44A78BFA");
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
                SetRadius(res, "CapsuleRadius", 30);
                SetRadius(res, "PanelRadius", 20);
                SetRadius(res, "CardRadius", 14);
                SetThickness(res, "CapsuleBorderWidth", 1.1);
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
                SetRadius(res, "CapsuleRadius", 26);
                SetRadius(res, "PanelRadius", 16);
                SetRadius(res, "CardRadius", 11);
                SetThickness(res, "CapsuleBorderWidth", 1);
                break;
        }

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

    private static void SetFont(ResourceDictionary res, string key, string fontSpec)
    {
        res[key] = new WpfFontFamily(fontSpec);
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
