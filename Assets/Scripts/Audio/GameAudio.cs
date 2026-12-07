using System.Collections.Generic;
using UnityEngine;

// 可播放音效。新项只追加在尾部，既有枚举值保持不变。
public enum Sfx { Click, Hover, Buy, Sell, Place, Rotate, Error, Hit, Crit, Dodge, RoundStart, Victory, Defeat, Upgrade, PageTurn }

// 波形种类：音效与音乐共用下面这一条合成管线。
internal enum Wv { Tone, Bell, Pad, Bass, Pluck, Hat, Noise }

// 音效 / 音乐共用的合成工具层：按采样把一条声部叠进缓冲区，只做波形、包络与归一化，不读音频资源。
// at / dur 以采样计；wrap = true 时尾部折回开头，用于无缝循环的音乐段落。
internal static class Synth
{
    public const int Rate = 44100;
    private const int Res = 1024;
    private static readonly float[] Shape = new float[Res + 1];
    public static int Smp(float sec) { return Mathf.RoundToInt(sec * Rate); }
    public static float[] Buf(float sec) { return new float[Mathf.Max(8, Smp(sec))]; }
    public static void Add(float[] buf, int at, int dur, float f0, float f1, Wv wv, float amp, int seed,
        float attack = 0.004f, float decay = 4f, float square = 0f, float noiseHz = 6000f, bool wrap = false)
    {
        int len = buf.Length; if (len < 2 || dur <= 0 || amp <= 0f) return;
        int n = Mathf.Min(dur, len), start = wrap ? ((at % len) + len) % len : Mathf.Clamp(at, 0, len - 1);
        System.Random rng = new System.Random(seed * 7919 + (int)wv * 104729 + 17);
        float ph = (float)rng.NextDouble() * 6.2832f, ph2 = (float)rng.NextDouble() * 6.2832f;
        float det = 1f + (float)(rng.NextDouble() - 0.5) * 0.005f;
        float cut = Mathf.Clamp01(noiseHz / Rate * 6.2832f), lp = 0f, prev = 0f;
        float inv = 1f / dur, kAtk = 1f / (Mathf.Max(0.0004f, attack) * Rate);
        // 衰减曲线先建表再查值：每个采样都调 Mathf.Pow 会让长音合成阻塞主线程几十毫秒
        for (int j = 0; j <= Res; j++) Shape[j] = Mathf.Pow(1f - j / (float)Res, decay);
        for (int i = 0; i < n; i++)
        {
            int idx = start + i;
            if (idx >= len) { if (!wrap) break; idx -= len; }
            float k = i * inv, env = Mathf.Min(1f, i * kAtk) * Shape[(int)(k * Res)], s, sn;
            switch (wv)
            {
                case Wv.Tone:
                    ph += Mathf.Lerp(f0, f1, k) / Rate; sn = Mathf.Sin(ph * 6.2832f);
                    s = Mathf.Lerp(sn, Mathf.Sign(sn) * .55f, square); break;
                case Wv.Bell:   // 三个泛音各自更快衰减，敲击的金属感来自这里
                    ph += f0 / Rate; sn = Mathf.Sin(ph * 6.2832f);
                    s = (sn + Mathf.Sin(ph * 12.72f) * .42f * (1f - k) + Mathf.Sin(ph * 19.05f) * .18f * (1f - k) * (1f - k)) * .62f; break;
                case Wv.Pad:
                    ph += f0 * det / Rate; ph2 += f0 * (2f - det) / Rate;
                    s = (Mathf.Sin(ph * 6.2832f) + Mathf.Sin(ph2 * 6.2832f)) * .5f; break;
                case Wv.Bass:
                    ph += Mathf.Lerp(f0, f0 * .994f, k) / Rate; sn = Mathf.Sin(ph * 6.2832f);
                    s = sn * .82f + Mathf.Sign(sn) * .18f; break;
                case Wv.Pluck: ph += f0 * (1f + .02f * (1f - k)) / Rate; s = Mathf.Sin(ph * 6.2832f); break;
                case Wv.Hat: { float nz = (float)rng.NextDouble() * 2f - 1f; s = (nz - prev) * .5f; prev = nz; break; }
                default: { float nz = (float)rng.NextDouble() * 2f - 1f; lp += (nz - lp) * cut; s = lp; break; }
            }
            buf[idx] += s * env * amp;
        }
    }

    // 按峰值归一后建 AudioClip，防削波。
    public static AudioClip Clip(string name, float[] b, float peak = 0.9f)
    {
        float max = 0.0001f;
        for (int i = 0; i < b.Length; i++) max = Mathf.Max(max, Mathf.Abs(b[i]));
        for (int i = 0; i < b.Length; i++) b[i] = Mathf.Clamp(b[i] * peak / max, -1f, 1f);
        AudioClip c = AudioClip.Create(name, b.Length, 1, Rate, false);
        c.SetData(b, 0); return c;
    }

    // 按 RMS 归一（响度更贴听感），再用峰值上限兜一层防削波。
    public static void Level(float[] b, float targetRms, float maxPeak)
    {
        double sum = 0; float peak = 0.0001f;
        for (int i = 0; i < b.Length; i++) { sum += (double)b[i] * b[i]; peak = Mathf.Max(peak, Mathf.Abs(b[i])); }
        float rms = Mathf.Sqrt((float)(sum / Mathf.Max(1, b.Length)));
        if (rms <= 0.00001f) return;
        float g = targetRms / rms; if (peak * g > maxPeak) g = maxPeak / peak;
        for (int i = 0; i < b.Length; i++) b[i] = Mathf.Clamp(b[i] * g, -1f, 1f);
    }
}

// 程序化音效：全部运行时合成，不依赖音频资源文件。三条音量互相独立——Volume 是总音量（音乐与音效的公共
// 上限），SfxVolume 只管音效，音乐音量在 GameMusic.Volume。
public static class GameAudio
{
    private const string MuteKey = "bp_muted", VolKey = "bp_volume", SfxKey = "bp_sfx_volume";
    private const int Variants = 3;
    private static AudioSource source;
    private static readonly Dictionary<Sfx, AudioClip[]> clips = new Dictionary<Sfx, AudioClip[]>();
    private static bool muted, loaded;
    private static float volume = 0.55f, sfxVolume = 1f;

    // 与 Volume 一样只写内存 + prefs 缓存，落盘交给 Flush()；读到 prefs 之前绝不落盘，免得盖掉玩家存档。
    public static bool Muted
    { get { return muted; } set { muted = value; if (loaded) PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); } }
    public static float Volume   // 总音量
    { get { return volume; } set { volume = Mathf.Clamp01(value); if (loaded) PlayerPrefs.SetFloat(VolKey, volume); } }
    public static float SfxVolume   // 音效独立音量
    { get { return sfxVolume; } set { sfxVolume = Mathf.Clamp01(value); if (loaded) PlayerPrefs.SetFloat(SfxKey, sfxVolume); } }

    // 落盘一次，暂停菜单关闭时调用。
    public static void Flush()
    {
        PlayerPrefs.SetInt(MuteKey, muted ? 1 : 0);
        PlayerPrefs.SetFloat(VolKey, volume);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        PlayerPrefs.Save();
    }

    public static void Init(GameObject host)
    {
        if (source != null || host == null) return;
        muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolKey, 0.55f));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f)); loaded = true;
        source = host.GetComponent<AudioSource>();
        if (source == null) source = host.AddComponent<AudioSource>();
        source.playOnAwake = false; source.loop = false; source.spatialBlend = 0f;
        source.volume = 1f; source.priority = 64;
        // 只预热开场必响的三个，其余首次 Play 时惰性合成（单个 <2ms），不会一次性整批阻塞主线程
        BuildOne(Sfx.Click); BuildOne(Sfx.Hover); BuildOne(Sfx.Error);
    }

    public static void ToggleMute() { Muted = !muted; if (!muted) Play(Sfx.Click); }

    public static void Play(Sfx sfx, float gain = 1f)
    {
        if (source == null || muted) return;
        AudioClip[] v;
        if (!clips.TryGetValue(sfx, out v)) { BuildOne(sfx); if (!clips.TryGetValue(sfx, out v)) return; }
        int start = Random.Range(0, v.Length);
        for (int i = 0; i < v.Length; i++)   // 变体槽可能留空，随机起点后顺延到第一个非空槽
        {
            AudioClip c = v[(start + i) % v.Length]; if (c == null) continue;
            source.PlayOneShot(c, Mathf.Clamp01(volume * sfxVolume * gain));
            return;
        }
    }

    internal static void BuildOne(Sfx sfx)
    {
        if (clips.ContainsKey(sfx)) return;
        AudioClip[] arr = new AudioClip[Variants];
        for (int i = 0; i < Variants; i++)
        {
            // 三个变体相差约一个半音，配合各自独立的随机相位，同一操作连点也不会机械重复
            float pitch = i == 0 ? 1f : i == 1 ? 1.0595f : 0.9439f;
            arr[i] = Synth.Clip(sfx + "_" + i, Voice(Recipes[(int)sfx], pitch, i));
        }
        clips[sfx] = arr;
    }

    // 一层声部：at / dur 秒；f0→f1 扫频；amp；attack；decay 指数；波形；随机种子；方波占比；噪声截止。
    private static float[] L(float at, float dur, float f0, float f1, float amp, float atk, float dec,
        Wv wv, int seed, float sq = 0f, float hz = 6000f)
    { return new[] { at, dur, f0, f1, amp, atk, dec, sq, hz, (float)wv, seed }; }

    // 顺序必须与 Sfx 枚举一致。每个音效 2~6 层叠加，宁可厚一点也别只剩一根正弦。
    private static readonly float[][][] Recipes =
    {
        /* Click     */ new[] { L(0f, .055f, 980f, 720f, .30f, .0015f, 5f, Wv.Tone, 11, .32f), L(0f, .020f, 2600f, 1600f, .06f, .0006f, 9f, Wv.Hat, 13) },
        /* Hover     */ new[] { L(0f, .055f, 1520f, 1300f, .16f, .002f, 6f, Wv.Tone, 21, .45f), L(0f, .050f, 0f, 0f, .05f, .010f, 4f, Wv.Noise, 23, 0f, 7000f) },
        /* Buy       */ new[] { L(0f, .14f, 659f, 0f, .26f, .002f, 4f, Wv.Bell, 31), L(.045f, .16f, 880f, 0f, .24f, .002f, 4f, Wv.Bell, 33),
                                 L(.090f, .20f, 1175f, 0f, .22f, .002f, 3.6f, Wv.Bell, 35), L(.090f, .16f, 2637f, 0f, .07f, .001f, 7f, Wv.Tone, 37) },
        /* Sell      */ new[] { L(0f, .14f, 880f, 0f, .24f, .002f, 4f, Wv.Bell, 41), L(.050f, .16f, 698f, 0f, .22f, .002f, 4.2f, Wv.Bell, 43),
                                 L(.100f, .18f, 523f, 0f, .20f, .002f, 4.5f, Wv.Bell, 45), L(.100f, .10f, 200f, 140f, .10f, .001f, 6f, Wv.Tone, 47) },
        /* Place     */ new[] { L(0f, .095f, 240f, 150f, .30f, .001f, 6f, Wv.Tone, 51), L(0f, .055f, 0f, 0f, .16f, .001f, 9f, Wv.Noise, 53, 0f, 2400f),
                                 L(.006f, .030f, 1400f, 900f, .10f, .001f, 8f, Wv.Tone, 55, .2f) },
        /* Rotate    */ new[] { L(0f, .060f, 1150f, 1680f, .17f, .001f, 6f, Wv.Tone, 61, .45f), L(0f, .022f, 3200f, 2200f, .05f, .0006f, 9f, Wv.Hat, 63) },
        /* Error     */ new[] { L(0f, .190f, 150f, 118f, .26f, .004f, 2.4f, Wv.Tone, 71, .85f), L(0f, .190f, 226f, 176f, .14f, .004f, 2.4f, Wv.Tone, 73, .75f),
                                 L(0f, .150f, 63f, 60f, .16f, .002f, 3f, Wv.Tone, 75), L(0f, .045f, 0f, 0f, .10f, .0008f, 8f, Wv.Noise, 77, 0f, 3000f) },
        /* Hit       */ new[] { L(0f, .100f, 0f, 0f, .34f, .001f, 7f, Wv.Noise, 81, 0f, 1600f), L(0f, .120f, 120f, 72f, .34f, .001f, 4.5f, Wv.Tone, 83) },
        /* Crit      */ new[] { L(0f, .150f, 0f, 0f, .30f, .001f, 5f, Wv.Noise, 91, 0f, 3400f), L(0f, .180f, 1650f, 620f, .26f, .001f, 4f, Wv.Tone, 93, .3f),
                                 L(0f, .200f, 160f, 90f, .30f, .001f, 4f, Wv.Tone, 95) },
        /* Dodge     */ new[] { L(0f, .170f, 0f, 0f, .22f, .030f, 2.2f, Wv.Noise, 101, 0f, 5200f), L(.020f, .150f, 900f, 380f, .10f, .020f, 3f, Wv.Tone, 103, .2f) },
        /* RoundStart*/ new[] { L(0f, .12f, 523f, 0f, .24f, .002f, 4f, Wv.Bell, 111), L(.070f, .16f, 784f, 0f, .22f, .002f, 3.8f, Wv.Bell, 113),
                                 L(0f, .030f, 2800f, 1800f, .05f, .0006f, 9f, Wv.Hat, 115) },
        /* Victory   */ new[] { L(0f, .22f, 523f, 0f, .22f, .002f, 3.6f, Wv.Bell, 121), L(.105f, .22f, 659f, 0f, .21f, .002f, 3.6f, Wv.Bell, 122), L(.210f, .22f, 784f, 0f, .20f, .002f, 3.6f, Wv.Bell, 123),
                                 L(.315f, .22f, 1046f, 0f, .19f, .002f, 3.6f, Wv.Bell, 124), L(.280f, .50f, 523f, 0f, .16f, .14f, .9f, Wv.Pad, 131) },
        /* Defeat    */ new[] { L(0f, .32f, 392f, 386f, .24f, .004f, 2.2f, Wv.Tone, 141, .3f), L(.145f, .32f, 330f, 325f, .24f, .004f, 2.2f, Wv.Tone, 142, .3f), L(.290f, .32f, 262f, 258f, .24f, .004f, 2.2f, Wv.Tone, 143, .3f),
                                 L(.435f, .32f, 196f, 193f, .24f, .004f, 2.2f, Wv.Tone, 144, .3f), L(.440f, .55f, 98f, 96f, .20f, .010f, 2f, Wv.Tone, 151) },
        /* Upgrade   */ new[] { L(0f, .26f, 784f, 0f, .20f, .002f, 3.4f, Wv.Bell, 161), L(.058f, .26f, 1046f, 0f, .21f, .002f, 3.4f, Wv.Bell, 162), L(.116f, .26f, 1318f, 0f, .22f, .002f, 3.4f, Wv.Bell, 163),
                                 L(.174f, .26f, 1568f, 0f, .23f, .002f, 3.4f, Wv.Bell, 164), L(.174f, .35f, 3136f, 0f, .07f, .004f, 5f, Wv.Tone, 171), L(.174f, .40f, 392f, 0f, .10f, .08f, 1.2f, Wv.Pad, 173) },
        /* PageTurn  */ new[] { L(0f, .075f, 0f, 0f, .20f, .015f, 3f, Wv.Noise, 181, 0f, 3000f), L(.055f, .110f, 0f, 0f, .17f, .020f, 2.6f, Wv.Noise, 183, 0f, 5200f),
                                 L(.020f, .120f, 700f, 1100f, .05f, .020f, 3f, Wv.Tone, 185) }
    };

    // 把一条配方渲染进缓冲区：p 为变体音高倍率，i 用于错开随机相位。
    private static float[] Voice(float[][] layers, float p, int i)
    {
        float dur = 0f; for (int n = 0; n < layers.Length; n++) dur = Mathf.Max(dur, layers[n][0] + layers[n][1]);
        float[] b = Synth.Buf(dur);
        for (int n = 0; n < layers.Length; n++)
        {
            float[] r = layers[n];
            Synth.Add(b, Synth.Smp(r[0]), Synth.Smp(r[1]), r[2] * p, r[3] * p, (Wv)(int)r[9], r[4],
                i * 37 + (int)r[10], r[5], r[6], r[7], r[8], false);
        }
        return b;
    }
}
