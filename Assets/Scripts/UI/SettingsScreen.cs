using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 设置界面：音频 / 显示 / 玩法 / 语言。改动只抛 Changed，由 GameFlow 统一应用并落盘。
public class SettingsScreen : MonoBehaviour {
    private RectTransform root, frameRt;
    private CanvasGroup group;
    private Button closeButton;
    private GameSettings bound;
    // 离散改动（显示 / 玩法 / 语言）：需要重新应用并落盘。
    public event Action Changed;
    // 连续拖动（音量）：只即时改音频，不要每次都动分辨率和磁盘。
    public event Action Adjusted;
    public event Action CloseRequested;
    public bool Visible => root != null && root.gameObject.activeSelf;
    public RectTransform Layer => root;
    public void Build(RectTransform host) {
        root = UIFactory.Node("Settings", host);
        UIFactory.Stretch(root); group = root.gameObject.AddComponent<CanvasGroup>();
        UIFactory.DimLayer(root, "Dim");
        Image frame = UIFactory.Modal(root, "Frame", 640f, 640f); frameRt = frame.rectTransform;
        UIFactory.AccentBar(frameRt, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        TextMeshProUGUI title = UIFactory.Text(frameRt, "Title", Loc.T(Loc.L.SettingsTitle), 20f, UIFactory.TextMain,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S4, 300f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;
        closeButton = UIFactory.Button(frameRt, "Close", Loc.T(Loc.L.Close), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)closeButton.transform, UIFactory.S5, UIFactory.S4, 88f, 30f);
        closeButton.onClick.AddListener(() => {
            GameAudio.Play(Sfx.Click, 0.8f); if (CloseRequested != null) CloseRequested();
        });
        root.gameObject.SetActive(false);
    }
    public void Show(GameSettings settings) {
        if (root == null || settings == null) return; bound = settings; BuildContent(); root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(group, frameRt); UIFocus.Select(closeButton);
    }
    private void BuildContent() {
        // 每次打开重建，保证显示的是当前值
        RectTransform old = (RectTransform)frameRt.Find("Content");
        if (old != null) { old.SetParent(null, false); Destroy(old.gameObject); }
        RectTransform content = UIFactory.Node("Content", frameRt);
        UIFactory.FillRegion(content, 0f, 48f, 0f, UIFactory.S4); float y = 0f;
        UIFactory.SectionTitle(content, "AudioCaption", Loc.T(Loc.L.SettingsAudio), y); y += 22f;
        UIFactory.SliderRow(content, "Master", Loc.T(Loc.L.SettingsMaster), y, bound.masterVolume, v => { bound.masterVolume = v; Adjust(); }); y += 46f;
        UIFactory.SliderRow(content, "Music", Loc.T(Loc.L.SettingsMusic), y, bound.musicVolume, v => { bound.musicVolume = v; Adjust(); }); y += 46f;
        UIFactory.SliderRow(content, "Sfx", Loc.T(Loc.L.SettingsSfx), y, bound.sfxVolume, v => { bound.sfxVolume = v; Adjust(); }); y += 54f;
        UIFactory.SectionTitle(content, "DisplayCaption", Loc.T(Loc.L.SettingsDisplay), y); y += 18f;
        OptionRow(content, "Window", Loc.T(Loc.L.SettingsWindowMode), y, 132f,
            new[] { Loc.T(Loc.L.SettingsWindowed), Loc.T(Loc.L.SettingsBorderless), Loc.T(Loc.L.SettingsFullscreen) },
            bound.windowMode, i => { bound.windowMode = i; Apply(); });
        y += 34f;
        UIFactory.SectionTitle(content, "ResCaption", Loc.T(Loc.L.SettingsResolution), y); y += 18f;
        string[] resLabels = new string[GameSettings.Resolutions.Length];
        for (int i = 0; i < resLabels.Length; i++) resLabels[i] = GameSettings.Resolutions[i].x + "×" + GameSettings.Resolutions[i].y;
        OptionRow(content, "Res", "", y, 0f, resLabels, bound.resolutionIndex, i => { bound.resolutionIndex = i; Apply(); });
        y += 34f;
        UIFactory.ToggleRow(content, "Vsync", Loc.T(Loc.L.SettingsVsync), bound.vsync, y, v => { bound.vsync = v; Apply(); }); y += 38f;
        UIFactory.SectionTitle(content, "FpsCaption", Loc.T(Loc.L.SettingsFpsCap), y); y += 18f;
        string[] fpsLabels = new string[GameSettings.FpsCaps.Length];
        for (int i = 0; i < fpsLabels.Length; i++)
            fpsLabels[i] = GameSettings.FpsCaps[i] == 0 ? Loc.T(Loc.L.SettingsFpsUnlimited) : GameSettings.FpsCaps[i].ToString();
        OptionRow(content, "Fps", "", y, 0f, fpsLabels, Array.IndexOf(GameSettings.FpsCaps, bound.fpsCap), i => { bound.fpsCap = GameSettings.FpsCaps[i]; Apply(); });
        y += 38f;
        UIFactory.SectionTitle(content, "GameCaption", Loc.T(Loc.L.SettingsGameplay), y); y += 18f;
        UIFactory.ToggleRow(content, "Shake", Loc.T(Loc.L.SettingsShake), bound.screenShake, y, v => { bound.screenShake = v; Apply(); }); y += 34f;
        UIFactory.ToggleRow(content, "Numbers", Loc.T(Loc.L.SettingsDamageNumbers), bound.damageNumbers, y, v => { bound.damageNumbers = v; Apply(); }); y += 38f;
        UIFactory.SectionTitle(content, "LangCaption", Loc.T(Loc.L.SettingsLanguage), y); y += 18f;
        OptionRow(content, "Lang", "", y, 0f, new[] { "中文", "English" }, (int)bound.language, i => { bound.SetLanguage((GameLanguage)i); Apply(); });
    }
    // 一行「标题 + 等分选项按钮」。width 为 0 时按钮占满行内宽度。
    private void OptionRow(RectTransform content, string name, string caption, float y, float labelWidth,
        string[] labels, int selected, Action<int> pick) {
        RectTransform row = UIFactory.Node(name, content); UIFactory.InsetTop(row, UIFactory.S4, UIFactory.S4, y, 28f); float left = 0f;
        if (labelWidth >= 0f && !string.IsNullOrEmpty(caption)) {
            TextMeshProUGUI label = UIFactory.Text(row, "Label", caption, UIFactory.F_Body, UIFactory.TextSoft);
            UIFactory.Place(label.rectTransform, 0f, 0f, labelWidth - UIFactory.S2, 28f); label.verticalAlignment = VerticalAlignmentOptions.Middle;
            left = labelWidth;
        }
        RectTransform track = (RectTransform)row; float usable = track.sizeDelta.x - left;
        float bw = (usable - UIFactory.S1 * (labels.Length - 1)) / labels.Length;
        for (int i = 0; i < labels.Length; i++) {
            int index = i; bool on = selected == i;
            Button b = UIFactory.Button(row, "O" + i, labels[i], on ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.06f),
                on ? UIFactory.Gold : UIFactory.TextSoft, 11, 10f);
            UIFactory.Place((RectTransform)b.transform, left + i * (bw + UIFactory.S1), 1f, bw, 26f);
            b.onClick.AddListener(() => {
                GameAudio.Play(Sfx.Click, 0.7f); pick(index); BuildContent();
            });
        }
    }
    // 只声明「改了」，谁来应用与落盘由上层统一决定（存档只写一处）。
    private void Apply() { if (Changed != null) Changed(); }
    private void Adjust() { if (Adjusted != null) Adjusted(); }
    // 切语言后重建可见内容，避免设置界面停在旧语言上。
    public void RebuildTexts() { if (Visible && bound != null) BuildContent(); }
    public void Hide() { if (root != null) root.gameObject.SetActive(false); }
    public void FocusDefault() { UIFocus.Select(closeButton); }
}
