using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 设置界面：语言 / 音频 / 显示 / 玩法。改动只抛 Changed，由 GameFlow 统一应用并落盘。
public class SettingsScreen : MonoBehaviour {
    private RectTransform root, frameRt, body, content;
    private CanvasGroup group;
    private Button closeButton, zhButton, enButton;
    private ScrollRect scroll;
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
        Image frame = UIFactory.Modal(root, "Frame", 640f, 720f); frameRt = frame.rectTransform;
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
        // 滚动区：行是绝对定位的，屏幕再矮也不会把「语言」这一行挤出可点范围。
        body = UIFactory.Node("Body", frameRt); UIFactory.FillRegion(body, 0f, 48f, 0f, UIFactory.S4);
        body.gameObject.AddComponent<RectMask2D>();
        scroll = body.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false; scroll.vertical = true;
        scroll.scrollSensitivity = 34f; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.inertia = true;
        root.gameObject.SetActive(false);
    }
    public void Show(GameSettings settings) {
        if (root == null || settings == null) return; bound = settings; BuildContent(); root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(group, frameRt); UIFocus.Select(closeButton);
    }
    private void BuildContent() {
        // 每次打开重建，保证显示的是当前值
        RectTransform old = (RectTransform)frameRt.Find("Body");
        if (old != null) {
            RectTransform oldContent = (RectTransform)old.Find("Content");
            if (oldContent != null) { oldContent.SetParent(null, false); Destroy(oldContent.gameObject); }
        }
        content = UIFactory.Node("Content", body);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        scroll.content = content; scroll.viewport = body;
        float y = 0f;
        // 语言放最上面：这是最常被找的一项，藏在最底下等于没有。
        UIFactory.SectionTitle(content, "LangCaption", Loc.T(Loc.L.SettingsLanguage), y, Loc.T(Loc.L.SettingsLangHint)); y += 22f;
        OptionRow(content, "Lang", Loc.T(Loc.L.SettingsLanguage), y, 132f,
            new[] { Loc.T(Loc.L.SettingsLangZh), Loc.T(Loc.L.SettingsLangEn) }, (int)bound.language,
            i => { bound.SetLanguage((GameLanguage)i); });
        y += 40f;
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
        UIFactory.ToggleRow(content, "Numbers", Loc.T(Loc.L.SettingsDamageNumbers), bound.damageNumbers, y, v => { bound.damageNumbers = v; Apply(); }); y += 44f;
        content.sizeDelta = new Vector2(0f, y);
        scroll.verticalNormalizedPosition = 1f;
    }
    // 一行「标题 + 等分选项按钮」。width 为 0 时按钮占满行内宽度。
    // 用 HorizontalLayoutGroup 分配宽度：行是拉伸锚点，sizeDelta.x 是 -2*S4 而不是真的宽度，
    // 之前按 sizeDelta 算出来的按钮宽度是负的，选项既画不出来也点不到。
    private void OptionRow(RectTransform content, string name, string caption, float y, float labelWidth,
        string[] labels, int selected, Action<int> pick) {
        RectTransform row = UIFactory.Node(name, content); UIFactory.InsetTop(row, UIFactory.S4, UIFactory.S4, y, 28f);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = UIFactory.S1; layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true; layout.childControlHeight = true;
        // ForceExpandWidth 会把标题也一起拉宽（标题的 flexibleWidth 归 0 也照拉），关掉让按钮独占余量
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
        if (!string.IsNullOrEmpty(caption) && labelWidth > 0f) {
            TextMeshProUGUI label = UIFactory.Text(row, "Label", caption, UIFactory.F_Body, UIFactory.TextSoft);
            label.verticalAlignment = VerticalAlignmentOptions.Middle; label.overflowMode = TextOverflowModes.Ellipsis;
            LayoutElement filler = label.gameObject.AddComponent<LayoutElement>();
            filler.minWidth = labelWidth; filler.preferredWidth = labelWidth; filler.flexibleWidth = 0f;
        }
        for (int i = 0; i < labels.Length; i++) {
            int index = i; bool on = selected == i;
            Button b = UIFactory.Button(row, "O" + i, labels[i], on ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.06f),
                on ? UIFactory.Gold : UIFactory.TextSoft, 11, 10f);
            LayoutElement element = b.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f; element.minWidth = 44f; element.preferredWidth = 120f;
            if (name == "Lang") { if (i == 0) zhButton = b; else enButton = b; }
            b.onClick.AddListener(() => {
                GameAudio.Play(Sfx.Click, 0.7f); pick(index); Apply();
                // 语言会整体重建界面（本面板会被重搭），其余选项就地重画高亮即可
                if (name != "Lang") BuildContent();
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
