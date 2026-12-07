using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 商店：4 个货位的大卡片 + 底部操作条（刷新 / 冻结）。
/// 卡片本身支持拖拽入包（按 R 旋转），也可以点「购买」自动塞空位。
/// </summary>
public class ShopPanel : MonoBehaviour
{
    public Func<ItemData, int, bool> TryPurchase;
    public Func<int, bool> TryRefresh;
    /// <summary>拖拽购买：data, price, x, y, rotated → 是否成功。</summary>
    public Func<ItemData, int, int, int, bool, bool> TryPurchaseAt;
    public Action<string> Refused;
    public event Action FreezeChanged;
    public event Action<ItemData, bool> HoverChanged;

    public BackpackGridView PlayerGrid;
    public RectTransform DragLayer;

    private readonly List<Card> cards = new List<Card>(4);
    private RectTransform content;
    private Button refreshButton;
    private TextMeshProUGUI refreshLabel;
    private Button freezeButton;
    private TextMeshProUGUI freezeLabel;
    private Image freezeBg;

    private int gold;
    private int refreshPrice = 2;
    private bool locked;
    private bool frozen;

    public int OfferCount { get { return cards.Count; } }
    public bool Locked { get { return locked; } }
    public bool Frozen { get { return frozen; } }
    internal float Cell { get { return PrepScreen.PlayerCell; } }

    /// <summary>一个货位的全部可视部件。</summary>
    private class Card
    {
        public RectTransform Root;
        public Image Frame, Strip, IconBg, Icon, Badge;
        public TextMeshProUGUI Name, Stats, Price, BadgeLabel, SoldStamp;
        public Button Buy;
        public TextMeshProUGUI BuyLabel;
        public ItemData Data;
        public bool IsSold;
        public RectTransform Hover;
    }

    public void Build()
    {
        RectTransform root = (RectTransform)transform;

        TextMeshProUGUI title = UIFactory.Text(root, "Title", "商店", 15f, UIFactory.TextMain,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S4, 12f, 200f, 24f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;

        content = UIFactory.Node("Cards", root);
        UIFactory.Stretch(content);

        for (int i = 0; i < 4; i++) cards.Add(BuildCard(content, i));
        BuildActionBar(root);
    }

    private Card BuildCard(RectTransform parent, int index)
    {
        Card c = new Card();
        int col = index % 2, row = index / 2;
        RectTransform rt = UIFactory.Node("Card" + index, parent);
        // 2×2 自适应：格子按父级宽度均分，留 12 边距与 8 间隙
        rt.anchorMin = new Vector2(col * 0.5f, 0.5f - row * 0.5f);
        rt.anchorMax = new Vector2(col * 0.5f + 0.5f, 1f - row * 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        float pad = index % 2 == 0 ? 0f : 4f;
        rt.offsetMin = new Vector2(index % 2 == 0 ? UIFactory.S4 : 0f, index / 2 == 1 ? UIFactory.S6 + 4f : UIFactory.S5);
        rt.offsetMax = new Vector2(index % 2 == 0 ? -4f : -UIFactory.S4, index / 2 == 1 ? -4f : -(UIFactory.S6 + 4f));

        c.Root = rt;
        c.Frame = UIFactory.CardPanel(rt, "Frame", UIFactory.Card);
        UIFactory.Stretch(c.Frame.rectTransform);
        c.Frame.raycastTarget = true;

        c.Strip = UIFactory.Solid(rt, "Rarity", UIFactory.Blue);
        UIFactory.Place(c.Strip.rectTransform, 0f, 0f, 3f, 0f);
        RectTransform sr = c.Strip.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(0f, 1f);
        sr.offsetMin = new Vector2(0f, 0f);
        sr.offsetMax = new Vector2(3f, 0f);

        c.IconBg = UIFactory.Image(rt, "IconBg", UIFactory.PanelSmSprite, UIFactory.A(UIFactory.Void, 0.5f));
        UIFactory.Place(c.IconBg.rectTransform, UIFactory.S3, 34f, 56f, 56f);
        c.Icon = UIFactory.Icon(c.IconBg.transform, "Icon", null, Color.white);
        UIFactory.Stretch(c.Icon.rectTransform);

        c.Name = UIFactory.Text(rt, "Name", "", 14f, UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(c.Name.rectTransform, UIFactory.S3 + 62f, 34f, 120f, 20f);
        c.Name.verticalAlignment = VerticalAlignmentOptions.Middle;
        c.Name.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform nr = c.Name.rectTransform;
        nr.anchorMin = new Vector2(0f, 1f);
        nr.anchorMax = new Vector2(1f, 1f);
        nr.offsetMin = new Vector2(72f, -56f);
        nr.offsetMax = new Vector2(-UIFactory.S2, -36f);

        c.Badge = UIFactory.Pill(rt, "Badge", UIFactory.A(UIFactory.Gold, 0.20f));
        RectTransform br = c.Badge.rectTransform;
        br.anchorMin = br.anchorMax = new Vector2(0f, 1f);
        br.pivot = new Vector2(0f, 1f);
        br.anchoredPosition = new Vector2(72f, -58f);
        br.sizeDelta = new Vector2(56f, 17f);
        c.BadgeLabel = UIFactory.Text(c.Badge.transform, "L", "", 11f, UIFactory.Gold, TextAlignmentOptions.Center,
            FontStyles.Bold);
        UIFactory.Stretch(c.BadgeLabel.rectTransform);
        c.BadgeLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
        c.Badge.gameObject.SetActive(false);

        c.Stats = UIFactory.Paragraph(rt, "Stats", "", 11.5f, UIFactory.TextSoft, TextAlignmentOptions.TopLeft, 2f);
        RectTransform st = c.Stats.rectTransform;
        st.anchorMin = new Vector2(0f, 0f);
        st.anchorMax = new Vector2(1f, 0f);
        st.pivot = new Vector2(0.5f, 0f);
        st.offsetMin = new Vector2(UIFactory.S3, 52f);
        st.offsetMax = new Vector2(-UIFactory.S3, 96f);
        c.Stats.overflowMode = TextOverflowModes.Ellipsis;

        c.SoldStamp = UIFactory.Text(rt, "Sold", Loc.T(Loc.L.Sold), 15f, UIFactory.L(1f, 1f, 1f, 0.62f),
            TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.PlaceCenter(c.SoldStamp.rectTransform, 140f, 30f);
        c.SoldStamp.gameObject.SetActive(false);

        c.Buy = UIFactory.Button(rt, "Buy", Loc.T(Loc.L.Buy), UIFactory.BuyReadyBg, UIFactory.BuyReadyFg, 13, 10f);
        RectTransform buyRt = (RectTransform)c.Buy.transform;
        buyRt.anchorMin = new Vector2(0f, 0f);
        buyRt.anchorMax = new Vector2(1f, 0f);
        buyRt.pivot = new Vector2(0.5f, 0f);
        buyRt.offsetMin = new Vector2(UIFactory.S3, UIFactory.S3 + 4f);
        buyRt.offsetMax = new Vector2(-UIFactory.S3, UIFactory.S3 + 36f);
        c.BuyLabel = c.Buy.GetComponentInChildren<TextMeshProUGUI>();

        c.Price = UIFactory.Text(rt, "Price", "", 11.5f, UIFactory.TextFaint, TextAlignmentOptions.Right);
        RectTransform pr = c.Price.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(1f, 1f);
        pr.pivot = new Vector2(1f, 1f);
        pr.anchoredPosition = new Vector2(-UIFactory.S3, -36f);
        pr.sizeDelta = new Vector2(60f, 18f);
        c.Price.verticalAlignment = VerticalAlignmentOptions.Middle;

        int idx = index;
        c.Buy.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            Purchase(idx);
        });

        ShopCardInput input = rt.gameObject.AddComponent<ShopCardInput>();
        input.Bind(this, idx);
        return c;
    }

    private void BuildActionBar(RectTransform root)
    {
        RectTransform bar = UIFactory.Node("Actions", root);
        UIFactory.Stretch(bar);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.offsetMin = new Vector2(UIFactory.S4, UIFactory.S5);
        bar.offsetMax = new Vector2(-UIFactory.S4, UIFactory.S5 + 34f);

        refreshButton = UIFactory.Button(bar, "Refresh", Loc.T(Loc.L.ToastRefreshed), UIFactory.L(1f, 1f, 1f, 0.08f),
            UIFactory.TextSoft, 12, 10f);
        RectTransform rr = (RectTransform)refreshButton.transform;
        rr.anchorMin = new Vector2(0f, 0f);
        rr.anchorMax = new Vector2(0.58f, 1f);
        rr.offsetMin = Vector2.zero;
        rr.offsetMax = new Vector2(-4f, 0f);
        refreshLabel = refreshButton.GetComponentInChildren<TextMeshProUGUI>();
        refreshButton.onClick.AddListener(OnRefreshClicked);

        freezeBg = UIFactory.PanelSm(bar, "FreezeBg", UIFactory.L(1f, 1f, 1f, 0.08f));
        freezeButton = UIFactory.Button(bar, "Freeze", Loc.T(Loc.L.FreezeShop), UIFactory.TextSoft, UIFactory.TextSoft, 12, 10f);
        RectTransform fr = (RectTransform)freezeButton.transform;
        fr.anchorMin = new Vector2(0.58f, 0f);
        fr.anchorMax = new Vector2(1f, 1f);
        fr.offsetMin = new Vector2(4f, 0f);
        fr.offsetMax = Vector2.zero;
        freezeLabel = freezeButton.GetComponentInChildren<TextMeshProUGUI>();
        freezeButton.onClick.AddListener(OnFreezeClicked);
    }

    /// <summary>语言切换后重刷所有固定文案。</summary>
    public void RebuildTexts()
    {
        if (refreshLabel != null)
            refreshLabel.text = Loc.T(Loc.L.RefreshShop, refreshPrice);
        PaintFreeze();
        for (int i = 0; i < cards.Count; i++)
            if (!cards[i].IsSold && cards[i].BuyLabel != null) cards[i].BuyLabel.text = Loc.T(Loc.L.Buy);
        for (int i = 0; i < cards.Count; i++)
            if (cards[i].SoldStamp != null) cards[i].SoldStamp.text = Loc.T(Loc.L.Sold);
    }

    public void SetOffers(List<ItemData> offers, int price)
    {
        refreshPrice = price;
        int count = offers != null ? Mathf.Min(cards.Count, offers.Count) : 0;
        for (int i = 0; i < cards.Count; i++)
        {
            Card c = cards[i];
            c.IsSold = false;
            c.Data = i < count ? offers[i] : null;
            BindCard(c);
        }
        RebuildTexts();
        SetAffordable(gold);
        ApplyInteractable();
    }

    private void BindCard(Card c)
    {
        if (c.Data == null)
        {
            c.Frame.color = UIFactory.A(UIFactory.Card, 0.4f);
            c.Name.text = "—";
            c.Stats.text = "";
            c.Price.text = "";
            c.Icon.sprite = null;
            c.Icon.enabled = false;
            c.Buy.interactable = false;
            c.BuyLabel.text = Loc.T(Loc.L.Sold);
            c.Badge.gameObject.SetActive(false);
            return;
        }

        Color rarity = UIFactory.RarityColor(c.Data.rarity);
        c.Frame.color = UIFactory.Card;
        c.Strip.color = rarity;
        UIFactory.AddStroke(c.Frame, UIFactory.A(rarity, 0.45f));
        c.Name.text = c.Data.itemName;
        c.Name.color = UIFactory.TextMain;
        c.Stats.text = c.Data.StatsLine();
        c.Stats.color = UIFactory.TextSoft;
        c.Price.text = c.Data.price + " " + Loc.T(Loc.L.GoldLabel);
        c.Price.color = UIFactory.TextFaint;
        c.Icon.sprite = ItemArt.Get(c.Data);
        c.Icon.enabled = c.Icon.sprite != null;
        c.Icon.color = Color.white;
        c.SoldStamp.gameObject.SetActive(false);
        c.Frame.gameObject.SetActive(true);

        int owned = OwnedCount(c.Data.id);
        bool stackable = c.Data.maxStack > 1 && owned > 0;
        c.Badge.gameObject.SetActive(stackable);
        if (stackable) c.BadgeLabel.text = Loc.T(Loc.L.Owned, owned);
        c.BuyLabel.text = Loc.T(Loc.L.Buy);
    }

    public void SetAffordable(int currentGold)
    {
        gold = currentGold;
        ApplyInteractable();
        if (refreshLabel != null) refreshLabel.text = Loc.T(Loc.L.RefreshShop, refreshPrice);
        if (refreshButton != null) refreshButton.interactable = !locked && gold >= refreshPrice;
    }

    private int OwnedCount(int id)
    {
        if (PlayerGrid == null || PlayerGrid.Model == null) return 0;
        List<Item> items = PlayerGrid.Model.GetAllItems();
        int n = 0;
        for (int i = 0; i < items.Count; i++) if (items[i].data.id == id) n += items[i].stackCount;
        return n;
    }

    public void RefreshBadges() { for (int i = 0; i < cards.Count; i++) if (!cards[i].IsSold) BindCard(cards[i]); }

    public void SetLocked(bool value)
    {
        locked = value;
        ApplyInteractable();
    }

    public void SetFrozen(bool value)
    {
        frozen = value;
        PaintFreeze();
        ApplyInteractable();
    }

    public void RestoreFrozen(bool value) { frozen = value; PaintFreeze(); }

    private void PaintFreeze()
    {
        if (freezeLabel == null) return;
        freezeLabel.text = Loc.T(frozen ? Loc.L.Unfreeze : Loc.L.FreezeShop);
        freezeLabel.color = frozen ? UIFactory.Gold : UIFactory.TextSoft;
        Image bg = freezeButton.targetGraphic as Image;
        if (bg != null) bg.color = frozen ? UIFactory.A(UIFactory.Gold, 0.20f) : UIFactory.L(1f, 1f, 1f, 0.08f);
    }

    private void OnFreezeClicked()
    {
        if (locked) { Refuse(Loc.T(Loc.L.ToastCannotBuyInBattle)); return; }
        GameAudio.Play(Sfx.Click, 0.8f);
        frozen = !frozen;
        PaintFreeze();
        if (FreezeChanged != null) FreezeChanged();
        ApplyInteractable();
    }

    private void OnRefreshClicked()
    {
        if (locked) { Refuse(Loc.T(Loc.L.ToastCannotBuyInBattle)); return; }
        if (TryRefresh == null) return;
        if (TryRefresh(refreshPrice)) GameAudio.Play(Sfx.Buy, 0.7f);
    }

    /// <summary>按钮状态由这一处单点计算：在售 &amp;&amp; 未锁 &amp;&amp; 买得起。</summary>
    private void ApplyInteractable()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            Card c = cards[i];
            bool onSale = c.Data != null && !c.IsSold;
            bool affordable = onSale && gold >= (c.Data != null ? c.Data.price : int.MaxValue);
            c.Buy.interactable = onSale && !locked && affordable;

            if (!onSale)
            {
                c.BuyLabel.text = Loc.T(Loc.L.Sold);
                Paint(c, UIFactory.BuySoldBg, UIFactory.BuySoldFg);
            }
            else if (locked)
            {
                c.BuyLabel.text = Loc.T(Loc.L.ShopLocked);
                Paint(c, UIFactory.BuyLockedBg, UIFactory.BuyLockedFg);
            }
            else if (!affordable)
            {
                c.BuyLabel.text = Loc.T(Loc.L.Buy);
                Paint(c, UIFactory.BuyPoorBg, UIFactory.BuyPoorFg);
            }
            else
            {
                c.BuyLabel.text = Loc.T(Loc.L.Buy);
                Paint(c, UIFactory.BuyReadyBg, UIFactory.BuyReadyFg);
            }
            c.Price.color = affordable ? UIFactory.Gold : UIFactory.TextFaint;
        }
        if (refreshButton != null) refreshButton.interactable = !locked && gold >= refreshPrice;
        if (freezeButton != null) freezeButton.interactable = !locked;
    }

    private static void Paint(Card c, Color bg, Color fg)
    {
        Image img = c.Buy.targetGraphic as Image;
        if (img != null) img.color = bg;
        // 禁用态不再与 disabledColor 叠乘，否则深色字压深色底读不出来
        ColorBlock cb = c.Buy.colors;
        cb.disabledColor = Color.white;
        c.Buy.colors = cb;
        c.BuyLabel.color = fg;
    }

    public void Refuse(string message) { if (Refused != null) Refused(message); }

    // ------------------------------------------------------------ 交互入口

    public bool Purchase(int index)
    {
        if (index < 0 || index >= cards.Count) return false;
        Card c = cards[index];
        if (c.Data == null) { Refuse(Loc.T(Loc.L.ToastBuyEmpty)); return false; }
        if (c.IsSold) { Refuse(Loc.T(Loc.L.ToastBuySoldOut)); return false; }
        if (locked) { Refuse(Loc.T(Loc.L.ToastCannotBuyInBattle)); return false; }
        if (gold < c.Data.price) { Refuse(Loc.T(Loc.L.ToastNotEnoughGold, c.Data.price - gold)); return false; }
        if (TryPurchase == null) return false;
        if (!TryPurchase(c.Data, c.Data.price)) return false;

        c.IsSold = true;
        c.SoldStamp.gameObject.SetActive(true);
        c.SoldStamp.text = Loc.T(Loc.L.Sold);
        Paint(c, UIFactory.BuySoldBg, UIFactory.BuySoldFg);
        ApplyInteractable();
        RefreshBadges();
        return true;
    }

    public bool PurchaseAt(int index, int x, int y, bool rotated)
    {
        if (index < 0 || index >= cards.Count) return false;
        Card c = cards[index];
        if (c.Data == null || c.IsSold || locked || gold < c.Data.price) return false;
        if (TryPurchaseAt == null) return false;
        if (!TryPurchaseAt(c.Data, c.Data.price, x, y, rotated)) return false;

        c.IsSold = true;
        c.SoldStamp.gameObject.SetActive(true);
        c.SoldStamp.text = Loc.T(Loc.L.Sold);
        ApplyInteractable();
        RefreshBadges();
        return true;
    }

    public ItemData CurrentData(int index)
    {
        return index >= 0 && index < cards.Count ? cards[index].Data : null;
    }

    public bool IsSold(int index)
    {
        return index >= 0 && index < cards.Count && cards[index].IsSold;
    }

    public void MarkSold(List<int> soldIndexes)
    {
        if (soldIndexes == null) return;
        for (int i = 0; i < soldIndexes.Count; i++)
        {
            int idx = soldIndexes[i];
            if (idx < 0 || idx >= cards.Count) continue;
            cards[idx].IsSold = true;
            cards[idx].SoldStamp.gameObject.SetActive(true);
            cards[idx].SoldStamp.text = Loc.T(Loc.L.Sold);
            Paint(cards[idx], UIFactory.BuySoldBg, UIFactory.BuySoldFg);
        }
        ApplyInteractable();
    }

    internal void RaiseHover(ItemData data, bool enter)
    {
        if (data != null && HoverChanged != null) HoverChanged(data, enter);
    }

    internal void SetHoverCard(int index, bool enter)
    {
        if (index < 0 || index >= cards.Count) return;
        Card c = cards[index];
        c.Root.localScale = Vector3.one * (enter ? 1.02f : 1f);
        if (!c.IsSold) c.Frame.color = enter ? UIFactory.CardHover : UIFactory.Card;
        RaiseHover(c.Data, enter);
    }

    internal RectTransform CardRoot(int index)
    {
        return index >= 0 && index < cards.Count ? cards[index].Root : null;
    }

    internal bool CanDrag(int index)
    {
        if (index < 0 || index >= cards.Count) return false;
        Card c = cards[index];
        return c.Data != null && !c.IsSold && !locked;
    }

    internal Vector2 GrabLocal(int index, Vector2 screenPos)
    {
        if (index < 0 || index >= cards.Count) return Vector2.zero;
        RectTransform rt = cards[index].Root;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out Vector2 local))
            return Vector2.zero;
        Vector2 center = rt.rect.center;
        return new Vector2(center.x - local.x, center.y - local.y);
    }
}
