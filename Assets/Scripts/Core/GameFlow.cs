using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 整局流程：标题 → 准备（商店/背包）→ 自动战斗 → 回合推进 → 结算 → 新局。
/// 同时是唯一的存档写入点与成就触发点。
/// </summary>
public class GameFlow : MonoBehaviour
{
    public const int MaxRounds = 8;
    private const string TutorialKey = "bp_tutorial_ok_v2";

    [SerializeField] private MainUIManager hud;
    [SerializeField] private Character player;
    [SerializeField] private Character enemy;
    [SerializeField] private CombatManager combat;

    private int gold = 15;
    private int round = 1;
    private bool inBattle;
    private bool runOver;
    private bool paused;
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

    public int Gold { get { return gold; } }
    public int Round { get { return round; } }
    public bool InBattle { get { return inBattle; } }
    public bool RunOver { get { return runOver; } }
    public bool Paused { get { return paused; } }
    public int BattleSpeed { get { return battleSpeed; } }
    public CombatManager Combat { get { return combat; } }
    public Character Player { get { return player; } }
    public Character Enemy { get { return enemy; } }
    public IList<int> BlessingList { get { return blessings; } }
    public bool TutorialPending { get { return tutorialPending; } }

    private static readonly string[] EnemyNamesZh =
    {
        "流浪剑客", "盗贼", "佣兵", "石像鬼", "黑暗骑士", "狂战士", "死灵法师", "深渊领主"
    };

    private static readonly string[] EnemyNamesEn =
    {
        "Drifter", "Brigand", "Mercenary", "Gargoyle", "Dark Knight", "Berserker", "Necromancer", "Abyss Lord"
    };

    private static string EnemyName(int r)
    {
        int i = Mathf.Clamp(r - 1, 0, MaxRounds - 1);
        return (Loc.Current == Lang.En ? EnemyNamesEn : EnemyNamesZh)[i];
    }

    // ------------------------------------------------------------ 生命周期

    private void Awake()
    {
        GameSettings.LoadOrDefault();
        Loc.Init(GameSettings.Current.language == GameLanguage.En ? Lang.En : Lang.Zh);

        GameAudio.Init(gameObject);
        GameMusic.Init(gameObject);
        SteamBridge.Initialize();

        GameSettings.MasterVolumeChanged += v => GameAudio.Volume = v;
        GameSettings.MusicVolumeChanged += v => GameMusic.Volume = v;
        GameSettings.SfxVolumeChanged += v => GameAudio.SfxVolume = v;
        GameSettings.LanguageChanged += _ => OnLanguageChanged();
        GameSettings.Current.ApplyAudio();
    }

    private void Start()
    {
        if (hud == null) hud = FindObjectOfType<MainUIManager>();
        if (combat == null) combat = GetComponent<CombatManager>();
        if (combat == null) combat = gameObject.AddComponent<CombatManager>();

        if (player == null)
        {
            player = new GameObject("PlayerCharacter").AddComponent<Character>();
            player.Configure(Loc.T(Loc.L.You), PlayerBaseStats(), true, 7);
        }
        if (enemy == null)
        {
            enemy = new GameObject("EnemyCharacter").AddComponent<Character>();
            enemy.Configure(Loc.T(Loc.L.Enemy), EnemyBaseStats(1), false, 7);
        }

        hud.StartBattleClicked += HandleStartBattle;
        hud.RestartClicked += Restart;
        hud.PauseClicked += TogglePause;
        hud.SpeedClicked += CycleSpeed;
        hud.MuteClicked += ToggleMute;
        hud.TidyClicked += OnTidyClicked;
        hud.SkipClicked += OnSkipClicked;
        hud.HelpClicked += ShowHelpPanel;
        hud.NewRunClicked += OnNewRunFromTitle;
        hud.ContinueClicked += OnContinueFromTitle;
        hud.QuitToMenuClicked += OnQuitToMenu;
        hud.SettingsChanged += OnSettingsChanged;

        combat.OnCombatLogAdded += OnLogAdded;
        combat.OnCombatEnded += OnCombatEnded;
        combat.OnHit += OnHit;

        hud.PlayerGrid.SellRequested += OnSellRequested;
        hud.PlayerGrid.Changed += OnPlayerGridChanged;
        hud.PlayerGrid.Message += OnGridMessage;
        if (hud.Help != null) hud.Help.Closed += OnHelpClosed;
        if (hud.Choices != null) hud.Choices.Chosen += OnBlessingChosen;

        hud.SetReferences(player, enemy, combat, hud.PlayerGrid, hud.EnemyGrid);

        hud.Shop.TryPurchase = TryPurchase;
        hud.Shop.TryRefresh = TryRefreshShop;
        hud.Shop.TryPurchaseAt = TryPurchaseAt;
        hud.Shop.PlayerGrid = hud.PlayerGrid;
        hud.Shop.DragLayer = hud.DragLayer;
        hud.Shop.Refused = message => { if (hud != null) hud.Toast(message); };
        hud.Shop.FreezeChanged += OnFreezeChanged;

        hud.SetMuted(GameAudio.Muted);
        hud.SetVolume(GameAudio.Volume);
        RunRecords.Load();

        // 直接停在标题界面：有存档就把「继续」点亮
        BeginGame(false);
        ShowTitle();
    }

    private void OnDestroy()
    {
        if (combat != null)
        {
            combat.OnCombatLogAdded -= OnLogAdded;
            combat.OnCombatEnded -= OnCombatEnded;
            combat.OnHit -= OnHit;
        }
        if (hud == null) return;
        hud.StartBattleClicked -= HandleStartBattle;
        hud.RestartClicked -= Restart;
        hud.PauseClicked -= TogglePause;
        hud.SpeedClicked -= CycleSpeed;
        hud.MuteClicked -= ToggleMute;
        hud.TidyClicked -= OnTidyClicked;
        hud.SkipClicked -= OnSkipClicked;
        hud.HelpClicked -= ShowHelpPanel;
        hud.NewRunClicked -= OnNewRunFromTitle;
        hud.ContinueClicked -= OnContinueFromTitle;
        hud.QuitToMenuClicked -= OnQuitToMenu;
        hud.SettingsChanged -= OnSettingsChanged;
        if (hud.PlayerGrid != null)
        {
            hud.PlayerGrid.SellRequested -= OnSellRequested;
            hud.PlayerGrid.Changed -= OnPlayerGridChanged;
            hud.PlayerGrid.Message -= OnGridMessage;
        }
        if (hud.Help != null) hud.Help.Closed -= OnHelpClosed;
        if (hud.Choices != null) hud.Choices.Chosen -= OnBlessingChosen;
        if (hud.Shop != null) hud.Shop.FreezeChanged -= OnFreezeChanged;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus || onTitle) return;
        // 失焦时抬起事件永远不会送达，拖拽状态必须主动收掉，否则背包会锁死
        CancelHeldDrag();
        MaybeAutoPause();
    }

    private void OnApplicationPause(bool pausedNow)
    {
        if (!pausedNow) return;
        CancelHeldDrag();
        MaybeAutoPause();
        SaveRun();
        GameAudio.Flush();
    }

    private void OnApplicationQuit()
    {
        if (!Application.isEditor) SaveRun();
        GameAudio.Flush();
        GameSettings.Current.Save();
        SteamBridge.Store();
        SteamBridge.Shutdown();
        Time.timeScale = 1f;
    }

    private void Update()
    {
        SteamBridge.RunCallbacks();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (hud.SettingsVisible) { hud.HideSettings(); return; }
            if (hud.CodexVisible) { hud.HideCodex(); return; }
            if (hud.HelpVisible) { hud.HideHelp(); return; }
            if (hud.OverlayVisible || hud.ChoiceVisible) return;
            if (onTitle) return;
            CancelHeldDrag();
            TogglePause();
            return;
        }

        if (onTitle || paused || hud == null) return;
        if (hud.OverlayVisible || hud.ChoiceVisible || hud.HelpVisible || hud.CodexVisible || hud.SettingsVisible) return;
        if (hud.Transitioning) return;

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (runOver) Restart();
            else if (!inBattle) StartBattle();
        }

        for (int i = 0; i < 4; i++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) ||
                Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i)))
            {
                if (hud.Shop != null) hud.Shop.Purchase(i);
                break;
            }
        }

        if (Input.GetKeyDown(KeyCode.T)) OnTidyClicked();

        if (!UIFocus.HasSelection && UIFocus.NavigationPressed()) hud.FocusPrimary();
    }

    private void MaybeAutoPause()
    {
        if (hud == null || paused || runOver) return;
        if (hud.OverlayVisible || hud.ChoiceVisible || hud.HelpVisible || hud.CodexVisible) return;
        if (Time.realtimeSinceStartup - runStartedAt < 2f) return;
        SetPausedState(true);
    }

    private void CancelHeldDrag()
    {
        if (hud != null && hud.PlayerGrid != null) hud.PlayerGrid.CancelDrag();
    }

    // ------------------------------------------------------------ 标题 / 新局

    private void ShowTitle()
    {
        onTitle = true;
        paused = false;
        Time.timeScale = 1f;
        hud.SetPaused(false);
        hud.HideOverlay();
        hud.HideChoices();
        hud.SetSkipVisible(false);
        hud.ShowTitle(RunSave.HasSave, RunSave.PeekRound());
        GameMusic.SetMood(false);
    }

    /// <summary>公开入口：从标题界面开始一局（自动化测试也走这条）。</summary>
    public void StartNewRun() { OnNewRunFromTitle(); }

    public bool OnTitle { get { return onTitle; } }

    private void OnNewRunFromTitle()
    {
        RunSave.Clear();
        hud.HideTitle();
        onTitle = false;
        Restart();
    }

    private void OnContinueFromTitle()
    {
        SavedRun pending = RunSave.Load();
        hud.HideTitle();
        onTitle = false;
        if (pending == null)
        {
            hud.Toast(Loc.T(Loc.L.SaveCorrupt));
            Restart();
            return;
        }
        RestoreRun(pending);
    }

    private void OnQuitToMenu()
    {
        SaveRun();
        ShowTitle();
    }

    private void OnSettingsChanged()
    {
        GameSettings.Current.Apply();
        hud.ApplySettings();
        GameSettings.Current.Save();
    }

    private void OnLanguageChanged()
    {
        Loc.SetLanguage(GameSettings.Current.language == GameLanguage.En ? Lang.En : Lang.Zh);
        hud.RebuildTexts();
    }

    // ------------------------------------------------------------ 数值

    private CharacterStats PlayerBaseStats()
    {
        return new CharacterStats
        {
            maxHealth = 100f,
            attack = 10f,
            defense = 5f,
            attackSpeed = 1f,
            critChance = 0.10f,
            critDamage = 1.5f,
            dodgeChance = 0.05f
        };
    }

    private CharacterStats EnemyBaseStats(int r)
    {
        return new CharacterStats
        {
            maxHealth = 60f + r * 16f,
            attack = 6f + r * 1.7f,
            defense = 2f + r * 1.1f,
            attackSpeed = 1f + (r >= 5 ? 0.05f : 0f),
            critChance = 0.08f,
            critDamage = 1.5f,
            dodgeChance = 0.03f + r * 0.005f
        };
    }

    private int RefreshCost { get { return Mathf.Min(6, 2 + (round - 1) / 2); } }

    private void BeginGame(bool countRun = true)
    {
        hud.CancelTransition();
        gold = 15;
        round = 1;
        inBattle = false;
        runOver = false;
        battleSpeed = 1;
        runStartedAt = Time.realtimeSinceStartup;
        blessings.Clear();
        pendingBlessing = null;
        runCombo = 0;
        runBestHit = 0f;
        runKills = 0;
        SetPausedState(false);

        if (countRun) RunRecords.BeginRun();
        combat.StopCombat();
        combat.ActionDelay = 0.55f;
        Time.timeScale = 1f;

        player.Configure(Loc.T(Loc.L.You), PlayerBaseStats(), true, 7);
        hud.ConfigurePlayerGrid(player.GetEquipmentGrid());
        player.ResetCharacter();

        SpawnEnemy(round);
        RollOffers();

        hud.SetTidyEnabled(true);
        hud.Shop.SetLocked(false);
        hud.PlayerGrid.SetInteractive(true);
        hud.SetRound(round, MaxRounds);
        hud.SetGold(gold);
        hud.SetPhase(Loc.T(Loc.L.PhasePrep), UIFactory.Gold);
        hud.SetBattleStatus(Loc.T(Loc.L.PrepStatus));
        hud.SetBattleButton(Loc.T(Loc.L.StartBattle), true);
        ApplySpeed();
        hud.SetRecords(PauseRecordText());
        hud.HideOverlay();
        hud.HideChoices();
        hud.SetSkipVisible(false);
        hud.ShowPrepImmediate();
        hud.ShowDefaultTooltip();
        hud.ClearLog();
        hud.AddLog(Loc.T(Loc.L.LogWelcome1));
        hud.AddLog(Loc.T(Loc.L.LogWelcome2));
        hud.AddLog(Loc.T(Loc.L.LogWelcome3));
        hud.AddLog(Loc.T(Loc.L.LogWelcome4));
        RefreshEverything();
    }

    public void Restart()
    {
        combat.StopCombat();
        RunSave.Clear();
        onTitle = false;
        hud.HideTitle();
        BeginGame();
        GameAudio.Play(Sfx.RoundStart);
        MaybeShowTutorial();
    }

    private void SpawnEnemy(int r)
    {
        enemy.Configure(EnemyName(r), EnemyBaseStats(r), false, 7);
        InventoryGrid grid = enemy.GetEquipmentGrid();
        grid.Clear();

        // 前几回合加单价上限，别让开局就出现战斧级别的装备把玩家一波带走
        int priceCap = r <= 3 ? 3 + r * 2 : int.MaxValue;
        int itemCount = Mathf.Clamp(1 + r, 1, 7);
        for (int i = 0; i < itemCount; i++)
        {
            ItemData d = null;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                ItemData candidate = ItemFactory.RollRandom(null, Mathf.Max(1, r - 1));
                if (candidate == null || candidate.price > priceCap) continue;
                d = candidate;
                break;
            }
            if (d == null) d = ItemFactory.RollRandom(null, Mathf.Max(1, r - 1));
            if (d == null) continue;
            Item item = ItemFactory.CreateItemById(d.id);
            if (item == null) continue;
            int x, y;
            bool rotated;
            if (grid.TryFindPlacement(item, out x, out y, out rotated)) grid.Place(item, x, y, rotated);
            if (d.rarity == ItemRarity.Legendary) SteamBridge.Unlock(Achievements.LegendaryFound);
        }
        enemy.RecalculateStats();
        enemy.ResetCharacter();

        if (hud.EnemyGrid != null)
        {
            hud.ConfigureEnemyGrid(enemy.GetEquipmentGrid());
            hud.EnemyGrid.RefreshTiles();
        }
    }

    private void RollOffers()
    {
        shopFrozen = false;
        if (hud.Shop != null) hud.Shop.SetFrozen(false);
        offers.Clear();
        for (int i = 0; i < 4; i++) offers.Add(ItemFactory.RollRandom(null, round));
        if (hud.Shop != null) hud.Shop.SetOffers(offers, RefreshCost);
    }

    /// <summary>换货：冻结过就原样保留一轮，然后自动解冻。</summary>
    private void AdvanceOffers()
    {
        if (shopFrozen && offers.Count > 0)
        {
            shopFrozen = false;
            hud.Shop.SetOffers(offers, RefreshCost);
            hud.Shop.SetFrozen(false);
            hud.Toast(Loc.T(Loc.L.ToastFrozen));
            return;
        }
        RollOffers();
    }

    private void OnFreezeChanged()
    {
        shopFrozen = hud.Shop != null && hud.Shop.Frozen;
        if (hud != null) hud.Toast(Loc.T(shopFrozen ? Loc.L.ToastFrozen : Loc.L.ToastUnfrozen));
        SaveRun();
    }

    // ------------------------------------------------------------ 战斗

    public void StartBattle()
    {
        if (runOver) { Restart(); return; }
        HandleStartBattle();
    }

    private void HandleStartBattle()
    {
        if (inBattle || runOver || hud.Transitioning) return;

        inBattle = true;
        GameAudio.Play(Sfx.RoundStart);
        hud.SetBattleButton(Loc.T(Loc.L.InBattle), false);
        hud.SetPhase(Loc.T(Loc.L.PhaseBattle), UIFactory.Red);
        hud.SetBattleStatus(enemy.CharacterName);
        hud.SetTidyEnabled(false);
        hud.Shop.SetLocked(true);
        hud.PlayerGrid.SetInteractive(false);
        hud.ClearLog();
        hud.AddLog(Loc.T(Loc.L.LogBattleStart, player.CharacterName, enemy.CharacterName));
        GameMusic.SetMood(true);

        string foe = enemy.CharacterName + "  " + Loc.T(Loc.L.Power, Mathf.RoundToInt(enemy.GetPower()));
        // 转到全黑那一帧才真正开打：玩家看到的第一帧就是双方武器就位、冷却从 0 开始跑
        hud.ToBattle(round, foe, () =>
        {
            combat.InitializeCombat(player, enemy);
            if (hud.Battle != null) hud.Battle.PrepareForBattle(round, enemy.CharacterName);
            hud.SetSkipVisible(true);
        });

        RefreshEverything();
    }

    private void OnCombatEnded(CombatResult result)
    {
        inBattle = false;
        hud.SetSkipVisible(false);
        if (result == null) return;

        hud.SetTidyEnabled(true);
        hud.Shop.SetLocked(false);
        hud.PlayerGrid.SetInteractive(true);

        if (result.maxCombo > runCombo) runCombo = result.maxCombo;
        if (result.bestHit > runBestHit) runBestHit = result.bestHit;
        if (runCombo >= 20) SteamBridge.Unlock(Achievements.Combo20);

        string banner, sub;
        System.Action afterTransition = null;

        if (result.isVictory)
        {
            GameAudio.Play(Sfx.Victory);
            runKills++;
            int reward = 4 + round * 2;
            gold += reward;
            hud.AddLog(Loc.T(Loc.L.LogRoundReward, reward));
            round++;
            banner = Loc.T(Loc.L.Victory);
            sub = "+" + reward;
            SteamBridge.Unlock(Achievements.FirstWin);

            if (round > MaxRounds)
            {
                runOver = true;
                RunSave.Clear();
                bool best = RunRecords.Submit(MaxRounds, true, runCombo, runBestHit, runKills);
                hud.SetGold(gold);
                hud.SetPhase(Loc.T(Loc.L.PhaseCleared), UIFactory.Gold);
                hud.SetBattleButton(Loc.T(Loc.L.PhaseCleared), false);
                banner = Loc.T(Loc.L.Cleared);
                sub = Loc.T(Loc.L.Victory);
                int finalGold = gold;
                CombatResult r = result;
                afterTransition = () =>
                {
                    hud.SetOverlayStats(Mathf.RoundToInt(r.totalDamageDealt).ToString(),
                        Mathf.RoundToInt(r.totalDamageTaken).ToString(), r.totalRounds.ToString());
                    hud.ShowOverlay(Loc.T(Loc.L.Cleared),
                        Loc.T(Loc.L.GoldLabel) + " " + finalGold + RecapLine(),
                        RunFooter(true, best), Loc.T(Loc.L.PlayAgain), Restart, UIFactory.Gold);
                };
                SteamBridge.Unlock(Achievements.ClearRun);
                SteamBridge.Store();
                RefreshEverything();
                hud.ToPrep(banner, sub, afterTransition);
                return;
            }

            SpawnEnemy(round);
            AdvanceOffers();
            hud.SetRound(round, MaxRounds);
            hud.SetGold(gold);
            hud.SetPhase(Loc.T(Loc.L.PhasePrep), UIFactory.Gold);
            hud.SetBattleStatus(enemy.CharacterName + "　" + EnemySummary());
            hud.SetBattleButton(Loc.T(Loc.L.StartBattle), true);
            hud.SetRecords(PauseRecordText());
            SaveRun();
            afterTransition = MaybeOfferBlessing;
            GameMusic.SetMood(false);
        }
        else
        {
            GameAudio.Play(Sfx.Defeat);
            runOver = true;
            RunSave.Clear();
            bool best = RunRecords.Submit(round, false, runCombo, runBestHit, runKills);
            hud.SetPhase(Loc.T(Loc.L.PhaseDefeat), UIFactory.Red);
            hud.SetBattleButton(Loc.T(Loc.L.PlayAgain), true);
            banner = result.isDraw ? Loc.T(Loc.L.Draw) : Loc.T(Loc.L.Defeat);
            sub = Loc.T(Loc.L.ReachedRound, round);
            CombatResult r = result;
            afterTransition = () =>
            {
                hud.SetOverlayStats(Mathf.RoundToInt(r.totalDamageDealt).ToString(),
                    Mathf.RoundToInt(r.totalDamageTaken).ToString(), r.totalRounds.ToString());
                hud.ShowOverlay(result.isDraw ? Loc.T(Loc.L.Draw) : Loc.T(Loc.L.Defeat),
                    Loc.T(Loc.L.ReachedRound, round) + RecapLine(),
                    RunFooter(false, best), Loc.T(Loc.L.PlayAgain), Restart, UIFactory.Red);
            };
            GameMusic.SetMood(false);
        }

        RefreshEverything();
        hud.ToPrep(banner, sub, afterTransition);
    }

    private string EnemySummary()
    {
        if (enemy == null || enemy.Stats == null) return "";
        InventoryGrid grid = enemy.GetEquipmentGrid();
        List<Item> items = grid != null ? grid.GetAllItems() : new List<Item>();
        return Loc.T(Loc.L.Health) + " " + Mathf.RoundToInt(enemy.Stats.GetFinalMaxHealth()) +
               "　" + Loc.T(Loc.L.StatAttack) + " " + Mathf.RoundToInt(enemy.Stats.GetFinalAttack()) +
               "　" + Loc.T(Loc.L.EnemyEquipment, items.Count);
    }

    private string RecapLine()
    {
        string line = "\n<color=" + UIFactory.HexGold + ">" + Loc.T(Loc.L.BestCombo) + " " + runCombo +
                      "</color>　" + Loc.T(Loc.L.BestHit) + " " + Mathf.RoundToInt(runBestHit) +
                      "　" + Loc.T(Loc.L.Kills) + " " + runKills;
        if (blessings.Count > 0) line += "\n" + Loc.T(Loc.L.BlessingsGained) + "：" + Blessings.Summarize(blessings);
        return line;
    }

    private string RunFooter(bool cleared, bool newRecord)
    {
        string record = newRecord ? "<color=#F0B429>" + Loc.T(Loc.L.NewRecord) + "</color>" : "";
        string clearTag = cleared ? "<color=#F0B429>" + Loc.T(Loc.L.Cleared) + "</color>　" : "";
        return clearTag + Loc.T(Loc.L.RoundOf, Mathf.Min(round, MaxRounds), MaxRounds) + "　" +
               Loc.T(Loc.L.BestCombo) + " " + Mathf.Max(RunRecords.BestRound, round) + "　" +
               Loc.T(Loc.L.PhaseCleared) + " " + RunRecords.Clears + "　" + record;
    }

    private void OnLogAdded(CombatLog log) { if (log != null) hud.AddLog(log.text); }

    private void OnHit(Character target, float damage, bool crit)
    {
        bool onPlayer = target == player;
        hud.FloatDamage(onPlayer, damage, crit);
        hud.FlashSide(onPlayer, crit);
        hud.RefreshCharacter(target);
    }

    private void OnPlayerGridChanged()
    {
        if (player == null) return;
        player.RecalculateStats();
        hud.RefreshCharacter(player);
        SaveRun();
    }

    private void OnSellRequested(Item item)
    {
        if (item == null) return;
        if (inBattle || runOver) { hud.Toast(Loc.T(Loc.L.ToastCannotSell)); return; }

        int price = Mathf.Max(1, item.data.sellPrice) * Mathf.Max(1, item.stackCount);
        gold += price;
        player.RecalculateStats();
        hud.SetGold(gold);
        hud.Toast(Loc.T(Loc.L.ToastSold, item.data.itemName, price));
        hud.RefreshCharacter(player);
        GameAudio.Play(Sfx.Sell, 0.8f);
        SaveRun();
    }

    private void OnTidyClicked()
    {
        if (hud == null) return;
        if (inBattle || runOver) { hud.Toast(Loc.T(Loc.L.ToastCannotTidy)); return; }

        InventoryGrid bag = player != null ? player.GetEquipmentGrid() : null;
        if (bag == null || bag.GetAllItems().Count == 0)
        {
            hud.Toast(Loc.T(Loc.L.ToastTidyEmpty));
            return;
        }

        if (player.AutoArrange())
        {
            hud.PlayerGrid.RefreshTiles();
            hud.RefreshCharacter(player);
            hud.Toast(Loc.T(Loc.L.ToastTidyFull));
            GameAudio.Play(Sfx.Place, 0.8f);
            SaveRun();
        }
        else
        {
            hud.Toast(Loc.T(Loc.L.BackpackFull));
        }
    }

    // ------------------------------------------------------------ 引导 / 祝福

    private void MaybeShowTutorial()
    {
        if (PlayerPrefs.GetInt(TutorialKey, 0) == 1) return;
        tutorialPending = true;
        hud.ShowHelp(Loc.T(Loc.L.TutorialTitle), Loc.T(Loc.L.HelpBody), Loc.T(Loc.L.TutorialStart),
            Loc.T(Loc.L.TutorialFooter));
    }

    private void OnHelpClosed()
    {
        if (!tutorialPending) return;
        tutorialPending = false;
        PlayerPrefs.SetInt(TutorialKey, 1);
        PlayerPrefs.Save();
    }

    private void ShowHelpPanel()
    {
        hud.ShowHelp(Loc.T(Loc.L.HelpTitle), Loc.T(Loc.L.HelpBody), Loc.T(Loc.L.Confirm), Loc.T(Loc.L.HelpFooter));
    }

    private void OnSkipClicked()
    {
        if (combat == null || !combat.IsInCombat) return;
        combat.SkipToEnd();
        hud.SetBattleStatus(Loc.T(Loc.L.BattleSkipDone));
    }

    private void OnGridMessage(string message)
    {
        if (!string.IsNullOrEmpty(message) && hud != null) hud.Toast(message);
    }

    private void MaybeOfferBlessing()
    {
        if (hud == null || hud.Choices == null || runOver || round > MaxRounds) return;
        if (Random.value > Blessings.Chance) return;
        pendingBlessing = Blessings.PickThree(null);
        hud.ShowChoices(Loc.T(Loc.L.BlessingTitle), Loc.T(Loc.L.BlessingBody, round - 1), pendingBlessing);
    }

    private void OnBlessingChosen(int index)
    {
        if (pendingBlessing == null || index < 0 || index >= pendingBlessing.Count) return;
        ApplyBlessing(pendingBlessing[index], true);
        pendingBlessing = null;
        SaveRun();
    }

    public void GrantBlessing(int id) { ApplyBlessing(id, true); }

    private void ApplyBlessing(int id, bool announce)
    {
        if (id == Blessings.Money) gold += 12;
        else Blessings.Apply(id, player);
        blessings.Add(id);

        if (!announce || hud == null) return;
        hud.Toast(Loc.T(Loc.L.LogBlessing, Blessings.NameOf(id), Blessings.DescOf(id)));
        hud.AddLog(Loc.T(Loc.L.LogBlessing, "<b>" + Blessings.NameOf(id) + "</b>", Blessings.DescOf(id)));
        hud.SetGold(gold);
        hud.RefreshCharacter(player);
    }

    private string PauseRecordText()
    {
        string line = Loc.T(Loc.L.BestCombo) + " " + Mathf.Max(RunRecords.BestRound, 1) + "　" +
                      Loc.T(Loc.L.PhaseCleared) + " " + RunRecords.Clears + "　" +
                      Loc.T(Loc.L.MenuLastRun, RunRecords.Runs);
        if (blessings.Count > 0) line += "\n" + Loc.T(Loc.L.BlessingsGained) + "：" + Blessings.Summarize(blessings);
        return line;
    }

    // ------------------------------------------------------------ 存档

    private void SaveRun()
    {
        if (runOver || onTitle || player == null || player.GetEquipmentGrid() == null)
        {
            RunSave.Clear();
            return;
        }

        SavedRun data = new SavedRun
        {
            round = Mathf.Clamp(round, 1, MaxRounds),
            gold = gold,
            speed = battleSpeed,
            runCombo = runCombo,
            runBestHit = runBestHit,
            runKills = runKills,
            shopFrozen = shopFrozen,
            language = (int)GameSettings.Current.language
        };

        InventoryGrid grid = player.GetEquipmentGrid();
        List<Item> items = grid.GetAllItems();
        for (int i = 0; i < items.Count; i++)
        {
            int ox, oy;
            if (!grid.TryGetOrigin(items[i], out ox, out oy)) continue;
            data.items.Add(new SavedItem
            {
                id = items[i].data.id,
                x = ox,
                y = oy,
                stack = items[i].stackCount,
                rotated = items[i].isRotated
            });
        }

        for (int i = 0; i < offers.Count; i++)
        {
            if (offers[i] == null) continue;
            data.offers.Add(offers[i].id);
            if (hud.Shop != null && hud.Shop.IsSold(i)) data.soldOffers.Add(data.offers.Count - 1);
        }
        data.hasOffers = data.offers.Count > 0;
        for (int i = 0; i < blessings.Count; i++) data.blessings.Add(blessings[i]);
        RunSave.Save(data);
    }

    private void RestoreRun(SavedRun data)
    {
        if (data == null) { BeginGame(); return; }

        hud.CancelTransition();
        BeginGame(false);
        round = Mathf.Clamp(data.round, 1, MaxRounds);
        gold = Mathf.Max(0, data.gold);
        battleSpeed = Mathf.Clamp(data.speed, 1, 3);
        runCombo = Mathf.Max(0, data.runCombo);
        runBestHit = Mathf.Max(0f, data.runBestHit);
        runKills = Mathf.Max(0, data.runKills);
        shopFrozen = data.shopFrozen;

        if (data.blessings != null)
        {
            for (int i = 0; i < data.blessings.Count; i++)
            {
                // 财运是一次性加钱，读档不再补发，但这条祝福本身要记进本局
                if (data.blessings[i] == Blessings.Money) blessings.Add(data.blessings[i]);
                else ApplyBlessing(data.blessings[i], false);
            }
        }

        InventoryGrid grid = player.GetEquipmentGrid();
        grid.Clear();
        if (data.items != null)
        {
            for (int i = 0; i < data.items.Count; i++)
            {
                SavedItem saved = data.items[i];
                Item item = ItemFactory.CreateItemById(saved.id);
                if (item == null) continue;
                item.stackCount = Mathf.Clamp(saved.stack, 1, item.MaxStack);
                if (!grid.Place(item, saved.x, saved.y, saved.rotated)) player.TryAutoEquip(item);
            }
        }
        player.RecalculateStats();
        player.ResetCharacter();
        SpawnEnemy(round);

        if (data.hasOffers && data.offers != null && data.offers.Count > 0)
        {
            offers.Clear();
            for (int i = 0; i < data.offers.Count; i++)
            {
                ItemData offer = ItemFactory.GetData(data.offers[i]);
                if (offer != null) offers.Add(offer);
            }
            if (offers.Count == 0) RollOffers();
            else
            {
                hud.Shop.SetOffers(offers, RefreshCost);
                if (data.soldOffers != null && data.soldOffers.Count > 0) hud.Shop.MarkSold(data.soldOffers);
            }
        }
        else
        {
            RollOffers();
        }

        hud.SetRound(round, MaxRounds);
        hud.SetGold(gold);
        hud.SetPhase(Loc.T(Loc.L.PhasePrep), UIFactory.Gold);
        hud.SetBattleButton(Loc.T(Loc.L.StartBattle), true);
        hud.Shop.RestoreFrozen(shopFrozen);
        ApplySpeed();
        hud.SetRecords(PauseRecordText());
        hud.SetBattleStatus(Loc.T(Loc.L.ToastResumed, round) + "　" + enemy.CharacterName);
        hud.ShowDefaultTooltip();
        hud.ClearLog();
        hud.AddLog(Loc.T(Loc.L.LogResumed, round, MaxRounds));
        if (blessings.Count > 0) hud.AddLog(Loc.T(Loc.L.BlessingsGained) + "：" + Blessings.Summarize(blessings));
        RefreshEverything();
        hud.Toast(Loc.T(Loc.L.ToastResumed, round));
        GameAudio.Play(Sfx.RoundStart);
    }

    // ------------------------------------------------------------ 商店

    private bool CanAfford(int price)
    {
        if (gold >= price) return true;
        hud.Toast(Loc.T(Loc.L.ToastNotEnoughGold, price - gold));
        return false;
    }

    private bool TryPurchase(ItemData data, int price)
    {
        if (data == null) return false;
        if (inBattle) { hud.Toast(Loc.T(Loc.L.ToastCannotBuyInBattle)); return false; }
        if (!CanAfford(price)) return false;

        Item item = ItemFactory.CreateItemById(data.id);
        if (item == null) return false;

        // 背包里有同名且还能叠的物品时优先叠上去，省格子
        InventoryGrid grid = player.GetEquipmentGrid();
        List<Item> bag = grid.GetAllItems();
        for (int i = 0; i < bag.Count; i++)
        {
            int ox, oy;
            Item candidate = bag[i];
            if (!candidate.CanMergeWith(item) || !grid.TryGetOrigin(candidate, out ox, out oy)) continue;
            if (!player.TryMergeAt(item, ox, oy)) continue;

            gold -= price;
            hud.SetGold(gold);
            hud.PlayerGrid.RefreshTiles();
            hud.RefreshCharacter(player);
            hud.Toast(Loc.T(Loc.L.ToastBoughtMerged, data.itemName, candidate.data.itemName));
            SaveRun();
            return true;
        }

        if (!player.TryAutoEquip(item))
        {
            hud.Toast(Loc.T(Loc.L.ToastNoSpace));
            return false;
        }

        gold -= price;
        hud.SetGold(gold);
        hud.PlayerGrid.RefreshTiles();
        hud.RefreshCharacter(player);
        hud.Toast(Loc.T(Loc.L.ToastBought, data.itemName));
        GameAudio.Play(Sfx.Buy, 0.8f);
        CheckBagAchievement();
        SaveRun();
        return true;
    }

    /// <summary>拖拽购买：直接放进指定格子（或叠到同名物品上）。</summary>
    private bool TryPurchaseAt(ItemData data, int price, int x, int y, bool rotated)
    {
        if (data == null) return false;
        if (inBattle) { hud.Toast(Loc.T(Loc.L.ToastCannotBuyInBattle)); return false; }
        if (!CanAfford(price)) return false;

        Item item = ItemFactory.CreateItemById(data.id);
        if (item == null) return false;

        bool merged = player.GetEquipmentGrid().GetItem(x, y) != null;
        if (!player.PlaceItemAt(item, x, y, rotated))
        {
            hud.Toast(Loc.T(Loc.L.ToastRotateToFit));
            return false;
        }

        gold -= price;
        hud.SetGold(gold);
        hud.PlayerGrid.RefreshTiles();
        hud.RefreshCharacter(player);
        hud.Toast(Loc.T(merged ? Loc.L.ToastBoughtUpgraded : Loc.L.ToastBought, data.itemName));
        CheckBagAchievement();
        SaveRun();
        return true;
    }

    private bool TryRefreshShop(int cost)
    {
        if (inBattle) { hud.Toast(Loc.T(Loc.L.ToastCannotRefresh)); return false; }
        if (gold < cost) { hud.Toast(Loc.T(Loc.L.ToastCannotRefresh)); return false; }
        gold -= cost;
        RollOffers();
        hud.SetGold(gold);
        SaveRun();
        return true;
    }

    private void CheckBagAchievement()
    {
        if (player.GetEquipmentGrid().GetUsagePercentage() >= 0.9f)
            SteamBridge.Unlock(Achievements.PerfectBackpack);
    }

    // ------------------------------------------------------------ 暂停 / 倍速 / 静音

    public void TogglePause()
    {
        if (hud == null || onTitle) return;
        if (hud.OverlayVisible || hud.ChoiceVisible || hud.HelpVisible || hud.CodexVisible || hud.SettingsVisible) return;
        SetPausedState(!paused);
        GameMusic.SetPaused(paused);
        if (paused) SaveRun();
        else GameAudio.Flush();
    }

    private void SetPausedState(bool value)
    {
        paused = value;
        if (hud != null) hud.SetPaused(paused);
        Time.timeScale = paused ? 0f : battleSpeed;
    }

    /// <summary>倍速只走 Time.timeScale 一条路径，不和战斗节奏叠乘。</summary>
    public void CycleSpeed()
    {
        if (paused || onTitle) return;
        battleSpeed = battleSpeed >= 3 ? 1 : battleSpeed + 1;
        ApplySpeed();
        GameAudio.Play(Sfx.Click, 0.7f);
    }

    private void ApplySpeed()
    {
        Time.timeScale = battleSpeed;
        if (hud != null) hud.SetSpeedLabel(battleSpeed);
    }

    private void ToggleMute()
    {
        GameAudio.ToggleMute();
        GameMusic.Muted = GameAudio.Muted;
        hud.SetMuted(GameAudio.Muted);
    }

    private void RefreshEverything()
    {
        hud.RefreshAll();
        if (hud.PlayerGrid != null) hud.PlayerGrid.RefreshTiles();
        if (hud.EnemyGrid != null) hud.EnemyGrid.RefreshTiles();
        if (hud.Shop != null) hud.Shop.SetAffordable(gold);
        hud.SetRound(Mathf.Min(round, MaxRounds), MaxRounds);
        hud.SetGold(gold);
        hud.RefreshPower();
    }
}
