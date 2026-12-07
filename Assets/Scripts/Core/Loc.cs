using System;
using System.Collections.Generic;
using UnityEngine;
public enum Lang { Zh = 0, En = 1 }
// 全部界面文案的唯一来源。键是枚举，缺键在编译期就写不出来；运行期越界由 Init 断言兜住。 新增文案：在 <see cref="L"/> 末尾加一项，并在 Rows 末尾加一行「中文|English」，顺序必须一致。
public static class Loc {
    public enum L {
        // 通用
        GameTitle, GameSubtitle, Version, Yes, No, On, Off, Close, Back, Confirm, Cancel, Apply, Reset, Unknown,
        // 主菜单
        MenuNewRun, MenuContinue, MenuSettings, MenuCodex, MenuCredits, MenuQuit, MenuQuitHint, MenuLastRun,
        // 设置
        SettingsTitle, SettingsAudio, SettingsDisplay, SettingsGameplay, SettingsLanguage, SettingsLangHint,
        SettingsMaster, SettingsMusic, SettingsSfx, SettingsFullscreen, SettingsResolution, SettingsVsync,
        SettingsFpsCap, SettingsShake, SettingsDamageNumbers, SettingsSaved, SettingsFpsUnlimited,
        SettingsWindowMode, SettingsWindowed, SettingsBorderless, Unarmed, CodexEmpty,
        // 暂停
        PauseTitle, PauseResume, PauseRestart, PauseRestartConfirm, PauseHelp, PauseCodex, PauseQuit,
        PauseRecords, PauseMuteMusic, PauseMuted, PauseVolume,
        // 准备界面
        YourBackpack, Tidy, TidyDone, SlotsUsed, StatsCaption, Power, PowerShort, Enemy, EnemyEquipment,
        EnemyThreat, ItemInfo, ItemInfoEmpty, SellZone, SellHint, LogTitle, StartBattle, InBattle,
        RefreshShop, FreezeShop, Frozen, Unfreeze, Sold, Buy, Owned, NotAffordable, ShopLocked,
        RoundLabel, RoundOf, GoldLabel, PhasePrep, PhaseBattle, PhaseCleared, PhaseDefeat,
        PrepStatus, BackpackFull, BackpackEmpty, DragHintFooter, SynergyHint, MergeHint, RotateHint,
        // 战斗界面
        BattleTitle, Skip, Speed, Health, Stamina, StatusPoison, StatusBleed, StatusBurn, StatusRegen, StatusBlock,
        BattleWaiting, BattleSkipDone, SuddenDeath, Dodge, Crit, Combo, Blocked, Absorbed,
        // 结算
        Victory, Defeat, Draw, Cleared, ReachedRound, DamageDealt, DamageTaken, Rounds, BestCombo, BestHit, Kills,
        NewRecord, BlessingsGained, PlayAgain, BackToMenu, SummaryTitle,
        // 祝福
        BlessingTitle, BlessingBody, BlessingPick, BlessingAttack, BlessingAttackDesc, BlessingDefense,
        BlessingDefenseDesc, BlessingHealth, BlessingHealthDesc, BlessingCrit, BlessingCritDesc, BlessingSpeed,
        BlessingSpeedDesc, BlessingDodge, BlessingDodgeDesc, BlessingMoney, BlessingMoneyDesc,
        // 物品
        RarityCommon, RarityUncommon, RarityRare, RarityEpic, RarityLegendary, TypeWeapon, TypeArmor, TypeAccessory, TypeConsumable,
        StatAttack, StatDefense, StatHealth, StatCrit, StatCritDamage, StatDodge, StatSpeed,
        StatCooldown, StatSwings, StatPoison, StatBleed, StatBurn, StatLifesteal, StatBlock, StatThorns,
        StatRegen, StatHealOverTime, StatDamageOverTime, StatShield,
        // 图鉴
        CodexTitle, CodexAll, CodexWeapons, CodexArmors, CodexAccessories, CodexConsumables, CodexCount,
        // 帮助
        HelpTitle, HelpBody, HelpFooter, TutorialTitle, TutorialFooter, TutorialStart,
        // 提示 / 日志
        ToastNotEnoughGold, ToastCannotBuyInBattle, ToastBought, ToastBoughtMerged, ToastBoughtUpgraded,
        ToastNoSpace, ToastSold, ToastRefreshed, ToastCannotRefresh, ToastBattleLocked, ToastFrozen,
        ToastUnfrozen, ToastDragToCell, ToastRotateToFit, ToastStackFull, ToastResumed, ToastRunRestarted,
        ToastTidyFull, ToastTidyEmpty, ToastCannotTidy, ToastCannotSell, ToastBuySoldOut, ToastBuyEmpty,
        LogWelcome1, LogWelcome2, LogWelcome3, LogWelcome4, LogBattleStart, LogRoundReward, LogBlessing,
        LogResumed, LogVictory, LogDefeat, LogDraw, LogTimeoutWin,
        // 成就
        AchFirstWin, AchFirstWinDesc, AchClearRun, AchClearRunDesc, AchCombo, AchComboDesc,
        AchLegendary, AchLegendaryDesc, AchFullBag, AchFullBagDesc, AchCodex, AchCodexDesc,
        // 存档
        SaveContinueTitle, SaveContinueBody, SaveContinueHint, SaveContinueOk, SaveContinueNew, SaveCorrupt,
        // 退出
        QuitTitle, QuitBody, You, BestRound,
        // 成就面板 / 制作名单
        MenuAchievements, PauseAchievements, AchPanelTitle, AchProgress, AchLockedHint, AchToast, CreditsTitle, CreditsBody, ShopTitle, ToastMerged,
        // 语言名（按钮上显示「可选的那一门语言」，标题界面与设置面板共用）
        SettingsLangZh, SettingsLangEn,
    }
    private static string[][] rows;
    private static Lang current;
    public static Lang Current => current;
    public static event Action Changed;
    // 启动时调用一次。
    public static void Init(Lang lang) {
        if (rows == null) Build(); int count = Enum.GetValues(typeof(L)).Length;
        if (rows.Length != count)
            Debug.LogError("[Loc] 文案表长度 " + rows.Length + " 与键数量 " + count + " 不一致，末尾文案会取错");
        current = lang;
    }
    public static void SetLanguage(Lang lang) {
        if (current == lang) return; current = lang; if (Changed != null) Changed();
    }
    public static string T(L key) {
        if (rows == null) Build(); int i = (int)key;
        if (i < 0 || i >= rows.Length) {
            Debug.LogError("[Loc] 越界键: " + key);
            return "??" + key + "??";
        }
        return rows[i][(int)current];
    }
    public static string T(L key, params object[] args) {
        try { return string.Format(T(key), args); } catch (FormatException) {
            Debug.LogError("[Loc] 占位符数量不匹配: " + key);
            return T(key);
        }
    }
    // 全部文案（两种语言），供字体预烘用。
    public static List<string> AllStrings() {
        if (rows == null) Build(); List<string> all = new List<string>(rows.Length * 2);
        for (int i = 0; i < rows.Length; i++) {
            all.Add(rows[i][0]); all.Add(rows[i][1]);
        }
        return all;
    }
    // 「中文|English」，用竖线分隔，行序与 <see cref="L"/> 严格一致。
    private static void Build() {
        string[] raw = {
            // 通用
            "背包乱斗|Backpack Brawl", "整理背包，自动战斗|Build your bag, watch it fight", "v{0}|v{0}",
            "是|Yes", "否|No", "开|On", "关|Off", "关闭|Close", "返回|Back", "确定|Confirm", "取消|Cancel", "应用|Apply", "重置|Reset", "未知|Unknown",
            // 主菜单
            "开始新的一局|Start a new run", "继续上一局|Continue last run", "设置|Settings", "装备图鉴|Item codex", "制作名单|Credits", "退出游戏|Quit game",
            "进度会自动保存在本地|Progress is saved locally", "上次：第 {0} 回合|Last run: round {0}",
            // 设置
            "设置|Settings", "音频|Audio", "显示|Display", "玩法|Gameplay", "语言|Language",
            "在标题界面也能切换|Also on the title screen",
            "总音量|Master volume", "音乐|Music", "音效|Sound effects", "全屏|Fullscreen",
            "分辨率|Resolution", "垂直同步|V-Sync", "帧率上限|Frame limit", "屏幕震动|Screen shake", "伤害数字|Damage numbers", "设置已保存|Settings saved", "不限制|Unlimited",
            "窗口模式|Window mode", "窗口|Windowed", "无边框|Borderless", "空手|Unarmed", "这个分类里没有物品|Nothing in this category",
            // 暂停
            "已暂停|Paused", "继续游戏|Resume", "重新开始|Restart run", "再点一次确认|Click again to confirm", "玩法说明|How to play", "图鉴|Codex", "退出到主菜单|Quit to menu",
            "本局纪录|Run records", "静音音乐|Mute music", "已静音|Muted", "音量|Volume",
            // 准备界面
            "你的背包|Your backpack", "整理|Tidy", "背包已整理|Backpack tidied",
            "背包 {0} / {1} 格|Bag {0} / {1} slots", "属性|Stats", "战力 {0}|Power {0}", "战力|Power", "对手|Opponent", "装备 {0} 件|{0} items", "对手情报|Scouting",
            "物品信息|Item info", "把指针移到物品上查看详情|Hover an item for details", "出售区　拖到这里卖钱|Sell zone — drag here",
            "右键旋转　同名物品叠放升级　整理键 T|Right-click to rotate · stack duplicates · T to tidy", "战斗日志|Battle log", "开始战斗|Start battle", "战斗中…|Fighting…",
            "刷新 {0}|Refresh {0}", "冻结货架|Freeze", "已冻结|Frozen", "解冻|Unfreeze",
            "已售出|Sold", "购买|Buy", "已有 {0}|Owned {0}", "金币不足|Not enough gold", "战斗中锁定|Locked",
            "回合|Round", "{0} / {1}", "金币|Gold", "准备阶段|Preparation", "战斗中|In battle", "已通关|Cleared", "战败|Defeated",
            "整理好背包后点击「开始战斗」|Set up your bag, then start the battle", "背包放不下了，先整理或出售物品|Bag is full — tidy up or sell something",
            "背包还是空的，先去商店买两件|Bag is empty — buy something first", "把同类物品摆在一起触发共鸣|Adjacent items of the same type resonate",
            "同名物品叠放可升级，占格不变|Stack duplicates to upgrade without using more space", "拖拽中按 R 或右键旋转|Press R or right-click while dragging to rotate",
            "整理：按 T 把背包重新码一遍|Press T to repack the bag",
            // 战斗界面
            "战斗|Battle", "跳过|Skip", "倍速|Speed", "生命|Health", "体力|Stamina", "中毒|Poison", "流血|Bleed", "灼烧|Burn", "再生|Regen", "格挡|Block",
            "等待开战|Waiting for battle…", "战斗已快速结算|Battle resolved instantly", "决斗加时｜伤害开始逐渐放大|Sudden death — damage is ramping up",
            "闪避|Dodged", "暴击|Crit", "连击|Combo", "格挡|Blocked", "护盾|Absorbed",
            // 结算
            "战斗胜利|Victory", "被击败了|Defeated", "同归于尽|Mutual destruction", "通关|Cleared",
            "倒在第 {0} 回合|Fell in round {0}", "造成伤害|Damage dealt", "承受伤害|Damage taken",
            "出手次数|Exchanges", "最高连击|Best combo", "最强一击|Biggest hit", "击败|Defeated",
            "新纪录！|New record!", "本局祝福|Blessings", "再来一局|Play again", "返回主菜单|Back to menu", "本局总结|Run summary",
            // 祝福
            "选择一份祝福|Choose a blessing", "第 {0} 回合的额外奖励，选一个，这一局永久生效|A reward for round {0}. Pick one — it lasts the rest of the run.",
            "第 {0} 回合|Round {0}", "磨刀石|Whetstone", "攻击 +3|Attack +3", "铁壁|Bulwark", "防御 +3|Defense +3",
            "体质|Vitality", "生命上限 +18，并立即回复|Max health +18, healed now", "锐眼|Keen eye", "暴击率 +5%|Crit chance +5%",
            "疾风|Tailwind", "攻速 +0.12|Attack speed +0.12", "轻身|Light feet", "闪避 +4%|Dodge +4%", "财运|Windfall", "立刻获得 12 金币|Gain 12 gold now",
            // 物品
            "普通|Common", "罕见|Uncommon", "稀有|Rare", "史诗|Epic", "传奇|Legendary", "武器|Weapon", "防具|Armor", "饰品|Accessory", "消耗品|Consumable",
            "攻击|Attack", "防御|Defense", "生命|Health", "暴击|Crit", "暴伤|Crit dmg", "闪避|Dodge", "攻速|Speed",
            "冷却|Cooldown", "连击|Swings", "中毒|Poison", "流血|Bleed", "灼烧|Burn", "吸血|Lifesteal",
            "格挡|Block", "荆棘|Thorns", "再生|Regen", "回复|Heal", "灼烧伤害|Burn dmg", "开战护盾|Shield",
            // 图鉴
            "装备图鉴|Item codex", "全部|All", "武器|Weapons", "防具|Armor", "饰品|Accessories", "消耗品|Consumables", "{0} 件装备|{0} items",
            // 帮助
            "玩法说明|How to play", "<b>1 准备</b>　右侧是商店：点「购买」自动塞空位，或直接把商品拖进背包指定格子。\n" + "<b>2 摆放</b>　拖拽中按 <b>R</b> 或右键旋转；拖到同名物品上叠放升级；<b>T</b> 一键整理。\n" +
            "<b>3 共鸣</b>　相邻同类互相加成：武器→攻击，防具→防御/生命/格挡，饰品→暴击/闪避/再生。\n" + "<b>4 开战</b>　点「开始战斗」转场进入战斗界面，战斗全自动结算。\n" +
            "<b>5 冷却</b>　每件武器有独立冷却条，填满就打一下；多带一把武器就多一条出手线。\n" + "<b>6 体力</b>　出手消耗体力，体力见底冷却会变慢——堆攻速的同时也要堆体力上限。\n" +
            "<b>7 状态</b>　中毒/流血/灼烧无视防御；格挡先吃伤害且会慢慢回满；荆棘反伤、吸血回血。\n" + "<b>8 运营</b>　「冻结货架」把这一轮的商品留到下一轮；每赢一场拿金币，偶尔三选一祝福。\n" +
            "<b>9 图鉴</b>　顶栏「图鉴」可以一次看完全部装备，按类型筛选。" + "|" + "<b>1 Shop</b>  Buy to auto-place, or drag an item into a specific bag cell.\n" +
            "<b>2 Arrange</b>  Press <b>R</b> or right-click while dragging to rotate; drop on a duplicate to stack; <b>T</b> tidies.\n" +
            "<b>3 Resonance</b>  Same-type neighbours boost each other: weapons→attack, armor→defense/health/block, trinkets→crit/dodge/regen.\n" +
            "<b>4 Fight</b>  Start the battle — combat resolves automatically.\n" +
            "<b>5 Cooldowns</b>  Every weapon runs its own cooldown bar. More weapons, more attack lines.\n" +
            "<b>6 Stamina</b>  Swings cost stamina; empty stamina slows cooldowns. Pair attack speed with stamina.\n" +
            "<b>7 Status</b>  Poison/bleed/burn ignore defense; block soaks damage first and recharges; thorns reflect, lifesteal heals.\n" +
            "<b>8 Economy</b>  Freeze the shelf to keep offers for one more round. Win gold every fight, occasionally pick a blessing.\n" +
            "<b>9 Codex</b>  The top bar codex lists every item, filterable by type.",
            "快捷键：空格 开战　Esc 暂停　1-4 买商品　T 整理　R 旋转|Keys: Space start · Esc pause · 1-4 buy · T tidy · R rotate", "怎么玩这个背包乱斗|How to play Backpack Brawl",
            "先买两件便宜的装备试摆一下，打输也不要紧，重开很快。|Buy two cheap items and try a layout. Losing early is fine — restarting is instant.", "开始第一局|Start playing",
            // 提示 / 日志
            "金币不足，还差 {0} 金|Not enough gold — need {0} more", "战斗中无法购买|Can't buy during a battle", "买入 {0}|Bought {0}",
            "买入 {0} 并叠到 {1} 上|Bought {0} and stacked it onto {1}", "买入 {0} 并叠放升级|Bought {0} and upgraded the stack", "这个位置放不下|Doesn't fit here",
            "出售 {0}，+{1} 金币|Sold {0} for {1} gold", "商店已刷新|Shop refreshed", "金币不足，无法刷新商店|Not enough gold to refresh",
            "战斗结算中，无法{0}|Can't {0} during combat", "货架已冻结：打完这一场不换货|Shelf frozen — offers stay after this battle", "已取消冻结|Freeze cancelled",
            "拖到格子里|Drop it into the grid", "位置放不下，按 R 旋转|Doesn't fit — press R to rotate", "已经叠满 {0} 层|Already stacked to {0}",
            "已继续第 {0} 回合|Resumed at round {0}", "已重开一局|New run started", "背包已经塞得很满了|The bag is packed", "背包已整理|Backpack tidied",
            "战斗结算中，无法整理背包|Can't tidy during combat", "战斗结算中，无法出售|Can't sell during combat", "这一格已经卖掉了|That slot is already sold",
            "这一格是空的|That slot is empty", "欢迎来到背包乱斗。你在和一个不断变强的对手赛跑。|Welcome to Backpack Brawl. You're racing an opponent that keeps getting stronger.",
            "左侧是你的 7×7 背包，右下是商店，买下的装备可以直接拖进去。|Your 7×7 bag is on the left, the shop on the right. Drag purchases straight in.",
            "同类型物品相邻摆放会产生「共鸣」加成，同名物品叠在一起可以升级。|Same-type neighbours resonate; duplicates stack into upgrades.",
            "准备好了就点右上角「开始战斗」，战斗全自动结算。|When ready, hit Start battle — combat runs itself.", "战斗开始：{0} VS {1}|Battle start: {0} VS {1}",
            "获得 {0} 金币奖励|+{0} gold", "获得祝福：{0}（{1}）|Blessing: {0} — {1}", "从存档继续：第 {0} / {1} 回合。|Resumed from save: round {0} / {1}.",
            "胜利｜你击败了 {0}！用时 {1} 秒|Victory — you beat {0} in {1}s", "失败｜你被 {0} 击败了|Defeat — {0} took you down", "同归于尽…|Mutual destruction…",
            "战斗超时｜按剩余生命判定，{0} 占优|Timeout — decided on remaining health, {0} ahead",
            // 成就
            "初战告捷|First blood", "赢下第一场战斗|Win your first battle", "通杀全场|Full clear", "击败全部 8 名对手通关|Defeat all 8 opponents in one run",
            "连击达人|Combo artist", "单场打出 20 连击|Land a 20-hit combo in one battle", "传说在手|Legendary", "获得一件传奇装备|Own a legendary item",
            "满背包|Packed bag", "把背包塞到 90% 以上|Fill your bag past 90%", "博览群书|Loremaster", "打开装备图鉴|Open the item codex",
            // 存档
            "继续上一局？|Continue last run?", "上次停在第 {0} 回合，剩余 {1} 金币。|You stopped at round {0} with {1} gold.",
            "选择「新开一局」会覆盖这份存档。|Starting a new run overwrites this save.", "继续|Continue", "新开一局|New run",
            "存档已损坏，已另存为 .bad 并开始新的一局|Save was corrupt — kept as .bad and started fresh",
            // 退出
            "退出游戏？|Quit game?", "当前进度已保存，下次可以从主菜单继续。|Progress is saved; you can continue from the menu next time.", "你|You", "最高回合|Best round",
            // 成就面板 / 制作名单
            "成就|Achievements", "成就|Achievements", "成就|Achievements", "已解锁 {0} / {1}|Unlocked {0} / {1}", "还没解锁|Locked yet",
            "成就解锁：{0}|Achievement unlocked: {0}", "制作名单|Credits",
            "程序、美术与音效全部由本项目程序化生成，不使用第三方美术素材。\n\n引擎　Unity 2022.3 LTS\n字体　Noto Sans SC（SIL OFL 1.1）\n音频　程序化合成\n\n第三方组件与许可见仓库根目录 NOTICE.md。\n\n谢谢每一位试玩并提出意见的人。" + "|" +
            "Code, art and audio are all generated procedurally — no third-party art assets.\n\nEngine  Unity 2022.3 LTS\nFont  Noto Sans SC (SIL OFL 1.1)\nAudio  Procedural synthesis\n\nThird-party notices live in NOTICE.md at the repo root.\n\nThanks to everyone who played and gave feedback.", "商店|Shop", "{0} 已叠放升级|{0} upgraded",
            // 语言名：中文界面下显示「English」，英文界面下显示「中文」
            "中文|中文", "English|English",
        };
        rows = new string[raw.Length][];
        for (int i = 0; i < raw.Length; i++) {
            int bar = raw[i].IndexOf('|');
            if (bar < 0) { rows[i] = new[] { raw[i], raw[i] }; continue; }
            rows[i] = new[] { raw[i].Substring(0, bar), raw[i].Substring(bar + 1) };
        }
    }
}
