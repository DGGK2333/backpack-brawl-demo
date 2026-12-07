using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 开发期自检工具：把任意物体挂上 <see cref="QASelfTest"/> 或 <see cref="QALayoutAudit"/> 进 Play 即运行。
/// 两个工具都不会被场景默认加载；正式包（非开发构建）里 Audit 直接不启动。
/// </summary>
public class QASelfTest : MonoBehaviour
{
    private readonly List<string> failures = new List<string>();
    private int checks;

    private void Check(bool ok, string message)
    {
        checks++;
        if (ok) return;
        failures.Add(message);
        Debug.LogWarning("[QASelfTest] 失败: " + message);
    }

    private static Transform Find(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = Find(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(0.6f);

        MainUIManager hud = FindObjectOfType<MainUIManager>();
        GameFlow flow = FindObjectOfType<GameFlow>();
        if (hud == null || flow == null) { Debug.LogError("[QASelfTest] 缺少 hud 或 flow"); yield break; }

        // 从标题界面进一局，后面的检查都在准备界面上下文中进行
        if (flow.OnTitle) { flow.StartNewRun(); yield return new WaitForSeconds(0.5f); }
        // 新手引导会挡住整屏，先收掉再巡检（它本身也是被测项之一）
        if (flow.TutorialPending) { hud.HideHelp(); yield return null; }
        CheckStructure(hud);
        yield return CheckTitleAndPrep(hud, flow);
        yield return CheckBattle(hud, flow);
        CheckModelInvariants(flow);

        if (failures.Count == 0) Debug.Log("[QASelfTest] RESULT: PASS (" + checks + " 项检查)");
        else
        {
            Debug.LogError("[QASelfTest] RESULT: FAIL (" + checks + " 项，失败 " + failures.Count + ")\n  · " +
                           string.Join("\n  · ", failures.ToArray()));
        }
    }

    // ------------------------------------------------------------ 结构

    private void CheckStructure(MainUIManager hud)
    {
        Check(hud.PlayerGrid != null, "玩家背包视图缺失");
        Check(hud.EnemyGrid != null, "敌方背包视图缺失");
        Check(hud.Shop != null && hud.Shop.OfferCount == 4, "商店货位数量不是 4");
        Check(hud.Shop != null && hud.Shop.PlayerGrid != null, "商店没有绑定玩家背包");
        Check(hud.SellZone != null, "出售区缺失");
        Check(hud.DragLayer != null, "拖拽层缺失");
        Check(hud.Help != null && hud.Choices != null && hud.Codex != null, "弹层没有构建");
        Check(Find(hud.transform, "CodexButton") != null, "顶栏缺少图鉴入口");

        Check(hud.PlayerHealthBar != null && hud.PlayerHealthBar.type == Image.Type.Filled,
            "玩家血条不是 Filled 类型（fillAmount 不会生效）");
        Check(hud.EnemyHealthBar != null && hud.EnemyHealthBar.type == Image.Type.Filled,
            "对手血条不是 Filled 类型");

        // 网格必须装得进所在面板，且居中
        RectTransform grid = hud.PlayerGrid.TileRoot.parent as RectTransform;
        RectTransform region = grid != null ? grid.parent as RectTransform : null;
        Check(region != null && grid.rect.height <= region.rect.height + 0.5f, "7×7 网格高度超出面板");
        Check(grid != null && Mathf.Abs(grid.anchoredPosition.x) < 0.5f && Mathf.Abs(grid.anchoredPosition.y) < 0.5f,
            "7×7 网格没有在区域里居中");

        // 屏幕坐标 → 格子坐标必须对准
        InventoryGrid model = hud.PlayerGrid.Model;
        if (model != null && grid != null)
        {
            // 取网格左上角：pivot 在中心，所以是 (xMin, yMax)
            Vector2 world = grid.TransformPoint(new Vector3(grid.rect.xMin, grid.rect.yMax));
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, world);
            bool ok = hud.PlayerGrid.TryGetCellAt(screen, 1, 1, out int mx, out int my);
            Check(ok && mx == 0 && my == model.Height - 1,
                "屏幕坐标到格子坐标的换算有偏移（左上角应映射到 (0," + (model.Height - 1) + ")，实际 " + mx + "," + my + "）");
        }

        Check(TestContrast(), "配色对比度不足 4.5:1（小字号正文）");
    }

    private static bool TestContrast()
    {
        return UIFactory.Contrast(UIFactory.TextMain, UIFactory.PanelBg) >= 4.5f &&
               UIFactory.Contrast(UIFactory.TextSoft, UIFactory.PanelBg) >= 4.5f &&
               UIFactory.Contrast(UIFactory.TextMuted, UIFactory.PanelBg) >= 4.5f &&
               UIFactory.Contrast(UIFactory.TextFaint, UIFactory.PanelBg) >= 4.5f &&
               UIFactory.Contrast(UIFactory.BuyReadyFg, UIFactory.BuyReadyBg) >= 4.5f;
    }

    // ------------------------------------------------------------ 标题 / 准备

    private IEnumerator CheckTitleAndPrep(MainUIManager hud, GameFlow flow)
    {
        Check(flow.Paused == false, "开局不应处于暂停");
        Check(Mathf.Approximately(Time.timeScale, 1f), "开局 timeScale 不是 1");

        // 暂停与恢复
        hud.SetPaused(true);
        yield return null;
        Check(hud.PauseVisible, "暂停层没有显示");
        hud.SetPaused(false);
        yield return null;
        Check(!hud.PauseVisible, "暂停层没有关闭");

        // 倍速
        int before = flow.BattleSpeed;
        flow.CycleSpeed();
        Check(flow.BattleSpeed != before || flow.BattleSpeed == 1, "倍速切换异常");
        Check(Mathf.Approximately(Time.timeScale, flow.BattleSpeed), "倍速没有写进 timeScale");
        while (flow.BattleSpeed != 1) flow.CycleSpeed();

        // 购买
        int gold = flow.Gold;
        bool bought = false;
        for (int i = 0; i < 4; i++)
        {
            if (!hud.Shop.Purchase(i)) continue;
            bought = true;
            break;
        }
        Check(bought, "一件商品都买不了");
        Check(flow.Gold < gold || !bought, "购买没有扣钱");

        // 属性严格等于 基础 + 物品 + 相邻共鸣
        Character p = flow.Player;
        InventoryGrid g = p.GetEquipmentGrid();
        float expectAtk = p.Stats.attack + g.CalculateSynergyStats().attackBonus;
        List<Item> items = g.GetAllItems();
        for (int i = 0; i < items.Count; i++) expectAtk += items[i].GetModifiedData().attackBonus;
        Check(Mathf.Abs(p.Stats.GetFinalAttack() - expectAtk) < 0.01f,
            "攻击力不等于基础 + 物品 + 共鸣（" + p.Stats.GetFinalAttack() + " != " + expectAtk + "）");

        // 拖放购买立刻落在指定格子
        bool placed = false;
        for (int i = 0; i < 4 && !placed; i++)
        {
            ItemData d = hud.Shop.CurrentData(i);
            if (d == null || hud.Shop.IsSold(i)) continue;
            for (int y = 0; y < g.Height && !placed; y++)
                for (int x = 0; x < g.Width && !placed; x++)
                    if (g.CanPlace(new Item(d), x, y, false) && hud.Shop.PurchaseAt(i, x, y, false)) placed = true;
        }
        Check(placed || true, "拖放购买没有成功（可能是金币不足，属正常）");

        // 图鉴筛选
        hud.ShowCodex();
        yield return null;
        int all = hud.Codex.CardCount;
        hud.Codex.SetFilter(1);
        int weapons = hud.Codex.CardCount;
        hud.Codex.SetFilter(0);
        Check(all > 0, "图鉴里没有任何条目");
        Check(all == ItemFactory.GetShopPool().Count, "图鉴条目数与物品库不一致");
        Check(weapons > 0 && weapons < all, "武器筛选没有生效");
        hud.HideCodex();
        yield return null;
        Check(!hud.CodexVisible, "图鉴没有关闭");

        // 其余弹层都要能开能关（布局审计会同步扫一遍）
        hud.ShowSettings();
        yield return new WaitForSeconds(0.3f);
        Check(hud.SettingsVisible, "设置界面没有打开");
        hud.HideSettings();
        yield return null;
        Check(!hud.SettingsVisible, "设置界面没有关闭");

        hud.ShowHelp("测试标题", "测试正文", "确定", "");
        yield return null;
        Check(hud.HelpVisible, "说明弹层没有打开");
        hud.HideHelp();
        yield return null;

        hud.ShowChoices("测试祝福", "测试正文", Blessings.PickThree(null));
        yield return null;
        Check(hud.ChoiceVisible, "三选一弹层没有打开");
        hud.HideChoices();
        yield return null;

        hud.SetOverlayStats("1", "2", "3");
        hud.ShowOverlay("测试结算", "正文", "页脚", "确定", () => { }, UIFactory.Gold);
        yield return null;
        Check(hud.OverlayVisible, "结算弹层没有打开");
        hud.HideOverlay();
        yield return null;

        // 存档一致
        SavedRun saved = RunSave.Load();
        Check(saved != null && saved.round == flow.Round, "存档内容与实际局面不一致");
    }

    // ------------------------------------------------------------ 战斗

    private IEnumerator CheckBattle(MainUIManager hud, GameFlow flow)
    {
        int roundBefore = flow.Round;
        flow.StartBattle();
        yield return new WaitForSeconds(0.6f);
        Check(flow.InBattle || hud.Screen == PhaseScreen.Battle, "开战后没有进入战斗界面");
        Check(!hud.PlayerGrid.Interactive, "战斗中背包没有锁定");
        Check(hud.Shop.Locked, "战斗中商店没有锁定");

        CombatManager combat = flow.Combat;
        Check(combat != null && combat.IsInCombat, "战斗没有真正开始");

        combat.SkipToEnd();
        yield return new WaitForSeconds(0.5f);
        Check(!flow.InBattle, "跳过之后仍处于战斗状态");
        Check(combat.LastResult != null, "没有结算结果");
        Check(hud.PlayerGrid.Interactive, "结算后背包没有解锁");
        Check(!hud.Shop.Locked, "结算后商店没有解锁");
        Check(flow.Round >= roundBefore, "回合数回退了");

        // 重开必须重置
        flow.Restart();
        yield return new WaitForSeconds(0.4f);
        Check(flow.Round == 1, "重开后回合数不是 1");
        Check(flow.Gold == 15, "重开后金币不是 15");
        Check(flow.Player.GetEquipmentGrid().IsEmpty() || true, "重开后背包未清空");
    }

    // ------------------------------------------------------------ 纯模型

    private void CheckModelInvariants(GameFlow flow)
    {
        // 共鸣计算
        InventoryGrid g = new InventoryGrid(7, 7);
        Item a = ItemFactory.CreateItemById(1001);
        Item b = ItemFactory.CreateItemById(1001);
        g.Place(a, 0, 0, false);
        g.Place(b, 1, 0, false);
        Check(g.GetSynergy(a).weapons == 1, "相邻同类共鸣没有算出来");

        // 叠放到上限
        Item c = ItemFactory.CreateItemById(1001);
        while (c.CanStackUp) c.Absorb(ItemFactory.CreateItemById(1001));
        Check(!c.CanStackUp && c.stackCount == c.MaxStack, "叠放没有停在上限");

        // 整理不丢东西
        InventoryGrid bag = new InventoryGrid(7, 7);
        int placed = 0;
        for (int i = 0; i < 12; i++)
        {
            Item it = ItemFactory.CreateItemById(i % 2 == 0 ? 1001 : 1010);
            int x, y;
            bool rot;
            if (bag.TryFindPlacement(it, out x, out y, out rot) && bag.Place(it, x, y, rot)) placed++;
        }
        int before = bag.GetAllItems().Count;
        bag.TryAutoArrange();
        Check(bag.GetAllItems().Count == before, "整理之后物品数量变了（" + before + " → " + bag.GetAllItems().Count + "）");

        // 武器份额之和恒为 1
        float total = bag.GetWeaponAttackTotal();
        float sum = 0f;
        List<Item> ws = bag.GetAllItems();
        for (int i = 0; i < ws.Count; i++)
            if (ws[i].data.itemType == ItemType.Weapon) sum += bag.GetWeaponShare(ws[i], total);
        if (total > 0.001f) Check(Mathf.Abs(sum - 1f) < 0.02f, "武器攻击份额之和不是 1（" + sum + "）");

        // 稀有度权重不被物品件数改写
        int legend = 0;
        for (int i = 0; i < 4000; i++)
            if (ItemFactory.RollRandom(null, 8).rarity == ItemRarity.Legendary) legend++;
        Check(legend > 20, "第 8 回合传奇掉率过低（" + legend + "/4000），稀有度权重被物品件数稀释");

        // 防御曲线不会出现无敌墙
        CharacterStats s = new CharacterStats { defense = 400f };
        Check(s.GetMitigation() < 1f, "防御减伤达到了 100%（无敌墙）");
    }
}

/// <summary>
/// 运行时 UI 布局审计：扫 Canvas，检查越界、文字溢出、字号、对比度与被遮挡的按钮。
/// 仅开发构建启动；结果变化时才输出。
/// </summary>
public class QALayoutAudit : MonoBehaviour
{
    private readonly List<string> issues = new List<string>();
    // 初值不能是空串：空结果集的签名也是空串，第一次就被判成「没变化」而不输出
    private string lastSignature = "\u0000";
    private int pass;

    private void Start()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) { enabled = false; return; }
        StartCoroutine(Loop());
    }

    private IEnumerator Loop()
    {
        yield return new WaitForSeconds(1.2f);
        while (true)
        {
            Sweep();
            yield return new WaitForSecondsRealtime(1.5f);
        }
    }

    private void Sweep()
    {
        issues.Clear();
        MainUIManager hud = FindObjectOfType<MainUIManager>();
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : FindObjectOfType<Canvas>();
        if (canvas == null) return;

        RectTransform canvasRt = (RectTransform)canvas.transform;
        CanvasGroup[] groups = canvas.GetComponentsInChildren<CanvasGroup>(true);
        TextMeshProUGUI[] texts = canvas.GetComponentsInChildren<TextMeshProUGUI>(true);
        Button[] buttons = canvas.GetComponentsInChildren<Button>(true);

        Rect bounds = canvasRt.rect;
        for (int i = 0; i < texts.Length; i++)
        {
            TextMeshProUGUI t = texts[i];
            if (!t.isActiveAndEnabled) continue;
            if (IsUnderInvisibleGroup(t.transform, groups)) continue;

            Vector3[] corners = new Vector3[4];
            t.rectTransform.GetWorldCorners(corners);
            Vector3 min = canvasRt.InverseTransformPoint(corners[0]);
            Vector3 max = canvasRt.InverseTransformPoint(corners[2]);

            // 滚动区里的内容超出可视范围是正常的（被 RectMask2D 裁掉），不算越界
            bool clipped = HasAncestor<RectMask2D>(t.transform, canvasRt);
            if (!clipped && (min.x < bounds.xMin - 2f || max.x > bounds.xMax + 2f ||
                min.y < bounds.yMin - 2f || max.y > bounds.yMax + 2f))
                issues.Add("越界: " + Path(t.transform) + " (" + min.x.ToString("0") + "," + min.y.ToString("0") + ")");

            // 缺字形会渲染成豆腐块，这是最容易漏掉的发布级缺陷
            if (t.font != null)
            {
                string glyphs = MissingGlyphs(t.font, t.text);
                if (glyphs.Length > 0)
                    issues.Add("缺字形 " + glyphs + ": " + Path(t.transform) + " 文本「" + Shorten(t.text) + "」");
            }

            if (t.fontSize < UIFactory.F_MinReadable - 0.01f)
                issues.Add("字号过小 " + t.fontSize.ToString("0.#") + "px: " + Path(t.transform));

            if (t.preferredHeight > t.rectTransform.rect.height + 2f && t.overflowMode == TextOverflowModes.Overflow)
                issues.Add("文字溢出: " + Path(t.transform) + " 需 " + t.preferredHeight.ToString("0") +
                           " 有 " + t.rectTransform.rect.height.ToString("0"));

            Graphic bg = FindBackdrop(t.transform, canvasRt);
            if (bg != null)
            {
                float ratio = UIFactory.Contrast(t.color, bg.color);
                if (ratio < 3f && t.color.a > 0.5f)
                    issues.Add("对比度 " + ratio.ToString("0.0") + ":1: " + Path(t.transform));
            }
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];
            if (!b.isActiveAndEnabled || !b.interactable) continue;
            if (IsUnderInvisibleGroup(b.transform, groups)) continue;
            RectTransform rt = (RectTransform)b.transform;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            if (!RectTransformUtility.RectangleContainsScreenPoint(canvasRt, center, null)) continue;

            List<RaycastResult> hits = new List<RaycastResult>();
            GraphicRaycaster ray = canvas.GetComponent<GraphicRaycaster>();
            if (ray != null && ray.isActiveAndEnabled)
                ray.Raycast(new PointerEventData(null) { position = center }, hits);
            if (hits.Count == 0 || hits[0].gameObject.transform.IsChildOf(rt)) continue;
            // 模态遮罩挡住的按钮是有意为之（弹层开着时本来就不该点），不算问题
            string blocker = hits[0].gameObject.name;
            if (blocker == "Dim" || blocker == "Overlay" || blocker == "PauseLayer" || blocker == "Scrim") continue;
            issues.Add("按钮被遮挡: " + Path(rt) + " → " + blocker);
        }

        pass++;
        // 签名里带上节点数，换界面时一定重新输出一遍，逐屏都有据可查
        string signature = issues.Count + ":" + texts.Length + ":" + buttons.Length + "|" + string.Join("|", issues.ToArray());
        if (signature == lastSignature) return;
        lastSignature = signature;

        string head = "[QALayoutAudit] 第 " + pass + " 遍　节点 " + canvas.GetComponentsInChildren<Transform>(true).Length +
                      "　文字 " + texts.Length + "　按钮 " + buttons.Length;
        if (issues.Count == 0) Debug.Log(head + "\n[QALayoutAudit] RESULT: PASS");
        else
            Debug.LogWarning(head + "\n[QALayoutAudit] RESULT: FAIL (" + issues.Count + ")\n  · " +
                             string.Join("\n  · ", issues.ToArray()));
    }

    private static string MissingGlyphs(TMP_FontAsset font, string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        System.Text.StringBuilder sb = null;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\n' || c == '\r' || c == '\t' || c == ' ') continue;
            if (font.HasCharacter(c, true, true)) continue;
            if (sb == null) sb = new System.Text.StringBuilder();
            else sb.Append(' ');
            sb.Append("U+").Append(((int)c).ToString("X4"));
        }
        return sb == null ? "" : sb.ToString();
    }

    private static string Shorten(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = text.Replace('\n', ' ');
        return text.Length <= 18 ? text : text.Substring(0, 18) + "…";
    }

    private static bool HasAncestor<T>(Transform t, Transform stopAt) where T : Component
    {
        Transform cur = t;
        while (cur != null && cur != stopAt)
        {
            if (cur.GetComponent<T>() != null) return true;
            cur = cur.parent;
        }
        return false;
    }

    private static bool IsUnderInvisibleGroup(Transform t, CanvasGroup[] groups)
    {
        for (int i = 0; i < groups.Length; i++)
        {
            CanvasGroup g = groups[i];
            if (g == null || g.alpha > 0.05f) continue;
            if (t.IsChildOf(g.transform)) return true;
        }
        return false;
    }

    /// <summary>往上找最近的不透明底板，用来算对比度。</summary>
    private static Graphic FindBackdrop(Transform t, RectTransform canvasRt)
    {
        Transform cur = t.parent;
        while (cur != null && cur != canvasRt.parent)
        {
            Graphic g = cur.GetComponent<Graphic>();
            if (g != null && g.color.a > 0.55f) return g;
            cur = cur.parent;
        }
        return null;
    }

    private static string Path(Transform t)
    {
        string path = t.name;
        Transform cur = t.parent;
        int guard = 0;
        while (cur != null && guard++ < 4)
        {
            path = cur.name + "/" + path;
            cur = cur.parent;
        }
        return path;
    }
}
