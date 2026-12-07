using System;
using System.Collections.Generic;
using UnityEngine;
// 整局流程：标题 → 准备（商店/背包）→ 自动战斗 → 回合推进 → 结算 → 新局。 同时是唯一的存档写入点与成就触发点。
public class GameFlow : MonoBehaviour {
    public const int MaxRounds = 8;
    private const string TutorialKey = "bp_tutorial_ok_v2";
    [SerializeField] private MainUIManager hud;
    [SerializeField] private Character player;
    [SerializeField] private Character enemy;
    [SerializeField] private CombatManager combat;
    private int gold = 15, round = 1;
    private bool inBattle, runOver, paused;
    private int battleSpeed = 1;
    private bool shopFrozen;
    private readonly List<ItemData> offers = new List<ItemData>(4);
    private readonly List<int> blessings = new List<int>(8);
    private List<int> pendingBlessing;
    private int runCombo;
    private float runBestHit;
    private int runKills;
    private bool tutorialPending;
    private float runStartedAt;
    private bool onTitle = true;
    // 本局最后一场战斗是否打赢了（仅在 runOver 时用来复原「已通关 / 战败」阶段文案）。
    private bool battleCleared = true;
    public int Gold => gold;
    public int Round => round;
    public bool InBattle => inBattle;
    public bool RunOver => runOver;
    public bool Paused => paused;
    public int BattleSpeed => battleSpeed;
    public CombatManager Combat => combat;
    public Character Player => player;
    public Character Enemy => enemy;
    public IList<int> BlessingList => blessings;
    public bool TutorialPending => tutorialPending;
    private static readonly string[] EnemyNamesZh = {
        "流浪剑客", "盗贼", "佣兵", "石像鬼", "黑暗骑士", "狂战士", "死灵法师", "深渊领主"
    };
    private static readonly string[] EnemyNamesEn = {
        "Drifter", "Brigand", "Mercenary", "Gargoyle", "Dark Knight", "Berserker", "Necromancer", "Abyss Lord"
    };
    private static string EnemyName(int r) {
        int i = Mathf.Clamp(r - 1, 0, MaxRounds - 1); return (Loc.Current == Lang.En ? EnemyNamesEn : EnemyNamesZh)[i];
    }
    // ------------------------------------------------------------ 生命周期
    private Action<float> onMasterVolume, onMusicVolume, onSfxVolume;
    private Action<GameLanguage> onLanguage;
    private void Awake() {
        Loc.Init(GameSettings.Current.language == GameLanguage.En ? Lang.En : Lang.Zh); GameAudio.Init(gameObject);
        GameMusic.Init(gameObject); SteamBridge.Initialize();
        // 存成字段，OnDestroy 才退得掉（lambda 直接 -= 是退不掉的）。
        onMasterVolume = v => GameAudio.Volume = v; onMusicVolume = v => GameMusic.Volume = v; onSfxVolume = v => GameAudio.SfxVolume = v;
        onLanguage = _ => OnLanguageChanged(); GameSettings.MasterVolumeChanged += onMasterVolume; GameSettings.MusicVolumeChanged += onMusicVolume;
        GameSettings.SfxVolumeChanged += onSfxVolume; GameSettings.LanguageChanged += onLanguage;
        // 画面设置在启动时自己落地一次，不依赖界面上任何一次 SetVolume 的副作用。
        GameSettings.Current.Apply(); AchievementState.ReplayToSteam();
    }
    private void Start() {
        if (hud == null) hud = FindObjectOfType<MainUIManager>(); if (combat == null) combat = GetComponent<CombatManager>();
        if (combat == null) combat = gameObject.AddComponent<CombatManager>();
        if (player == null) {
            player = new GameObject("PlayerCharacter").AddComponent<Character>();
            player.Configure(Loc.T(Loc.L.You), PlayerBaseStats(), true, 7);
        }
        if (enemy == null) {
            enemy = new GameObject("EnemyCharacter").AddComponent<Character>();
            enemy.Configure(Loc.T(Loc.L.Enemy), EnemyBaseStats(1), false, 7);
        }
        hud.StartBattleClicked += HandleStartBattle; hud.RestartClicked += Restart; hud.PauseClicked += TogglePause; hud.SpeedClicked += CycleSpeed;
        hud.MuteClicked += ToggleMute; hud.TidyClicked += OnTidyClicked; hud.SkipClicked += OnSkipClicked; hud.HelpClicked += ShowHelpPanel;
        hud.NewRunClicked += OnNewRunFromTitle; hud.ContinueClicked += OnContinueFromTitle; hud.QuitToMenuClicked += OnQuitToMenu; hud.QuitGameRequested += QuitGame;
        hud.SettingsChanged += OnSettingsChanged; combat.OnCombatLogAdded += OnLogAdded; combat.OnCombatEnded += OnCombatEnded; combat.OnHit += OnHit;
        hud.PlayerGrid.SellRequested += OnSellRequested; hud.PlayerGrid.Changed += OnPlayerGridChanged; hud.PlayerGrid.Message += OnGridMessage;
        if (hud.Choices != null) hud.Choices.Chosen += OnBlessingChosen; if (hud.Help != null) hud.Help.Closed += OnHelpClosed;
        BindShopAndGrids(); hud.SetMuted(GameAudio.Muted); RunRecords.Load();
        // 界面在 Awake 里先按默认语言搭好，语言是从设置文件读出来的：
        // 玩家存档是英文的话，标题与各面板此刻还是中文，必须按当前语言重刷一遍文案。
        hud.RebuildTexts();
        // 直接停在标题界面：有存档就把「继续」点亮
        BeginGame(false); ShowTitle();
    }
    // 商店与背包的接线（界面重建后必须重接一遍，否则按钮点了没反应）。
    private void BindShopAndGrids() {
        if (hud == null) return; hud.SetReferences(player, enemy, combat, hud.PlayerGrid, hud.EnemyGrid);
        if (hud.PlayerGrid != null) { hud.PlayerGrid.SellRequested -= OnSellRequested; hud.PlayerGrid.Changed -= OnPlayerGridChanged;
            hud.PlayerGrid.Message -= OnGridMessage; hud.PlayerGrid.SellRequested += OnSellRequested; hud.PlayerGrid.Changed += OnPlayerGridChanged;
            hud.PlayerGrid.Message += OnGridMessage; }
        // 战斗中 / 结算后不能卖：拖到出售区之前就先判定，别把物品从背包里摘掉再报错
        hud.PlayerGrid.CanSell = item => !inBattle && !runOver;
        if (hud.Shop == null) return; hud.Shop.TryPurchase = TryPurchase; hud.Shop.TryRefresh = TryRefreshShop;
        hud.Shop.TryPurchaseAt = TryPurchaseAt; hud.Shop.PlayerGrid = hud.PlayerGrid; hud.Shop.DragLayer = hud.DragLayer;
        hud.Shop.Refused = message => { if (hud != null) hud.Toast(message); };
        hud.Shop.FreezeChanged -= OnFreezeChanged; hud.Shop.FreezeChanged += OnFreezeChanged;
    }
    private void OnDestroy() {
        GameSettings.MasterVolumeChanged -= onMasterVolume; GameSettings.MusicVolumeChanged -= onMusicVolume;
        GameSettings.SfxVolumeChanged -= onSfxVolume; GameSettings.LanguageChanged -= onLanguage;
        if (combat != null) {
            combat.OnCombatLogAdded -= OnLogAdded; combat.OnCombatEnded -= OnCombatEnded; combat.OnHit -= OnHit;
        }
        if (hud == null) return; hud.StartBattleClicked -= HandleStartBattle; hud.RestartClicked -= Restart; hud.PauseClicked -= TogglePause;
        hud.SpeedClicked -= CycleSpeed; hud.MuteClicked -= ToggleMute; hud.TidyClicked -= OnTidyClicked; hud.SkipClicked -= OnSkipClicked;
        hud.HelpClicked -= ShowHelpPanel; hud.NewRunClicked -= OnNewRunFromTitle; hud.ContinueClicked -= OnContinueFromTitle;
        hud.QuitToMenuClicked -= OnQuitToMenu; hud.QuitGameRequested -= QuitGame; hud.SettingsChanged -= OnSettingsChanged;
        if (hud.PlayerGrid != null) {
            hud.PlayerGrid.SellRequested -= OnSellRequested; hud.PlayerGrid.Changed -= OnPlayerGridChanged; hud.PlayerGrid.Message -= OnGridMessage;
        }
        if (hud.Choices != null) hud.Choices.Chosen -= OnBlessingChosen; if (hud.Help != null) hud.Help.Closed -= OnHelpClosed;
        if (hud.Shop != null) hud.Shop.FreezeChanged -= OnFreezeChanged;
    }
    private void OnApplicationFocus(bool hasFocus) {
        if (hasFocus || onTitle) return;
        // 失焦时抬起事件永远不会送达，拖拽状态必须主动收掉，否则背包会锁死
        CancelHeldDrag(); MaybeAutoPause();
    }
    private void OnApplicationPause(bool pausedNow) {
        if (!pausedNow) return; CancelHeldDrag(); MaybeAutoPause(); SaveRun(); GameAudio.Flush();
    }
    private void OnApplicationQuit() {
        if (!Application.isEditor) SaveRun(); GameAudio.Flush(); GameSettings.Current.Save(); SteamBridge.Store(); SteamBridge.Shutdown();
        Time.timeScale = 1f;
    }
    private void Update() {
        SteamBridge.RunCallbacks(); if (hud == null) return;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            if (hud.SettingsVisible) { hud.HideSettings(); return; }
            if (hud.CodexVisible) { hud.HideCodex(); return; }
            if (hud.AchievementsVisible) { hud.HideAchievements(); return; }
            if (hud.HelpVisible) { hud.HideHelp(); return; }
            if (hud.OverlayVisible || hud.ChoiceVisible) return; if (onTitle) return; CancelHeldDrag(); TogglePause(); return;
        }
        if (onTitle || paused) return;
        if (hud.OverlayVisible || hud.ChoiceVisible || hud.HelpVisible || hud.CodexVisible || hud.SettingsVisible || hud.AchievementsVisible) return;
        if (hud.Transitioning) return;
        if (Input.GetKeyDown(KeyCode.Space)) {
            if (runOver) Restart(); else if (!inBattle) StartBattle();
        }
        for (int i = 0; i < 4; i++) {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i))) {
                if (hud.Shop != null) hud.Shop.Purchase(i); break;
            }
        }
        if (Input.GetKeyDown(KeyCode.T)) OnTidyClicked(); if (!UIFocus.HasSelection && UIFocus.NavigationPressed()) hud.FocusPrimary();
    }
    private void MaybeAutoPause() {
        if (hud == null || paused || runOver) return; if (hud.OverlayVisible || hud.ChoiceVisible || hud.HelpVisible || hud.CodexVisible || hud.AchievementsVisible) return;
        if (Time.realtimeSinceStartup - runStartedAt < 2f) return; SetPaused(true);
    }
    private void CancelHeldDrag() {
        if (hud != null && hud.PlayerGrid != null) hud.PlayerGrid.CancelDrag();
    }
    // ------------------------------------------------------------ 标题 / 新局
    private void ShowTitle() {
        // 回到标题就不能再有活着的战斗，否则它会在标题下背地里打完并结算
        // 转场协程也要一起掐掉：Start Battle 后 0.4 秒内点「退出到主菜单」，
        // 转场中途那一下仍然会把战斗拉起来。
        if (hud != null) hud.CancelTransition();
        combat.StopCombat(); inBattle = false;
        onTitle = true; paused = false; Time.timeScale = 1f; hud.SetPaused(false); hud.HideOverlay(); hud.HideChoices(); hud.SetSkipVisible(false);
        hud.ShowTitle(RunSave.HasSave, RunSave.PeekRound()); GameMusic.SetMood(false);
    }
    // 公开入口：从标题界面开始一局（自动化测试也走这条）。
    public void StartNewRun() { OnNewRunFromTitle(); }
    public bool OnTitle => onTitle;
    private void OnNewRunFromTitle() {
        RunSave.Clear(); hud.HideTitle(); onTitle = false; Restart();
    }
    private void OnContinueFromTitle() {
        SavedRun pending = RunSave.Load();
        if (pending == null) {
            // 不要 Restart()：那会 Clear() 掉刚被隔离的存档，回到标题才能重新选
            hud.Toast(Loc.T(Loc.L.SaveCorrupt)); ShowTitle(); return;
        }
        hud.HideTitle(); onTitle = false; RestoreRun(pending);
    }
    private void OnQuitToMenu() {
        SaveRun(); ShowTitle();
    }
    // 真正退出进程（标题界面确认过一次才走到这里）。编辑器里停播放，构建里退进程。
    public void QuitGame() {
        SaveRun(); GameSettings.Current.Save(); SteamBridge.Store(); SteamBridge.Shutdown(); Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    private void OnSettingsChanged() {
        GameSettings.Current.Apply(); hud.ApplySettings(); GameSettings.Current.Save();
    }
    // 切语言时整体重建界面，而不是逐个去补每块写死的文案。
    // 上一版只重建了 title/prep/battle/codex/help/成就，顶栏、暂停菜单、商店按钮、
    // 出售区提示、对手情报、图鉴关闭键全都停在旧语言 —— 补一个漏一个。
    private void OnLanguageChanged() {
        Loc.SetLanguage(GameSettings.Current.language == GameLanguage.En ? Lang.En : Lang.Zh); if (hud == null) return;
        // 转场协程跑在 MainUIManager 上，它引用的图层马上就会被重建掉，必须先停。
        // 用 inBattle 而不是当前屏幕判断要回到哪一屏：转场中途 Screen 还是旧值。
        IList<string> log = hud.LogLines; bool wasPaused = paused; bool settingsOpen = hud.SettingsVisible; hud.CancelTransition();
        hud.BuildUI(); // 内部先退订再重搭，不会出现重复监听
        BindShopAndGrids(); if (player != null) player.Rename(Loc.T(Loc.L.You)); if (enemy != null) enemy.Rename(EnemyName(round));
        hud.SetReferences(player, enemy, combat, hud.PlayerGrid, hud.EnemyGrid);
        hud.ConfigurePlayerGrid(player != null ? player.GetEquipmentGrid() : null);
        hud.ConfigureEnemyGrid(enemy != null ? enemy.GetEquipmentGrid() : null); for (int i = 0; i < log.Count; i++) hud.AddLog(log[i]);
        hud.SetRound(Mathf.Min(round, MaxRounds), MaxRounds); hud.SetGold(gold); hud.SetRecords(PauseRecordText()); hud.ShowDefaultTooltip();
        if (onTitle) {
            hud.ShowTitle(RunSave.HasSave, RunSave.PeekRound());
        } else {
            hud.HideTitle(); if (inBattle) hud.ShowBattleImmediate(); else hud.ShowPrepImmediate();
            hud.SetBattleButton(Loc.T(inBattle ? Loc.L.InBattle : Loc.L.StartBattle), !inBattle);
            hud.SetPhase(Loc.T(runOver ? (battleCleared ? Loc.L.PhaseCleared : Loc.L.PhaseDefeat) : inBattle ? Loc.L.PhaseBattle : Loc.L.PhasePrep),
                runOver && !battleCleared ? UIFactory.Red : inBattle ? UIFactory.Red : UIFactory.Gold);
            hud.SetBattleStatus(inBattle ? enemy.CharacterName : Loc.T(Loc.L.PrepStatus));
            hud.SetTidyEnabled(!inBattle && !runOver); hud.Shop.SetLocked(inBattle); hud.PlayerGrid.SetInteractive(!inBattle && !runOver);
            hud.SetSkipVisible(inBattle); if (paused) hud.SetPaused(true);
        }
        hud.RefreshAll(); hud.PlayerGrid.RefreshTiles(); hud.EnemyGrid.RefreshTiles(); hud.Shop.SetAffordable(gold);
        // 在设置面板里点语言：界面重搭之后要把面板放回来，否则选项一按就整个消失
        if (settingsOpen) hud.ShowSettings();
    }
    // ------------------------------------------------------------ 数值
    private CharacterStats PlayerBaseStats() {
        return new CharacterStats {
            maxHealth = 100f, attack = 10f, defense = 5f, attackSpeed = 1f, critChance = 0.10f, critDamage = 1.5f, dodgeChance = 0.05f
        };
    }
    private CharacterStats EnemyBaseStats(int r) {
        return new CharacterStats {
            maxHealth = 60f + r * 16f, attack = 6f + r * 1.7f, defense = 2f + r * 1.1f, attackSpeed = 1f + (r >= 5 ? 0.05f : 0f), critChance = 0.08f,
            critDamage = 1.5f, dodgeChance = 0.03f + r * 0.005f
        };
    }
    private int RefreshCost => Mathf.Min(6, 2 + (round - 1) / 2);
    private void BeginGame(bool countRun = true) {
        hud.CancelTransition(); gold = 15; round = 1; inBattle = false; runOver = false; battleSpeed = 1; runStartedAt = Time.realtimeSinceStartup;
        blessings.Clear(); pendingBlessing = null; runCombo = 0; runBestHit = 0f; runKills = 0; battleCleared = true; SetPausedState(false);
        if (countRun) RunRecords.BeginRun(); combat.StopCombat(); combat.ActionDelay = 0.55f; Time.timeScale = 1f;
        player.Configure(Loc.T(Loc.L.You), PlayerBaseStats(), true, 7); hud.ConfigurePlayerGrid(player.GetEquipmentGrid()); player.ResetCharacter();
        SpawnEnemy(round); RollOffers(); hud.SetTidyEnabled(true); hud.Shop.SetLocked(false); hud.PlayerGrid.SetInteractive(true);
        hud.SetRound(round, MaxRounds); hud.SetGold(gold); hud.SetPhase(Loc.T(Loc.L.PhasePrep), UIFactory.Gold);
        hud.SetBattleStatus(Loc.T(Loc.L.PrepStatus)); hud.SetBattleButton(Loc.T(Loc.L.StartBattle), true); ApplySpeed();
        hud.SetRecords(PauseRecordText()); hud.HideOverlay(); hud.HideChoices(); hud.SetSkipVisible(false); hud.ShowPrepImmediate();
        hud.ShowDefaultTooltip(); hud.ClearLog(); hud.AddLog(Loc.T(Loc.L.LogWelcome1)); hud.AddLog(Loc.T(Loc.L.LogWelcome2));
        hud.AddLog(Loc.T(Loc.L.LogWelcome3)); hud.AddLog(Loc.T(Loc.L.LogWelcome4)); RefreshEverything();
    }
    public void Restart() {
        combat.StopCombat(); RunSave.Clear(); onTitle = false; hud.HideTitle(); BeginGame(); GameAudio.Play(Sfx.RoundStart); MaybeShowTutorial();
    }
    private void SpawnEnemy(int r) {
        enemy.Configure(EnemyName(r), EnemyBaseStats(r), false, 7); InventoryGrid grid = enemy.GetEquipmentGrid(); grid.Clear();
        // 前几回合加单价上限，别让开局就出现战斧级别的装备把玩家一波带走
        int priceCap = r <= 3 ? 3 + r * 2 : int.MaxValue, itemCount = Mathf.Clamp(1 + r, 1, 7);
        for (int i = 0; i < itemCount; i++) {
            ItemData d = null;
            for (int attempt = 0; attempt < 8; attempt++) {
                ItemData candidate = ItemFactory.RollRandom(null, Mathf.Max(1, r - 1)); if (candidate == null || candidate.price > priceCap) continue;
                d = candidate; break;
            }
            if (d == null) d = ItemFactory.RollRandom(null, Mathf.Max(1, r - 1)); if (d == null) continue;
            Item item = ItemFactory.CreateItemById(d.id); if (item == null) continue; int x, y; bool rotated;
            if (grid.TryFindPlacement(item, out x, out y, out rotated)) grid.Place(item, x, y, rotated);
        }
        enemy.RecalculateStats(); enemy.ResetCharacter();
        if (hud.EnemyGrid != null) {
            hud.ConfigureEnemyGrid(enemy.GetEquipmentGrid()); hud.EnemyGrid.RefreshTiles();
        }
    }
    private void RollOffers() {
        shopFrozen = false; if (hud.Shop != null) hud.Shop.SetFrozen(false); offers.Clear();
        for (int i = 0; i < 4; i++) offers.Add(ItemFactory.RollRandom(null, round)); if (hud.Shop != null) hud.Shop.SetOffers(offers, RefreshCost);
    }
    // 换货：冻结过就原样保留一轮，然后自动解冻。
    private void AdvanceOffers() {
        if (shopFrozen && offers.Count > 0) {
            // 冻结保留的是「货架」而不是「库存」：SetOffers 会把售罄状态清空，
            // 不先把已售出的位号记下来再补回去，买过的格子会在下一轮白送一次。
            List<int> sold = new List<int>(offers.Count);
            for (int i = 0; i < offers.Count; i++) if (hud.Shop != null && hud.Shop.IsSold(i)) sold.Add(i);
            shopFrozen = false; hud.Shop.SetOffers(offers, RefreshCost); if (sold.Count > 0) hud.Shop.MarkSold(sold);
            hud.Shop.SetFrozen(false); hud.Toast(Loc.T(Loc.L.ToastFrozen)); return;
        }
        RollOffers();
    }
    private void OnFreezeChanged() {
        shopFrozen = hud.Shop != null && hud.Shop.Frozen; if (hud != null) hud.Toast(Loc.T(shopFrozen ? Loc.L.ToastFrozen : Loc.L.ToastUnfrozen));
        SaveRun();
    }
    // ------------------------------------------------------------ 战斗
    public void StartBattle() {
        if (runOver) { Restart(); return; }
        HandleStartBattle();
    }
    private void HandleStartBattle() {
        if (inBattle || runOver || hud.Transitioning) return; inBattle = true; GameAudio.Play(Sfx.RoundStart);
        hud.SetBattleButton(Loc.T(Loc.L.InBattle), false); hud.SetPhase(Loc.T(Loc.L.PhaseBattle), UIFactory.Red);
        hud.SetBattleStatus(enemy.CharacterName); hud.SetTidyEnabled(false); hud.Shop.SetLocked(true); hud.PlayerGrid.SetInteractive(false);
        hud.ClearLog(); hud.AddLog(Loc.T(Loc.L.LogBattleStart, player.CharacterName, enemy.CharacterName)); GameMusic.SetMood(true);
        string foe = enemy.CharacterName + "  " + Loc.T(Loc.L.Power, Mathf.RoundToInt(enemy.GetPower()));
        // 转到全黑那一帧才真正开打：玩家看到的第一帧就是双方武器就位、冷却从 0 开始跑
        hud.ToBattle(round, foe, () => {
            combat.InitializeCombat(player, enemy); if (hud.Battle != null) hud.Battle.PrepareForBattle(round, enemy.CharacterName);
            hud.SetSkipVisible(true);
        });
        RefreshEverything();
    }
    private void OnCombatEnded(CombatResult result) {
        inBattle = false; hud.SetSkipVisible(false); if (result == null) return;
        // 已经在标题界面了：这一局原样保留，不要在标题下结算
        if (onTitle) return; hud.SetTidyEnabled(true); hud.Shop.SetLocked(false);
        hud.PlayerGrid.SetInteractive(true); if (result.maxCombo > runCombo) runCombo = result.maxCombo;
        if (result.bestHit > runBestHit) runBestHit = result.bestHit; if (runCombo >= 20) AchievementState.Unlock(Achievements.Combo20);
        string banner, sub; System.Action afterTransition = null;
        if (result.isVictory) {
            GameAudio.Play(Sfx.Victory); runKills++; int reward = 4 + round * 2; gold += reward; hud.AddLog(Loc.T(Loc.L.LogRoundReward, reward));
            round++; banner = Loc.T(Loc.L.Victory);
            sub = "+" + reward;
            AchievementState.Unlock(Achievements.FirstWin);
            if (round > MaxRounds) {
                runOver = true; battleCleared = true; RunSave.Clear(); bool best = RunRecords.Submit(MaxRounds, true, runCombo, runBestHit, runKills); hud.SetGold(gold);
                hud.SetPhase(Loc.T(Loc.L.PhaseCleared), UIFactory.Gold); hud.SetBattleButton(Loc.T(Loc.L.PhaseCleared), false);
                banner = Loc.T(Loc.L.Cleared); sub = Loc.T(Loc.L.Victory); int finalGold = gold; CombatResult r = result;
                afterTransition = () => {
                    hud.ShowOverlay(Loc.T(Loc.L.Cleared), Loc.T(Loc.L.GoldLabel) + " " + finalGold + RecapLine(),
                        RunFooter(true, best), Loc.T(Loc.L.PlayAgain), Restart, UIFactory.Gold);
                    hud.SetOverlayStats(Mathf.RoundToInt(r.totalDamageDealt).ToString(),
                        Mathf.RoundToInt(r.totalDamageTaken).ToString(), r.totalRounds.ToString());
                };
                AchievementState.Unlock(Achievements.ClearRun); GameMusic.SetMood(false);
                RefreshEverything(); hud.ToPrep(banner, sub, afterTransition); return;
            }
            SpawnEnemy(round); AdvanceOffers(); hud.SetRound(round, MaxRounds); hud.SetGold(gold);
            hud.SetPhase(Loc.T(Loc.L.PhasePrep), UIFactory.Gold);
            hud.SetBattleStatus(enemy.CharacterName + "　" + EnemySummary());
            hud.SetBattleButton(Loc.T(Loc.L.StartBattle), true); hud.SetRecords(PauseRecordText());
            // 先把祝福摇出来再落盘：转场途中被掐掉也不会白丢这一次成长机会
            RollPendingBlessing(); SaveRun(); afterTransition = ShowPendingBlessing;
            GameMusic.SetMood(false);
        } else {
            GameAudio.Play(Sfx.Defeat); runOver = true; battleCleared = false; RunSave.Clear(); bool best = RunRecords.Submit(round, false, runCombo, runBestHit, runKills);
            hud.SetPhase(Loc.T(Loc.L.PhaseDefeat), UIFactory.Red); hud.SetBattleButton(Loc.T(Loc.L.PlayAgain), true);
            banner = result.isDraw ? Loc.T(Loc.L.Draw) : Loc.T(Loc.L.Defeat); sub = Loc.T(Loc.L.ReachedRound, round); CombatResult r = result;
            afterTransition = () => {
                hud.ShowOverlay(result.isDraw ? Loc.T(Loc.L.Draw) : Loc.T(Loc.L.Defeat), Loc.T(Loc.L.ReachedRound, round) + RecapLine(),
                    RunFooter(false, best), Loc.T(Loc.L.PlayAgain), Restart, UIFactory.Red);
                hud.SetOverlayStats(Mathf.RoundToInt(r.totalDamageDealt).ToString(),
                    Mathf.RoundToInt(r.totalDamageTaken).ToString(), r.totalRounds.ToString());
            };
            GameMusic.SetMood(false);
        }
        RefreshEverything(); hud.ToPrep(banner, sub, afterTransition);
    }
    private string EnemySummary() {
        if (enemy == null || enemy.Stats == null) return "";
        InventoryGrid grid = enemy.GetEquipmentGrid(); List<Item> items = grid != null ? grid.GetAllItems() : new List<Item>();
        return Loc.T(Loc.L.Health) + " " + Mathf.RoundToInt(enemy.Stats.GetFinalMaxHealth()) +
               "　" + Loc.T(Loc.L.StatAttack) + " " + Mathf.RoundToInt(enemy.Stats.GetFinalAttack()) + "　" + Loc.T(Loc.L.EnemyEquipment, items.Count);
    }
    private string RecapLine() {
        string line = "\n<color=" + UIFactory.HexGold + ">" + Loc.T(Loc.L.BestCombo) + " " + runCombo +
                      "</color>　" + Loc.T(Loc.L.BestHit) + " " + Mathf.RoundToInt(runBestHit) + "　" + Loc.T(Loc.L.Kills) + " " + runKills;
        if (blessings.Count > 0) line += "\n" + Loc.T(Loc.L.BlessingsGained) + "：" + Blessings.Summarize(blessings);
        return line;
    }
    private string RunFooter(bool cleared, bool newRecord) {
        string record = newRecord ? "<color=#F0B429>" + Loc.T(Loc.L.NewRecord) + "</color>" : "";
        string clearTag = cleared ? "<color=#F0B429>" + Loc.T(Loc.L.Cleared) + "</color>　" : "";
        return clearTag + Loc.T(Loc.L.RoundOf, Mathf.Min(round, MaxRounds), MaxRounds) + "　" +
               Loc.T(Loc.L.BestRound) + " " + Mathf.Max(RunRecords.BestRound, round) + "　" +
               Loc.T(Loc.L.PhaseCleared) + " " + RunRecords.Clears + "　" + record;
    }
    private void OnLogAdded(CombatLog log) {
        if (log == null) return; hud.AddLog(log.text);
        // 准备界面的日志框战斗中是被隐藏的，战斗界面另有自己的日志面板，两边都要写
        if (inBattle && hud.Battle != null) hud.Battle.AppendLog(log.text);
    }
    private void OnHit(Character target, float damage, bool crit) {
        bool onPlayer = target == player; hud.FloatDamage(onPlayer, damage, crit); hud.FlashSide(onPlayer, crit); hud.RefreshCharacter(target);
    }
    private void OnPlayerGridChanged() {
        if (player == null) return; player.RecalculateStats(); hud.RefreshCharacter(player); SaveRun();
    }
    private void OnSellRequested(Item item) {
        if (item == null) return;
        if (inBattle || runOver) { hud.Toast(Loc.T(Loc.L.ToastCannotSell)); return; }
        int price = Mathf.Max(1, item.data.sellPrice) * Mathf.Max(1, item.stackCount); gold += price; player.RecalculateStats(); hud.SetGold(gold);
        hud.Toast(Loc.T(Loc.L.ToastSold, item.data.LocalizedName, price)); hud.RefreshCharacter(player); GameAudio.Play(Sfx.Sell, 0.8f); SaveRun();
    }
    private void OnTidyClicked() {
        if (hud == null) return;
        if (inBattle || runOver) { hud.Toast(Loc.T(Loc.L.ToastCannotTidy)); return; }
        InventoryGrid bag = player != null ? player.GetEquipmentGrid() : null;
        if (bag == null || bag.GetAllItems().Count == 0) {
            hud.Toast(Loc.T(Loc.L.ToastTidyEmpty)); return;
        }
        if (player.AutoArrange()) {
            hud.PlayerGrid.RefreshTiles(); hud.RefreshCharacter(player); hud.Toast(Loc.T(Loc.L.ToastTidyFull)); GameAudio.Play(Sfx.Place, 0.8f);
            SaveRun();
        } else {
            hud.Toast(Loc.T(Loc.L.BackpackFull));
        }
    }
    // ------------------------------------------------------------ 引导 / 祝福
    // 新手引导关闭即记为看过（写过就永不再弹）。
    private void OnHelpClosed() {
        if (!tutorialPending) return; tutorialPending = false; PlayerPrefs.SetInt(TutorialKey, 1); PlayerPrefs.Save();
    }
    private void MaybeShowTutorial() {
        if (PlayerPrefs.GetInt(TutorialKey, 0) == 1) return; tutorialPending = true;
        hud.ShowHelp(Loc.T(Loc.L.TutorialTitle), Loc.T(Loc.L.HelpBody), Loc.T(Loc.L.TutorialStart), Loc.T(Loc.L.TutorialFooter));
    }
    private void ShowHelpPanel() {
        hud.ShowHelp(Loc.T(Loc.L.HelpTitle), Loc.T(Loc.L.HelpBody), Loc.T(Loc.L.Confirm), Loc.T(Loc.L.HelpFooter));
    }
    private void OnSkipClicked() {
        if (combat == null || !combat.IsInCombat) return;
        // 先写「已跳过」再结算：SkipToEnd 是同步跑完并触发战斗结束的，
        // 写作顺序反了会把下一回合的对手情报盖掉。
        hud.SetBattleStatus(Loc.T(Loc.L.BattleSkipDone)); combat.SkipToEnd();
    }
    private void OnGridMessage(string message) {
        if (!string.IsNullOrEmpty(message) && hud != null) hud.Toast(message);
    }
    // 摇出这一场的祝福（只摇，不弹）。先摇再落盘，转场中退出也带得走。
    private void RollPendingBlessing() {
        pendingBlessing = null;
        if (runOver || round > MaxRounds) return; if (UnityEngine.Random.value > Blessings.Chance) return;
        pendingBlessing = Blessings.PickThree(null);
    }
    // 把已经摇好的三选一弹出来（转场结束后调用）。
    private void ShowPendingBlessing() {
        if (hud == null || hud.Choices == null || pendingBlessing == null || pendingBlessing.Count == 0) return;
        hud.ShowChoices(Loc.T(Loc.L.BlessingTitle), Loc.T(Loc.L.BlessingBody, round - 1), pendingBlessing);
    }
    private void OnBlessingChosen(int index) {
        if (pendingBlessing == null || index < 0 || index >= pendingBlessing.Count) return; ApplyBlessing(pendingBlessing[index], true);
        pendingBlessing = null; hud.HideChoices(); SaveRun();
    }
    public void GrantBlessing(int id) { ApplyBlessing(id, true); }
    private void ApplyBlessing(int id, bool announce) {
        if (id == Blessings.Money) gold += 12; else Blessings.Apply(id, player); blessings.Add(id); if (!announce || hud == null) return;
        hud.Toast(Loc.T(Loc.L.LogBlessing, Blessings.NameOf(id), Blessings.DescOf(id)));
        hud.AddLog(Loc.T(Loc.L.LogBlessing, "<b>" + Blessings.NameOf(id) + "</b>", Blessings.DescOf(id)));
        hud.SetGold(gold); hud.RefreshCharacter(player);
    }
    private string PauseRecordText() {
        string line = Loc.T(Loc.L.BestRound) + " " + Mathf.Max(RunRecords.BestRound, 1) + "　" +
                      Loc.T(Loc.L.PhaseCleared) + " " + RunRecords.Clears + "　" + Loc.T(Loc.L.MenuLastRun, RunRecords.Runs);
        if (blessings.Count > 0) line += "\n" + Loc.T(Loc.L.BlessingsGained) + "：" + Blessings.Summarize(blessings);
        return line;
    }
    // ------------------------------------------------------------ 存档
    private void SaveRun() {
        // 标题界面不代表磁盘状态：直接返回，千万别 Clear()——否则一进标题就把存档删了
        if (onTitle) return;
        // 战斗中的状态不是可继续的状态：输了之后 Alt-Tab / 暂停都会走到这里，
        // 存下去就等于把「必输的一回合」变成了可以无限重试的存档点。保留上一份准备阶段的档。
        if (inBattle) return;
        if (runOver || player == null || player.GetEquipmentGrid() == null) {
            RunSave.Clear(); return;
        }
        SavedRun data = new SavedRun {
            round = Mathf.Clamp(round, 1, MaxRounds), gold = gold, speed = battleSpeed, runCombo = runCombo, runBestHit = runBestHit,
            runKills = runKills, shopFrozen = shopFrozen
        };
        InventoryGrid grid = player.GetEquipmentGrid(); List<Item> items = grid.GetAllItems();
        for (int i = 0; i < items.Count; i++) {
            int ox, oy; if (!grid.TryGetOrigin(items[i], out ox, out oy)) continue;
            data.items.Add(new SavedItem {
                id = items[i].data.id, x = ox, y = oy, stack = items[i].stackCount, rotated = items[i].isRotated
            });
        }
        for (int i = 0; i < offers.Count; i++) {
            if (offers[i] == null) continue; data.offers.Add(offers[i].id);
            if (hud.Shop != null && hud.Shop.IsSold(i)) data.soldOffers.Add(data.offers.Count - 1);
        }
        // 对手装备也存下来：不存的话读档会重新随机一个对手，可以反复刷到软柿子
        InventoryGrid foeBag = enemy != null ? enemy.GetEquipmentGrid() : null;
        if (foeBag != null) {
            List<Item> foes = foeBag.GetAllItems();
            for (int i = 0; i < foes.Count; i++) {
                int ex, ey; if (!foeBag.TryGetOrigin(foes[i], out ex, out ey)) continue;
                data.enemyItems.Add(new SavedItem { id = foes[i].data.id, x = ex, y = ey, stack = foes[i].stackCount, rotated = foes[i].isRotated });
            }
        }
        // 待选的三选一祝福也要落盘，否则「打赢→退出」会白白丢一次成长
        data.hasPendingBlessing = pendingBlessing != null && pendingBlessing.Count > 0;
        if (data.hasPendingBlessing) data.pendingBlessing.AddRange(pendingBlessing);
        for (int i = 0; i < blessings.Count; i++) data.blessings.Add(blessings[i]); RunSave.Save(data);
    }
    private void RestoreRun(SavedRun data) {
        if (data == null) { BeginGame(); return; }
        hud.CancelTransition(); BeginGame(false); round = Mathf.Clamp(data.round, 1, MaxRounds); gold = Mathf.Max(0, data.gold);
        battleSpeed = Mathf.Clamp(data.speed, 1, 3); runCombo = Mathf.Max(0, data.runCombo); runBestHit = Mathf.Max(0f, data.runBestHit);
        runKills = Mathf.Max(0, data.runKills); shopFrozen = data.shopFrozen;
        if (data.blessings != null) {
            for (int i = 0; i < data.blessings.Count; i++) {
                // 财运是一次性加钱，读档不再补发，但这条祝福本身要记进本局
                if (data.blessings[i] == Blessings.Money) blessings.Add(data.blessings[i]); else ApplyBlessing(data.blessings[i], false);
            }
        }
        InventoryGrid grid = player.GetEquipmentGrid(); grid.Clear();
        if (data.items != null) {
            for (int i = 0; i < data.items.Count; i++) {
                SavedItem saved = data.items[i]; Item item = ItemFactory.CreateItemById(saved.id); if (item == null) continue;
                item.stackCount = Mathf.Clamp(saved.stack, 1, item.MaxStack);
                if (!grid.Place(item, saved.x, saved.y, saved.rotated)) player.TryAutoEquip(item);
            }
        }
        player.RecalculateStats(); player.ResetCharacter(); SpawnEnemy(round);
        // 用存档里的敌方装备重建，而不是重新随机
        // 空表（老版本存档没有这个字段，JsonUtility 会把字段初始化成空 List）不能拿来清空对手，
        // 否则「继续上一局」进去是一个手无寸铁的敌人，白送一回合。
        if (data.enemyItems != null && data.enemyItems.Count > 0 && enemy != null) {
            InventoryGrid foeBag = enemy.GetEquipmentGrid(); foeBag.Clear();
            for (int i = 0; i < data.enemyItems.Count; i++) {
                SavedItem savedFoe = data.enemyItems[i]; Item foeItem = ItemFactory.CreateItemById(savedFoe.id);
                if (foeItem == null) continue; foeItem.stackCount = Mathf.Clamp(savedFoe.stack, 1, foeItem.MaxStack);
                foeBag.Place(foeItem, savedFoe.x, savedFoe.y, savedFoe.rotated);
            }
            enemy.RecalculateStats(); enemy.ResetCharacter(); if (hud.EnemyGrid != null) hud.EnemyGrid.RefreshTiles();
        }
        if (data.offers != null && data.offers.Count > 0) {
            offers.Clear();
            for (int i = 0; i < data.offers.Count; i++) {
                ItemData offer = ItemFactory.GetData(data.offers[i]); if (offer != null) offers.Add(offer);
            }
            if (offers.Count == 0) RollOffers(); else {
                hud.Shop.SetOffers(offers, RefreshCost); if (data.soldOffers != null && data.soldOffers.Count > 0) hud.Shop.MarkSold(data.soldOffers);
            }
        } else {
            RollOffers();
        }
        hud.SetRound(round, MaxRounds); hud.SetGold(gold); hud.SetPhase(Loc.T(Loc.L.PhasePrep), UIFactory.Gold);
        hud.SetBattleButton(Loc.T(Loc.L.StartBattle), true); hud.Shop.RestoreFrozen(shopFrozen); ApplySpeed(); hud.SetRecords(PauseRecordText());
        hud.SetBattleStatus(Loc.T(Loc.L.ToastResumed, round) + "　" + enemy.CharacterName);
        hud.ShowDefaultTooltip(); hud.ClearLog(); hud.AddLog(Loc.T(Loc.L.LogResumed, round, MaxRounds));
        if (blessings.Count > 0) hud.AddLog(Loc.T(Loc.L.BlessingsGained) + "：" + Blessings.Summarize(blessings));
        RefreshEverything(); hud.Toast(Loc.T(Loc.L.ToastResumed, round)); GameAudio.Play(Sfx.RoundStart);
        // 存档里有待选祝福就把它弹回来
        if (data.hasPendingBlessing && data.pendingBlessing != null && data.pendingBlessing.Count > 0) {
            pendingBlessing = new List<int>(data.pendingBlessing);
            hud.ShowChoices(Loc.T(Loc.L.BlessingTitle), Loc.T(Loc.L.BlessingBody, round - 1), pendingBlessing);
        }
    }
    // ------------------------------------------------------------ 商店
    private bool CanAfford(int price) {
        if (gold >= price) return true; hud.Toast(Loc.T(Loc.L.ToastNotEnoughGold, price - gold)); return false;
    }
    private bool TryPurchase(ItemData data, int price) {
        if (data == null) return false;
        if (inBattle) { hud.Toast(Loc.T(Loc.L.ToastCannotBuyInBattle)); return false; }
        if (!CanAfford(price)) return false; Item item = ItemFactory.CreateItemById(data.id); if (item == null) return false;
        // 背包里有同名且还能叠的物品时优先叠上去，省格子
        InventoryGrid grid = player.GetEquipmentGrid(); List<Item> bag = grid.GetAllItems();
        for (int i = 0; i < bag.Count; i++) {
            int ox, oy; Item candidate = bag[i]; if (!candidate.CanMergeWith(item) || !grid.TryGetOrigin(candidate, out ox, out oy)) continue;
            if (!player.TryMergeAt(item, ox, oy)) continue; gold -= price; hud.SetGold(gold); hud.PlayerGrid.RefreshTiles();
            hud.RefreshCharacter(player); hud.Toast(Loc.T(Loc.L.ToastBoughtMerged, data.LocalizedName, candidate.data.LocalizedName)); SaveRun(); return true;
        }
        if (!player.TryAutoEquip(item)) {
            hud.Toast(Loc.T(Loc.L.ToastNoSpace)); return false;
        }
        gold -= price; hud.SetGold(gold); hud.PlayerGrid.RefreshTiles(); hud.RefreshCharacter(player);
        hud.Toast(Loc.T(Loc.L.ToastBought, data.LocalizedName)); GameAudio.Play(Sfx.Buy, 0.8f); CheckBagAchievement(); SaveRun(); return true;
    }
    // 拖拽购买：直接放进指定格子（或叠到同名物品上）。
    private bool TryPurchaseAt(ItemData data, int price, int x, int y, bool rotated) {
        if (data == null) return false;
        if (inBattle) { hud.Toast(Loc.T(Loc.L.ToastCannotBuyInBattle)); return false; }
        if (!CanAfford(price)) return false; Item item = ItemFactory.CreateItemById(data.id); if (item == null) return false;
        bool merged = player.GetEquipmentGrid().GetItem(x, y) != null;
        if (!player.PlaceItemAt(item, x, y, rotated)) {
            hud.Toast(Loc.T(Loc.L.ToastRotateToFit)); return false;
        }
        gold -= price; hud.SetGold(gold); hud.PlayerGrid.RefreshTiles(); hud.RefreshCharacter(player);
        hud.Toast(Loc.T(merged ? Loc.L.ToastBoughtUpgraded : Loc.L.ToastBought, data.LocalizedName)); CheckBagAchievement(); SaveRun(); return true;
    }
    private bool TryRefreshShop(int cost) {
        if (inBattle) { hud.Toast(Loc.T(Loc.L.ToastCannotRefresh)); return false; }
        if (gold < cost) { hud.Toast(Loc.T(Loc.L.ToastCannotRefresh)); return false; }
        gold -= cost; RollOffers(); hud.SetGold(gold); SaveRun(); return true;
    }
    private void CheckBagAchievement() {
        InventoryGrid bag = player.GetEquipmentGrid(); if (bag.GetUsagePercentage() >= 0.9f) AchievementState.Unlock(Achievements.PerfectBackpack);
        // 传奇成就看玩家自己有没有，不是看对手刷出了什么
        List<Item> items = bag.GetAllItems();
        for (int i = 0; i < items.Count; i++)
            if (items[i].data.rarity == ItemRarity.Legendary) { AchievementState.Unlock(Achievements.LegendaryFound); break; }
    }
    // ------------------------------------------------------------ 暂停 / 倍速 / 静音
    public void TogglePause() {
        if (hud == null || onTitle) return;
        if (hud.OverlayVisible || hud.ChoiceVisible || hud.HelpVisible || hud.CodexVisible || hud.SettingsVisible || hud.AchievementsVisible) return;
        SetPaused(!paused);
    }
    // 暂停的全部副作用收在一处：失焦自动暂停与手动暂停必须表现一致，
    // 否则 alt-tab 出去音乐照放、当回合也没落盘，界面却写着「已暂停」。
    private void SetPaused(bool value) {
        SetPausedState(value); GameMusic.SetPaused(value); if (value) SaveRun(); else GameAudio.Flush();
    }
    private void SetPausedState(bool value) {
        paused = value; if (hud != null) hud.SetPaused(paused); Time.timeScale = paused ? 0f : battleSpeed;
    }
    // 倍速只走 Time.timeScale 一条路径，不和战斗节奏叠乘。
    public void CycleSpeed() {
        if (paused || onTitle) return; battleSpeed = battleSpeed >= 3 ? 1 : battleSpeed + 1; ApplySpeed(); GameAudio.Play(Sfx.Click, 0.7f);
    }
    private void ApplySpeed() {
        Time.timeScale = battleSpeed; if (hud != null) hud.SetSpeedLabel(battleSpeed);
    }
    private void ToggleMute() {
        GameAudio.ToggleMute(); GameMusic.Muted = GameAudio.Muted; hud.SetMuted(GameAudio.Muted);
    }
    private void RefreshEverything() {
        hud.RefreshAll(); if (hud.PlayerGrid != null) hud.PlayerGrid.RefreshTiles(); if (hud.EnemyGrid != null) hud.EnemyGrid.RefreshTiles();
        if (hud.Shop != null) hud.Shop.SetAffordable(gold); hud.SetRound(Mathf.Min(round, MaxRounds), MaxRounds); hud.SetGold(gold);
    }
}
