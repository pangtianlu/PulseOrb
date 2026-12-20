using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace SpeedBall.Services;

public enum BallDisplayMode
{
    Capsule = 0,     // 经典双联胶囊（动态水波球 + 实时网速）
    OrbOnly = 1,     // 极简悬浮水波球
    MiniPill = 2     // 超紧凑横条（内存% + 精简网速）
}

public sealed class AppSettings
{
    public double BallLeft { get; set; } = -1;
    public double BallTop { get; set; } = -1;
    public BallDisplayMode DisplayMode { get; set; } = BallDisplayMode.Capsule;
    public string ThemeName { get; set; } = "Obsidian"; // Obsidian | Frost | Hud | Aurora
    public string Language { get; set; } = "auto";      // auto | en | zh-CN
    public bool AlwaysOnTop { get; set; } = true;
    public bool AutoEdgeDock { get; set; } = true;      // 拖到屏幕边缘自动吸附半隐藏，鼠标靠近滑出
    public bool LockPosition { get; set; } = false;
    public bool AutoBoostEnabled { get; set; } = false;   // 内存超过阈值自动静默释放
    public int AutoBoostThreshold { get; set; } = 82;
    public bool SoundFxEnabled { get; set; } = true;      // 14 套主题专属合成微音效
    public double Opacity { get; set; } = 0.96;

    public List<string> WhitelistProcesses { get; set; } = new()
    {
        "explorer", "dwm", "csrss", "lsass", "svchost", "System",
        "360sd", "360rp", "360rps", "360tray", "ZhuDongFangYu",
        "clash-verge", "verge-mihomo", "tailscaled", "tailscale-ipn",
        "SpeedBall"
    };

    private static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "speedball-config.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppSettings>(json);
                if (cfg != null) return cfg;
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch { }
    }

    private const string RunRegPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "SpeedBallPure";
    private const string AutoStartTaskName = "SpeedBallPureAutoStart";

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegPath, false);
            var val = key?.GetValue(RunValueName) as string;
            if (!string.IsNullOrWhiteSpace(val)) return true;

            // 也检测是否存在提权自启计划任务
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Query /TN \"{AutoStartTaskName}\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
            p?.WaitForExit(1500);
            return p != null && p.ExitCode == 0;
        }
        catch { return false; }
    }

    public static void SetAutoStart(bool enabled)
    {
        try
        {
            var exePath = Environment.ProcessPath;
            using var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true);

            if (!enabled)
            {
                key?.DeleteValue(RunValueName, false);
                RunSchtasks($"/Delete /TN \"{AutoStartTaskName}\" /F");
                return;
            }

            if (string.IsNullOrWhiteSpace(exePath)) return;

            // 若当前具备管理员权限，优先注册 Highest 级登录计划任务（开机免 UAC 直接拥有单进程网速与深度清内存）
            if (BallWindow.IsProcessElevated())
            {
                key?.DeleteValue(RunValueName, false);
                if (RunSchtasks($"/Create /TN \"{AutoStartTaskName}\" /TR \"\\\"{exePath}\\\"\" /SC ONLOGON /RL HIGHEST /F") == 0)
                    return;
            }

            key?.SetValue(RunValueName, $"\"{exePath}\"");
        }
        catch { }
    }

    private static int RunSchtasks(string args)
    {
        try
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = args,
                CreateNoWindow = true,
                UseShellExecute = false
            });
            p?.WaitForExit(3000);
            return p?.ExitCode ?? -1;
        }
        catch { return -1; }
    }
}
