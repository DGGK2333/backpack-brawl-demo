using System.Collections;
using UnityEngine;

// 程序化背景音乐：与 GameAudio 共用 Synth 管线，全部波形运行时生成，不落任何音频文件。
// 两段共用一条 Am–F–C–G（i–VI–III–VII）和声：准备段慢速工坊氛围，战斗段同和声换快板、加八分低音与鼓点。
// 两条 AudioSource 一直循环、切换只靠音量交叉配平，所以不重起音源；段落取整小节、越界音符的尾巴折回开头写入，
// 循环点因此是「尾巴接开头」而不是硬切。
public class GameMusic : MonoBehaviour
{
    private const string MuteKey = "bp_music_mute", VolKey = "bp_music_volume";
    private const float PrepBpm = 84f, BattleBpm = 104f;
    private const int BeatsPerBar = 4, Bars = 4;
    private static readonly float[] Roots = { 55f, 43.65f, 65.41f, 49f };   // A1 F1 C2 G1
    private static readonly float[][] Chords = { new[] { 220f, 261.63f, 329.63f }, new[] { 174.61f, 220f, 261.63f },
        new[] { 261.63f, 329.63f, 392f }, new[] { 196f, 246.94f, 293.66f } };
    // 拨弦型：-1 为空拍。准备段稀疏，战斗段密度翻倍。
    private static readonly int[] PrepA = { 0, 2, -1, 1 }, PrepB = { 1, -1, 2, 0 };
    private static readonly int[] BattleA = { 0, 1, 2, 1, 0, 2, 1, 2 }, BattleB = { 2, 1, 0, 1, 2, 0, 1, 0 };

    private static GameMusic instance;
    private AudioSource prep, battle;
    private AudioClip prepClip, battleClip;
    private bool ready, muted, paused, battleMood;
    private float musicVolume = 0.34f, blend;   // blend: 0 = 纯准备段，1 = 纯战斗段
    private Coroutine fade;

    public static bool InstanceReady { get { return instance != null && instance.ready; } }
    public static bool Muted
    { get { return instance != null ? instance.muted : PlayerPrefs.GetInt(MuteKey, 0) == 1; }
      set { PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); PlayerPrefs.Save(); if (instance != null) instance.muted = value; } }
    // 音乐独立音量，与 GameAudio.Volume 相乘后生效。
    public static float Volume
    { get { return instance != null ? instance.musicVolume : PlayerPrefs.GetFloat(VolKey, 0.34f); }
      set { float v = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolKey, v); if (instance != null) instance.musicVolume = v; } }

    public static void Init(GameObject host)
    {
        if (instance != null) return;
        GameObject go = new GameObject("GameMusic");
        go.transform.SetParent(host != null ? host.transform : null, false);
        instance = go.AddComponent<GameMusic>();
        instance.muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
        instance.musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolKey, 0.34f));
        instance.prep = instance.MakeSource("Prep"); instance.battle = instance.MakeSource("Battle");
        instance.StartCoroutine(instance.Build());   // 合成走协程，分帧完成
    }

    private AudioSource MakeSource(string name)
    {
        GameObject go = new GameObject(name); go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.priority = 128;
        return s;
    }

    private void OnDestroy()
    {
        if (prepClip != null) Destroy(prepClip); if (battleClip != null) Destroy(battleClip);
        instance = null;
    }

    public static void SetMood(bool battle)
    {
        if (instance == null) return;
        instance.battleMood = battle;
        if (!instance.ready) return;
        if (instance.fade != null) instance.StopCoroutine(instance.fade);
        instance.fade = instance.StartCoroutine(instance.FadeTo(battle ? 1f : 0f));
    }

    public static void SetPaused(bool value) { if (instance != null) instance.paused = value; }

    private IEnumerator FadeTo(float target)   // 只动音量，不动音源，播放位置连续
    {
        float from = blend, t = 0f;
        EnsurePlaying();
        while (t < 1.1f) { t += Time.unscaledDeltaTime; blend = Mathf.Lerp(from, target, Mathf.Clamp01(t / 1.1f)); yield return null; }
        blend = target; fade = null;
    }

    private void EnsurePlaying()
    {
        if (prepClip != null && !prep.isPlaying) { prep.clip = prepClip; prep.Play(); }
        if (battleClip != null && !battle.isPlaying) { battle.clip = battleClip; battle.Play(); }
    }

    private void Update()
    {
        if (!ready) return;
        // 暂停 / 静音不去 Pause 音源，只把目标音量压到 0：恢复时位置连续，不会每暂停一次就从头播
        float master = (paused || muted) ? 0f : (GameAudio.Muted ? 0f : GameAudio.Volume) * musicVolume;
        float k = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
        prep.volume = Mathf.Lerp(prep.volume, master * (1f - blend), k);
        battle.volume = Mathf.Lerp(battle.volume, master * blend, k);
    }

    private IEnumerator Build()
    {
        int seed = System.Environment.TickCount;
        int pb = Mathf.Max(1, Synth.Smp(60f / PrepBpm)), bb = Mathf.Max(1, Synth.Smp(60f / BattleBpm));
        float[] buf = new float[pb * BeatsPerBar * Bars];
        yield return Fill(buf, pb, false, seed);
        prepClip = Synth.Clip("bgm_prep", buf, 0.62f);
        buf = new float[bb * BeatsPerBar * Bars];
        yield return Fill(buf, bb, true, seed + 977);
        // 战斗段按 RMS 归一而不是峰值：鼓点会把峰值顶起来，按峰值归一反而让更激烈的一段实际更小声
        Synth.Level(buf, 0.105f, 0.92f);
        battleClip = Synth.Clip("bgm_battle", buf);
        blend = battleMood ? 1f : 0f; ready = true;
        EnsurePlaying();
    }

    // 把一整段的音符直接叠进缓冲区；每若干个声部让出一帧，长段合成也不会一次性阻塞主线程。
    private static IEnumerator Fill(float[] buf, int beat, bool battle, int seed)
    {
        System.Random rng = new System.Random(seed);
        int barLen = beat * BeatsPerBar, half = beat / 2, ops = 0;
        float padAtk = barLen / (float)Synth.Rate * 0.3f;
        for (int bar = 0; bar < Bars; bar++)
        {
            int at = bar * barLen; float[] chord = Chords[bar & 3]; float root = Roots[bar & 3];
            for (int v = 0; v < chord.Length; v++)   // 铺底：整小节缓慢起落，尾巴在小节末收干净
            {
                Synth.Add(buf, at, barLen, chord[v], chord[v], Wv.Pad, battle ? 0.058f : 0.052f,
                    seed + bar * 7 + v, padAtk, 0.9f, 0f, 0f, true);
                if (++ops % 6 == 0) yield return null;
            }
            if (battle)
            {
                for (int e = 0; e < BeatsPerBar * 2; e++)   // 八分低音；第二小节留一个空，别变成打点机
                {
                    if (e == 5 && (bar & 1) == 1) continue;
                    Synth.Add(buf, at + e * half, half, e % 2 == 0 ? root : root * 2f, 0f, Wv.Bass, 0.19f,
                        seed + e * 3 + bar, 0.004f, 7f, 0f, 0f, true);
                }
                // 鼓点压得比铺底低一点：峰值全给瞬态的话战斗段 RMS 反而更低，听上去「更不激烈」
                Synth.Add(buf, at, Synth.Smp(0.16f), 130f, 46f, Wv.Tone, 0.34f, bar + 70, .001f, 3.5f, 0f, 0f, true);
                Synth.Add(buf, at + beat * 2, Synth.Smp(0.16f), 130f, 46f, Wv.Tone, 0.28f, bar + 77, .001f, 3.5f, 0f, 0f, true);
                for (int o = 0; o < BeatsPerBar; o++)
                    Synth.Add(buf, at + Mathf.RoundToInt(beat * (o + 0.5f)), Synth.Smp(0.05f), 0f, 0f, Wv.Hat,
                        0.038f, o + bar * 3 + 90, .0005f, 6f, 0f, 0f, true);
            }
            else
                Synth.Add(buf, at, barLen * 9 / 10, root, 0f, Wv.Bass, 0.14f, bar + 31, 0.012f, 7f, 0f, 0f, true);
            // 拨弦走和弦音，随机 ±9ms 抖动避免完全对齐的电子感
            int[] pattern = battle ? ((bar & 1) == 0 ? BattleA : BattleB) : ((bar & 1) == 0 ? PrepA : PrepB);
            int step = barLen / pattern.Length;
            for (int s = 0; s < pattern.Length; s++)
            {
                if (pattern[s] < 0) continue;
                Synth.Add(buf, at + s * step + rng.Next(-9, 10) * Synth.Rate / 1000, Synth.Smp(0.30f), chord[pattern[s]] * 2f, 0f,
                    Wv.Pluck, 0.055f * (0.75f + (float)rng.NextDouble() * .5f) * (battle ? 1.15f : 1f),
                    s + bar * 5 + seed % 97, 0.002f, 5f, 0f, 0f, true);
            }
            yield return null;
        }
    }
}
