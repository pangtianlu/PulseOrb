using System.Collections.Concurrent;
using System.IO;
using System.Media;

namespace SpeedBall.Services;

/// <summary>
/// 零依赖纯内存 PCM WAV 主题微音效合成服务。
/// 每次首次触发某个主题时在内存中实时合成 16-bit 44.1kHz 单声道 WAV 并缓存，
/// 后续播放零重复计算、全异步执行、任何音频设备或播放异常均静默兜底。
/// </summary>
public static class ThemeSoundService
{
    private const int SampleRate = 44100;
    private const double TwoPi = Math.PI * 2.0;
    private const double MaxPeakAmplitude = 0.14;

    private static readonly ConcurrentDictionary<string, byte[]> WavCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 按主题异步播放极短促、低音量的专属释放微音效。
    /// </summary>
    /// <param name="themeId">主题标识（大小写不敏感，未知值回退至 Obsidian 默认水滴音）。</param>
    /// <param name="enabled">是否启用音效；为 <c>false</c> 时直接返回。</param>
    public static void PlayBoostSound(string? themeId, bool enabled)
    {
        if (!enabled)
        {
            return;
        }

        string key = NormalizeThemeKey(themeId);

        try
        {
            _ = Task.Run(() =>
            {
                try
                {
                    byte[] wavBytes = WavCache.GetOrAdd(key, SynthesizeThemeWav);
                    using var stream = new MemoryStream(wavBytes, writable: false);
                    using var player = new SoundPlayer(stream);
                    player.PlaySync();
                }
                catch
                {
                    // 音频设备不可用、服务被禁用或并发中断时静默兜底，绝不影响主流程
                }
            });
        }
        catch
        {
            // 静默兜底
        }
    }

    private static string NormalizeThemeKey(string? themeId)
    {
        if (string.IsNullOrWhiteSpace(themeId))
        {
            return "Obsidian";
        }

        return themeId.Trim().ToLowerInvariant() switch
        {
            "marvel" => "Marvel",
            "starwars" => "StarWars",
            "hogwarts" => "Hogwarts",
            "minecraft" => "Minecraft",
            "hextech" => "Hextech",
            "evangelion" => "Evangelion",
            "cyberpunk" => "Cyberpunk",
            "ghibli" => "Ghibli",
            "zelda" => "Zelda",
            "sakura" => "Sakura",
            "hud" => "Hud",
            "aurora" => "Aurora",
            "frost" => "Frost",
            _ => "Obsidian"
        };
    }

    private static byte[] SynthesizeThemeWav(string canonicalThemeId)
    {
        return canonicalThemeId switch
        {
            "Marvel" => SynthesizeMarvel(),
            "StarWars" => SynthesizeStarWars(),
            "Hogwarts" => SynthesizeHogwarts(),
            "Minecraft" => SynthesizeMinecraft(),
            "Hextech" => SynthesizeHextech(),
            "Evangelion" => SynthesizeEvangelion(),
            "Cyberpunk" => SynthesizeCyberpunk(),
            "Ghibli" => SynthesizeGhibli(),
            "Zelda" => SynthesizeZelda(),
            "Sakura" => SynthesizeSakura(),
            "Hud" => SynthesizeHud(),
            "Aurora" => SynthesizeAurora(),
            "Frost" => SynthesizeFrost(),
            _ => SynthesizeObsidian()
        };
    }

    // -------------------------------------------------------------------------
    // 14 套主题专属微音效合成器（时长 185ms ~ 340ms，峰值振幅严格 <= 0.14）
    // -------------------------------------------------------------------------

    /// <summary>
    /// Marvel（雷神）：低频短雷鸣（95Hz→48Hz 扫频 + 轻微低通雷声纹理）+ 清脆高频电弧微颤（1400Hz FM/AM 调制）。
    /// </summary>
    private static byte[] SynthesizeMarvel()
    {
        double[] buf = CreateBuffer(310);

        // 1) 低频雷鸣主扫频：95Hz -> 48Hz（附加柔和二次谐波确保笔记本扬声器也可感知低频重量）
        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 310,
            freqAtProgress: p => ExpLerp(95.0, 48.0, Math.Pow(p, 0.72)),
            gain: 1.00,
            attackMs: 8,
            decayRate: 5.2,
            tailFadeMs: 42,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.24 * Math.Sin(2.0 * phase) * Math.Exp(-6.0 * t)
                + 0.08 * Math.Sin(3.0 * phase) * Math.Exp(-11.0 * t));

        // 2) 低通滤波雷声空气冲击感（固定种子确定性噪声，低截止柔和不刺耳）
        AddFilteredNoise(
            buf,
            startMs: 0,
            durationMs: 155,
            gain: 0.26,
            attackMs: 4,
            decayRate: 18.0,
            tailFadeMs: 28,
            lowPassAlpha: 0.055,
            highPassAlpha: 0.0,
            seed: 0x54484F52);

        // 3) 1400Hz 高频电弧微颤（56Hz FM 频偏 + 68Hz AM 颤音）
        AddPitchSweep(
            buf,
            startMs: 18,
            durationMs: 198,
            freqAtProgress: p =>
            {
                double t = p * 0.198;
                return 1400.0 + 185.0 * Math.Sin(TwoPi * 56.0 * t);
            },
            gain: 0.34,
            attackMs: 3,
            decayRate: 11.5,
            tailFadeMs: 30,
            waveFunc: (phase, t) =>
            {
                double tremolo = 0.58 + 0.42 * Math.Sin(TwoPi * 68.0 * t);
                return (Math.Sin(phase) + 0.20 * Math.Sin(2.0 * phase) * Math.Exp(-14.0 * t)) * tremolo;
            });

        return FinalizeAndEncodeWav(buf, targetPeak: 0.135);
    }

    /// <summary>
    /// StarWars（星战光剑）：经典光剑点火升频嗡鸣（140Hz→360Hz 叠加奇次谐波与微失谐双振拍频）。
    /// </summary>
    private static byte[] SynthesizeStarWars()
    {
        double[] buf = CreateBuffer(320);

        // 1) 点火瞬间极轻等离子体气流瞬态
        AddFilteredNoise(
            buf,
            startMs: 0,
            durationMs: 56,
            gain: 0.18,
            attackMs: 3,
            decayRate: 44.0,
            tailFadeMs: 16,
            lowPassAlpha: 0.32,
            highPassAlpha: 0.07,
            seed: 0x53414252);

        // 2) 主光剑升频嗡鸣：140Hz -> 360Hz（前 160ms 点火上扬，后 160ms 稳定微沉至 332Hz），叠 3/5 奇次谐波
        Func<double, double> saberFreq = p =>
        {
            if (p < 0.50)
            {
                return ExpLerp(140.0, 360.0, SmoothStep(p / 0.50));
            }
            return ExpLerp(360.0, 332.0, (p - 0.50) / 0.50);
        };

        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 320,
            freqAtProgress: saberFreq,
            gain: 0.85,
            attackMs: 10,
            decayRate: 4.5,
            tailFadeMs: 60,
            waveFunc: (phase, _) =>
                Math.Sin(phase)
                + 0.30 * Math.Sin(3.0 * phase)
                + 0.12 * Math.Sin(5.0 * phase));

        // 3) 微失谐（+4.2Hz）副振子产生标志性光剑律动拍频
        AddPitchSweep(
            buf,
            startMs: 6,
            durationMs: 314,
            freqAtProgress: p => saberFreq(p) + 4.2,
            gain: 0.45,
            attackMs: 14,
            decayRate: 4.8,
            tailFadeMs: 60,
            waveFunc: (phase, _) =>
                Math.Sin(phase)
                + 0.22 * Math.Sin(3.0 * phase));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.130);
    }

    /// <summary>
    /// Hogwarts（哈利波特魔法）：清灵魔法风铃琶音（C6 → E6 → G6 → B6 柔正弦泛音）。
    /// </summary>
    private static byte[] SynthesizeHogwarts()
    {
        double[] buf = CreateBuffer(340);

        (double startMs, double durMs, double freqHz, double gain)[] notes =
        {
            (0,   185, 1046.50, 0.78), // C6
            (56,  190, 1318.51, 0.86), // E6
            (112, 195, 1567.98, 0.94), // G6
            (168, 172, 1975.53, 1.00)  // B6
        };

        foreach (var note in notes)
        {
            AddPitchSweep(
                buf,
                startMs: note.startMs,
                durationMs: note.durMs,
                freqAtProgress: p => note.freqHz * (1.0 + 0.003 * Math.Sin(TwoPi * 5.8 * p * note.durMs / 1000.0)),
                gain: note.gain,
                attackMs: 4,
                decayRate: 11.0,
                tailFadeMs: 36,
                waveFunc: (phase, t) =>
                    Math.Sin(phase)
                    + 0.18 * Math.Sin(2.0 * phase) * Math.Exp(-14.0 * t)
                    + 0.06 * Math.Sin(3.0 * phase) * Math.Exp(-24.0 * t));
        }

        return FinalizeAndEncodeWav(buf, targetPeak: 0.105);
    }

    /// <summary>
    /// Minecraft（我的世界）：经典 8-bit 像素方波经验球跳音（E5 → A5 → C#6 清脆带限短方波）。
    /// </summary>
    private static byte[] SynthesizeMinecraft()
    {
        double[] buf = CreateBuffer(260);

        AddNote(buf, startMs: 0,   durationMs: 76,  freqHz: 659.25,  gain: 0.82, attackMs: 2.5, decayRate: 16.0, tailFadeMs: 14, waveFunc: (p, _) => BandLimitedSquare(p)); // E5
        AddNote(buf, startMs: 70,  durationMs: 80,  freqHz: 880.00,  gain: 0.90, attackMs: 2.5, decayRate: 15.0, tailFadeMs: 14, waveFunc: (p, _) => BandLimitedSquare(p)); // A5
        AddNote(buf, startMs: 140, durationMs: 120, freqHz: 1108.73, gain: 1.00, attackMs: 2.5, decayRate: 12.5, tailFadeMs: 24, waveFunc: (p, _) => BandLimitedSquare(p)); // C#6

        return FinalizeAndEncodeWav(buf, targetPeak: 0.100);
    }

    /// <summary>
    /// Hextech（LoL 海克斯）：水晶充能共鸣双音（520Hz + 780Hz 晶透泛音）。
    /// </summary>
    private static byte[] SynthesizeHextech()
    {
        double[] buf = CreateBuffer(310);

        // 基底水晶充能音（520Hz 轻微聚能锁频 + 高次晶体泛音）
        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 275,
            freqAtProgress: p => p < 0.10 ? ExpLerp(510.0, 520.0, p / 0.10) : 520.0,
            gain: 0.86,
            attackMs: 8,
            decayRate: 6.8,
            tailFadeMs: 45,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.24 * Math.Sin(2.0 * phase) * Math.Exp(-9.0 * t)
                + 0.10 * Math.Sin(3.0 * phase) * Math.Exp(-16.0 * t)
                + 0.05 * Math.Sin(5.0 * phase) * Math.Exp(-26.0 * t));

        // 纯五度共鸣水晶音（780Hz + 柔和奥术微闪颤音）
        AddNote(
            buf,
            startMs: 62,
            durationMs: 248,
            freqHz: 780.0,
            gain: 0.96,
            attackMs: 7,
            decayRate: 7.2,
            tailFadeMs: 50,
            waveFunc: (phase, t) =>
            {
                double shimmer = 0.88 + 0.12 * Math.Sin(TwoPi * 11.0 * t);
                return (Math.Sin(phase)
                        + 0.22 * Math.Sin(2.0 * phase) * Math.Exp(-10.0 * t)
                        + 0.08 * Math.Sin(3.0 * phase) * Math.Exp(-18.0 * t)) * shimmer;
            });

        return FinalizeAndEncodeWav(buf, targetPeak: 0.115);
    }

    /// <summary>
    /// Evangelion（EVA 初号机）：干脆机甲电子双短哔（880Hz → 1320Hz 锐利三角波）。
    /// </summary>
    private static byte[] SynthesizeEvangelion()
    {
        double[] buf = CreateBuffer(215);

        AddNote(
            buf,
            startMs: 0,
            durationMs: 72,
            freqHz: 880.0,
            gain: 0.88,
            attackMs: 2.5,
            decayRate: 10.0,
            tailFadeMs: 16,
            waveFunc: (phase, _) => 0.85 * TriangleWave(phase) + 0.15 * Math.Sin(2.0 * phase));

        AddNote(
            buf,
            startMs: 98,
            durationMs: 117,
            freqHz: 1320.0,
            gain: 1.00,
            attackMs: 2.5,
            decayRate: 9.5,
            tailFadeMs: 24,
            waveFunc: (phase, _) => 0.85 * TriangleWave(phase) + 0.15 * Math.Sin(2.0 * phase));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.105);
    }

    /// <summary>
    /// Cyberpunk（赛博朋克 2077）：电子故障感下滑再上扬脉冲（620Hz→310Hz→980Hz）。
    /// </summary>
    private static byte[] SynthesizeCyberpunk()
    {
        double[] buf = CreateBuffer(275);

        // 相位连续三段式：0~115ms 下滑 620->310Hz（附带平滑故障微断续门控），115~215ms 疾速上扬 310->980Hz，215~275ms 锁定 980Hz
        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 275,
            freqAtProgress: p =>
            {
                if (p < 0.42)
                {
                    return ExpLerp(620.0, 310.0, p / 0.42);
                }
                if (p < 0.78)
                {
                    return ExpLerp(310.0, 980.0, (p - 0.42) / 0.36);
                }
                return 980.0;
            },
            gain: 0.92,
            attackMs: 4,
            decayRate: 3.6,
            tailFadeMs: 42,
            waveFunc: (phase, t) =>
            {
                // 前段轻度故障脉冲斩波（余弦包络无硬截断，不产生刺耳爆音）
                double glitchGate = t < 0.115 ? (0.68 + 0.32 * Math.Cos(TwoPi * 44.0 * t)) : 1.0;
                double body = Math.Sin(phase)
                            + 0.30 * Math.Sin(2.0 * phase)
                            + 0.15 * Math.Sin(3.0 * phase) * Math.Exp(-6.0 * t);
                return body * glitchGate;
            });

        // 尾段清亮神经链接确认泛音（980Hz）
        AddNote(
            buf,
            startMs: 192,
            durationMs: 83,
            freqHz: 980.0,
            gain: 0.28,
            attackMs: 4,
            decayRate: 18.0,
            tailFadeMs: 24,
            waveFunc: (phase, _) => Math.Sin(phase) + 0.16 * Math.Sin(2.0 * phase));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.115);
    }

    /// <summary>
    /// Ghibli（宫崎骏森林）：温润木琴/陶笛双音（F5 → A5 柔暖正弦）。
    /// </summary>
    private static byte[] SynthesizeGhibli()
    {
        double[] buf = CreateBuffer(300);

        // F5：木琴温润起音（含极短四倍频木条泛音）
        AddNote(
            buf,
            startMs: 0,
            durationMs: 170,
            freqHz: 698.46,
            gain: 0.90,
            attackMs: 7,
            decayRate: 9.5,
            tailFadeMs: 36,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.14 * Math.Sin(2.0 * phase) * Math.Exp(-18.0 * t)
                + 0.05 * Math.Sin(4.0 * phase) * Math.Exp(-55.0 * t));

        // A5：陶笛般柔和微颤延展尾音
        AddPitchSweep(
            buf,
            startMs: 102,
            durationMs: 198,
            freqAtProgress: p => 880.0 * (1.0 + 0.003 * Math.Sin(TwoPi * 5.2 * p * 0.198)),
            gain: 1.00,
            attackMs: 9,
            decayRate: 7.5,
            tailFadeMs: 46,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.12 * Math.Sin(2.0 * phase) * Math.Exp(-14.0 * t)
                + 0.04 * Math.Sin(4.0 * phase) * Math.Exp(-50.0 * t));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.120);
    }

    /// <summary>
    /// Zelda（塞尔达希卡）：古代神庙清亮三音阶（D6 → F#6 → A6 晶莹感）。
    /// </summary>
    private static byte[] SynthesizeZelda()
    {
        double[] buf = CreateBuffer(320);

        (double startMs, double durMs, double freqHz, double gain)[] notes =
        {
            (0,   155, 1174.66, 0.85), // D6
            (78,  165, 1479.98, 0.93), // F#6
            (156, 164, 1760.00, 1.00)  // A6
        };

        foreach (var note in notes)
        {
            AddNote(
                buf,
                startMs: note.startMs,
                durationMs: note.durMs,
                freqHz: note.freqHz,
                gain: note.gain,
                attackMs: 3.5,
                decayRate: 11.0,
                tailFadeMs: 36,
                waveFunc: (phase, t) =>
                    Math.Sin(phase)
                    + 0.20 * Math.Sin(2.0 * phase) * Math.Exp(-13.0 * t)
                    + 0.07 * Math.Sin(3.0 * phase) * Math.Exp(-25.0 * t));
        }

        // 末音下方叠加极轻 D5 古代石室温暖共鸣
        AddNote(
            buf,
            startMs: 156,
            durationMs: 164,
            freqHz: 587.33,
            gain: 0.20,
            attackMs: 8,
            decayRate: 9.0,
            tailFadeMs: 40,
            waveFunc: (phase, _) => Math.Sin(phase));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.105);
    }

    /// <summary>
    /// Sakura（京都樱花）：和风五声轻盈玻璃风铃（E6 → B6 极轻清脆尾音）。
    /// </summary>
    private static byte[] SynthesizeSakura()
    {
        double[] buf = CreateBuffer(330);

        // E6：轻盈风铃第一声（2.756x 真实玻璃钟微泛音极短衰减，营造清脆玻璃质感）
        AddNote(
            buf,
            startMs: 0,
            durationMs: 180,
            freqHz: 1318.51,
            gain: 0.85,
            attackMs: 3,
            decayRate: 13.0,
            tailFadeMs: 40,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.10 * Math.Sin(2.0 * phase) * Math.Exp(-16.0 * t)
                + 0.07 * Math.Sin(2.756 * phase) * Math.Exp(-42.0 * t));

        // B6：清透悠扬尾音
        AddNote(
            buf,
            startMs: 86,
            durationMs: 244,
            freqHz: 1975.53,
            gain: 0.95,
            attackMs: 3.5,
            decayRate: 9.5,
            tailFadeMs: 60,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.09 * Math.Sin(2.0 * phase) * Math.Exp(-15.0 * t)
                + 0.06 * Math.Sin(2.756 * phase) * Math.Exp(-45.0 * t));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.095);
    }

    /// <summary>
    /// Hud（赛博仪表盘）：精准雷达短滴声（1200Hz 极短脉冲 + 微弱声呐回波）。
    /// </summary>
    private static byte[] SynthesizeHud()
    {
        double[] buf = CreateBuffer(185);

        // 主脉冲：极短微锁频 1218Hz -> 1200Hz 带来精准航电锁定质感
        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 105,
            freqAtProgress: p => p < 0.10 ? ExpLerp(1218.0, 1200.0, p / 0.10) : 1200.0,
            gain: 1.00,
            attackMs: 2.5,
            decayRate: 22.0,
            tailFadeMs: 20,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.12 * Math.Sin(2.0 * phase) * Math.Exp(-45.0 * t));

        // 极轻雷达尾波反射
        AddNote(
            buf,
            startMs: 75,
            durationMs: 110,
            freqHz: 1200.0,
            gain: 0.22,
            attackMs: 4,
            decayRate: 20.0,
            tailFadeMs: 26,
            waveFunc: (phase, _) => Math.Sin(phase));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.105);
    }

    /// <summary>
    /// Aurora（深空极光紫）：空灵交错上扬和弦扫音（A4/E5/B5 -> B4/F#5/C#6 + F#6 极光光晕）。
    /// </summary>
    private static byte[] SynthesizeAurora()
    {
        double[] buf = CreateBuffer(340);

        AddPitchSweep(
            buf, startMs: 0, durationMs: 340,
            freqAtProgress: p => ExpLerp(440.00, 493.88, SmoothStep(p)),
            gain: 0.55, attackMs: 34, decayRate: 3.8, tailFadeMs: 95,
            waveFunc: (phase, _) => Math.Sin(phase));

        AddPitchSweep(
            buf, startMs: 18, durationMs: 322,
            freqAtProgress: p => ExpLerp(659.25, 739.99, SmoothStep(p)),
            gain: 0.50, attackMs: 36, decayRate: 4.0, tailFadeMs: 95,
            waveFunc: (phase, _) => Math.Sin(phase));

        AddPitchSweep(
            buf, startMs: 40, durationMs: 300,
            freqAtProgress: p => ExpLerp(987.77, 1108.73, SmoothStep(p)),
            gain: 0.40, attackMs: 38, decayRate: 4.5, tailFadeMs: 95,
            waveFunc: (phase, _) => Math.Sin(phase));

        AddNote(
            buf, startMs: 70, durationMs: 270,
            freqHz: 1479.98,
            gain: 0.22, attackMs: 42, decayRate: 5.5, tailFadeMs: 90,
            waveFunc: (phase, t) => Math.Sin(phase) * (0.85 + 0.15 * Math.Sin(TwoPi * 7.0 * t)));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.115);
    }

    /// <summary>
    /// Obsidian（默认）：类似 macOS / Fluent 的极克制液态水滴清响（540Hz→820Hz 柔滑正弦）。
    /// </summary>
    private static byte[] SynthesizeObsidian()
    {
        double[] buf = CreateBuffer(210);

        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 210,
            freqAtProgress: p =>
            {
                if (p < 0.48)
                {
                    double u = p / 0.48;
                    double curve = 1.0 - Math.Pow(1.0 - u, 2.2);
                    return ExpLerp(540.0, 820.0, curve);
                }
                return ExpLerp(820.0, 836.0, (p - 0.48) / 0.52);
            },
            gain: 1.00,
            attackMs: 4,
            decayRate: 13.5,
            tailFadeMs: 36,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.08 * Math.Sin(2.0 * phase) * Math.Exp(-18.0 * t));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.115);
    }

    /// <summary>
    /// Frost（冰川极简白）：同源极克制水滴清响（540Hz→820Hz），微添一缕冰透玻璃清辉。
    /// </summary>
    private static byte[] SynthesizeFrost()
    {
        double[] buf = CreateBuffer(200);

        AddPitchSweep(
            buf,
            startMs: 0,
            durationMs: 200,
            freqAtProgress: p =>
            {
                if (p < 0.48)
                {
                    double u = p / 0.48;
                    double curve = 1.0 - Math.Pow(1.0 - u, 2.2);
                    return ExpLerp(540.0, 820.0, curve);
                }
                return ExpLerp(820.0, 838.0, (p - 0.48) / 0.52);
            },
            gain: 1.00,
            attackMs: 3.5,
            decayRate: 14.5,
            tailFadeMs: 34,
            waveFunc: (phase, t) =>
                Math.Sin(phase)
                + 0.14 * Math.Sin(2.0 * phase) * Math.Exp(-16.0 * t)
                + 0.04 * Math.Sin(3.0 * phase) * Math.Exp(-32.0 * t));

        return FinalizeAndEncodeWav(buf, targetPeak: 0.110);
    }

    // -------------------------------------------------------------------------
    // DSP 合成原语（相位积分防失真、余弦包络防爆音、峰值硬限幅与 PCM WAV 封装）
    // -------------------------------------------------------------------------

    private static double[] CreateBuffer(int durationMs)
    {
        int sampleCount = Math.Max(1, (int)Math.Round(SampleRate * durationMs / 1000.0));
        return new double[sampleCount];
    }

    private static void AddNote(
        double[] buffer,
        double startMs,
        double durationMs,
        double freqHz,
        double gain,
        double attackMs,
        double decayRate,
        double tailFadeMs,
        Func<double, double, double> waveFunc)
    {
        AddPitchSweep(
            buffer,
            startMs,
            durationMs,
            _ => freqHz,
            gain,
            attackMs,
            decayRate,
            tailFadeMs,
            waveFunc);
    }

    private static void AddPitchSweep(
        double[] buffer,
        double startMs,
        double durationMs,
        Func<double, double> freqAtProgress,
        double gain,
        double attackMs,
        double decayRate,
        double tailFadeMs,
        Func<double, double, double> waveFunc)
    {
        int startIndex = Math.Max(0, (int)Math.Round(SampleRate * startMs / 1000.0));
        int length = Math.Max(1, (int)Math.Round(SampleRate * durationMs / 1000.0));
        int endIndex = Math.Min(buffer.Length, startIndex + length);

        double durationSec = length / (double)SampleRate;
        double attackSec = attackMs / 1000.0;
        double tailFadeSec = tailFadeMs / 1000.0;
        double invLength = length > 1 ? 1.0 / (length - 1) : 1.0;

        double phase = 0.0;
        for (int i = startIndex; i < endIndex; i++)
        {
            int localIndex = i - startIndex;
            double localTime = localIndex / (double)SampleRate;
            double progress = localIndex * invLength;

            double freq = freqAtProgress(progress);
            double env = ComputeEnvelope(localTime, durationSec, attackSec, decayRate, tailFadeSec);
            buffer[i] += waveFunc(phase, localTime) * env * gain;

            phase += TwoPi * freq / SampleRate;
        }
    }

    private static void AddFilteredNoise(
        double[] buffer,
        double startMs,
        double durationMs,
        double gain,
        double attackMs,
        double decayRate,
        double tailFadeMs,
        double lowPassAlpha,
        double highPassAlpha,
        uint seed)
    {
        int startIndex = Math.Max(0, (int)Math.Round(SampleRate * startMs / 1000.0));
        int length = Math.Max(1, (int)Math.Round(SampleRate * durationMs / 1000.0));
        int endIndex = Math.Min(buffer.Length, startIndex + length);

        double durationSec = length / (double)SampleRate;
        double attackSec = attackMs / 1000.0;
        double tailFadeSec = tailFadeMs / 1000.0;

        uint state = seed == 0 ? 0x12345678u : seed;
        double lpFast = 0.0;
        double lpSlow = 0.0;

        for (int i = startIndex; i < endIndex; i++)
        {
            // 确定性 Xorshift32 白噪声 [-1, 1]
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            double white = (state / (double)uint.MaxValue) * 2.0 - 1.0;

            lpFast += lowPassAlpha * (white - lpFast);
            double filtered;
            if (highPassAlpha > 0.0)
            {
                lpSlow += highPassAlpha * (white - lpSlow);
                filtered = lpFast - lpSlow;
            }
            else
            {
                filtered = lpFast;
            }

            double localTime = (i - startIndex) / (double)SampleRate;
            double env = ComputeEnvelope(localTime, durationSec, attackSec, decayRate, tailFadeSec);
            buffer[i] += filtered * env * gain;
        }
    }

    private static double ComputeEnvelope(
        double localTime,
        double durationSec,
        double attackSec,
        double decayRate,
        double tailFadeSec)
    {
        double attack = attackSec > 0.0 && localTime < attackSec
            ? 0.5 * (1.0 - Math.Cos(Math.PI * localTime / attackSec))
            : 1.0;

        double decay = decayRate > 0.0
            ? Math.Exp(-decayRate * Math.Max(0.0, localTime - attackSec * 0.5))
            : 1.0;

        double remaining = durationSec - localTime;
        double release = tailFadeSec > 0.0 && remaining < tailFadeSec
            ? (remaining <= 0.0 ? 0.0 : 0.5 * (1.0 - Math.Cos(Math.PI * remaining / tailFadeSec)))
            : 1.0;

        return attack * decay * release;
    }

    private static double BandLimitedSquare(double phase)
    {
        // 仅叠加至 7 次奇次谐波，保留纯正 8-bit 像素方波韵味且完全避免混叠毛刺
        return 0.78 * (Math.Sin(phase)
                     + (1.0 / 3.0) * Math.Sin(3.0 * phase)
                     + (1.0 / 5.0) * Math.Sin(5.0 * phase)
                     + (1.0 / 7.0) * Math.Sin(7.0 * phase));
    }

    private static double TriangleWave(double phase)
    {
        return (2.0 / Math.PI) * Math.Asin(Math.Sin(phase));
    }

    private static double ExpLerp(double from, double to, double t)
    {
        double clamped = Math.Clamp(t, 0.0, 1.0);
        return from * Math.Pow(to / from, clamped);
    }

    private static double SmoothStep(double t)
    {
        double x = Math.Clamp(t, 0.0, 1.0);
        return x * x * (3.0 - 2.0 * x);
    }

    private static byte[] FinalizeAndEncodeWav(double[] samples, double targetPeak)
    {
        int count = samples.Length;

        // 1) 去除微小直流偏置
        double sum = 0.0;
        for (int i = 0; i < count; i++)
        {
            sum += samples[i];
        }
        double mean = sum / count;
        for (int i = 0; i < count; i++)
        {
            samples[i] -= mean;
        }

        // 2) 全局首尾余弦柔化护栏（确保首末采样严格归零，彻底杜绝任何起止爆音）
        int fadeInSamples = Math.Min(count / 4, (int)Math.Round(SampleRate * 0.003));
        for (int i = 0; i < fadeInSamples; i++)
        {
            double gain = 0.5 * (1.0 - Math.Cos(Math.PI * i / fadeInSamples));
            samples[i] *= gain;
        }

        int fadeOutSamples = Math.Min(count / 3, (int)Math.Round(SampleRate * 0.008));
        for (int i = 0; i < fadeOutSamples; i++)
        {
            int idx = count - 1 - i;
            double gain = 0.5 * (1.0 - Math.Cos(Math.PI * i / fadeOutSamples));
            samples[idx] *= gain;
        }

        // 3) 严格峰值归一化（始终不超过 0.14）
        double maxAbs = 0.0;
        for (int i = 0; i < count; i++)
        {
            double abs = Math.Abs(samples[i]);
            if (abs > maxAbs)
            {
                maxAbs = abs;
            }
        }

        double clampedPeak = Math.Clamp(targetPeak, 0.01, MaxPeakAmplitude);
        double scale = maxAbs > 1e-9 ? clampedPeak / maxAbs : 0.0;

        // 4) 写入标准 44 字节 RIFF/WAVE 16-bit 44.1kHz 单声道 PCM 头 + 采样数据
        int dataSize = count * sizeof(short);
        byte[] wavBytes = new byte[44 + dataSize];

        using (var ms = new MemoryStream(wavBytes, writable: true))
        using (var writer = new BinaryWriter(ms))
        {
            WriteFourCc(writer, 'R', 'I', 'F', 'F');
            writer.Write(36 + dataSize);
            WriteFourCc(writer, 'W', 'A', 'V', 'E');

            WriteFourCc(writer, 'f', 'm', 't', ' ');
            writer.Write(16);               // PCM Subchunk1Size
            writer.Write((short)1);         // AudioFormat = PCM
            writer.Write((short)1);         // NumChannels = 1 (Mono)
            writer.Write(SampleRate);       // SampleRate = 44100
            writer.Write(SampleRate * 2);   // ByteRate = SampleRate * BlockAlign
            writer.Write((short)2);         // BlockAlign = 2
            writer.Write((short)16);        // BitsPerSample = 16

            WriteFourCc(writer, 'd', 'a', 't', 'a');
            writer.Write(dataSize);

            for (int i = 0; i < count; i++)
            {
                double scaled = samples[i] * scale;
                short pcm = (short)Math.Clamp(Math.Round(scaled * short.MaxValue), short.MinValue, short.MaxValue);
                writer.Write(pcm);
            }
        }

        return wavBytes;
    }

    private static void WriteFourCc(BinaryWriter writer, char c0, char c1, char c2, char c3)
    {
        writer.Write((byte)c0);
        writer.Write((byte)c1);
        writer.Write((byte)c2);
        writer.Write((byte)c3);
    }
}
