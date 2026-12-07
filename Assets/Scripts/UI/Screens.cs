using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>标题界面：新局 / 继续 / 设置 / 图鉴 / 制作名单 / 退出。</summary>
public class TitleScreen : MonoBehaviour
{
    private RectTransform root;
    private CanvasGroup group;
    private Button continueButton, newRunButton;
    private TextMeshProUGUI lastRunLabel, subtitle, versionLabel, titleLabel;
    private Button creditsButton;

    public event Action NewRunClicked;
    public event Action ContinueClicked;
    public event Action SettingsClicked;
    public event Action CodexClicked;
    public event Action CreditsClicked;
    public event Action QuitClicked;

    public bool Visible { get { return root != null && root.gameObject.activeSelf; } }

    public void Build(RectTransform host)
    {
        root = UIFactory.Node("Title", host);
        UIFactory.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();

        Image backdrop = UIFactory.Image(root, "Bg", UIFactory.BgSprite, Color.white, false);
        UIFactory.Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;
        Image scrim = UIFactory.Solid(root, "Scrim", UIFactory.L(0.02f, 0.03f, 0.05f, 0.72f));
        UIFactory.Stretch(scrim.rectTransform);

        RectTransform column = UIFactory.Node("Column", root);
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.5f);
        column.pivot = new Vector2(0.5f, 0.5f);
        column.sizeDelta = new Vector2(420f, 560f);
        column.anchoredPosition = new Vector2(0f, 10f);

        titleLabel = UIFactory.Text(column, "Title", Loc.T(Loc.L.GameTitle), 52f, UIFactory.Gold,
            TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = titleLabel.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0.5f, 1f);
        tr.offsetMin = new Vector2(0f, -78f);
        tr.offsetMax = new Vector2(0f, -8f);
        UIFactory.AddTextShadow(titleLabel, 0.85f);

        subtitle = UIFactory.Text(column, "Sub", Loc.T(Loc.L.GameSubtitle), 13f, UIFactory.TextSoft,
            TextAlignmentOptions.Center);
        RectTransform sr = subtitle.rectTransform;
        sr.anchorMin = new Vector2(0f, 1f);
        sr.anchorMax = new Vector2(1f, 1f);
        sr.pivot = new Vector2(0.5f, 1f);
        sr.offsetMin = new Vector2(0f, -104f);
        sr.offsetMax = new Vector2(0f, -80f);

        RectTransform buttons = UIFactory.Node("Buttons", column);
        buttons.anchorMin = new Vector2(0f, 1f);
        buttons.anchorMax = new Vector2(1f, 1f);
        buttons.pivot = new Vector2(0.5f, 1f);
        buttons.offsetMin = new Vector2(0f, -462f);
        buttons.offsetMax = new Vector2(0f, -128f);

        continueButton = Make(buttons, 0, Loc.T(Loc.L.MenuContinue), UIFactory.A(UIFactory.Gold, 0.22f),
            UIFactory.Gold, () => { if (ContinueClicked != null) ContinueClicked(); });
        newRunButton = Make(buttons, 1, Loc.T(Loc.L.MenuNewRun), UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f),
            () => { if (NewRunClicked != null) NewRunClicked(); });
        Make(buttons, 2, Loc.T(Loc.L.MenuSettings), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { if (SettingsClicked != null) SettingsClicked(); });
        Make(buttons, 3, Loc.T(Loc.L.MenuCodex), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { if (CodexClicked != null) CodexClicked(); });
        creditsButton = Make(buttons, 4, Loc.T(Loc.L.MenuCredits), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { if (CreditsClicked != null) CreditsClicked(); });
        Make(buttons, 5, Loc.T(Loc.L.MenuQuit), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { if (QuitClicked != null) QuitClicked(); });

        lastRunLabel = UIFactory.Text(column, "LastRun", "", 11.5f, UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform lr = lastRunLabel.rectTransform;
        lr.anchorMin = new Vector2(0f, 0f);
        lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.offsetMin = new Vector2(0f, 34f);
        lr.offsetMax = new Vector2(0f, 56f);

        versionLabel = UIFactory.Text(column, "Version", Loc.T(Loc.L.Version, Application.version), 11f,
            UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform vr = versionLabel.rectTransform;
        vr.anchorMin = new Vector2(0f, 0f);
        vr.anchorMax = new Vector2(1f, 0f);
        vr.pivot = new Vector2(0.5f, 0f);
        vr.offsetMin = new Vector2(0f, 10f);
        vr.offsetMax = new Vector2(0f, 30f);

        root.gameObject.SetActive(false);
    }

    private Button Make(RectTransform parent, int index, string label, Color bg, Color fg, Action onClick)
    {
        Button b = UIFactory.Button(parent, "B" + index, label, bg, fg, 16, 18f);
        RectTransform rt = (RectTransform)b.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, 0f);
        rt.offsetMax = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 46f);
        rt.anchoredPosition = new Vector2(0f, -index * 54f);
        b.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            onClick();
        });
        return b;
    }

    public void Show(bool hasSave, int lastRound)
    {
        if (root == null) return;
        root.gameObject.SetActive(true);
        continueButton.interactable = hasSave;
        lastRunLabel.text = hasSave ? Loc.T(Loc.L.MenuLastRun, lastRound) : Loc.T(Loc.L.MenuQuitHint);
        continueButton.gameObject.GetComponent<Image>().color =
            hasSave ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.05f);
        UIFactory.Anim.Enter(group, null);
        UIFocus.Select(hasSave ? continueButton : newRunButton);
    }

    public void Hide() { if (root != null) root.gameObject.SetActive(false); }

    public void RebuildTexts()
    {
        if (root == null) return;
        titleLabel.text = Loc.T(Loc.L.GameTitle);
        subtitle.text = Loc.T(Loc.L.GameSubtitle);
        versionLabel.text = Loc.T(Loc.L.Version, Application.version);
        TextMeshProUGUI[] labels = buttonsOf();
        string[] keys =
        {
            Loc.T(Loc.L.MenuContinue), Loc.T(Loc.L.MenuNewRun), Loc.T(Loc.L.MenuSettings),
            Loc.T(Loc.L.MenuCodex), Loc.T(Loc.L.MenuCredits), Loc.T(Loc.L.MenuQuit)
        };
        for (int i = 0; i < labels.Length && i < keys.Length; i++) labels[i].text = keys[i];
    }

    private TextMeshProUGUI[] buttonsOf()
    {
        RectTransform parent = (RectTransform)transform.Find("Column/Buttons");
        TextMeshProUGUI[] result = new TextMeshProUGUI[parent.childCount];
        for (int i = 0; i < parent.childCount; i++)
            result[i] = parent.GetChild(i).GetComponentInChildren<TextMeshProUGUI>();
        return result;
    }
}

/// <summary>设置界面：音频 / 显示 / 玩法 / 语言。改动即时落到 GameSettings。</summary>
public class SettingsScreen : MonoBehaviour
{
    private RectTransform root, frameRt;
    private CanvasGroup group;
    private Button closeButton, resetButton;
    private GameSettings bound;

    public event Action Changed;
    public event Action CloseRequested;
    public bool Visible { get { return root != null && root.gameObject.activeSelf; } }

    public void Build(RectTransform host)
    {
        root = UIFactory.Node("Settings", host);
        UIFactory.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();

        Image dim = UIFactory.Solid(root, "Dim", UIFactory.Dim);
        UIFactory.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image frame = UIFactory.CardPanel(root, "Frame", UIFactory.PanelBg);
        frameRt = frame.rectTransform;
        frameRt.anchorMin = frameRt.anchorMax = new Vector2(0.5f, 0.5f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.sizeDelta = new Vector2(640f, 640f);

        UIFactory.AccentBar(frameRt, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        TextMeshProUGUI title = UIFactory.Text(frameRt, "Title", Loc.T(Loc.L.SettingsTitle), 20f, UIFactory.TextMain,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S4, 300f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;

        closeButton = UIFactory.Button(frameRt, "Close", Loc.T(Loc.L.Close), UIFactory.L(1f, 1f, 1f, 0.08f),
            UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)closeButton.transform, UIFactory.S5, UIFactory.S4, 88f, 30f);
        closeButton.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            if (CloseRequested != null) CloseRequested();
        });

        root.gameObject.SetActive(false);
    }

    public void Show(GameSettings settings)
    {
        if (root == null || settings == null) return;
        bound = settings;
        BuildContent();
        root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(group, frameRt);
        UIFocus.Select(closeButton);
    }

    private void BuildContent()
    {
        // 每次打开重建，保证显示的是当前值
        RectTransform old = (RectTransform)frameRt.Find("Content");
        if (old != null) { old.SetParent(null, false); Destroy(old.gameObject); }

        RectTransform content = UIFactory.Node("Content", frameRt);
        UIFactory.FillRegion(content, 0f, 48f, 0f, UIFactory.S4);

        float y = 0f;
        UIFactory.SectionTitle(content, "AudioCaption", Loc.T(Loc.L.SettingsAudio), y);
        y += 22f;
        UIFactory.SliderRow(content, "Master", Loc.T(Loc.L.SettingsMaster), y, bound.masterVolume,
            v => { bound.masterVolume = v; Apply(); });
        y += 46f;
        UIFactory.SliderRow(content, "Music", Loc.T(Loc.L.SettingsMusic), y, bound.musicVolume,
            v => { bound.musicVolume = v; Apply(); });
        y += 46f;
        UIFactory.SliderRow(content, "Sfx", Loc.T(Loc.L.SettingsSfx), y, bound.sfxVolume,
            v => { bound.sfxVolume = v; Apply(); });
        y += 54f;

        UIFactory.SectionTitle(content, "DisplayCaption", Loc.T(Loc.L.SettingsDisplay), y);
        y += 18f;
        UIFactory.ToggleRow(content, "Fullscreen", Loc.T(Loc.L.SettingsFullscreen), bound.fullscreen, y,
            v => { bound.fullscreen = v; Apply(); });
        y += 34f;

        string[] resLabels = new string[GameSettings.Resolutions.Length];
        for (int i = 0; i < resLabels.Length; i++)
            resLabels[i] = GameSettings.Resolutions[i].x + "×" + GameSettings.Resolutions[i].y;
        UIFactory.SectionTitle(content, "ResCaption", Loc.T(Loc.L.SettingsResolution), y);
        y += 18f;
        RectTransform resRow = UIFactory.Node("Res", content);
        UIFactory.InsetTop(resRow, UIFactory.S4, UIFactory.S4, y, 28f);
        float bw = (640f - UIFactory.S4 * 2f - UIFactory.S1 * (resLabels.Length - 1)) / resLabels.Length;
        for (int i = 0; i < resLabels.Length; i++)
        {
            int index = i;
            bool on = bound.resolutionIndex == i;
            Button b = UIFactory.Button(resRow, "R" + i, resLabels[i],
                on ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.06f),
                on ? UIFactory.Gold : UIFactory.TextSoft, 11, 10f);
            UIFactory.Place((RectTransform)b.transform, i * (bw + UIFactory.S1), 0f, bw, 26f);
            b.onClick.AddListener(() =>
            {
                GameAudio.Play(Sfx.Click, 0.7f);
                bound.SetResolution(index);
                Apply();
                BuildContent();
            });
        }
        y += 34f;

        UIFactory.ToggleRow(content, "Vsync", Loc.T(Loc.L.SettingsVsync), bound.vsync, y,
            v => { bound.vsync = v; Apply(); });
        y += 34f;

        UIFactory.SectionTitle(content, "GameCaption", Loc.T(Loc.L.SettingsGameplay), y);
        y += 18f;
        UIFactory.ToggleRow(content, "Shake", Loc.T(Loc.L.SettingsShake), bound.screenShake, y,
            v => { bound.screenShake = v; Apply(); });
        y += 34f;
        UIFactory.ToggleRow(content, "Numbers", Loc.T(Loc.L.SettingsDamageNumbers), bound.damageNumbers, y,
            v => { bound.damageNumbers = v; Apply(); });
        y += 34f;

        UIFactory.SectionTitle(content, "LangCaption", Loc.T(Loc.L.SettingsLanguage), y);
        y += 18f;
        RectTransform langRow = UIFactory.Node("Lang", content);
        UIFactory.InsetTop(langRow, UIFactory.S4, UIFactory.S4, y, 28f);
        string[] langs = { "中文", "English" };
        for (int i = 0; i < langs.Length; i++)
        {
            int index = i;
            bool on = (int)bound.language == i;
            Button b = UIFactory.Button(langRow, "L" + i, langs[i],
                on ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.06f),
                on ? UIFactory.Gold : UIFactory.TextSoft, 11, 10f);
            UIFactory.Place((RectTransform)b.transform, i * 100f, 0f, 96f, 26f);
            b.onClick.AddListener(() =>
            {
                GameAudio.Play(Sfx.Click, 0.7f);
                bound.SetLanguage((GameLanguage)index);
                Apply();
                BuildContent();
            });
        }
    }

    private void Apply()
    {
        bound.Apply();
        if (Changed != null) Changed();
    }

    public void Hide() { if (root != null) root.gameObject.SetActive(false); }
    public void FocusDefault() { UIFocus.Select(closeButton); }
}
