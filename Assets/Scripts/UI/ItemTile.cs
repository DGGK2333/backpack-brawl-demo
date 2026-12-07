using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 背包里的一件物品。整块由代码搭建：底板 → 图标 → 稀有度描边 → 层数角标 → 共鸣角标。
/// 交互（拖拽 / 右键旋转 / 悬停）全部转交给 <see cref="BackpackGridView"/>，自己只负责长相与状态。
/// </summary>
public class ItemTile : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private BackpackGridView owner;
    private Image frame, icon, glow, badge, synergy;
    private TextMeshProUGUI stackLabel, synergyLabel;
    private float cell = 60f;
    private bool hovering;

    public Item Item { get; private set; }
    public RectTransform Rect { get { return (RectTransform)transform; } }
    public bool IsDragging { get; set; }

    private void EnsureBuilt()
    {
        if (frame != null) return;

        frame = gameObject.AddComponent<Image>();
        frame.sprite = UIFactory.PanelSmSprite;
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = true;

        glow = UIFactory.Solid(transform, "Glow", Color.clear);
        UIFactory.Stretch(glow.rectTransform);
        glow.gameObject.AddComponent<RectMask2D>();

        icon = UIFactory.Image(transform, "Icon", null, Color.white, false);
        icon.type = Image.Type.Simple;
        icon.preserveAspect = true;
        RectTransform ir = icon.rectTransform;
        ir.anchorMin = new Vector2(0.08f, 0.08f);
        ir.anchorMax = new Vector2(0.92f, 0.92f);
        ir.offsetMin = Vector2.zero;
        ir.offsetMax = Vector2.zero;

        // 层数角标：右下角，等比拉伸整张胶囊（18px 高时九宫格边距会被压缩，不能用 Sliced）
        badge = UIFactory.Pill(transform, "Badge", UIFactory.BadgeBg);
        UIFactory.Stretch(badge.rectTransform);
        badge.rectTransform.anchorMin = new Vector2(1f, 0f);
        badge.rectTransform.anchorMax = new Vector2(1f, 0f);
        badge.rectTransform.pivot = new Vector2(1f, 0f);
        badge.rectTransform.anchoredPosition = new Vector2(-2f, 2f);
        badge.rectTransform.sizeDelta = new Vector2(24f, 16f);
        badge.gameObject.SetActive(false);

        stackLabel = UIFactory.Text(badge.transform, "Count", "1", 11f, UIFactory.Green,
            TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(stackLabel.rectTransform);
        stackLabel.verticalAlignment = VerticalAlignmentOptions.Middle;

        // 共鸣角标：左上角
        synergy = UIFactory.Pill(transform, "Synergy", UIFactory.A(UIFactory.Gold, 0.22f));
        RectTransform sr = synergy.rectTransform;
        sr.anchorMin = new Vector2(0f, 1f);
        sr.anchorMax = new Vector2(0f, 1f);
        sr.pivot = new Vector2(0f, 1f);
        sr.anchoredPosition = new Vector2(2f, -2f);
        sr.sizeDelta = new Vector2(24f, 16f);
        synergy.gameObject.SetActive(false);

        synergyLabel = UIFactory.Text(synergy.transform, "Count", "1", 11f, UIFactory.Gold,
            TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(synergyLabel.rectTransform);
        synergyLabel.verticalAlignment = VerticalAlignmentOptions.Middle;

        frame.color = UIFactory.Card;
        frame.sprite = UIFactory.PanelSmSprite;
    }

    public void Bind(Item newItem, BackpackGridView newOwner, float cellSize, int synergyCount = 0)
    {
        EnsureBuilt();
        owner = newOwner;
        Item = newItem;
        cell = cellSize;

        ItemData d = newItem != null ? newItem.data : null;
        icon.sprite = d != null ? ItemArt.Get(d) : null;
        icon.enabled = icon.sprite != null;
        icon.color = Color.white;

        RefreshFrame();
        ApplyBadges(synergyCount);
        SetVisualState(false);
        SetSynergyState(false);
        SetMergeState(false);
        SetIconRotation(newItem != null && newItem.isRotated);
    }

    /// <summary>稀有度决定描边色，普通品质用中性灰，避免整屏彩虹。</summary>
    private void RefreshFrame()
    {
        if (Item == null) return;
        Color rarity = UIFactory.RarityColor(Item.data.rarity);
        frame.color = UIFactory.Card;
        glow.color = UIFactory.A(rarity, Item.data.rarity == ItemRarity.Common ? 0.06f : 0.13f);
    }

    private void ApplyBadges(int synergyCount)
    {
        bool hasStack = Item != null && Item.stackCount > 1;
        badge.gameObject.SetActive(hasStack);
        if (hasStack) stackLabel.text = "x" + Item.stackCount;

        bool hasSynergy = synergyCount > 0;
        synergy.gameObject.SetActive(hasSynergy);
        if (hasSynergy) synergyLabel.text = synergyCount.ToString();
    }

    /// <summary>旋转后图标要跟着转，否则 1×3 的物品看起来还是 1×3。</summary>
    public void SetIconRotation(bool rotated)
    {
        if (icon == null) return;
        icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotated ? -90f : 0f);
        // 1×N 的物品旋转后长宽互换，图标框也要跟着换，不然会缩成一条
        bool swap = rotated;
        RectTransform ir = icon.rectTransform;
        ir.anchorMin = swap ? new Vector2(0.08f, 0.08f) : new Vector2(0.08f, 0.08f);
        ir.anchorMax = swap ? new Vector2(0.92f, 0.92f) : new Vector2(0.92f, 0.92f);
        ir.offsetMin = Vector2.zero;
        ir.offsetMax = Vector2.zero;
    }

    public void SetVisualState(bool value)
    {
        hovering = value;
        if (frame == null) return;
        frame.color = value ? UIFactory.CardHover : UIFactory.Card;
        transform.localScale = Vector3.one * (value ? 1.03f : 1f);
    }

    public void SetSynergyState(bool value)
    {
        if (glow == null) return;
        Color rarity = Item != null ? UIFactory.RarityColor(Item.data.rarity) : UIFactory.TextMuted;
        glow.color = value ? UIFactory.A(UIFactory.Gold, 0.30f) : UIFactory.A(rarity, 0.10f);
        if (frame != null) frame.color = value ? UIFactory.Lit(UIFactory.Card, 0.10f) : (hovering ? UIFactory.CardHover : UIFactory.Card);
    }

    public void SetMergeState(bool value)
    {
        if (glow == null) return;
        if (value) glow.color = UIFactory.A(UIFactory.Gold, 0.42f);
    }

    // ------------------------------------------------------------ 交互

    public void OnBeginDrag(PointerEventData eventData) { if (owner != null) owner.BeginDrag(this, eventData); }
    public void OnDrag(PointerEventData eventData) { if (owner != null) owner.UpdateDrag(eventData); }
    public void OnEndDrag(PointerEventData eventData) { if (owner != null) owner.EndDrag(this, eventData); }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner == null) return;
        SetVisualState(true);
        owner.NotifyHover(Item, true);
        if (!IsDragging) GameAudio.Play(Sfx.Hover, 0.35f);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner == null) return;
        SetVisualState(false);
        SetSynergyState(false);
        owner.NotifyHover(Item, false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (owner == null || Item == null) return;
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            GameAudio.Play(Sfx.Rotate, 0.7f);
            owner.RequestRotate(Item);
        }
    }
}
