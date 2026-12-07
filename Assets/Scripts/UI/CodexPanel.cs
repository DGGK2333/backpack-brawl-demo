using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 装备图鉴：全部物品按类型筛选浏览。打开即视为解锁「博览群书」。
public class CodexPanel : MonoBehaviour {
    // 「关闭」按钮统一交回 MainUIManager：焦点栈的 Push/Pop 在那边配对，
    // 面板自己直接 Close() 会让栈只涨不落，之后键盘/手柄焦点就丢了。
    public event System.Action CloseRequested;
    private RectTransform root, content;
    private readonly List<Button> filterButtons = new List<Button>(5);
    private readonly List<TextMeshProUGUI> filterLabels = new List<TextMeshProUGUI>(5);
    private int filter; // 0 全部 / 1 武器 / 2 防具 / 3 饰品 / 4 消耗品
    // 「博览群书」要真的把每一件装备都翻到，而不是打开面板就白给。
    private static readonly HashSet<int> seen = new HashSet<int>();
    private static bool seenLoaded;
    private const string SeenKey = "bp_codex_seen_v1";
    private static void LoadSeen() {
        if (seenLoaded) return; seenLoaded = true; string raw = PlayerPrefs.GetString(SeenKey, ""); if (string.IsNullOrEmpty(raw)) return;
        string[] parts = raw.Split(','); for (int i = 0; i < parts.Length; i++) { int id; if (int.TryParse(parts[i], out id)) seen.Add(id); }
    }
    private static bool seenDirty;
    // 只改内存中的集合；真正落盘在 FlushSeen 里做一次。
    // 以前每张卡都重拼一遍全量串再 SetString，翻一次图鉴是 O(n²) 的字符串拼接。
    private static void NoteSeen(int id) { LoadSeen(); if (seen.Add(id)) seenDirty = true; }
    private static void FlushSeen() {
        if (!seenDirty) return; seenDirty = false; System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (int value in seen) { if (sb.Length > 0) sb.Append(','); sb.Append(value); }
        PlayerPrefs.SetString(SeenKey, sb.ToString()); PlayerPrefs.Save();
    }
    public bool Visible => root != null && root.gameObject.activeSelf;
    public RectTransform Layer => root;
    // 卡数按实际渲染的条目算，空状态提示不算一张卡。
    private int shownCount;
    public int CardCount => shownCount;
    public void Build(RectTransform host) {
        // BuildUI 会重跑这里（切语言），旧筛选按钮已销毁：不清表就会遍历到已销毁对象
        filterButtons.Clear(); filterLabels.Clear();
        root = UIFactory.Node("Codex", host);
        UIFactory.Stretch(root);
        Image dim = UIFactory.DimLayer(root, "Dim");
        Image frame = UIFactory.Modal(root, "Frame", 980f, 660f); RectTransform ft = frame.rectTransform;
        UIFactory.AccentBar(ft, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        TextMeshProUGUI title = UIFactory.Text(ft, "Title", Loc.T(Loc.L.CodexTitle), 20f, UIFactory.TextMain,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S3, 400f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;
        Button close = UIFactory.Button(ft, "Close", Loc.T(Loc.L.Close), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)close.transform, UIFactory.S5, UIFactory.S3, 88f, 30f);
        close.onClick.AddListener(() => { GameAudio.Play(Sfx.Click, 0.8f); if (CloseRequested != null) CloseRequested(); else Close(); });
        // 筛选行
        RectTransform filters = UIFactory.Node("Filters", ft);
        UIFactory.InsetTop(filters, UIFactory.S5, UIFactory.S5, 56f, 32f);
        string[] names = {
            Loc.T(Loc.L.CodexAll), Loc.T(Loc.L.CodexWeapons), Loc.T(Loc.L.CodexArmors), Loc.T(Loc.L.CodexAccessories), Loc.T(Loc.L.CodexConsumables)
        };
        float fw = (980f - UIFactory.S5 * 2f - UIFactory.S2 * 4f) / 5f;
        for (int i = 0; i < names.Length; i++) {
            int index = i;
            Button b = UIFactory.Button(filters, "F" + i, names[i], UIFactory.L(1f, 1f, 1f, 0.06f), UIFactory.TextSoft, 12, 12f);
            UIFactory.Place((RectTransform)b.transform, i * (fw + UIFactory.S2), 0f, fw, 30f);
            b.onClick.AddListener(() => { GameAudio.Play(Sfx.PageTurn, 0.6f); SetFilter(index); }); filterButtons.Add(b);
            filterLabels.Add(b.GetComponentInChildren<TextMeshProUGUI>());
        }
        // 滚动区
        RectTransform viewport = UIFactory.Node("Viewport", ft);
        UIFactory.FillRegion(viewport, UIFactory.S5, 100f, UIFactory.S5, UIFactory.S5); viewport.gameObject.AddComponent<RectMask2D>();
        // 滚轮/拖拽需要可命中的 graphic，而卡片本身全是 raycastTarget=false
        UIFactory.AddHitPlate(viewport);
        content = UIFactory.Node("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero; ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.content = content;
        scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 32f;
        scroll.movementType = ScrollRect.MovementType.Clamped; root.gameObject.SetActive(false);
    }
    public void Show() {
        if (root == null) return; root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(root.gameObject.GetComponent<CanvasGroup>() ?? root.gameObject.AddComponent<CanvasGroup>(),
            (RectTransform)root.GetChild(1));
        // 保留上次的筛选：每次打开都退回「全部」会让人反复重新点。
        SetFilter(filter); FocusDefault();
    }
    public void FocusDefault() { if (filterButtons.Count > 0) UIFocus.Select(filterButtons[0]); }
    public void Close() { FlushSeen(); if (root != null) root.gameObject.SetActive(false); }
    public void SetFilter(int index) {
        filter = Mathf.Clamp(index, 0, 4);
        for (int i = 0; i < filterButtons.Count; i++) {
            bool on = i == filter; Image img = filterButtons[i].targetGraphic as Image;
            if (img != null) img.color = on ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.06f);
            filterLabels[i].color = on ? UIFactory.Gold : UIFactory.TextSoft;
        }
        Rebuild();
    }
    public void ScrollToTop() { if (content != null) content.anchoredPosition = Vector2.zero; }
    private void Rebuild() {
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--) {
            Transform t = content.GetChild(i); t.SetParent(null, false); Destroy(t.gameObject);
        }
        List<ItemData> all = ItemFactory.GetShopPool();
        all.Sort((a, b) => {
            if (a.itemType != b.itemType) return a.itemType - b.itemType; return a.rarity != b.rarity ? a.rarity - b.rarity : a.id - b.id;
        });
        int columns = 4;
        const float cardW = 206f, cardH = 96f, gap = 10f;
        int shown = 0;
        for (int i = 0; i < all.Count; i++) {
            if (filter != 0 && (int)all[i].itemType != filter - 1) continue; NoteSeen(all[i].id); BuildCard(all[i], shown, columns, cardW, cardH, gap); shown++;
        }
        shownCount = shown; FlushSeen();
        if (shown == 0) {
            TextMeshProUGUI empty = UIFactory.Text(content, "Empty", Loc.T(Loc.L.CodexEmpty), 13f, UIFactory.TextFaint, TextAlignmentOptions.Center);
            UIFactory.InsetTop(empty.rectTransform, 0f, 0f, 24f, 24f); content.sizeDelta = new Vector2(0f, 64f);
        }
        int rows = Mathf.CeilToInt(shown / (float)columns); if (shown > 0) content.sizeDelta = new Vector2(0f, Mathf.Max(1f, rows * (cardH + gap)));
        ScrollToTop(); if (seen.Count >= all.Count) AchievementState.Unlock(Achievements.AllCodex);
    }
    private void BuildCard(ItemData d, int index, int columns, float w, float h, float gap) {
        int col = index % columns, row = index / columns;
        Image frame = UIFactory.CardPanel(content, "Card" + index, UIFactory.Card);
        RectTransform rt = frame.rectTransform; rt.At(col * (w + gap), row * (h + gap), w, h);
        UIFactory.AddStroke(frame, UIFactory.A(UIFactory.RarityColor(d.rarity), 0.5f));
        Image icon = UIFactory.Icon(rt, "Icon", ItemArt.Get(d), Color.white);
        UIFactory.Place(icon.rectTransform, UIFactory.S2, UIFactory.S2, 44f, 44f);
        TextMeshProUGUI name = UIFactory.Text(rt, "Name", d.LocalizedName, 13f, UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(name.rectTransform, 56f, UIFactory.S2, w - 64f, 18f); name.verticalAlignment = VerticalAlignmentOptions.Middle;
        name.overflowMode = TextOverflowModes.Ellipsis;
        TextMeshProUGUI meta = UIFactory.Text(rt, "Meta",
            Loc.T(Loc.L.RarityCommon + (int)d.rarity) + " · " + d.TypeName + " · " + d.gridWidth + "×" + d.gridHeight,
            11f, UIFactory.RarityColor(d.rarity), TextAlignmentOptions.Left);
        UIFactory.Place(meta.rectTransform, 56f, 32f, w - 64f, 16f); meta.verticalAlignment = VerticalAlignmentOptions.Middle;
        TextMeshProUGUI stats = UIFactory.Paragraph(rt, "Stats", d.StatsLine(), 11f, UIFactory.TextSoft);
        RectTransform sr = stats.rectTransform; sr.anchorMin = new Vector2(0f, 0f); sr.anchorMax = new Vector2(1f, 0f);
        sr.pivot = new Vector2(0.5f, 0f); sr.offsetMin = new Vector2(56f, UIFactory.S2); sr.offsetMax = new Vector2(-UIFactory.S2, 30f);
        stats.overflowMode = TextOverflowModes.Ellipsis;
    }
    public void RebuildTexts() {
        if (filterLabels.Count == 0) return;
        string[] names = {
            Loc.T(Loc.L.CodexAll), Loc.T(Loc.L.CodexWeapons), Loc.T(Loc.L.CodexArmors), Loc.T(Loc.L.CodexAccessories), Loc.T(Loc.L.CodexConsumables)
        };
        for (int i = 0; i < filterLabels.Count && i < names.Length; i++) filterLabels[i].text = names[i]; Rebuild();
    }
}
