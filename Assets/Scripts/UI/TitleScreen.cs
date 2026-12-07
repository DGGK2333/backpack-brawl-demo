using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 标题界面：新局 / 继续 / 设置 / 图鉴 / 制作名单 / 退出。
public class TitleScreen : MonoBehaviour {
    private RectTransform root;
    private CanvasGroup group;
    private Button continueButton, newRunButton;
    private TextMeshProUGUI lastRunLabel, subtitle, versionLabel, titleLabel;
    private Button creditsButton;
    // 右上角的一键语言切换：不用进设置也能换语言。
    private Button langButton;
    private TextMeshProUGUI langLabel;
    public event Action LanguageClicked;
    public event Action NewRunClicked;
    public event Action ContinueClicked;
    public event Action SettingsClicked;
    public event Action CodexClicked;
    public event Action CreditsClicked;
    public event Action AchievementsClicked;
    public event Action QuitClicked;
    public bool Visible => root != null && root.gameObject.activeSelf;
    public void Build(RectTransform host) {
        root = UIFactory.Node("Title", host);
        UIFactory.Stretch(root); group = root.gameObject.AddComponent<CanvasGroup>();
        Image backdrop = UIFactory.Image(root, "Bg", UIFactory.BgSprite, Color.white, false);
        UIFactory.Stretch(backdrop.rectTransform); backdrop.raycastTarget = true;
        Image scrim = UIFactory.Solid(root, "Scrim", UIFactory.L(0.02f, 0.03f, 0.05f, 0.72f));
        UIFactory.Stretch(scrim.rectTransform);
        RectTransform column = UIFactory.Node("Column", root);
        column.Mid(420f, 560f, 0f, 10f);
        titleLabel = UIFactory.Text(column, "Title", Loc.T(Loc.L.GameTitle), 52f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = titleLabel.rectTransform; tr.TopStretch(0f, 0f, 8f, 86f); UIFactory.AddTextShadow(titleLabel, 0.85f);
        subtitle = UIFactory.Text(column, "Sub", Loc.T(Loc.L.GameSubtitle), 13f, UIFactory.TextSoft, TextAlignmentOptions.Center);
        RectTransform sr = subtitle.rectTransform; sr.TopStretch(0f, 0f, 80f, 184f);
        RectTransform buttons = UIFactory.Node("Buttons", column);
        buttons.TopStretch(0f, 0f, 128f, 590f);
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
        Make(buttons, 5, Loc.T(Loc.L.MenuAchievements), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { if (AchievementsClicked != null) AchievementsClicked(); });
        Make(buttons, 6, Loc.T(Loc.L.MenuQuit), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { if (QuitClicked != null) QuitClicked(); });
        lastRunLabel = UIFactory.Text(column, "LastRun", "", 11.5f, UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform lr = lastRunLabel.rectTransform; lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(0.5f, 0f); lr.offsetMin = new Vector2(0f, 34f); lr.offsetMax = new Vector2(0f, 56f);
        versionLabel = UIFactory.Text(column, "Version", Loc.T(Loc.L.Version, Application.version), 11f,
            UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform vr = versionLabel.rectTransform; vr.anchorMin = new Vector2(0f, 0f); vr.anchorMax = new Vector2(1f, 0f);
        vr.pivot = new Vector2(0.5f, 0f); vr.offsetMin = new Vector2(0f, 10f); vr.offsetMax = new Vector2(0f, 30f); root.gameObject.SetActive(false);
        // 放在列之后建：层级压在上面，右上角这一块点得到
        langButton = UIFactory.Button(root, "LangToggle", LangToggleLabel(), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)langButton.transform, UIFactory.S5, UIFactory.S5, 100f, 32f);
        langLabel = langButton.GetComponentInChildren<TextMeshProUGUI>();
        langButton.onClick.AddListener(() => { GameAudio.Play(Sfx.Click, 0.8f); if (LanguageClicked != null) LanguageClicked(); });
    }
    // 按钮上写「点一下就切过去的那个语言」，而不是当前语言。
    private static string LangToggleLabel() {
        return Loc.T(Loc.Current == Lang.En ? Loc.L.SettingsLangZh : Loc.L.SettingsLangEn);
    }
    private Button Make(RectTransform parent, int index, string label, Color bg, Color fg, Action onClick) {
        Button b = UIFactory.Button(parent, "B" + index, label, bg, fg, 16, 18f);
        RectTransform rt = (RectTransform)b.transform; rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f); rt.offsetMin = new Vector2(0f, 0f); rt.offsetMax = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 46f); rt.anchoredPosition = new Vector2(0f, -index * 54f);
        b.onClick.AddListener(() => {
            GameAudio.Play(Sfx.Click, 0.8f); onClick();
        });
        return b;
    }
    public void Show(bool hasSave, int lastRound) {
        if (root == null) return; root.gameObject.SetActive(true);
        if (langLabel != null) langLabel.text = LangToggleLabel();
        lastRunLabel.text = hasSave ? Loc.T(Loc.L.MenuLastRun, lastRound) : Loc.T(Loc.L.MenuQuitHint);
        // 只改底色不改文字色的话，置灰的「继续」看起来还是可点的
        UIFactory.SetEnabled(continueButton, hasSave, UIFactory.A(UIFactory.Gold, 0.22f), UIFactory.Gold, UIFactory.BuyLockedFg);
        UIFactory.Anim.Enter(group, null); UIFocus.Select(hasSave ? continueButton : newRunButton);
    }
    public void Hide() { if (root != null) root.gameObject.SetActive(false); }
    public void RebuildTexts() {
        if (root == null) return; titleLabel.text = Loc.T(Loc.L.GameTitle); subtitle.text = Loc.T(Loc.L.GameSubtitle);
        versionLabel.text = Loc.T(Loc.L.Version, Application.version); TextMeshProUGUI[] labels = buttonsOf();
        string[] keys = {
            Loc.T(Loc.L.MenuContinue), Loc.T(Loc.L.MenuNewRun), Loc.T(Loc.L.MenuSettings),
            Loc.T(Loc.L.MenuCodex), Loc.T(Loc.L.MenuCredits), Loc.T(Loc.L.MenuAchievements), Loc.T(Loc.L.MenuQuit)
        };
        for (int i = 0; i < labels.Length && i < keys.Length; i++) labels[i].text = keys[i];
        if (langLabel != null) langLabel.text = LangToggleLabel();
    }
    private TextMeshProUGUI[] buttonsOf() {
        // 必须从本界面的 root 往下找：transform 是 MainUIManager 所在的 GameObject，
        // 用它 Find("Column/Buttons") 恒为 null，切语言时就 NullReferenceException
        RectTransform parent = (RectTransform)root.Find("Column/Buttons");
        if (parent == null) return new TextMeshProUGUI[0]; TextMeshProUGUI[] result = new TextMeshProUGUI[parent.childCount];
        for (int i = 0; i < parent.childCount; i++)
            result[i] = parent.GetChild(i).GetComponentInChildren<TextMeshProUGUI>();
        return result;
    }
}
