using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 装备图鉴：全部物品按类型筛选浏览。打开即视为解锁「博览群书」。
/// </summary>
public class CodexPanel : MonoBehaviour
{
    private RectTransform root, content;
    private readonly List<Button> filterButtons = new List<Button>(5);
    private readonly List<TextMeshProUGUI> filterLabels = new List<TextMeshProUGUI>(5);
    private int filter;   // 0 全部 / 1 武器 / 2 防具 / 3 饰品 / 4 消耗品

    public bool Visible { get { return root != null && root.gameObject.activeSelf; } }
    public RectTransform Layer { get { return root; } }
    public int CardCount { get { return content != null ? content.childCount : 0; } }

    public void Build(RectTransform host)
    {
        root = UIFactory.Node("Codex", host);
        UIFactory.Stretch(root);

        Image dim = UIFactory.Solid(root, "Dim", UIFactory.Dim);
        UIFactory.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image frame = UIFactory.CardPanel(root, "Frame", UIFactory.PanelBg);
        RectTransform ft = frame.rectTransform;
        ft.anchorMin = new Vector2(0.5f, 0.5f);
        ft.anchorMax = new Vector2(0.5f, 0.5f);
        ft.pivot = new Vector2(0.5f, 0.5f);
        ft.sizeDelta = new Vector2(980f, 660f);

        UIFactory.AccentBar(ft, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        TextMeshProUGUI title = UIFactory.Text(ft, "Title", Loc.T(Loc.L.CodexTitle), 20f, UIFactory.TextMain,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S3, 400f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;

        Button close = UIFactory.Button(ft, "Close", Loc.T(Loc.L.Close), UIFactory.L(1f, 1f, 1f, 0.08f),
            UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)close.transform, UIFactory.S5, UIFactory.S3, 88f, 30f);
        close.onClick.AddListener(() => { GameAudio.Play(Sfx.Click, 0.8f); Close(); });

        // 筛选行
        RectTransform filters = UIFactory.Node("Filters", ft);
        UIFactory.InsetTop(filters, UIFactory.S5, UIFactory.S5, 56f, 32f);
        string[] names =
        {
            Loc.T(Loc.L.CodexAll), Loc.T(Loc.L.CodexWeapons), Loc.T(Loc.L.CodexArmors),
            Loc.T(Loc.L.CodexAccessories), Loc.T(Loc.L.CodexConsumables)
        };
        float fw = (980f - UIFactory.S5 * 2f - UIFactory.S2 * 4f) / 5f;
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            Button b = UIFactory.Button(filters, "F" + i, names[i], UIFactory.L(1f, 1f, 1f, 0.06f), UIFactory.TextSoft,
                12, 12f);
            UIFactory.Place((RectTransform)b.transform, i * (fw + UIFactory.S2), 0f, fw, 30f);
            b.onClick.AddListener(() => { GameAudio.Play(Sfx.PageTurn, 0.6f); SetFilter(index); });
            filterButtons.Add(b);
            filterLabels.Add(b.GetComponentInChildren<TextMeshProUGUI>());
        }

        // 滚动区
        RectTransform viewport = UIFactory.Node("Viewport", ft);
        UIFactory.FillRegion(viewport, UIFactory.S5, 100f, UIFactory.S5, UIFactory.S5);
        viewport.gameObject.AddComponent<RectMask2D>();

        content = UIFactory.Node("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 32f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        root.gameObject.SetActive(false);
    }

    public void Show()
    {
        if (root == null) return;
        root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(root.gameObject.GetComponent<CanvasGroup>() ?? root.gameObject.AddComponent<CanvasGroup>(),
            (RectTransform)root.GetChild(1));
        SetFilter(0);
        Rebuild();
        FocusDefault();
        SteamBridge.Unlock(Achievements.AllCodex);
    }

    public void FocusDefault() { if (filterButtons.Count > 0) UIFocus.Select(filterButtons[0]); }
    public void Close() { if (root != null) root.gameObject.SetActive(false); }

    public void SetFilter(int index)
    {
        filter = Mathf.Clamp(index, 0, 4);
        for (int i = 0; i < filterButtons.Count; i++)
        {
            bool on = i == filter;
            Image img = filterButtons[i].targetGraphic as Image;
            if (img != null) img.color = on ? UIFactory.A(UIFactory.Gold, 0.22f) : UIFactory.L(1f, 1f, 1f, 0.06f);
            filterLabels[i].color = on ? UIFactory.Gold : UIFactory.TextSoft;
        }
        Rebuild();
    }

    public void ScrollToTop() { if (content != null) content.anchoredPosition = Vector2.zero; }

    private void Rebuild()
    {
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Transform t = content.GetChild(i);
            t.SetParent(null, false);
            Destroy(t.gameObject);
        }

        List<ItemData> all = ItemFactory.GetShopPool();
        all.Sort((a, b) =>
        {
            if (a.itemType != b.itemType) return a.itemType - b.itemType;
            return a.rarity != b.rarity ? a.rarity - b.rarity : a.id - b.id;
        });

        int columns = 4;
        const float cardW = 206f, cardH = 96f, gap = 10f;
        int shown = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (filter != 0 && (int)all[i].itemType != filter - 1) continue;
            BuildCard(all[i], shown, columns, cardW, cardH, gap);
            shown++;
        }

        int rows = Mathf.CeilToInt(shown / (float)columns);
        content.sizeDelta = new Vector2(0f, Mathf.Max(1f, rows * (cardH + gap)));
        ScrollToTop();
    }

    private void BuildCard(ItemData d, int index, int columns, float w, float h, float gap)
    {
        int col = index % columns, row = index / columns;
        Image frame = UIFactory.CardPanel(content, "Card" + index, UIFactory.Card);
        RectTransform rt = frame.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(col * (w + gap), -row * (h + gap));
        rt.sizeDelta = new Vector2(w, h);
        UIFactory.AddStroke(frame, UIFactory.A(UIFactory.RarityColor(d.rarity), 0.5f));

        Image icon = UIFactory.Icon(rt, "Icon", ItemArt.Get(d), Color.white);
        UIFactory.Place(icon.rectTransform, UIFactory.S2, UIFactory.S2, 44f, 44f);

        TextMeshProUGUI name = UIFactory.Text(rt, "Name", d.itemName, 13f, UIFactory.TextMain,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(name.rectTransform, 56f, UIFactory.S2, w - 64f, 18f);
        name.verticalAlignment = VerticalAlignmentOptions.Middle;
        name.overflowMode = TextOverflowModes.Ellipsis;

        TextMeshProUGUI meta = UIFactory.Text(rt, "Meta",
            Loc.T(Loc.L.RarityCommon + (int)d.rarity) + " · " + d.TypeName + " · " + d.gridWidth + "×" + d.gridHeight,
            11f, UIFactory.RarityColor(d.rarity), TextAlignmentOptions.Left);
        UIFactory.Place(meta.rectTransform, 56f, 32f, w - 64f, 16f);
        meta.verticalAlignment = VerticalAlignmentOptions.Middle;

        TextMeshProUGUI stats = UIFactory.Paragraph(rt, "Stats", d.StatsLine(), 11f, UIFactory.TextSoft);
        RectTransform sr = stats.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(1f, 0f);
        sr.pivot = new Vector2(0.5f, 0f);
        sr.offsetMin = new Vector2(56f, UIFactory.S2);
        sr.offsetMax = new Vector2(-UIFactory.S2, 30f);
        stats.overflowMode = TextOverflowModes.Ellipsis;
    }

    public void RebuildTexts()
    {
        if (filterLabels.Count == 0) return;
        string[] names =
        {
            Loc.T(Loc.L.CodexAll), Loc.T(Loc.L.CodexWeapons), Loc.T(Loc.L.CodexArmors),
            Loc.T(Loc.L.CodexAccessories), Loc.T(Loc.L.CodexConsumables)
        };
        for (int i = 0; i < filterLabels.Count && i < names.Length; i++) filterLabels[i].text = names[i];
        Rebuild();
    }
}
