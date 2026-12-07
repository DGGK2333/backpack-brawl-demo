// ===========================================================================
// GameSettings —— 玩家设置数据 + 应用层
//
// 存到 Application.persistentDataPath/settings.json，原子写（先写 .tmp 再替换）。
// 读坏了把文件改名 .bad 留档并回落默认值，绝不因为设置文件损坏而崩启动。
//
// 音量不直接依赖 GameAudio（避免和并行重构的音频层编译耦合），
// 而是抛静态事件由外部接过去：音频层在初始化时订阅 MasterVolumeChanged /
// MusicVolumeChanged / SfxVolumeChanged 即可。
// ===========================================================================

using System;
using System.IO;
using UnityEngine;

/// <summary>界面语言。</summary>
public enum GameLanguage
{
    /// <summary>简体中文。</summary>
    Zh = 0,
    /// <summary>英文。</summary>
    En = 1
}

/// <summary>
/// 一份玩家设置。字段全部可序列化，用 JsonUtility 存盘。
/// </summary>
[Serializable]
public class GameSettings
{
    public const string FileName = "settings.json";
    /// <summary>写入中转文件：先写它再替换正式档，中途崩溃不会留下半截 JSON。</summary>
    private const string TempSuffix = ".tmp";
    /// <summary>解析失败时把坏档改名留档，方便排查。</summary>
    private const string BadSuffix = ".bad";

    /// <summary>可选分辨率。索引 2（1920x1080）为默认值。</summary>
    public static readonly Vector2Int[] Resolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440),
        new Vector2Int(3840, 2160)
    };

    /// <summary>可选帧率上限，0 表示不限制。</summary>
    public static readonly int[] FpsCaps = { 0, 30, 60, 120, 144, 240 };

    /// <summary>默认分辨率索引（1920x1080）。</summary>
    public const int DefaultResolutionIndex = 2;

    // ---- 序列化字段 ----
    /// <summary>设置文件版本，便于以后迁移。</summary>
    public int version = 1;
    /// <summary>总音量 0~1。</summary>
    public float masterVolume = 1f;
    /// <summary>音乐音量 0~1。</summary>
    public float musicVolume = 0.8f;
    /// <summary>音效音量 0~1。</summary>
    public float sfxVolume = 1f;
    /// <summary>是否全屏。</summary>
    public bool fullscreen = true;
    /// <summary>是否垂直同步。</summary>
    public bool vsync = true;
    /// <summary>帧率上限，0 表示不限制。</summary>
    public int fpsCap = 0;
    /// <summary>界面语言。</summary>
    public GameLanguage language = GameLanguage.Zh;
    /// <summary>是否开启屏幕震动。</summary>
    public bool screenShake = true;
    /// <summary>是否显示飘字伤害数字。</summary>
    public bool damageNumbers = true;
    /// <summary>战斗速度倍率，与游戏内 1x/2x/3x 档位对应。</summary>
    public float battleSpeed = 1f;
    /// <summary>所选分辨率在 <see cref="Resolutions"/> 里的下标。</summary>
    public int resolutionIndex = DefaultResolutionIndex;

    // ---- 运行时记录（不序列化）----
    /// <summary>最近一次 Apply 实际设置的宽度。</summary>
    [NonSerialized] public int appliedWidth;
    /// <summary>最近一次 Apply 实际设置的高度。</summary>
    [NonSerialized] public int appliedHeight;

    // ---- 对外事件：由音频层 / 界面层订阅 ----
    /// <summary>总音量变化，参数为 0~1。</summary>
    public static event Action<float> MasterVolumeChanged;
    /// <summary>音乐音量变化，参数为 0~1。</summary>
    public static event Action<float> MusicVolumeChanged;
    /// <summary>音效音量变化，参数为 0~1。</summary>
    public static event Action<float> SfxVolumeChanged;
    /// <summary>语言变化。</summary>
    public static event Action<GameLanguage> LanguageChanged;
    /// <summary>整份设置已经应用完毕，界面可以据此刷新控件。</summary>
    public static event Action<GameSettings> Applied;

    // ---- 静态便捷入口 ----
    private static GameSettings current;

    /// <summary>存档路径。</summary>
    public static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, FileName); }
    }

    /// <summary>当前生效的设置（首次访问时从磁盘读，读不到就是默认值）。</summary>
    public static GameSettings Current
    {
        get
        {
            if (current == null)
            {
                current = new GameSettings();
                current.Load();
            }
            return current;
        }
    }

    /// <summary>新建一份默认设置并尝试用磁盘内容覆盖它。</summary>
    public static GameSettings LoadOrDefault()
    {
        GameSettings s = new GameSettings();
        s.Load();
        return s;
    }

    /// <summary>所选分辨率。</summary>
    public Vector2Int SelectedResolution
    {
        get { return Resolutions[Mathf.Clamp(resolutionIndex, 0, Resolutions.Length - 1)]; }
    }

    // =======================================================================
    // 存盘 / 读盘
    // =======================================================================

    /// <summary>原子写入设置文件。成功返回 true。</summary>
    public bool Save()
    {
        Clamp();

        string target = FilePath;
        string temp = target + TempSuffix;
        try
        {
            string json = JsonUtility.ToJson(this, true);
            File.WriteAllText(temp, json);

            if (File.Exists(target))
            {
                try
                {
                    File.Replace(temp, target, null);
                }
                catch (Exception)
                {
                    // FAT / 网络盘不支持 Replace，退回删除后改名
                    File.Delete(target);
                    File.Move(temp, target);
                }
            }
            else
            {
                File.Move(temp, target);
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GameSettings] 保存失败: " + e.Message);
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            return false;
        }
    }

    /// <summary>
    /// 从磁盘读取设置。读到返回 true；文件不存在 / 为空 / 损坏返回 false，
    /// 此时字段保持原样（新实例就是默认值）。
    /// </summary>
    public bool Load()
    {
        string json;
        try
        {
            if (!File.Exists(FilePath)) return false;
            json = File.ReadAllText(FilePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GameSettings] 读取失败: " + e.Message);
            return false;
        }

        if (string.IsNullOrEmpty(json))
        {
            Quarantine();
            return false;
        }

        GameSettings loaded;
        try
        {
            loaded = JsonUtility.FromJson<GameSettings>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GameSettings] 设置文件损坏，已改名 .bad 并回落默认值: " + e.Message);
            Quarantine();
            return false;
        }

        if (loaded == null)
        {
            Quarantine();
            return false;
        }

        CopyFrom(loaded);
        Clamp();
        return true;
    }

    /// <summary>把坏档改名成 xxx.bad 留档，避免每次启动都踩同一坨坏 JSON。</summary>
    private static void Quarantine()
    {
        try
        {
            string target = FilePath;
            if (!File.Exists(target)) return;
            string bad = target + BadSuffix;
            if (File.Exists(bad)) File.Delete(bad);
            File.Move(target, bad);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GameSettings] 隔离坏设置文件失败: " + e.Message);
        }
    }

    private void CopyFrom(GameSettings other)
    {
        if (other == null) return;
        version = other.version;
        masterVolume = other.masterVolume;
        musicVolume = other.musicVolume;
        sfxVolume = other.sfxVolume;
        fullscreen = other.fullscreen;
        vsync = other.vsync;
        fpsCap = other.fpsCap;
        language = other.language;
        screenShake = other.screenShake;
        damageNumbers = other.damageNumbers;
        battleSpeed = other.battleSpeed;
        resolutionIndex = other.resolutionIndex;
    }

    /// <summary>把字段夹回合法范围（读盘后、存盘前都会走一遍）。</summary>
    public void Clamp()
    {
        masterVolume = Mathf.Clamp01(masterVolume);
        musicVolume = Mathf.Clamp01(musicVolume);
        sfxVolume = Mathf.Clamp01(sfxVolume);

        if (fpsCap < 0) fpsCap = 0;
        if (fpsCap > 480) fpsCap = 480;

        if (resolutionIndex < 0) resolutionIndex = 0;
        if (resolutionIndex >= Resolutions.Length) resolutionIndex = Resolutions.Length - 1;

        // 游戏内只有 1x / 2x / 3x，留一点余量到 0.5x~3x
        battleSpeed = Mathf.Clamp(battleSpeed, 0.5f, 3f);

        if (language != GameLanguage.En) language = GameLanguage.Zh;
    }

    /// <summary>恢复全部默认值（不自动存盘）。</summary>
    public void ResetToDefaults()
    {
        version = 1;
        masterVolume = 1f;
        musicVolume = 0.8f;
        sfxVolume = 1f;
        fullscreen = true;
        vsync = true;
        fpsCap = 0;
        language = GameLanguage.Zh;
        screenShake = true;
        damageNumbers = true;
        battleSpeed = 1f;
        resolutionIndex = DefaultResolutionIndex;
    }

    // =======================================================================
    // 应用
    // =======================================================================

    /// <summary>把设置真正作用到引擎上，并把音量派发出去。</summary>
    public void Apply()
    {
        Clamp();
        ApplyScreen();
        ApplyAudio();
        ApplyMisc();

        if (Applied != null) Applied(this);
    }

    /// <summary>只应用画面相关的设置（全屏 / 分辨率 / 垂直同步 / 帧率）。</summary>
    public void ApplyScreen()
    {
        Vector2Int res = SelectedResolution;

        Screen.fullScreen = fullscreen;
        Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Screen.SetResolution(res.x, res.y, Screen.fullScreenMode);

        appliedWidth = res.x;
        appliedHeight = res.y;

        QualitySettings.vSyncCount = vsync ? 1 : 0;
        // 0 表示不限制：-1 才是「跟着平台默认跑」的写法
        Application.targetFrameRate = fpsCap > 0 ? fpsCap : -1;
    }

    /// <summary>把三档音量派发给订阅者（音频层）。</summary>
    public void ApplyAudio()
    {
        if (MasterVolumeChanged != null) MasterVolumeChanged(masterVolume);
        if (MusicVolumeChanged != null) MusicVolumeChanged(musicVolume);
        if (SfxVolumeChanged != null) SfxVolumeChanged(sfxVolume);
    }

    /// <summary>应用不涉及引擎状态的开关（预留给界面层订阅 Applied 使用）。</summary>
    public void ApplyMisc()
    {
        // screenShake / damageNumbers / battleSpeed 是纯游戏逻辑开关，
        // 由订阅 Applied 的界面和战斗层自己读取，这里不碰引擎。
    }

    /// <summary>选择分辨率（按 <see cref="Resolutions"/> 下标），并立刻应用画面设置。</summary>
    public void SetResolution(int index)
    {
        if (Resolutions.Length == 0) return;
        resolutionIndex = Mathf.Clamp(index, 0, Resolutions.Length - 1);
        ApplyScreen();
    }

    /// <summary>切换语言并派发事件。</summary>
    public void SetLanguage(GameLanguage value)
    {
        if (language == value) return;
        language = value;
        if (LanguageChanged != null) LanguageChanged(language);
    }

    /// <summary>把设置存成二进制，供云存档使用。</summary>
    public byte[] ToBytes()
    {
        return System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(this, true));
    }

    /// <summary>从云存档带回的二进制解析设置。成功返回 true。</summary>
    public bool FromBytes(byte[] data)
    {
        if (data == null || data.Length == 0) return false;
        try
        {
            GameSettings loaded = JsonUtility.FromJson<GameSettings>(System.Text.Encoding.UTF8.GetString(data));
            if (loaded == null) return false;
            CopyFrom(loaded);
            Clamp();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
