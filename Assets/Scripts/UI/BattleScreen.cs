using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 战斗界面：左右两侧各一列「武器冷却条」，中间是胜负判读与实时日志。
/// 冷却条的形状就是这场战斗的全部信息——哪条亮起来，谁就在出手。
/// </summary>
public class BattleScreen : MonoBehaviour
{
    public event Action SkipClicked;

    private const int MaxLogLines = 7;

    private RectTransform root, playerRack, enemyRack, fxLayer;
    private Image playerHpFill, enemyHpFill, playerStamFill, enemyStamFill;
    private TextMeshProUGUI playerHpLabel, enemyHpLabel, playerStatus, enemyStatus, playerStatsLine, enemyStatsLine;
    private TextMeshProUGUI playerName, enemyName, centerTitle, centerSub, logText;
    private Image playerPanel, enemyPanel;
    private Button skipButton;
    private TextMeshProUGUI skipLabel;

    private readonly List<WeaponCard> playerCards = new List<WeaponCard>(8);
    private readonly List<WeaponCard> enemyCards = new List<WeaponCard>(8);
    private readonly List<string> logLines = new List<string>(MaxLogLines);

    private CombatManager combat;
    private Character playerChar, enemyChar;

    public Image PlayerHpBar { get { return playerHpFill; } }
    public Image EnemyHpBar { get { return enemyHpFill; } }
    public RectTransform Root { get { return root; } }
    public bool Visible { get { return root != null && root.gameObject.activeSelf; } }

    /// <summary>一根冷却条。</summary>
    private class WeaponCard
    {
        public RectTransform Root;
        public Image Frame, Fill;
        public TextMeshProUGUI Name, Count;
        public float Flash;
    }

    public void Build(RectTransform host)
    {
        root = UIFactory.Node("BattleScreen", host);
        UIFactory.Stretch(root);

        BuildSide(true);
        BuildSide(false);
        BuildCenter();

        fxLayer = UIFactory.Node("FX", root);
        UIFactory.Stretch(fxLayer);

        root.gameObject.SetActive(false);
    }

    private void BuildSide(bool isPlayer)
    {
        Image panel = UIFactory.Panel(root, isPlayer ? "PlayerSide" : "EnemySide", UIFactory.PanelBg);
        panel.raycastTarget = true;
        RectTransform t = panel.rectTransform;
        if (isPlayer)
        {
            t.anchorMin = new Vector2(0f, 0f);
            t.anchorMax = new Vector2(0f, 1f);
            t.pivot = new Vector2(0f, 0.5f);
            t.offsetMin = new Vector2(UIFactory.S4, UIFactory.S4 + 44f);
            t.offsetMax = new Vector2(UIFactory.S4 + 400f, -84f);
            playerPanel = panel;
        }
        else
        {
            t.anchorMin = new Vector2(1f, 0f);
            t.anchorMax = new Vector2(1f, 1f);
            t.pivot = new Vector2(1f, 0.5f);
            t.offsetMin = new Vector2(-(UIFactory.S4 + 400f), UIFactory.S4 + 44f);
            t.offsetMax = new Vector2(-UIFactory.S4, -84f);
            enemyPanel = panel;
        }

        Color accent = isPlayer ? UIFactory.Green : UIFactory.Red;
        UIFactory.AccentBar(t, "Accent", UIFactory.A(accent, 0.9f), UIFactory.S5, UIFactory.S3 + 4f, 24f, 3f);

        TextMeshProUGUI name = UIFactory.Text(t, "Name", isPlayer ? Loc.T(Loc.L.You) : Loc.T(Loc.L.Enemy), 18f,
            UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(name.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S2, 280f, 28f);
        name.verticalAlignment = VerticalAlignmentOptions.Middle;

        TextMeshProUGUI hpLabel;
        Image hp = UIFactory.Bar(t, "Hp", accent, UIFactory.S5, 44f, 400f - UIFactory.S6 - UIFactory.S4, 26f, out hpLabel);
        RectTransform hr = hp.transform.parent.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0f, 1f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.pivot = new Vector2(0.5f, 1f);
        hr.offsetMin = new Vector2(UIFactory.S5, -72f);
        hr.offsetMax = new Vector2(-UIFactory.S4, -44f);
        hpLabel.fontSize = 13f;

        TextMeshProUGUI stamLabel;
        Image stam = UIFactory.Bar(t, "Stamina", UIFactory.Blue, UIFactory.S5, 80f, 400f - UIFactory.S6 - UIFactory.S4, 12f,
            out stamLabel);
        RectTransform sr = stam.transform.parent.GetComponent<RectTransform>();
        sr.anchorMin = new Vector2(0f, 1f);
        sr.anchorMax = new Vector2(1f, 1f);
        sr.pivot = new Vector2(0.5f, 1f);
        sr.offsetMin = new Vector2(UIFactory.S5, -88f);
        sr.offsetMax = new Vector2(-UIFactory.S4, -78f);
        stamLabel.text = "";

        TextMeshProUGUI stats = UIFactory.Text(t, "Stats", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Left);
        RectTransform st = stats.rectTransform;
        st.anchorMin = new Vector2(0f, 1f);
        st.anchorMax = new Vector2(1f, 1f);
        st.pivot = new Vector2(0.5f, 1f);
        st.offsetMin = new Vector2(UIFactory.S5, -108f);
        st.offsetMax = new Vector2(-UIFactory.S4, -90f);

        TextMeshProUGUI status = UIFactory.Text(t, "Status", "", 11f, UIFactory.TextSoft, TextAlignmentOptions.Left);
        RectTransform str = status.rectTransform;
        str.anchorMin = new Vector2(0f, 1f);
        str.anchorMax = new Vector2(1f, 1f);
        str.pivot = new Vector2(0.5f, 1f);
        str.offsetMin = new Vector2(UIFactory.S5, -128f);
        str.offsetMax = new Vector2(-UIFactory.S4, -110f);

        UIFactory.Divider(t, "Divider", 134f, UIFactory.S4);

        UIFactory.SectionTitle(t, "RackCaption", Loc.T(Loc.L.Speed), 142f);

        List<WeaponCard> cards = isPlayer ? playerCards : enemyCards;
        RectTransform rack = UIFactory.Node("Rack", t);
        RectTransform rackRt = rack;
        rackRt.anchorMin = new Vector2(0f, 0f);
        rackRt.anchorMax = new Vector2(1f, 1f);
        rackRt.offsetMin = new Vector2(UIFactory.S5, UIFactory.S4);
        rackRt.offsetMax = new Vector2(-UIFactory.S4, -166f);
        if (isPlayer) playerRack = rack; else enemyRack = rack;

        for (int i = 0; i < 8; i++)
        {
            WeaponCard card = BuildCard(rack, i);
            card.Root.gameObject.SetActive(false);
            cards.Add(card);
        }

        if (isPlayer)
        {
            playerName = name;
            playerHpFill = hp;
            playerHpLabel = hpLabel;
            playerStamFill = stam;
            playerStatus = status;
            playerStatsLine = stats;
        }
        else
        {
            enemyName = name;
            enemyHpFill = hp;
            enemyHpLabel = hpLabel;
            enemyStamFill = stam;
            enemyStatus = status;
            enemyStatsLine = stats;
        }
    }

    private WeaponCard BuildCard(RectTransform parent, int index)
    {
        WeaponCard c = new WeaponCard();
        Image frame = UIFactory.CardPanel(parent, "Weapon" + index, UIFactory.Card);
        RectTransform rt = frame.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, 40f);
        rt.anchoredPosition = new Vector2(0f, -index * 46f);
        c.Root = rt;
        c.Frame = frame;

        c.Name = UIFactory.Label(rt, "Name", "", 12f, UIFactory.TextMain, UIFactory.S3, 3f, 240f, 18f, TextAlignmentOptions.Left, FontStyles.Bold);
        c.Name.overflowMode = TextOverflowModes.Ellipsis;

        c.Count = UIFactory.Text(rt, "Count", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Right);
        UIFactory.PlaceRight(c.Count.rectTransform, UIFactory.S3, 3f, 80f, 18f);
        c.Count.verticalAlignment = VerticalAlignmentOptions.Middle;

        Image bg = UIFactory.Solid(rt, "Track", UIFactory.L(0f, 0f, 0f, 0.42f));
        RectTransform tr = bg.rectTransform;
        tr.anchorMin = new Vector2(0f, 0f);
        tr.anchorMax = new Vector2(1f, 0f);
        tr.pivot = new Vector2(0.5f, 0f);
        tr.offsetMin = new Vector2(UIFactory.S3, UIFactory.S1 + 3f);
        tr.offsetMax = new Vector2(-UIFactory.S3, UIFactory.S1 + 11f);

        Image fill = UIFactory.Solid(bg.transform, "Fill", UIFactory.Gold);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        UIFactory.Stretch(fill.rectTransform);
        fill.fillAmount = 0f;
        c.Fill = fill;
        return c;
    }

    private void BuildCenter()
    {
        RectTransform center = UIFactory.Node("Center", root);
        center.anchorMin = new Vector2(0f, 0f);
        center.anchorMax = new Vector2(1f, 1f);
        center.offsetMin = new Vector2(UIFactory.S4 + 400f + UIFactory.S3, UIFactory.S4 + 44f);
        center.offsetMax = new Vector2(-(UIFactory.S4 + 400f + UIFactory.S3), -84f);

        centerTitle = UIFactory.Text(center, "VS", "VS", 32f, UIFactory.Gold, TextAlignmentOptions.Center,
            FontStyles.Bold);
        RectTransform ct = centerTitle.rectTransform;
        ct.anchorMin = new Vector2(0f, 1f);
        ct.anchorMax = new Vector2(1f, 1f);
        ct.pivot = new Vector2(0.5f, 1f);
        ct.offsetMin = new Vector2(0f, -56f);
        ct.offsetMax = new Vector2(0f, -8f);

        centerSub = UIFactory.Text(center, "Sub", "", 12f, UIFactory.TextMuted, TextAlignmentOptions.Center);
        RectTransform cs = centerSub.rectTransform;
        cs.anchorMin = new Vector2(0f, 1f);
        cs.anchorMax = new Vector2(1f, 1f);
        cs.pivot = new Vector2(0.5f, 1f);
        cs.offsetMin = new Vector2(0f, -80f);
        cs.offsetMax = new Vector2(0f, -58f);

        Image logPanel = UIFactory.Panel(center, "LogPanel", UIFactory.PanelDeep);
        RectTransform lr = logPanel.rectTransform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = new Vector2(0f, 56f);
        lr.offsetMax = new Vector2(0f, -92f);

        UIFactory.SectionTitle(logPanel.transform, "LogTitle", Loc.T(Loc.L.LogTitle), 6f);

        logText = UIFactory.Paragraph(logPanel.transform, "Log", "", 11.5f, UIFactory.TextSoft,
            TextAlignmentOptions.BottomLeft, 2f);
        logText.overflowMode = TextOverflowModes.Truncate;
        RectTransform lg = logText.rectTransform;
        lg.anchorMin = Vector2.zero;
        lg.anchorMax = Vector2.one;
        lg.offsetMin = new Vector2(UIFactory.S3, UIFactory.S2);
        lg.offsetMax = new Vector2(-UIFactory.S3, -24f);

        skipButton = UIFactory.Button(center, "Skip", Loc.T(Loc.L.Skip), UIFactory.L(1f, 1f, 1f, 0.10f),
            UIFactory.TextSoft, 14, 16f);
        RectTransform sk = (RectTransform)skipButton.transform;
        sk.anchorMin = sk.anchorMax = new Vector2(0.5f, 0f);
        sk.pivot = new Vector2(0.5f, 0f);
        sk.anchoredPosition = new Vector2(0f, 4f);
        sk.sizeDelta = new Vector2(180f, 40f);
        skipLabel = skipButton.GetComponentInChildren<TextMeshProUGUI>();
        skipButton.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            if (SkipClicked != null) SkipClicked();
        });
        skipButton.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------ 外部接口

    public void SetReferences(Character playerCharacter, Character enemyCharacter, CombatManager combatManager)
    {
        playerChar = playerCharacter;
        enemyChar = enemyCharacter;
        if (combat != null) combat.OnSlotFired -= OnSlotFired;
        combat = combatManager;
        if (combat != null) combat.OnSlotFired += OnSlotFired;
    }

    private void OnDestroy()
    {
        if (combat != null) combat.OnSlotFired -= OnSlotFired;
    }

    public void SetSkipInteractable(bool value) { if (skipButton != null) skipButton.interactable = value; }
    public void FocusDefault() { UIFocus.Select(skipButton != null && skipButton.gameObject.activeSelf ? skipButton : null); }

    public void PrepareForBattle(int round, string enemyNameText)
    {
        centerTitle.text = Loc.T(Loc.L.RoundLabel) + " " + round;
        centerSub.text = enemyNameText;
        if (enemyName != null) enemyName.text = enemyNameText;
        if (combat != null)
        {
            Rebuild(playerRack, playerCards, combat.PlayerUnit);
            Rebuild(enemyRack, enemyCards, combat.EnemyUnit);
        }
        RefreshAll();
    }

    public void ClearRacks()
    {
        for (int i = 0; i < playerCards.Count; i++) playerCards[i].Root.gameObject.SetActive(false);
        for (int i = 0; i < enemyCards.Count; i++) enemyCards[i].Root.gameObject.SetActive(false);
        logLines.Clear();
        if (logText != null) logText.text = "";
    }

    private void Rebuild(RectTransform rack, List<WeaponCard> cards, BattleUnit unit)
    {
        if (rack == null || unit == null) return;
        int n = 0;
        for (int i = 0; i < unit.Slots.Count && n < cards.Count; i++)
        {
            CombatSlot slot = unit.Slots[i];
            if (slot == null) continue;
            WeaponCard c = cards[n];
            c.Root.gameObject.SetActive(true);
            c.Name.text = slot.Name;
            c.Count.text = "";
            c.Fill.color = slot.IsWeapon ? UIFactory.Gold : UIFactory.Blue;
            c.Fill.fillAmount = slot.Progress;
            c.Flash = 0f;
            n++;
        }
        for (int i = n; i < cards.Count; i++) cards[i].Root.gameObject.SetActive(false);
    }

    public void AppendLog(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        logLines.Add(line);
        while (logLines.Count > MaxLogLines) logLines.RemoveAt(0);
        if (logText != null) logText.text = string.Join("\n", logLines.ToArray());
    }

    private void Update()
    {
        if (root == null || !root.gameObject.activeSelf || combat == null) return;

        BattleUnit p = combat.PlayerUnit, e = combat.EnemyUnit;
        if (p == null || e == null) return;

        RefreshBars(p, e);
        RefreshRack(playerCards, p);
        RefreshRack(enemyCards, e);
    }

    private void RefreshRack(List<WeaponCard> cards, BattleUnit unit)
    {
        for (int i = 0; i < cards.Count && i < unit.Slots.Count; i++)
        {
            CombatSlot slot = unit.Slots[i];
            if (slot == null || !cards[i].Root.gameObject.activeSelf) continue;
            cards[i].Fill.fillAmount = slot.Progress;
            float flash = slot.Flash;
            if (flash > 0.01f)
            {
                cards[i].Frame.color = UIFactory.Lit(UIFactory.Card, flash * 0.28f);
                cards[i].Name.color = UIFactory.Lit(UIFactory.TextMain, flash * 0.6f);
            }
            else
            {
                cards[i].Frame.color = UIFactory.Card;
                cards[i].Name.color = UIFactory.TextMain;
            }
        }
    }

    private void RefreshBars(BattleUnit p, BattleUnit e)
    {
        ApplyBar(playerHpFill, playerHpLabel, playerStamFill, playerStatus, playerStatsLine, p, UIFactory.Green);
        ApplyBar(enemyHpFill, enemyHpLabel, enemyStamFill, enemyStatus, enemyStatsLine, e, UIFactory.Red);
    }

    private static void ApplyBar(Image hpFill, TextMeshProUGUI hpLabel, Image stamFill, TextMeshProUGUI status,
        TextMeshProUGUI statsLine, BattleUnit unit, Color tint)
    {
        CharacterStats s = unit.Stats;
        if (s == null) return;

        float max = Mathf.Max(1f, s.GetFinalMaxHealth());
        float pct = Mathf.Clamp01(s.currentHealth / max);
        if (hpFill != null)
        {
            hpFill.fillAmount = pct;
            hpFill.color = pct > 0.55f ? tint : pct > 0.28f ? UIFactory.Gold : UIFactory.Red;
        }
        if (hpLabel != null)
            hpLabel.text = Mathf.RoundToInt(s.currentHealth) + " / " + Mathf.RoundToInt(max) +
                           (s.shield > 0.5f ? "  <color=" + UIFactory.HexBlue + ">+" + Mathf.RoundToInt(s.shield) + "</color>" : "");

        if (stamFill != null) stamFill.fillAmount = Mathf.Clamp01(unit.Stamina / Mathf.Max(1f, unit.MaxStamina));

        if (status != null)
        {
            List<string> parts = new List<string>(4);
            if (unit.Poison > 0.5f) parts.Add("<color=#7BF3A4>" + Loc.T(Loc.L.StatusPoison) + " " + Mathf.RoundToInt(unit.Poison) + "</color>");
            if (unit.Bleed > 0.5f) parts.Add("<color=#FF8080>" + Loc.T(Loc.L.StatusBleed) + " " + Mathf.RoundToInt(unit.Bleed) + "</color>");
            if (unit.Burn > 0.5f) parts.Add("<color=#FFA45C>" + Loc.T(Loc.L.StatusBurn) + " " + Mathf.RoundToInt(unit.Burn) + "</color>");
            if (unit.Block > 0.5f) parts.Add("<color=#8FD3FF>" + Loc.T(Loc.L.StatusBlock) + " " + Mathf.RoundToInt(unit.Block) + "</color>");
            status.text = string.Join("　", parts.ToArray());
        }

        if (statsLine != null)
            statsLine.text = Loc.T(Loc.L.StatAttack) + " " + Mathf.RoundToInt(s.GetFinalAttack()) +
                             "　" + Loc.T(Loc.L.StatDefense) + " " + Mathf.RoundToInt(s.GetFinalDefense()) +
                             "　" + Loc.T(Loc.L.StatSpeed) + " " + s.GetFinalAttackSpeed().ToString("0.00");
    }

    private void OnSlotFired(BattleUnit owner, CombatSlot slot)
    {
        // 出手音效已经在 BattleSim 里播过；这里只做视觉反馈
        if (root == null || !root.gameObject.activeSelf) return;
    }

    public void Shake(bool onPlayerSide, bool crit)
    {
        Image panel = onPlayerSide ? playerPanel : enemyPanel;
        if (panel == null) return;
        UIFactory.Anim.Punch(panel.rectTransform, crit ? 0.012f : 0.006f, 0.14f);
    }

    public void FloatDamage(bool onPlayerSide, float amount, bool crit)
    {
        Color color = crit ? UIFactory.Gold : onPlayerSide ? UIFactory.Red : UIFactory.TextMain;
        string text = (crit ? "-" : "") + Mathf.RoundToInt(amount).ToString() + (crit ? "!" : "");
        FloatText(onPlayerSide, text, color, crit ? 22f : 16f);
    }

    public void FloatText(bool onPlayerSide, string text, Color color, float size = 14f)
    {
        if (fxLayer == null) return;
        TextMeshProUGUI label = UIFactory.Text(fxLayer, "Float", text, size, color, TextAlignmentOptions.Center,
            FontStyles.Bold);
        UIFactory.AddTextShadow(label);

        RectTransform rt = label.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(onPlayerSide ? 0.24f : 0.76f, 0.52f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(UnityEngine.Random.Range(-24f, 24f), UnityEngine.Random.Range(-10f, 10f));

        FloatingLabel float_ = label.gameObject.AddComponent<FloatingLabel>();
        float_.Setup(label, rt.anchoredPosition, 0.85f, 46f, 1.12f);
    }

    public void RefreshAll()
    {
        if (combat == null) return;
        if (combat.PlayerUnit != null && combat.EnemyUnit != null) RefreshBars(combat.PlayerUnit, combat.EnemyUnit);
    }

    public void RebuildTexts()
    {
        if (skipLabel != null) skipLabel.text = Loc.T(Loc.L.Skip);
    }

    public void Show() { if (root != null) root.gameObject.SetActive(true); }
    public void Hide() { if (root != null) root.gameObject.SetActive(false); }
}

/// <summary>伤害飘字：向上飘并淡出，结束自毁。</summary>
public class FloatingLabel : MonoBehaviour
{
    private TextMeshProUGUI label;
    private Vector2 start;
    private float lifetime, rise, scale;
    private float age;

    public void Setup(TextMeshProUGUI text, Vector2 anchoredPos, float life, float riseDistance, float scaleTo)
    {
        label = text;
        start = anchoredPos;
        lifetime = Mathf.Max(0.1f, life);
        rise = riseDistance;
        scale = scaleTo;
    }

    private void Update()
    {
        if (label == null) { Destroy(gameObject); return; }
        age += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(age / lifetime);

        RectTransform rt = label.rectTransform;
        rt.anchoredPosition = start + new Vector2(0f, rise * UIFactory.Anim.Ease(t));
        rt.localScale = Vector3.one * Mathf.Lerp(1f, scale, Mathf.Min(1f, t * 3f));

        Color c = label.color;
        c.a = 1f - t * t;
        label.color = c;

        if (t >= 1f) Destroy(gameObject);
    }
}
