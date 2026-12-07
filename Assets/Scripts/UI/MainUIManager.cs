using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 界面总装：搭出全部层级、顶栏、转场、弹层、Toast 与设置界面，并把子界面的输入转发给外部。 自身不含游戏规则；所有决策都在 GameFlow。
public class MainUIManager : MonoBehaviour {
    public event Action StartBattleClicked;
    public event Action RestartClicked;
    public event Action PauseClicked;
    public event Action SpeedClicked;
    public event Action MuteClicked;
    public event Action TidyClicked;
    public event Action SkipClicked;
    public event Action HelpClicked;
    public event Action NewRunClicked;
    public event Action ContinueClicked;
    public event Action QuitToMenuClicked;
    public event Action SettingsChanged;
    // 玩家确认退出游戏（区别于「退出到主菜单」）。
    public event Action QuitGameRequested;
    // 把弹层提到最上层（Toast 与转场仍压在最上面）。
    // 从标题界面打开图鉴/设置/成就时，弹层比标题先建，不提上来就被标题的背板盖住、按钮点不到。
    private void BringToFront(RectTransform layer) {
        if (layer == null) return; layer.SetAsLastSibling();
        if (toastRoot != null) toastRoot.SetAsLastSibling(); if (transitionLayer != null) transitionLayer.SetAsLastSibling();
    }
    private const float TopBarH = 56f, Margin = 24f;
    // 从暂停菜单打开的弹层：关掉之后要把暂停面板放回来。
    private bool modalFromPause;
    private Canvas canvas;
    private RectTransform root, dragLayer, toastRoot, transitionLayer;
    private CanvasGroup transitionGroup;
    private TextMeshProUGUI transitionTitle, transitionSub;
    private Coroutine transitionRoutine;
    private PrepScreen prep;
    private BattleScreen battle;
    private TitleScreen title;
    private SettingsScreen settings;
    private HelpPanel helpPanel;
    private ChoiceOverlay choiceOverlay;
    private CodexPanel codexPanel;
    private AchievementsPanel achievementsPanel;
    private Image overlayDim;
    private CanvasGroup overlayGroup;
    private RectTransform overlayFrame;
    private TextMeshProUGUI overlayTitle, overlayBody, overlayFooter, overlayStats;
    private Button overlayPrimary, overlaySecondary;
    private TextMeshProUGUI overlayPrimaryLabel, overlaySecondaryLabel;
    private Action overlayPrimaryAction, overlaySecondaryAction;
    private RectTransform pauseLayer;
    private TextMeshProUGUI pauseRecords;
    private Button pauseRestart;
    private TextMeshProUGUI pauseRestartLabel;
    private bool restartArmed;
    private TextMeshProUGUI toastLabel;
    private CanvasGroup toastGroup;
    private float toastUntil;
    private int lastGold = int.MinValue;
    private TextMeshProUGUI goldText, roundLabel, speedLabel, headerHint;
    // 顶栏与暂停菜单的字形要在切语言时重建，所以必须留引用（只写在构建函数里的局部变量切完还是旧语言）。
    private TextMeshProUGUI headerTitleLabel, headerRoundCaption;
    private readonly TextMeshProUGUI[] pauseLabels = new TextMeshProUGUI[7];
    private static readonly Loc.L[] PauseKeys = {
        Loc.L.PauseResume, Loc.L.PauseRestart, Loc.L.PauseHelp, Loc.L.PauseCodex, Loc.L.PauseQuit, Loc.L.SettingsTitle, Loc.L.PauseAchievements
    };
    private Button speedButton, muteButton, pauseButton, codexButton;
    private Image muteIconImage;
    private RectTransform goldPill;
    private readonly List<Image> roundDots = new List<Image>(8);
    private bool skipArmed;
    public PhaseScreen Screen { get; private set; }
    public bool Transitioning => transitionRoutine != null;
    public ShopPanel Shop => prep != null ? prep.Shop : null;
    public BackpackGridView PlayerGrid => prep != null ? prep.PlayerGrid : null;
    public BackpackGridView EnemyGrid => prep != null ? prep.EnemyGrid : null;
    public RectTransform DragLayer => dragLayer;
    public RectTransform SellZone => prep != null ? prep.SellZone : null;
    public HelpPanel Help => helpPanel;
    public ChoiceOverlay Choices => choiceOverlay;
    public CodexPanel Codex => codexPanel;
    public BattleScreen Battle => battle;
    public bool HelpVisible => helpPanel != null && helpPanel.Visible;
    public bool ChoiceVisible => choiceOverlay != null && choiceOverlay.Visible;
    public bool CodexVisible => codexPanel != null && codexPanel.Visible;
    public bool AchievementsVisible => achievementsPanel != null && achievementsPanel.Visible;
    public bool SettingsVisible => settings != null && settings.Visible;
    public bool SkipVisible => skipArmed;
    public bool OverlayVisible => overlayDim != null && overlayDim.gameObject.activeSelf;
    public bool PauseVisible => pauseLayer != null && pauseLayer.gameObject.activeSelf;
    public Image PlayerHealthBar => battle != null ? battle.PlayerHpBar : null;
    public Image EnemyHealthBar => battle != null ? battle.EnemyHpBar : null;
    private void Awake() { BuildUI(); }
    private void OnDestroy() { UnbindEvents(); }
    // 子界面是场景里的常驻组件，BuildUI 会把它们复用（GetOrAdd），所以每次重建前必须先退订，
    // 否则第二次 BuildUI 之后每个点击都会被处理两遍。
    private void UnbindEvents() {
        AchievementState.Unlocked -= OnAchievementUnlocked;
        if (title != null) {
            title.NewRunClicked -= RaiseNewRun; title.ContinueClicked -= RaiseContinue; title.SettingsClicked -= ShowSettings;
            title.CodexClicked -= ShowCodex; title.QuitClicked -= RaiseQuit; title.LanguageClicked -= ToggleLanguage;
            title.AchievementsClicked -= ShowAchievements; title.CreditsClicked -= ShowCredits;
        }
        if (codexPanel != null) codexPanel.CloseRequested -= HideCodex;
        if (achievementsPanel != null) achievementsPanel.CloseRequested -= HideAchievements;
        if (helpPanel != null) helpPanel.CloseRequested -= HideHelp;
        if (settings != null) {
            settings.CloseRequested -= HideSettings; settings.Changed -= RaiseSettingsChanged; settings.Adjusted -= ApplyAudioSettings;
        }
        if (prep != null) {
            prep.TidyClicked -= RaiseTidy; prep.StartBattleClicked -= RaiseStartBattle; prep.PlayerHover -= OnPlayerItemHover;
            prep.EnemyHover -= OnEnemyItemHover; prep.ShopHover -= OnShopHover;
        }
        if (battle != null) battle.SkipClicked -= RaiseSkip;
    }
    // ------------------------------------------------------------ 搭建
    // 搭建全部界面。场景构建器在编辑期也会调一次，把层级 bake 进场景。
    public void BuildUI() {
        UnbindEvents(); CancelTransition(); canvas = GetComponentInParent<Canvas>(); if (canvas == null) canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>(); Transform host = canvas != null ? canvas.transform : transform;
        Transform bgT = host.Find("Background");
        Image bg = bgT != null ? bgT.GetComponent<Image>() : null;
        if (bg == null) {
            bg = UIFactory.Image(host, "Background", UIFactory.BgSprite, Color.white, false);
            UIFactory.Stretch(bg.rectTransform); bg.rectTransform.SetAsFirstSibling();
        }
        Transform stageT = host.Find("Stage");
        RectTransform stage = stageT != null ? stageT.GetComponent<RectTransform>() : null;
        if (stage == null) stage = UIFactory.Node("Stage", host);
        UIFactory.Stretch(stage); root = stage;
        for (int i = root.childCount - 1; i >= 0; i--) {
            GameObject child = root.GetChild(i).gameObject; child.transform.SetParent(null, false);
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        roundDots.Clear(); BuildTopBar();
        // 拖拽层要先存在：准备界面的背包与商店都要把幽灵物品放进去
        dragLayer = UIFactory.Node("DragLayer", root);
        UIFactory.Stretch(dragLayer); prep = GetOrAdd<PrepScreen>(); prep.Build(root, dragLayer); battle = GetOrAdd<BattleScreen>();
        battle.Build(root); BuildOverlay(); BuildPause(); BuildToast(); BuildTransition(); helpPanel = GetOrAdd<HelpPanel>(); helpPanel.Build(root);
        choiceOverlay = GetOrAdd<ChoiceOverlay>(); choiceOverlay.Build(root); codexPanel = GetOrAdd<CodexPanel>(); codexPanel.Build(root);
        achievementsPanel = GetOrAdd<AchievementsPanel>(); achievementsPanel.Build(root);
        // 成就解锁的统一反馈入口（重复订阅前先退订，编辑器里重复 BuildUI 也不会叠加）
        AchievementState.Unlocked -= OnAchievementUnlocked; AchievementState.Unlocked += OnAchievementUnlocked;
        settings = GetOrAdd<SettingsScreen>(); settings.Build(root); title = GetOrAdd<TitleScreen>(); title.Build(root);
        // 层级：界面 → 弹层 → 设置 → 标题 → 拖拽 → Toast → 转场
        // 层级固定：准备/战斗最底 → 顶栏 → 拖拽层 → 弹层 → 设置 → 标题 → Toast → 转场
        if (prep.Root != null) prep.Root.SetSiblingIndex(0); if (battle.Root != null) battle.Root.SetSiblingIndex(1);
        Transform barT = root.Find("TopBar");
        if (barT != null) barT.SetSiblingIndex(2); dragLayer.SetSiblingIndex(3); if (toastRoot != null) toastRoot.SetAsLastSibling();
        if (transitionLayer != null) transitionLayer.SetAsLastSibling(); prep.TidyClicked += RaiseTidy; prep.StartBattleClicked += RaiseStartBattle;
        prep.PlayerHover += OnPlayerItemHover; prep.EnemyHover += OnEnemyItemHover; prep.ShopHover += OnShopHover; battle.SkipClicked += RaiseSkip;
        settings.CloseRequested += HideSettings;
        // 面板的「关闭」按钮回到这里，UIFocus.Push/Pop 才配对
        codexPanel.CloseRequested += HideCodex; achievementsPanel.CloseRequested += HideAchievements;
        helpPanel.CloseRequested += HideHelp;
        // 设置面板只声明「变了」：离散改动走 SettingsChanged（应用 + 落盘），音量拖动只即时改音频。
        settings.Changed += RaiseSettingsChanged; settings.Adjusted += ApplyAudioSettings;
        title.NewRunClicked += RaiseNewRun; title.ContinueClicked += RaiseContinue; title.SettingsClicked += ShowSettings;
        title.LanguageClicked += ToggleLanguage;
        title.CodexClicked += ShowCodex; title.QuitClicked += RaiseQuit; ShowPrepImmediate();
        title.AchievementsClicked += ShowAchievements; title.CreditsClicked += ShowCredits;
    }
    private T GetOrAdd<T>() where T : Component {
        T existing = gameObject.GetComponent<T>(); return existing != null ? existing : gameObject.AddComponent<T>();
    }
    private void BuildTopBar() {
        Image bar = UIFactory.Panel(root, "TopBar", UIFactory.A(UIFactory.PanelDeep, 0.96f));
        bar.raycastTarget = true; RectTransform t = bar.rectTransform; UIFactory.StretchX(t, Margin, Margin, 12f, TopBarH);
        Image mark = UIFactory.Solid(t, "LogoMark", UIFactory.Gold);
        UIFactory.Place(mark.rectTransform, 14f, 13f, 3f, 30f);
        headerTitleLabel = UIFactory.Text(t, "Title", Loc.T(Loc.L.GameTitle), 20f, UIFactory.Gold, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(headerTitleLabel.rectTransform, 26f, 4f, 176f, 48f); headerTitleLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
        TextMeshProUGUI roundCaption = UIFactory.Text(t, "RoundCaption", Loc.T(Loc.L.RoundLabel), 11f, UIFactory.TextFaint);
        UIFactory.Place(roundCaption.rectTransform, 206f, 4f, 48f, 48f); roundCaption.verticalAlignment = VerticalAlignmentOptions.Middle;
        headerRoundCaption = roundCaption;
        // 回合点按 MaxRounds 推导，改回合数不会压在一起
        const float dotStart = 244f, dotStep = 15f;
        for (int i = 0; i < GameFlow.MaxRounds; i++) {
            Image dot = UIFactory.Circle(t, "Dot" + i, UIFactory.L(1f, 1f, 1f, 0.10f));
            UIFactory.Place(dot.rectTransform, dotStart + i * dotStep, 23f, 10f, 10f); roundDots.Add(dot);
        }
        float goldX = dotStart + GameFlow.MaxRounds * dotStep + 14f;
        Image pill = UIFactory.PanelSm(t, "GoldPill", UIFactory.A(UIFactory.Gold, 0.13f));
        UIFactory.Place(pill.rectTransform, goldX, 12f, 112f, 32f); goldPill = pill.rectTransform;
        Image coin = UIFactory.Icon(pill.transform, "Coin", Resources.Load<Sprite>("Art/UI/icon_coin"), UIFactory.Gold);
        UIFactory.Place(coin.rectTransform, 10f, 8f, 15f, 15f);
        goldText = UIFactory.Text(pill.transform, "Gold", "15", 16f, UIFactory.Gold, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(goldText.rectTransform, 30f, 0f, 76f, 32f); goldText.verticalAlignment = VerticalAlignmentOptions.Middle;
        goldText.overflowMode = TextOverflowModes.Ellipsis;
        roundLabel = UIFactory.Label(t, "RoundLabel", "1 / 8", 11f, UIFactory.TextFaint, goldX + 118f, 4f, 52f, 48f);
        headerHint = UIFactory.Text(t, "Hint", Loc.T(Loc.L.PrepStatus), 12f, UIFactory.TextMuted);
        // 556 而非 494：回合计数占 496-548，从 494 起笔会和它叠在一起。
        RectTransform hintRt = headerHint.rectTransform; hintRt.TopStretch(556f, 318f, 6f, 46f);
        headerHint.verticalAlignment = VerticalAlignmentOptions.Middle; headerHint.overflowMode = TextOverflowModes.Ellipsis;
        speedButton = UIFactory.Button(t, "Speed", "1×", UIFactory.L(1f, 1f, 1f, 0.07f), UIFactory.TextSoft, 13, 10f);
        UIFactory.PlaceRight((RectTransform)speedButton.transform, 122f, 12f, 44f, 32f);
        speedLabel = speedButton.GetComponentInChildren<TextMeshProUGUI>(); speedButton.onClick.AddListener(RaiseSpeed);
        muteButton = UIFactory.IconButton(t, "Mute", "Art/UI/icon_sound", UIFactory.L(1f, 1f, 1f, 0.07f), UIFactory.TextSoft, 0f, 0f, 34f);
        UIFactory.PlaceRight((RectTransform)muteButton.transform, 174f, 11f, 34f, 34f);
        Transform muteIcon = muteButton.transform.Find("Icon");
        muteIconImage = muteIcon != null ? muteIcon.GetComponent<Image>() : null; muteButton.onClick.AddListener(RaiseMute);
        codexButton = UIFactory.Button(t, "CodexButton", Loc.T(Loc.L.CodexTitle), UIFactory.L(1f, 1f, 1f, 0.07f), UIFactory.TextSoft, 11, 10f);
        UIFactory.PlaceRight((RectTransform)codexButton.transform, 216f, 12f, 54f, 32f); codexButton.onClick.AddListener(ShowCodex);
        pauseButton = UIFactory.IconButton(t, "Pause", "Art/UI/icon_pause", UIFactory.L(1f, 1f, 1f, 0.07f), UIFactory.TextSoft, 0f, 0f, 34f);
        UIFactory.PlaceRight((RectTransform)pauseButton.transform, 12f, 11f, 34f, 34f); pauseButton.onClick.AddListener(RaisePause);
    }
    private void BuildTransition() {
        transitionLayer = UIFactory.Node("Transition", root);
        UIFactory.Stretch(transitionLayer); transitionGroup = transitionLayer.gameObject.AddComponent<CanvasGroup>(); transitionGroup.alpha = 0f;
        transitionGroup.blocksRaycasts = false; transitionLayer.gameObject.SetActive(false);
        Image backdrop = UIFactory.Solid(transitionLayer, "Backdrop", UIFactory.L(0.015f, 0.02f, 0.04f, 0.97f));
        UIFactory.Stretch(backdrop.rectTransform);
        transitionTitle = UIFactory.Text(transitionLayer, "Title", "", 42f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = transitionTitle.rectTransform; tr.anchorMin = new Vector2(0f, 0.5f); tr.anchorMax = new Vector2(1f, 0.5f);
        tr.offsetMin = new Vector2(0f, 6f); tr.offsetMax = new Vector2(0f, 90f);
        transitionSub = UIFactory.Text(transitionLayer, "Sub", "", 15f, UIFactory.TextSoft, TextAlignmentOptions.Center);
        RectTransform sr = transitionSub.rectTransform; sr.anchorMin = new Vector2(0f, 0.5f); sr.anchorMax = new Vector2(1f, 0.5f);
        sr.offsetMin = new Vector2(0f, -44f); sr.offsetMax = new Vector2(0f, 4f);
    }
    // ------------------------------------------------------------ 转场
    public void ToBattle(int round, string enemyName, Action onBattleShown) {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(TransitionRoutine(Loc.T(Loc.L.RoundLabel) + " " + round, enemyName, true, onBattleShown));
    }
    public void ToPrep(string title, string sub, Action onPrepShown) {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(TransitionRoutine(title, sub, false, onPrepShown));
    }
    private IEnumerator TransitionRoutine(string titleText, string sub, bool toBattle, Action midAction) {
        transitionLayer.gameObject.SetActive(true);
        transitionTitle.text = titleText ?? "";
        transitionSub.text = sub ?? "";
        yield return Fade(0f, 1f, 0.16f);
        // 转到全黑那一帧才换界面，屏幕上永远不会闪空
        if (toBattle) { battle.Show(); prep.Hide(); Screen = PhaseScreen.Battle; } else { prep.Show(); battle.Hide(); Screen = PhaseScreen.Prep; }
        if (midAction != null) midAction(); yield return new WaitForSecondsRealtime(0.06f); yield return Fade(1f, 0f, 0.2f);
        transitionLayer.gameObject.SetActive(false); transitionRoutine = null;
    }
    private IEnumerator Fade(float from, float to, float duration) {
        float t = 0f;
        while (t < duration) {
            t += Time.unscaledDeltaTime; transitionGroup.alpha = Mathf.Lerp(from, to, UIFactory.Anim.Ease(Mathf.Clamp01(t / duration)));
            yield return null;
        }
        transitionGroup.alpha = to;
    }
    public void CancelTransition() {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine); transitionRoutine = null;
        if (transitionLayer != null) transitionLayer.gameObject.SetActive(false);
    }
    public void ShowPrepImmediate() {
        CancelTransition(); Screen = PhaseScreen.Prep; prep.Show(); battle.Hide();
    }
    public void ShowBattleImmediate() {
        CancelTransition(); Screen = PhaseScreen.Battle; battle.Show(); prep.Hide();
    }
    // ------------------------------------------------------------ 标题
    public void ShowTitle(bool hasSave, int lastRound) {
        Screen = PhaseScreen.Title; title.Show(hasSave, lastRound); SetTopBarVisible(false); prep.Hide(); battle.Hide();
    }
    public void HideTitle() {
        title.Hide(); SetTopBarVisible(true); ShowPrepImmediate();
    }
    private void SetTopBarVisible(bool visible) {
        if (root == null) return;
        Transform bar = root.Find("TopBar");
        if (bar != null) bar.gameObject.SetActive(visible);
    }
    // ------------------------------------------------------------ 弹层
    private void BuildOverlay() {
        overlayDim = UIFactory.Solid(root, "Overlay", UIFactory.Dim);
        UIFactory.Stretch(overlayDim.rectTransform); overlayDim.raycastTarget = true;
        Image card = UIFactory.Modal(overlayDim.transform, "Card", 600f, 380f); RectTransform cardRt = card.rectTransform;
        overlayGroup = overlayDim.gameObject.AddComponent<CanvasGroup>(); overlayFrame = cardRt;
        overlayTitle = UIFactory.Text(cardRt, "Title", "", 26f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = overlayTitle.rectTransform; tr.TopStretch(UIFactory.S5, UIFactory.S5, 20f, 84f);
        overlayBody = UIFactory.Paragraph(cardRt, "Body", "", 12.5f, UIFactory.TextSoft, TextAlignmentOptions.Top);
        RectTransform br = overlayBody.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
        br.offsetMin = new Vector2(UIFactory.S5, 146f); br.offsetMax = new Vector2(-UIFactory.S5, -70f);
        overlayStats = UIFactory.Text(cardRt, "Stats", "", 12f, UIFactory.TextMain, TextAlignmentOptions.Center);
        RectTransform st = overlayStats.rectTransform; st.anchorMin = new Vector2(0f, 0f); st.anchorMax = new Vector2(1f, 0f);
        st.pivot = new Vector2(0.5f, 0f); st.offsetMin = new Vector2(UIFactory.S5, 112f); st.offsetMax = new Vector2(-UIFactory.S5, 144f);
        overlayFooter = UIFactory.Text(cardRt, "Footer", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform fr = overlayFooter.rectTransform; fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(1f, 0f);
        fr.pivot = new Vector2(0.5f, 0f); fr.offsetMin = new Vector2(UIFactory.S5, 88f); fr.offsetMax = new Vector2(-UIFactory.S5, 110f);
        overlaySecondary = UIFactory.Button(cardRt, "Secondary", "", UIFactory.L(1f, 1f, 1f, 0.09f), UIFactory.TextSoft, 14, 18f);
        RectTransform scr = (RectTransform)overlaySecondary.transform; scr.anchorMin = new Vector2(0f, 0f); scr.anchorMax = new Vector2(0.5f, 0f);
        scr.pivot = new Vector2(0.5f, 0f); scr.offsetMin = new Vector2(UIFactory.S5, UIFactory.S5); scr.offsetMax = new Vector2(-UIFactory.S2, 60f);
        overlaySecondaryLabel = overlaySecondary.GetComponentInChildren<TextMeshProUGUI>();
        overlaySecondary.onClick.AddListener(() => {
            GameAudio.Play(Sfx.Click, 0.8f); RunOverlay(overlaySecondaryAction);
        });
        overlayPrimary = UIFactory.Button(cardRt, "Primary", "", UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f), 15, 18f);
        RectTransform prc = (RectTransform)overlayPrimary.transform; prc.anchorMin = new Vector2(0f, 0f); prc.anchorMax = new Vector2(1f, 0f);
        prc.pivot = new Vector2(0.5f, 0f); prc.offsetMin = new Vector2(UIFactory.S5, UIFactory.S5); prc.offsetMax = new Vector2(-UIFactory.S5, 60f);
        overlayPrimaryLabel = overlayPrimary.GetComponentInChildren<TextMeshProUGUI>();
        overlayPrimary.onClick.AddListener(() => {
            GameAudio.Play(Sfx.Click, 0.8f); RunOverlay(overlayPrimaryAction);
        });
        overlayDim.gameObject.SetActive(false);
    }
    private void RunOverlay(Action action) {
        Action copy = action; HideOverlay(); if (copy != null) copy();
    }
    public void ShowOverlay(string titleText, string body, string buttonLabel, Action action) {
        ShowOverlay(titleText, body, "", buttonLabel, action, null, null, UIFactory.Gold);
    }
    public void ShowOverlay(string titleText, string body, string buttonLabel, Action action, Color accent) {
        ShowOverlay(titleText, body, "", buttonLabel, action, null, null, accent);
    }
    public void ShowOverlay(string titleText, string body, string footer, string buttonLabel, Action action, Color accent) {
        ShowOverlay(titleText, body, footer, buttonLabel, action, null, null, accent);
    }
    // 双按钮语义：secondary 为空时收掉左键，避免残留上一次绑定的回调。
    public void ShowOverlay(string titleText, string body, string footer, string primaryLabel, Action primaryAction,
        string secondaryLabel, Action secondaryAction, Color accent) {
        if (overlayDim == null) return; overlayTitle.text = titleText; overlayTitle.color = accent; overlayBody.text = body;
        // 上一次战斗的统计行必须清掉：否则紧接着打开的「制作名单」「退出确认」下面会拖着旧的伤害数字。
        overlayStats.text = "";
        overlayFooter.text = footer ?? "";
        overlayPrimaryLabel.text = primaryLabel; overlayPrimaryAction = primaryAction; overlaySecondaryAction = secondaryAction;
        bool two = !string.IsNullOrEmpty(secondaryLabel); overlaySecondary.gameObject.SetActive(two);
        RectTransform prc = (RectTransform)overlayPrimary.transform;
        if (two) {
            overlaySecondaryLabel.text = secondaryLabel; prc.anchorMin = new Vector2(0.5f, 0f);
            prc.offsetMin = new Vector2(UIFactory.S2, UIFactory.S5);
        } else {
            prc.anchorMin = new Vector2(0f, 0f); prc.offsetMin = new Vector2(UIFactory.S5, UIFactory.S5);
        }
        overlayDim.gameObject.SetActive(true); BringToFront(overlayDim.rectTransform);
        UIFactory.Anim.Enter(overlayGroup, overlayFrame); UIFocus.Push(); UIFocus.Select(overlayPrimary);
    }
    public void HideOverlay() {
        if (overlayDim == null || !overlayDim.gameObject.activeSelf) return;
        overlayDim.gameObject.SetActive(false); overlayPrimaryAction = null; overlaySecondaryAction = null; UIFocus.Pop();
    }
    public void SetOverlayStats(string dealt, string taken, string rounds) {
        overlayStats.text = Loc.T(Loc.L.DamageDealt) + " " + dealt + "　" + Loc.T(Loc.L.DamageTaken) + " " + taken + "　" +
                            Loc.T(Loc.L.Rounds) + " " + rounds;
    }
    private void BuildPause() {
        Image dim = UIFactory.Solid(root, "PauseLayer", UIFactory.Dim);
        UIFactory.Stretch(dim.rectTransform); dim.raycastTarget = true; pauseLayer = dim.rectTransform; pauseLayer.gameObject.SetActive(false);
        Image card = UIFactory.Modal(pauseLayer, "Card", 420f, 470f); RectTransform cardRt = card.rectTransform;
        TextMeshProUGUI title = UIFactory.Text(cardRt, "Title", Loc.T(Loc.L.PauseTitle), 24f, UIFactory.Gold,
            TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = title.rectTransform; tr.TopStretch(0f, 0f, 18f, 76f);
        RectTransform buttons = UIFactory.Node("Buttons", cardRt);
        // 60 + 7×40 = 340：任何一行都压不到下面的纪录区（342 起）
        buttons.TopStretch(UIFactory.S5, UIFactory.S5, 60f, 340f);
        pauseLabels[0] = Label(PauseButton(buttons, 0, Loc.T(Loc.L.PauseResume), UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f), RaisePause));
        pauseRestart = PauseButton(buttons, 1, Loc.T(Loc.L.PauseRestart), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft, OnRestartPressed);
        pauseRestartLabel = pauseLabels[1] = Label(pauseRestart);
        pauseLabels[2] = Label(PauseButton(buttons, 2, Loc.T(Loc.L.PauseHelp), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => OpenFromPause(() => HelpClicked?.Invoke())));
        pauseLabels[3] = Label(PauseButton(buttons, 3, Loc.T(Loc.L.PauseCodex), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => OpenFromPause(ShowCodex)));
        pauseLabels[4] = Label(PauseButton(buttons, 4, Loc.T(Loc.L.PauseQuit), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft, RaiseQuitToMenu));
        pauseLabels[6] = Label(PauseButton(buttons, 6, Loc.T(Loc.L.PauseAchievements), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => OpenFromPause(ShowAchievements)));
        pauseLabels[5] = Label(PauseButton(buttons, 5, Loc.T(Loc.L.SettingsTitle), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => OpenFromPause(ShowSettings)));
        pauseRecords = UIFactory.Paragraph(cardRt, "Records", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Top);
        RectTransform rr = pauseRecords.rectTransform; rr.anchorMin = new Vector2(0f, 0f); rr.anchorMax = new Vector2(1f, 0f);
        rr.pivot = new Vector2(0.5f, 0f); rr.offsetMin = new Vector2(UIFactory.S5, 74f); rr.offsetMax = new Vector2(-UIFactory.S5, 128f);
        // 与设置面板共用同一套滑条行：带标签和百分比读数，不再是一根光秃秃的滑轨
        RectTransform volumeRow = UIFactory.Node("VolumeRow", cardRt);
        UIFactory.InsetTop(volumeRow, UIFactory.S5, UIFactory.S5, 470f - 56f, 44f);
        UIFactory.SliderRow(volumeRow, "Volume", Loc.T(Loc.L.PauseVolume), 0f, GameAudio.Volume, SetVolume);
    }
    private Button PauseButton(RectTransform parent, int index, string label, Color bg, Color fg, Action action) {
        Button b = UIFactory.Button(parent, "P" + index, label, bg, fg, 13, 16f);
        RectTransform rt = (RectTransform)b.transform; rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f); rt.offsetMin = new Vector2(0f, 0f); rt.offsetMax = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 32f); rt.anchoredPosition = new Vector2(0f, -index * 40f);
        b.onClick.AddListener(() => { GameAudio.Play(Sfx.Click, 0.8f); action(); }); return b;
    }
    private static TextMeshProUGUI Label(Button b) { return b != null ? b.GetComponentInChildren<TextMeshProUGUI>() : null; }
    private void HidePauseForModal() { pauseLayer.gameObject.SetActive(false); }
    // 暂停菜单里打开弹层：只把暂停面板收起来，时钟继续保持 0。
    // 之前这里顺手 RaisePause()，等于把游戏切回播放——站在设置/图鉴后面战斗会继续打。
    private void OpenFromPause(Action show) {
        if (show == null) return; modalFromPause = true;
        if (pauseLayer != null) pauseLayer.gameObject.SetActive(false); show();
    }
    // 弹层关掉之后把暂停面板放回来（只有从暂停菜单进的弹层才会走这里）。
    private void RestorePauseLayer() {
        if (!modalFromPause) return; modalFromPause = false;
        if (pauseLayer == null) return; pauseLayer.gameObject.SetActive(true); UIFocus.Select(pauseRestart);
    }
    private void RaiseQuitToMenu() { pauseLayer.gameObject.SetActive(false); QuitToMenuClicked?.Invoke(); }
    // 重开要点两次：手滑一下不会把整局背包清掉。
    private void OnRestartPressed() {
        if (!restartArmed) {
            restartArmed = true; if (pauseRestartLabel != null) pauseRestartLabel.text = Loc.T(Loc.L.PauseRestartConfirm); return;
        }
        restartArmed = false; if (pauseRestartLabel != null) pauseRestartLabel.text = Loc.T(Loc.L.PauseRestart);
        pauseLayer.gameObject.SetActive(false); RestartClicked?.Invoke();
    }
    public void SetPaused(bool paused) {
        if (pauseLayer != null && pauseLayer.gameObject.activeSelf != paused) {
            pauseLayer.gameObject.SetActive(paused); if (paused) UIFocus.Push(); else UIFocus.Pop();
        }
        // 暂停时收掉悬在空中的商店拖拽，否则暂停中松手仍会买到东西
        if (paused && Shop != null) Shop.CancelDrag();
        if (paused) {
            restartArmed = false; if (pauseRestartLabel != null) pauseRestartLabel.text = Loc.T(Loc.L.PauseRestart); UIFocus.Select(pauseRestart);
        }
    }
    public void SetRecords(string text) { if (pauseRecords != null) pauseRecords.text = text; }
    // ------------------------------------------------------------ Toast
    private void BuildToast() {
        toastRoot = UIFactory.Node("Toast", root);
        UIFactory.Stretch(toastRoot); toastRoot.gameObject.SetActive(false); toastGroup = toastRoot.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        Image pill = UIFactory.Pill(toastRoot, "Pill", UIFactory.A(UIFactory.PanelDeep, 0.96f));
        RectTransform pr = pill.rectTransform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f); pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, 96f); pr.sizeDelta = new Vector2(460f, 38f); UIFactory.AddStroke(pill, UIFactory.LineStrong);
        toastLabel = UIFactory.Text(pill.transform, "Label", "", 12f, UIFactory.TextMain, TextAlignmentOptions.Center);
        UIFactory.Stretch(toastLabel.rectTransform); toastLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
        toastLabel.margin = new Vector4(UIFactory.S4, 0f, UIFactory.S4, 0f); toastLabel.overflowMode = TextOverflowModes.Ellipsis;
    }
    // 新消息排进队列，不打断正在显示的那条（否则连点两下只看得见后一句）。
    private readonly Queue<string> toastQueue = new Queue<string>(8);
    public void Toast(string message) {
        if (toastRoot == null || string.IsNullOrEmpty(message)) return;
        if (toastRoot.gameObject.activeSelf && toastGroup.alpha > 0.2f) { if (toastQueue.Count < 8) toastQueue.Enqueue(message); return; }
        ShowToastNow(message);
    }
    private void ShowToastNow(string message) {
        toastLabel.text = message; toastRoot.gameObject.SetActive(true); toastGroup.alpha = 0f;
        toastUntil = Time.unscaledTime + 2.4f; UIFactory.Anim.Fade(toastGroup, 1f, 0.12f);
    }
    private void Update() {
        if (toastRoot != null && toastRoot.gameObject.activeSelf && Time.unscaledTime > toastUntil) {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, Time.unscaledDeltaTime * 4f);
            if (toastGroup.alpha <= 0.01f) {
                if (toastQueue.Count > 0) ShowToastNow(toastQueue.Dequeue()); else toastRoot.gameObject.SetActive(false);
            }
        }
    }
    // ------------------------------------------------------------ 设置 / 图鉴 / 帮助
    public void ShowSettings() {
        if (settings == null) return; UIFocus.Push(); settings.Show(GameSettings.Current); BringToFront(settings.Layer);
    }
    public void HideSettings() {
        if (settings == null || !settings.Visible) return; settings.Hide(); GameSettings.Current.Save(); UIFocus.Pop(); RestorePauseLayer();
    }
    // 拖动音量滑条时只把音频推下去，不碰分辨率也不写盘。
    private void ApplyAudioSettings() { GameSettings.Current.ApplyAudio(); ApplySettings(); }
    private void RaiseSettingsChanged() { if (SettingsChanged != null) SettingsChanged(); }
    // 设置改动后把音量真正推到音频层。
    public void ApplySettings() {
        GameSettings s = GameSettings.Current; GameAudio.Volume = s.masterVolume; GameAudio.SfxVolume = s.sfxVolume; GameMusic.Volume = s.musicVolume;
    }
    public void SetMusicMuted(bool muted) { GameMusic.Muted = muted; }
    public void SetVolume(float value) {
        GameAudio.Volume = value; GameSettings.Current.masterVolume = value; SettingsChanged?.Invoke();
    }
    public void ShowCodex() { if (codexPanel == null) return; UIFocus.Push(); codexPanel.Show(); BringToFront(codexPanel.Layer); }
    public void HideCodex() { if (codexPanel == null || !codexPanel.Visible) return; codexPanel.Close(); UIFocus.Pop(); RestorePauseLayer(); }
    public void ShowAchievements() { if (achievementsPanel == null) return; UIFocus.Push(); achievementsPanel.Show(); BringToFront(achievementsPanel.Layer); }
    public void HideAchievements() { if (achievementsPanel == null || !achievementsPanel.Visible) return; achievementsPanel.Close(); UIFocus.Pop(); RestorePauseLayer(); }
    // 制作名单：复用结果弹层，关闭按钮就是「确定」。
    private void ShowCredits() {
        ShowOverlay(Loc.T(Loc.L.CreditsTitle), Loc.T(Loc.L.CreditsBody), "", Loc.T(Loc.L.Close), null, UIFactory.Gold);
    }
    private void OnAchievementUnlocked(string id) {
        GameAudio.Play(Sfx.Upgrade, 0.9f); Toast(Loc.T(Loc.L.AchToast, AchievementState.NameOf(id)));
    }
    public void ShowHelp(string title, string body, string label = null, string footer = "") {
        if (helpPanel == null) return; UIFocus.Push(); helpPanel.Show(title, body, label, footer); BringToFront(helpPanel.Layer);
    }
    public void HideHelp() { if (helpPanel == null || !helpPanel.Visible) return; helpPanel.Close(); UIFocus.Pop(); RestorePauseLayer(); }
    public void ShowChoices(string title, string body, IList<int> ids) {
        if (choiceOverlay == null) return; UIFocus.Push(); choiceOverlay.Show(title, body, ids); BringToFront(choiceOverlay.Layer);
    }
    public void HideChoices() { if (choiceOverlay == null || !choiceOverlay.Visible) return; choiceOverlay.Hide(); UIFocus.Pop(); }
    // 标题界面右上角的一键语言切换：不用进设置也能换。
    public void ToggleLanguage() {
        GameSettings s = GameSettings.Current;
        s.SetLanguage(s.language == GameLanguage.Zh ? GameLanguage.En : GameLanguage.Zh);
        GameSettings.Current.Save();
    }
    public void SetSkipVisible(bool visible) {
        skipArmed = visible; if (battle != null) battle.SetSkipInteractable(visible);
    }
    // ------------------------------------------------------------ 顶栏数据
    public void SetRound(int current, int total) {
        for (int i = 0; i < roundDots.Count; i++)
            roundDots[i].color = i < current - 1 ? UIFactory.Gold : i == current - 1 ? UIFactory.Lit(UIFactory.Gold, 0.35f)
                : UIFactory.L(1f, 1f, 1f, 0.10f);
        if (roundLabel != null) roundLabel.text = Loc.T(Loc.L.RoundOf, current, total);
    }
    public void SetGold(int gold) {
        if (goldText != null) { string next = gold.ToString("N0"); if (goldText.text != next) goldText.text = next; }
        // 只有真的变了才弹一下：每帧刷新也会调这里，无脑 Punch 会让金币一直抖
        if (goldPill != null && lastGold != gold) { lastGold = gold; UIFactory.Anim.Punch(goldPill, 0.09f, 0.16f); }
        // 金币的唯一显示入口同时刷新商店：卖出/祝福/扣钱后按钮必须立刻跟着变，
        // 否则「卖东西凑钱再买」这条核心循环里按钮永远是过期的灰态。
        if (Shop != null) Shop.SetAffordable(gold);
    }
    public void SetPhase(string text, Color color) { SetHeaderHint(text); if (prep != null) prep.SetPhase(text, color); }
    public void SetHeaderHint(string text) { if (headerHint != null) headerHint.text = text; }
    public void SetBattleStatus(string text) { if (prep != null) prep.SetBattleStatus(text); }
    public void SetBattleButton(string label, bool interactable) {
        if (prep != null) prep.SetBattleButton(label, interactable);
    }
    public void SetSpeedLabel(int speed) {
        if (speedLabel != null) speedLabel.text = speed + "×";
    }
    public void SetMuted(bool muted) {
        if (muteIconImage != null) muteIconImage.color = muted ? UIFactory.Red : UIFactory.TextSoft; GameMusic.Muted = muted;
    }
    public void SetTidyEnabled(bool enabled) { if (prep != null) prep.SetTidyEnabled(enabled); }
    public void RefreshCharacter(Character c) {
        if (prep == null || c == null) return; if (c.IsPlayer) prep.RefreshPlayer(c); else prep.RefreshEnemy(c);
        if (battle != null) battle.RefreshAll();
    }
    public void RefreshAll() {
        // 不清日志：战斗结束时刚写进去的奖励行会被这一步抹掉
        if (prep != null) prep.ShowDefaultTooltip();
    }
    // 战斗界面的引用接线（角色 + CombatManager）。
    public void SetReferences(Character playerCharacter, Character enemyCharacter, CombatManager combatManager,
        BackpackGridView playerGridView, BackpackGridView enemyGridView) {
        if (battle != null) battle.SetReferences(playerCharacter, enemyCharacter, combatManager);
    }
    public void ConfigurePlayerGrid(InventoryGrid grid) { if (prep != null) prep.ConfigurePlayerGrid(grid); }
    public void ConfigureEnemyGrid(InventoryGrid grid) { if (prep != null) prep.ConfigureEnemyGrid(grid); }
    public IList<string> LogLines => prep != null ? prep.LogLines : new List<string>();
    public void ClearLog() { if (prep != null) prep.ClearLog(); }
    public void AddLog(string line) { if (prep != null) prep.AddLog(line); }
    public void ShowItemTooltip(Item item) {
        if (prep != null) prep.ShowItemTooltip(item, PlayerGrid != null ? PlayerGrid.Model : null);
    }
    public void ShowDataTooltip(ItemData d, int stack) { if (prep != null) prep.ShowDataTooltip(d, stack); }
    public void ShowDefaultTooltip() { if (prep != null) prep.ShowDefaultTooltip(); }
    public void FloatDamage(bool onPlayerSide, float amount, bool crit) {
        if (battle != null && GameSettings.Current.damageNumbers) battle.FloatDamage(onPlayerSide, amount, crit);
    }
    public void FloatText(bool onPlayerSide, string text, Color color) {
        if (battle != null) battle.FloatText(onPlayerSide, text, color);
    }
    public void FlashSide(bool onPlayerSide, bool crit) {
        if (battle != null && GameSettings.Current.screenShake) battle.Shake(onPlayerSide, crit);
    }
    public void FocusPrimary() { if (prep != null) prep.FocusDefault(); }
    public void RebuildTexts() {
        // 顶栏与暂停菜单的文案是构建期一次性写死的，不跟这里一起重建的话，
        // 切成英文后整块 HUD 仍然是中文，直到重启进程。
        if (headerTitleLabel != null) headerTitleLabel.text = Loc.T(Loc.L.GameTitle);
        if (headerRoundCaption != null) headerRoundCaption.text = Loc.T(Loc.L.RoundLabel);
        if (codexButton != null) Label(codexButton).text = Loc.T(Loc.L.CodexTitle);
        for (int i = 0; i < pauseLabels.Length; i++) {
            if (pauseLabels[i] == null) continue;
            pauseLabels[i].text = i == 1 && restartArmed ? Loc.T(Loc.L.PauseRestartConfirm) : Loc.T(PauseKeys[i]);
        }
        if (title != null) title.RebuildTexts(); if (prep != null) prep.RebuildTexts(); if (battle != null) battle.RebuildTexts();
        if (codexPanel != null) codexPanel.RebuildTexts(); if (helpPanel != null) helpPanel.RebuildTexts();
        if (achievementsPanel != null) achievementsPanel.RebuildTexts(); if (settings != null) settings.RebuildTexts();
    }
    // ------------------------------------------------------------ 事件转发
    private void RaiseStartBattle() { StartBattleClicked?.Invoke(); }
    private void RaiseTidy() { TidyClicked?.Invoke(); }
    private void RaiseSkip() { SkipClicked?.Invoke(); }
    private void RaiseSpeed() { SpeedClicked?.Invoke(); }
    private void RaiseMute() { MuteClicked?.Invoke(); }
    private void RaisePause() { PauseClicked?.Invoke(); }
    private void RaiseNewRun() { NewRunClicked?.Invoke(); }
    private void RaiseContinue() { ContinueClicked?.Invoke(); }
    // 标题界面的「退出游戏」：先弹二次确认，确认后才真正退进程（之前这个按钮只是重新显示标题界面）。
    private void RaiseQuit() {
        ShowOverlay(Loc.T(Loc.L.QuitTitle), Loc.T(Loc.L.QuitBody), "", Loc.T(Loc.L.Confirm), () => QuitGameRequested?.Invoke(),
            Loc.T(Loc.L.Cancel), null, UIFactory.Gold);
    }
    private void OnPlayerItemHover(Item item, bool enter) {
        if (enter) ShowItemTooltip(item); else ShowDefaultTooltip();
    }
    private void OnEnemyItemHover(Item item, bool enter) {
        if (!enter) { ShowDefaultTooltip(); return; }
        if (prep != null && EnemyGrid != null) prep.ShowItemTooltip(item, EnemyGrid.Model);
    }
    private void OnShopHover(ItemData data, bool enter) {
        if (!enter) { ShowDefaultTooltip(); return; }
        ShowDataTooltip(data, 1);
    }
}
public enum PhaseScreen { Title = 0, Prep = 1, Battle = 2 }
