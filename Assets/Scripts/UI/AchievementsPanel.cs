using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 成就面板：6 项成就的解锁状态一览，标题界面与暂停菜单都能打开。
// 之前成就只有 Loc 文案与解锁调用，没有任何地方能看见，玩家拿不到反馈。
public class AchievementsPanel : MonoBehaviour {
    // 关闭按钮交回 MainUIManager，保证 UIFocus.Push/Pop 配对。
    public event System.Action CloseRequested;
    private RectTransform root, content;
    private CanvasGroup group;
    private TextMeshProUGUI title, progress;
    private Button close;
    private readonly List<TextMeshProUGUI> names = new List<TextMeshProUGUI>(8);
    private readonly List<TextMeshProUGUI> descs = new List<TextMeshProUGUI>(8);
    public bool Visible => root != null && root.gameObject.activeSelf;
    public int RowCount => content != null ? content.childCount : 0;
    public RectTransform Layer => root;
    public void Build(RectTransform host) {
        root = UIFactory.Node("Achievements", host); UIFactory.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();
        Image dim = UIFactory.DimLayer(root, "Dim");
        Image frame = UIFactory.CardPanel(root, "Frame", UIFactory.PanelBg);
        RectTransform ft = frame.rectTransform; ft.Mid(760f, 540f);
        UIFactory.AccentBar(ft, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        title = UIFactory.Text(ft, "Title", Loc.T(Loc.L.AchPanelTitle), 20f, UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S3, 420f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;
        progress = UIFactory.Text(ft, "Progress", "", 11.5f, UIFactory.Gold, TextAlignmentOptions.Left);
        UIFactory.Place(progress.rectTransform, UIFactory.S6 + UIFactory.S3, 44f, 420f, 18f);
        progress.verticalAlignment = VerticalAlignmentOptions.Middle;
        close = UIFactory.Button(ft, "Close", Loc.T(Loc.L.Close), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)close.transform, UIFactory.S5, UIFactory.S3, 88f, 30f);
        close.onClick.AddListener(() => { GameAudio.Play(Sfx.Click, 0.8f); if (CloseRequested != null) CloseRequested(); else Close(); });
        RectTransform viewport = UIFactory.Node("Viewport", ft);
        UIFactory.FillRegion(viewport, UIFactory.S5, 80f, UIFactory.S5, UIFactory.S5); viewport.gameObject.AddComponent<RectMask2D>();
        content = UIFactory.Node("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f); content.sizeDelta = Vector2.zero; ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
        scroll.scrollSensitivity = 32f; scroll.movementType = ScrollRect.MovementType.Clamped; root.gameObject.SetActive(false);
    }
    public void Show() {
        if (root == null) return; root.gameObject.SetActive(true);
        Rebuild(); UIFactory.Anim.Enter(group, root.GetChild(1) as RectTransform); FocusDefault();
    }
    public void Close() { if (root != null) root.gameObject.SetActive(false); }
    public void FocusDefault() { if (close != null) UIFocus.Select(close); }
    public void Rebuild() {
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--) {
            Transform t = content.GetChild(i); t.SetParent(null, false); Destroy(t.gameObject);
        }
        names.Clear(); descs.Clear();
        const float rowH = 62f, gap = 8f;
        for (int i = 0; i < Achievements.All.Length; i++) {
            string id = Achievements.All[i]; bool got = AchievementState.IsUnlocked(id);
            Image row = UIFactory.CardPanel(content, "Row" + i, got ? UIFactory.Card : UIFactory.PanelDeep);
            RectTransform rt = row.rectTransform; rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -i * (rowH + gap)); rt.sizeDelta = new Vector2(0f, rowH);
            // 左侧状态点：解锁是金色实心，未解锁是暗色空心
            Image dot = UIFactory.Circle(rt, "Dot", got ? UIFactory.Gold : UIFactory.L(1f, 1f, 1f, 0.12f));
            UIFactory.Place(dot.rectTransform, UIFactory.S4, 23f, 14f, 14f);
            TextMeshProUGUI name = UIFactory.Text(rt, "Name", AchievementState.NameOf(id), 14f,
                got ? UIFactory.TextMain : UIFactory.TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            UIFactory.Place(name.rectTransform, 38f, 10f, 600f, 20f); name.verticalAlignment = VerticalAlignmentOptions.Middle;
            name.overflowMode = TextOverflowModes.Ellipsis;
            TextMeshProUGUI desc = UIFactory.Text(rt, "Desc", got ? AchievementState.DescOf(id) : Loc.T(Loc.L.AchLockedHint), 11.5f,
                got ? UIFactory.TextFaint : UIFactory.TextMuted, TextAlignmentOptions.Left);
            UIFactory.Place(desc.rectTransform, 38f, 32f, 600f, 18f); desc.verticalAlignment = VerticalAlignmentOptions.Middle;
            desc.overflowMode = TextOverflowModes.Ellipsis; names.Add(name); descs.Add(desc);
        }
        content.sizeDelta = new Vector2(0f, Mathf.Max(1f, Achievements.All.Length * (rowH + gap)));
        content.anchoredPosition = Vector2.zero; RefreshProgress();
    }
    private void RefreshProgress() {
        if (progress != null) progress.text = Loc.T(Loc.L.AchProgress, AchievementState.UnlockedCount, AchievementState.Total);
    }
    public void RebuildTexts() {
        if (title != null) title.text = Loc.T(Loc.L.AchPanelTitle);
        if (close != null) { var label = close.GetComponentInChildren<TextMeshProUGUI>(); if (label != null) label.text = Loc.T(Loc.L.Close); }
        Rebuild();
    }
}
