using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 准备界面：左「你的背包」、中「对手 / 物品信息 / 日志 / 开战」、右「商店」。 只管摆样子与转发输入，所有数据都从外部推进来。
public class PrepScreen : MonoBehaviour {
    public event Action TidyClicked;
    public event Action StartBattleClicked;
    public event Action<Item, bool> PlayerHover;
    public event Action<Item, bool> EnemyHover;
    public event Action<ItemData, bool> ShopHover;
    private const float Margin = UIFactory.S4, Gap = UIFactory.S3, SideW = 548f, Top = 84f, Bottom = UIFactory.S4;
    public const float PlayerCell = 58f, EnemyCell = 30f;
    private const int GridSize = 7, MaxLogLines = 8;
    private RectTransform root, dragLayer, sellZone;
    private BackpackGridView playerGrid, enemyGrid;
    private ShopPanel shop;
    private TextMeshProUGUI playerName, playerTag, playerPower, playerHpLabel, playerShieldLabel;
    private Image playerHpFill;
    private readonly UIFactory.StatCell[] playerStats = new UIFactory.StatCell[6];
    private TextMeshProUGUI enemyName, enemyTag, threatLabel;
    private TextMeshProUGUI tooltipTitle, tooltipBody, tooltipHint;
    private Image tooltipPanel;
    private TextMeshProUGUI logText, logCount;
    private readonly List<string> logLines = new List<string>(MaxLogLines);
    private Image phasePill;
    private TextMeshProUGUI phaseText, battleStatus;
    private Button startButton;
    private TextMeshProUGUI startLabel;
    private Button tidyButton;
    private TextMeshProUGUI tidyLabel;
    public ShopPanel Shop => shop;
    public BackpackGridView PlayerGrid => playerGrid;
    public BackpackGridView EnemyGrid => enemyGrid;
    public RectTransform SellZone => sellZone;
    public RectTransform Root => root;
    public bool Visible => root != null && root.gameObject.activeSelf;
    public void Build(RectTransform host, RectTransform dragRoot) {
        dragLayer = dragRoot;
        root = UIFactory.Node("PrepScreen", host);
        UIFactory.Stretch(root); BuildPlayerPanel(); BuildCenter(); BuildShop(); root.gameObject.SetActive(false);
    }
    // ------------------------------------------------------------ 玩家面板
    private void BuildPlayerPanel() {
        Image panel = UIFactory.Panel(root, "PlayerPanel", UIFactory.PanelBg);
        panel.raycastTarget = true; RectTransform t = panel.rectTransform; t.anchorMin = new Vector2(0f, 0f); t.anchorMax = new Vector2(0f, 1f);
        t.pivot = new Vector2(0f, 0.5f); t.offsetMin = new Vector2(Margin, Bottom); t.offsetMax = new Vector2(Margin + SideW, -Top);
        float inner = SideW - UIFactory.S6;
        UIFactory.AccentBar(t, "Accent", UIFactory.A(UIFactory.Green, 0.9f), UIFactory.S5, UIFactory.S3 + 2f, 26f, 3f);
        playerName = UIFactory.Text(t, "Name", Loc.T(Loc.L.You), 20f, UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(playerName.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S2, 260f, 30f);
        playerName.verticalAlignment = VerticalAlignmentOptions.Middle;
        tidyButton = UIFactory.Button(t, "Tidy", Loc.T(Loc.L.Tidy), UIFactory.L(1f, 1f, 1f, 0.09f), UIFactory.TextSoft, 12, 12f);
        UIFactory.PlaceRight((RectTransform)tidyButton.transform, UIFactory.S4, UIFactory.S2 + 2f, 74f, 26f);
        tidyLabel = tidyButton.GetComponentInChildren<TextMeshProUGUI>();
        tidyButton.onClick.AddListener(() => {
            GameAudio.Play(Sfx.Click, 0.8f); if (TidyClicked != null) TidyClicked();
        });
        playerTag = UIFactory.Text(t, "Tag", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Right);
        playerTag.overflowMode = TextOverflowModes.Ellipsis; UIFactory.PlaceRight(playerTag.rectTransform, 100f, UIFactory.S2 + 4f, 190f, 22f);
        playerTag.verticalAlignment = VerticalAlignmentOptions.Middle; TextMeshProUGUI hpLabel;
        playerHpFill = UIFactory.Bar(t, "HpBar", UIFactory.Green, UIFactory.S5, 42f, inner, 24f, out hpLabel);
        playerHpLabel = hpLabel; playerHpLabel.fontSize = 12f;
        playerShieldLabel = UIFactory.Text(t, "Shield", "", 12f, UIFactory.Blue, TextAlignmentOptions.Right, FontStyles.Bold);
        UIFactory.PlaceRight(playerShieldLabel.rectTransform, UIFactory.S5 + 4f, 42f, 90f, 24f);
        playerShieldLabel.verticalAlignment = VerticalAlignmentOptions.Middle; UIFactory.AddTextShadow(playerShieldLabel);
        UIFactory.SectionTitle(t, "StatsCaption", Loc.T(Loc.L.StatsCaption), 74f);
        playerPower = UIFactory.Text(t, "Power", Loc.T(Loc.L.PowerShort), 11f, UIFactory.TextFaint, TextAlignmentOptions.Right);
        UIFactory.PlaceRight(playerPower.rectTransform, UIFactory.S5, 74f, 160f, 16f);
        playerPower.verticalAlignment = VerticalAlignmentOptions.Middle;
        RectTransform statRow = UIFactory.Node("Stats", t);
        UIFactory.Place(statRow, UIFactory.S5, 92f, inner, 62f);
        string[] labels = {
            Loc.T(Loc.L.StatAttack), Loc.T(Loc.L.StatDefense), Loc.T(Loc.L.StatHealth),
            Loc.T(Loc.L.StatCrit), Loc.T(Loc.L.StatDodge), Loc.T(Loc.L.StatSpeed)
        };
        Color[] dots = {
            UIFactory.Red, UIFactory.Blue, UIFactory.Green, UIFactory.Gold, UIFactory.Violet, UIFactory.L(0.4f, 0.85f, 1f)
        };
        float pillW = (inner - UIFactory.S2 * 2f) / 3f;
        for (int i = 0; i < 6; i++)
            playerStats[i] = UIFactory.StatPill(statRow, "Stat" + i, labels[i], dots[i], UIFactory.StatIcon(i),
                (i % 3) * (pillW + UIFactory.S2), (i / 3) * 32f, pillW, 28f);
        UIFactory.Divider(t, "DividerB", 162f);
        RectTransform gridRegion = UIFactory.Node("GridRegion", t);
        UIFactory.FillRegion(gridRegion, UIFactory.S1, 168f, UIFactory.S1, 96f);
        RectTransform gridHost = UIFactory.Node("GridHost", gridRegion);
        UIFactory.PlaceCenter(gridHost, GridSize * PlayerCell, GridSize * PlayerCell);
        playerGrid = gridHost.gameObject.AddComponent<BackpackGridView>(); playerGrid.BuildPreview(GridSize, PlayerCell);
        playerGrid.HoverChanged += (item, enter) => { if (PlayerHover != null) PlayerHover(item, enter); };
        sellZone = UIFactory.PanelSm(t, "SellZone", UIFactory.L(0.96f, 0.42f, 0.34f, 0.13f)).rectTransform;
        sellZone.anchorMin = new Vector2(0f, 0f); sellZone.anchorMax = new Vector2(1f, 0f); sellZone.pivot = new Vector2(0.5f, 0f);
        sellZone.offsetMin = new Vector2(UIFactory.S4, 58f); sellZone.offsetMax = new Vector2(-UIFactory.S4, 92f);
        sellZone.GetComponent<Image>().raycastTarget = true;
        Image trash = UIFactory.Icon(sellZone, "Icon", Resources.Load<Sprite>("Art/UI/icon_trash"), UIFactory.L(1f, 0.58f, 0.5f, 0.9f));
        RectTransform tr = trash.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(0f, 0.5f); tr.pivot = new Vector2(0f, 0.5f);
        tr.anchoredPosition = new Vector2(14f, 0f); tr.sizeDelta = new Vector2(20f, 20f);
        TextMeshProUGUI sellText = UIFactory.Text(sellZone, "Label", Loc.T(Loc.L.SellZone), 11.5f,
            UIFactory.L(1f, 0.66f, 0.58f, 0.95f), TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(sellText.rectTransform); sellText.verticalAlignment = VerticalAlignmentOptions.Middle;
        sellText.rectTransform.offsetMin = new Vector2(36f, 0f); sellText.rectTransform.offsetMax = new Vector2(-8f, 0f);
        TextMeshProUGUI foot = UIFactory.Text(t, "Foot", Loc.T(Loc.L.DragHintFooter), 11f, UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform fr = foot.rectTransform; fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(1f, 0f);
        fr.pivot = new Vector2(0.5f, 0f); fr.offsetMin = new Vector2(UIFactory.S4, UIFactory.S4);
        fr.offsetMax = new Vector2(-UIFactory.S4, UIFactory.S4 + 36f); foot.verticalAlignment = VerticalAlignmentOptions.Middle;
        // 允许换行就要给两行的余量：20px 的字框装不下两行，会盖到出售区上
        foot.enableWordWrapping = true; foot.overflowMode = TextOverflowModes.Ellipsis;
    }
    // ------------------------------------------------------------ 中列
    private void BuildCenter() {
        RectTransform center = UIFactory.Node("Center", root);
        center.FillIn(Margin + SideW + Gap, Top, (Margin + SideW + Gap), Bottom);
        Image foe = UIFactory.Panel(center, "EnemyPanel", UIFactory.PanelBg);
        foe.raycastTarget = true; RectTransform ft = foe.rectTransform; ft.anchorMin = new Vector2(0f, 1f); ft.anchorMax = new Vector2(1f, 1f);
        ft.pivot = new Vector2(0.5f, 1f); ft.offsetMin = new Vector2(0f, -330f); ft.offsetMax = Vector2.zero;
        UIFactory.AccentBar(ft, "Accent", UIFactory.A(UIFactory.Red, 0.9f), UIFactory.S5, UIFactory.S3 + 2f, 26f, 3f);
        enemyName = UIFactory.Text(ft, "Name", Loc.T(Loc.L.Enemy), 18f, UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(enemyName.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S2, 260f, 30f);
        enemyName.verticalAlignment = VerticalAlignmentOptions.Middle;
        enemyTag = UIFactory.Text(ft, "Tag", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Right);
        enemyTag.overflowMode = TextOverflowModes.Ellipsis; UIFactory.PlaceRight(enemyTag.rectTransform, UIFactory.S4, UIFactory.S2 + 4f, 170f, 22f);
        enemyTag.verticalAlignment = VerticalAlignmentOptions.Middle;
        UIFactory.SectionTitle(ft, "ThreatCaption", Loc.T(Loc.L.EnemyThreat), 44f);
        threatLabel = UIFactory.Paragraph(ft, "Threat", "", 11.5f, UIFactory.TextSoft);
        RectTransform tr = threatLabel.rectTransform; tr.TopStretch(UIFactory.S5, UIFactory.S5, 58f, 38f);
        threatLabel.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform foeRegion = UIFactory.Node("GridRegion", ft);
        UIFactory.FillRegion(foeRegion, UIFactory.S1, 100f, UIFactory.S1, UIFactory.S1);
        RectTransform foeHost = UIFactory.Node("GridHost", foeRegion);
        UIFactory.PlaceCenter(foeHost, GridSize * EnemyCell, GridSize * EnemyCell); enemyGrid = foeHost.gameObject.AddComponent<BackpackGridView>();
        enemyGrid.BuildPreview(GridSize, EnemyCell); enemyGrid.HoverChanged += (item, enter) => { if (EnemyHover != null) EnemyHover(item, enter); };
        tooltipPanel = UIFactory.PanelSm(center, "ItemInfo", UIFactory.L(1f, 1f, 1f, 0.04f));
        RectTransform tp = tooltipPanel.rectTransform; tp.anchorMin = Vector2.zero; tp.anchorMax = Vector2.one; tp.offsetMin = new Vector2(0f, 214f);
        tp.offsetMax = new Vector2(0f, -342f);
        tooltipTitle = UIFactory.Text(tooltipPanel.transform, "Title", Loc.T(Loc.L.ItemInfo), 14f,
            UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(tooltipTitle.rectTransform, UIFactory.S4, UIFactory.S3, 340f, 22f);
        tooltipTitle.verticalAlignment = VerticalAlignmentOptions.Middle; tooltipTitle.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Divider(tooltipPanel.transform, "Line", 40f, UIFactory.S4);
        tooltipBody = UIFactory.Paragraph(tooltipPanel.transform, "Body", "", 11.5f, UIFactory.TextSoft);
        RectTransform tb = tooltipBody.rectTransform; tb.anchorMin = Vector2.zero; tb.anchorMax = Vector2.one;
        tb.offsetMin = new Vector2(UIFactory.S4, 50f); tb.offsetMax = new Vector2(-UIFactory.S4, -46f);
        tooltipBody.overflowMode = TextOverflowModes.Truncate;
        tooltipHint = UIFactory.Paragraph(tooltipPanel.transform, "Hint", "", 11f, UIFactory.TextFaint);
        RectTransform th = tooltipHint.rectTransform; th.anchorMin = new Vector2(0f, 0f); th.anchorMax = new Vector2(1f, 0f);
        th.pivot = new Vector2(0.5f, 0f); th.offsetMin = new Vector2(UIFactory.S4, UIFactory.S2);
        th.offsetMax = new Vector2(-UIFactory.S4, UIFactory.S2 + 40f);
        phasePill = UIFactory.PanelSm(center, "PhasePill", UIFactory.A(UIFactory.Gold, 0.14f));
        RectTransform pr = phasePill.rectTransform; pr.anchorMin = pr.anchorMax = new Vector2(0f, 0f); pr.pivot = new Vector2(0f, 0f);
        pr.anchoredPosition = new Vector2(0f, 172f); pr.sizeDelta = new Vector2(132f, 28f);
        phaseText = UIFactory.Text(phasePill.transform, "Phase", Loc.T(Loc.L.PhasePrep), 12f, UIFactory.Gold,
            TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(phaseText.rectTransform); phaseText.verticalAlignment = VerticalAlignmentOptions.Middle;
        battleStatus = UIFactory.Paragraph(center, "BattleStatus", Loc.T(Loc.L.PrepStatus), 11.5f, UIFactory.TextMuted);
        RectTransform bs = battleStatus.rectTransform; bs.anchorMin = new Vector2(0f, 0f); bs.anchorMax = new Vector2(1f, 0f);
        bs.pivot = new Vector2(0.5f, 0f); bs.offsetMin = new Vector2(144f, 172f); bs.offsetMax = new Vector2(-UIFactory.S1, 200f);
        battleStatus.overflowMode = TextOverflowModes.Ellipsis;
        Image logPanel = UIFactory.Panel(center, "LogPanel", UIFactory.PanelDeep);
        RectTransform lr = logPanel.rectTransform; lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(0.5f, 0f); lr.offsetMin = Vector2.zero; lr.offsetMax = new Vector2(0f, 96f);
        UIFactory.SectionTitle(logPanel.transform, "LogTitle", Loc.T(Loc.L.LogTitle), 6f);
        logCount = UIFactory.Text(logPanel.transform, "Count", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Right);
        UIFactory.PlaceRight(logCount.rectTransform, UIFactory.S3, 6f, 80f, 16f);
        logText = UIFactory.Paragraph(logPanel.transform, "Log", "", 11.5f, UIFactory.TextSoft, TextAlignmentOptions.BottomLeft, 2f);
        logText.overflowMode = TextOverflowModes.Truncate; RectTransform lg = logText.rectTransform; lg.anchorMin = Vector2.zero;
        lg.anchorMax = Vector2.one; lg.offsetMin = new Vector2(UIFactory.S3, UIFactory.S2); lg.offsetMax = new Vector2(-UIFactory.S3, -24f);
        startButton = UIFactory.Button(center, "StartBattle", Loc.T(Loc.L.StartBattle), UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f), 20, 24f);
        RectTransform sb = (RectTransform)startButton.transform; sb.anchorMin = new Vector2(0f, 0f); sb.anchorMax = new Vector2(1f, 0f);
        sb.pivot = new Vector2(0.5f, 0f); sb.offsetMin = new Vector2(0f, 104f); sb.offsetMax = new Vector2(0f, 160f);
        startLabel = startButton.GetComponentInChildren<TextMeshProUGUI>(); ColorBlock cb = startButton.colors; cb.disabledColor = Color.white;
        startButton.colors = cb; startButton.onClick.AddListener(() => { if (StartBattleClicked != null) StartBattleClicked(); });
    }
    private void BuildShop() {
        RectTransform t = UIFactory.Node("ShopHost", root);
        t.anchorMin = new Vector2(1f, 0f); t.anchorMax = new Vector2(1f, 1f); t.pivot = new Vector2(1f, 0.5f);
        t.offsetMin = new Vector2(-(Margin + SideW), Bottom); t.offsetMax = new Vector2(-Margin, -Top);
        Image panel = UIFactory.Panel(t, "ShopPanel", UIFactory.PanelDeep);
        UIFactory.Stretch(panel.rectTransform); shop = panel.gameObject.AddComponent<ShopPanel>(); shop.Build();
        shop.HoverChanged += (data, enter) => { if (ShopHover != null) ShopHover(data, enter); };
    }
    // ------------------------------------------------------------ 外部接口
    // 玩家背包的唯一配置入口。格子尺寸只在这里决定，外部再传一次会把 7×7 顶出面板。
    public void ConfigurePlayerGrid(InventoryGrid grid) {
        if (playerGrid == null) return; playerGrid.Configure(grid, GridSize, PlayerCell, true, dragLayer, sellZone);
    }
    public void ConfigureEnemyGrid(InventoryGrid grid) {
        if (enemyGrid == null) return; enemyGrid.Configure(grid, GridSize, EnemyCell, false, dragLayer, null);
    }
    public void SetPhase(string text, Color color) {
        if (phaseText == null) return; phaseText.text = text; phaseText.color = color; Image bg = phasePill.GetComponent<Image>();
        if (bg != null) bg.color = UIFactory.A(color, 0.14f);
    }
    public void SetBattleStatus(string text) { if (battleStatus != null) battleStatus.text = text; }
    public void SetBattleButton(string label, bool interactable) {
        if (startButton == null) return; startButton.interactable = interactable;
        if (startLabel != null)
            startLabel.color = interactable ? UIFactory.L(0.07f, 0.08f, 0.13f) : UIFactory.L(0.62f, 0.64f, 0.7f);
        if (startLabel != null) startLabel.text = label; Image img = startButton.targetGraphic as Image;
        if (img != null) img.color = interactable ? UIFactory.Gold : UIFactory.BuyLockedBg;
    }
    public void SetTidyEnabled(bool enabled) {
        if (tidyButton != null) tidyButton.interactable = enabled;
    }
    public void SetThreat(string text) { if (threatLabel != null) threatLabel.text = text; }
    public void RefreshPlayer(Character c) {
        if (c == null || c.Stats == null) return; CharacterStats s = c.Stats; playerName.text = c.CharacterName;
        int used = c.GetEquipmentGrid().GetUsedSlots(); playerTag.text = Loc.T(Loc.L.SlotsUsed, used, c.GetEquipmentGrid().TotalSlots);
        playerPower.text = Loc.T(Loc.L.Power, Mathf.RoundToInt(c.GetPower()));
        float max = Mathf.Max(1f, s.GetFinalMaxHealth()), pct = Mathf.Clamp01(s.currentHealth / max); playerHpFill.fillAmount = pct;
        playerHpFill.color = pct > 0.55f ? UIFactory.Green : pct > 0.28f ? UIFactory.Gold : UIFactory.Red;
        playerHpLabel.text = Mathf.RoundToInt(s.currentHealth) + " / " + Mathf.RoundToInt(max);
        playerShieldLabel.text = s.shield > 0.5f ? "+" + Mathf.RoundToInt(s.shield) : "";
        float atk = s.GetFinalAttack(), def = s.GetFinalDefense(); UIFactory.StatCell[] cells = playerStats;
        SetStat(cells[0], Mathf.RoundToInt(atk).ToString(), s.attackBonus); SetStat(cells[1], Mathf.RoundToInt(def).ToString(), s.defenseBonus);
        SetStat(cells[2], Mathf.RoundToInt(s.GetFinalMaxHealth()).ToString(), s.healthBonus);
        SetStat(cells[3], Mathf.RoundToInt(s.GetFinalCritChance() * 100f) + "%", s.critChanceBonus * 100f);
        SetStat(cells[4], Mathf.RoundToInt(s.GetFinalDodgeChance() * 100f) + "%", s.dodgeChanceBonus * 100f);
        SetStat(cells[5], s.GetFinalAttackSpeed().ToString("0.00"), s.attackSpeedBonus);
    }
    public void RefreshEnemy(Character c) {
        if (c == null) return; enemyName.text = c.CharacterName; scouted = c;
        enemyTag.text = Loc.T(Loc.L.EnemyEquipment, c.GetEquipmentGrid().GetAllItems().Count); RefreshThreat();
    }
    // 对手情报：留一份引用，切语言时按当前对手重新拼一遍（以前是 SetThreat(自己) 的空转）。
    private Character scouted;
    private void RefreshThreat() {
        Character c = scouted; if (c == null || c.Stats == null) return;
        SetThreat(Loc.T(Loc.L.Health) + " " + Mathf.RoundToInt(c.Stats.GetFinalMaxHealth()) + "　" +
                  Loc.T(Loc.L.StatAttack) + " " + Mathf.RoundToInt(c.Stats.GetFinalAttack()) + "　" +
                  Loc.T(Loc.L.PowerShort) + " " + Mathf.RoundToInt(c.GetPower()));
    }
    private static void SetStat(UIFactory.StatCell cell, string total, float delta) {
        if (cell == null || cell.Value == null) return; cell.Value.text = UIFactory.ValueWithDelta(total, delta);
    }
    // 物品提示：属性、共鸣加成、说明与操作提示一次给全。
    public void ShowItemTooltip(Item item, InventoryGrid model) {
        if (item == null) { ShowDefaultTooltip(); return; }
        ItemData d = item.GetModifiedData();
        tooltipTitle.text = "<color=" + ColorUtility.ToHtmlStringRGB(UIFactory.RarityColor(d.rarity)) + ">" + d.LocalizedName + "</color>";
        if (item.stackCount > 1) tooltipTitle.text += " <size=11>x" + item.stackCount + "</size>";
        List<string> lines = new List<string>(6);
        lines.Add(UIFactory.RarityName(d.rarity) + " · " + d.TypeName + " · " + d.gridWidth + "×" + d.gridHeight);
        string stats = d.StatsLine(); if (!string.IsNullOrEmpty(stats)) lines.Add(stats); string synergy = null;
        if (model != null) {
            // 共鸣加成要真的显示出来：之前 bonus 算完就丢，提示里只说「有加成」却不给数
            CharacterStats bonus; model.DescribeSynergy(item, out synergy, out bonus); string delta = SynergyDelta(bonus);
            if (!string.IsNullOrEmpty(delta)) lines.Add(Loc.T(Loc.L.SynergyHint) + " " + delta);
        }
        tooltipBody.text = string.Join("\n", lines.ToArray());
        tooltipHint.text = synergy ?? Loc.T(Loc.L.SynergyHint); tooltipHint.color = UIFactory.Gold;
        if (item.CanStackUp)
            tooltipHint.text += "\n" + Loc.T(Loc.L.MergeHint);
    }
    // 把共鸣加成拼成「攻 +3　防 +1」这样的串，全零时返回空。
    private static string SynergyDelta(CharacterStats b) {
        if (b == null) return null; List<string> parts = new List<string>(4);
        if (b.attackBonus != 0f) parts.Add(Loc.T(Loc.L.StatAttack) + " +" + Mathf.RoundToInt(b.attackBonus));
        if (b.defenseBonus != 0f) parts.Add(Loc.T(Loc.L.StatDefense) + " +" + Mathf.RoundToInt(b.defenseBonus));
        if (b.healthBonus != 0f) parts.Add(Loc.T(Loc.L.StatHealth) + " +" + Mathf.RoundToInt(b.healthBonus));
        if (b.critChanceBonus != 0f) parts.Add(Loc.T(Loc.L.StatCrit) + " +" + Mathf.RoundToInt(b.critChanceBonus * 100f) + "%");
        if (b.dodgeChanceBonus != 0f) parts.Add(Loc.T(Loc.L.StatDodge) + " +" + Mathf.RoundToInt(b.dodgeChanceBonus * 100f) + "%");
        if (b.attackSpeedBonus != 0f) parts.Add(Loc.T(Loc.L.StatSpeed) + " +" + b.attackSpeedBonus.ToString("0.00"));
        return parts.Count == 0 ? null : string.Join("　", parts.ToArray());
    }
    public void ShowDefaultTooltip() {
        tooltipTitle.text = Loc.T(Loc.L.ItemInfo);
        tooltipBody.text = "";
        tooltipHint.text = Loc.T(Loc.L.ItemInfoEmpty); tooltipHint.color = UIFactory.TextFaint;
    }
    public void ShowDataTooltip(ItemData d, int stack) {
        if (d == null) { ShowDefaultTooltip(); return; }
        tooltipTitle.text = "<color=" + ColorUtility.ToHtmlStringRGB(UIFactory.RarityColor(d.rarity)) + ">" + d.LocalizedName + "</color>";
        tooltipBody.text = UIFactory.RarityName(d.rarity) + " · " + d.TypeName + "\n" + d.StatsLine();
        tooltipHint.text = Loc.T(Loc.L.SynergyHint); tooltipHint.color = UIFactory.Gold;
    }
    // 日志行快照：切语言时界面会整体重建，要把已有日志带过去。
    public IList<string> LogLines => logLines.AsReadOnly();
    public void ClearLog() {
        logLines.Clear();
        if (logText != null) logText.text = "";
        if (logCount != null) logCount.text = "";
    }
    public void AddLog(string line) {
        if (string.IsNullOrEmpty(line)) return; logLines.Add(line); while (logLines.Count > MaxLogLines) logLines.RemoveAt(0);
        if (logText != null) logText.text = string.Join("\n", logLines.ToArray());
        if (logCount != null) logCount.text = logLines.Count + " / " + MaxLogLines;
    }
    public void RebuildTexts() {
        tidyLabel.text = Loc.T(Loc.L.Tidy); UIFactory.StatCell[] cells = playerStats;
        string[] labels = {
            Loc.T(Loc.L.StatAttack), Loc.T(Loc.L.StatDefense), Loc.T(Loc.L.StatHealth),
            Loc.T(Loc.L.StatCrit), Loc.T(Loc.L.StatDodge), Loc.T(Loc.L.StatSpeed)
        };
        for (int i = 0; i < cells.Length; i++) if (cells[i] != null) cells[i].Label.text = labels[i]; RefreshThreat();
        if (shop != null) shop.RebuildTexts();
    }
    public void FocusDefault() { UIFocus.Select(startButton); }
    public void Show() { if (root != null) root.gameObject.SetActive(true); }
    public void Hide() { if (root != null) root.gameObject.SetActive(false); }
}
