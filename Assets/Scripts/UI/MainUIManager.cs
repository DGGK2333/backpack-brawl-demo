using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 界面总装：搭出全部层级、顶栏、转场、弹层、Toast 与设置界面，并把子界面的输入转发给外部。
/// 自身不含游戏规则；所有决策都在 GameFlow。
/// </summary>
public class MainUIManager : MonoBehaviour
{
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

    private const float TopBarH = 56f;
    private const float Margin = 24f;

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

    private Image overlayDim;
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

    private TextMeshProUGUI goldText, roundLabel, speedLabel, headerHint;
    private Button speedButton, muteButton, pauseButton, codexButton;
    private Image muteIconImage;
    private RectTransform goldPill;
    private readonly List<Image> roundDots = new List<Image>(8);
    private bool skipArmed;

    public PhaseScreen Screen { get; private set; }
    public bool Transitioning { get { return transitionRoutine != null; } }
    public ShopPanel Shop { get { return prep != null ? prep.Shop : null; } }
    public BackpackGridView PlayerGrid { get { return prep != null ? prep.PlayerGrid : null; } }
    public BackpackGridView EnemyGrid { get { return prep != null ? prep.EnemyGrid : null; } }
    public RectTransform DragLayer { get { return dragLayer; } }
    public RectTransform SellZone { get { return prep != null ? prep.SellZone : null; } }
    public HelpPanel Help { get { return helpPanel; } }
    public ChoiceOverlay Choices { get { return choiceOverlay; } }
    public CodexPanel Codex { get { return codexPanel; } }
    public BattleScreen Battle { get { return battle; } }
    public bool HelpVisible { get { return helpPanel != null && helpPanel.Visible; } }
    public bool ChoiceVisible { get { return choiceOverlay != null && choiceOverlay.Visible; } }
    public bool CodexVisible { get { return codexPanel != null && codexPanel.Visible; } }
    public bool SettingsVisible { get { return settings != null && settings.Visible; } }
    public bool SkipVisible { get { return skipArmed; } }
    public bool OverlayVisible { get { return overlayDim != null && overlayDim.gameObject.activeSelf; } }
    public bool PauseVisible { get { return pauseLayer != null && pauseLayer.gameObject.activeSelf; } }
    public Image PlayerHealthBar { get { return battle != null ? battle.PlayerHpBar : null; } }
    public Image EnemyHealthBar { get { return battle != null ? battle.EnemyHpBar : null; } }

    private void Awake() { BuildUI(); }

    private void OnDestroy()
    {
        if (title != null)
        {
            title.NewRunClicked -= RaiseNewRun;
            title.ContinueClicked -= RaiseContinue;
            title.SettingsClicked -= ShowSettings;
            title.CodexClicked -= ShowCodex;
            title.QuitClicked -= RaiseQuit;
        }
        if (settings != null) settings.CloseRequested -= HideSettings;
        if (prep != null)
        {
            prep.TidyClicked -= RaiseTidy;
            prep.StartBattleClicked -= RaiseStartBattle;
            prep.PlayerHover -= OnPlayerItemHover;
            prep.EnemyHover -= OnEnemyItemHover;
            prep.ShopHover -= OnShopHover;
        }
        if (battle != null) battle.SkipClicked -= RaiseSkip;
        if (helpPanel != null) helpPanel.Closed -= OnHelpClosed;
        if (choiceOverlay != null) choiceOverlay.Chosen -= OnChoiceMade;
    }

    // ------------------------------------------------------------ 搭建

    /// <summary>搭建全部界面。场景构建器在编辑期也会调一次，把层级 bake 进场景。</summary>
    public void BuildUI()
    {
        canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        Transform host = canvas != null ? canvas.transform : transform;

        Transform bgT = host.Find("Background");
        Image bg = bgT != null ? bgT.GetComponent<Image>() : null;
        if (bg == null)
        {
            bg = UIFactory.Image(host, "Background", UIFactory.BgSprite, Color.white, false);
            UIFactory.Stretch(bg.rectTransform);
            bg.rectTransform.SetAsFirstSibling();
        }

        Transform stageT = host.Find("Stage");
        RectTransform stage = stageT != null ? stageT.GetComponent<RectTransform>() : null;
        if (stage == null) stage = UIFactory.Node("Stage", host);
        UIFactory.Stretch(stage);
        root = stage;

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            GameObject child = root.GetChild(i).gameObject;
            child.transform.SetParent(null, false);
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
        roundDots.Clear();

        BuildTopBar();

        // 拖拽层要先存在：准备界面的背包与商店都要把幽灵物品放进去
        dragLayer = UIFactory.Node("DragLayer", root);
        UIFactory.Stretch(dragLayer);

        prep = GetOrAdd<PrepScreen>();
        prep.Build(root, dragLayer);
        battle = GetOrAdd<BattleScreen>();
        battle.Build(root);

        BuildOverlay();
        BuildPause();
        BuildToast();
        BuildTransition();

        helpPanel = GetOrAdd<HelpPanel>();
        helpPanel.Build(root);
        choiceOverlay = GetOrAdd<ChoiceOverlay>();
        choiceOverlay.Build(root);
        codexPanel = GetOrAdd<CodexPanel>();
        codexPanel.Build(root);
        settings = GetOrAdd<SettingsScreen>();
        settings.Build(root);
        title = GetOrAdd<TitleScreen>();
        title.Build(root);

        // 层级：界面 → 弹层 → 设置 → 标题 → 拖拽 → Toast → 转场
        if (prep.Root != null) prep.Root.SetSiblingIndex(0);
        if (battle.Root != null) battle.Root.SetSiblingIndex(1);
        dragLayer.SetAsLastSibling();
        if (toastRoot != null) toastRoot.SetAsLastSibling();
        if (transitionLayer != null) transitionLayer.SetAsLastSibling();

        prep.TidyClicked += RaiseTidy;
        prep.StartBattleClicked += RaiseStartBattle;
        prep.PlayerHover += OnPlayerItemHover;
        prep.EnemyHover += OnEnemyItemHover;
        prep.ShopHover += OnShopHover;
        battle.SkipClicked += RaiseSkip;
        helpPanel.Closed += OnHelpClosed;
        choiceOverlay.Chosen += OnChoiceMade;
        settings.CloseRequested += HideSettings;
        title.NewRunClicked += RaiseNewRun;
        title.ContinueClicked += RaiseContinue;
        title.SettingsClicked += ShowSettings;
        title.CodexClicked += ShowCodex;
        title.QuitClicked += RaiseQuit;

        ShowPrepImmediate();
    }

    private T GetOrAdd<T>() where T : Component
    {
        T existing = gameObject.GetComponent<T>();
        return existing != null ? existing : gameObject.AddComponent<T>();
    }

    private void BuildTopBar()
    {
        Image bar = UIFactory.Panel(root, "TopBar", UIFactory.A(UIFactory.PanelDeep, 0.96f));
        bar.raycastTarget = true;
        RectTransform t = bar.rectTransform;
        UIFactory.StretchX(t, Margin, Margin, 12f, TopBarH);

        Image mark = UIFactory.Solid(t, "LogoMark", UIFactory.Gold);
        UIFactory.Place(mark.rectTransform, 14f, 13f, 3f, 30f);

        TextMeshProUGUI titleLabel = UIFactory.Text(t, "Title", Loc.T(Loc.L.GameTitle), 20f, UIFactory.Gold,
            TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(titleLabel.rectTransform, 26f, 4f, 176f, 48f);
        titleLabel.verticalAlignment = VerticalAlignmentOptions.Middle;

        TextMeshProUGUI roundCaption = UIFactory.Text(t, "RoundCaption", Loc.T(Loc.L.RoundLabel), 11f,
            UIFactory.TextFaint);
        UIFactory.Place(roundCaption.rectTransform, 206f, 4f, 48f, 48f);
        roundCaption.verticalAlignment = VerticalAlignmentOptions.Middle;

        // 回合点按 MaxRounds 推导，改回合数不会压在一起
        const float dotStart = 244f, dotStep = 15f;
        for (int i = 0; i < GameFlow.MaxRounds; i++)
        {
            Image dot = UIFactory.Circle(t, "Dot" + i, UIFactory.L(1f, 1f, 1f, 0.10f));
            UIFactory.Place(dot.rectTransform, dotStart + i * dotStep, 23f, 10f, 10f);
            roundDots.Add(dot);
        }

        float goldX = dotStart + GameFlow.MaxRounds * dotStep + 14f;
        Image pill = UIFactory.PanelSm(t, "GoldPill", UIFactory.A(UIFactory.Gold, 0.13f));
        UIFactory.Place(pill.rectTransform, goldX, 12f, 112f, 32f);
        goldPill = pill.rectTransform;

        Image coin = UIFactory.Icon(pill.transform, "Coin", Resources.Load<Sprite>("Art/UI/icon_coin"), UIFactory.Gold);
        UIFactory.Place(coin.rectTransform, 10f, 8f, 15f, 15f);

        goldText = UIFactory.Text(pill.transform, "Gold", "15", 16f, UIFactory.Gold, TextAlignmentOptions.Left,
            FontStyles.Bold);
        UIFactory.Place(goldText.rectTransform, 30f, 0f, 74f, 32f);
        goldText.verticalAlignment = VerticalAlignmentOptions.Middle;

        roundLabel = UIFactory.Label(t, "RoundLabel", "1 / 8", 11f, UIFactory.TextFaint, goldX + 118f, 4f, 52f, 48f);

        headerHint = UIFactory.Text(t, "Hint", Loc.T(Loc.L.PrepStatus), 12f, UIFactory.TextMuted);
        RectTransform hintRt = headerHint.rectTransform;
        hintRt.anchorMin = new Vector2(0f, 1f);
        hintRt.anchorMax = new Vector2(1f, 1f);
        hintRt.pivot = new Vector2(0.5f, 1f);
        hintRt.offsetMin = new Vector2(494f, -40f);
        hintRt.offsetMax = new Vector2(-318f, -6f);
        headerHint.verticalAlignment = VerticalAlignmentOptions.Middle;
        headerHint.overflowMode = TextOverflowModes.Ellipsis;

        speedButton = UIFactory.Button(t, "Speed", "1×", UIFactory.L(1f, 1f, 1f, 0.07f), UIFactory.TextSoft, 13, 10f);
        UIFactory.PlaceRight((RectTransform)speedButton.transform, 122f, 12f, 44f, 32f);
        speedLabel = speedButton.GetComponentInChildren<TextMeshProUGUI>();
        speedButton.onClick.AddListener(RaiseSpeed);

        muteButton = UIFactory.IconButton(t, "Mute", "Art/UI/icon_sound", UIFactory.L(1f, 1f, 1f, 0.07f),
            UIFactory.TextSoft, 0f, 0f, 34f);
        UIFactory.PlaceRight((RectTransform)muteButton.transform, 174f, 11f, 34f, 34f);
        Transform muteIcon = muteButton.transform.Find("Icon");
        muteIconImage = muteIcon != null ? muteIcon.GetComponent<Image>() : null;
        muteButton.onClick.AddListener(RaiseMute);

        codexButton = UIFactory.Button(t, "CodexButton", Loc.T(Loc.L.CodexTitle), UIFactory.L(1f, 1f, 1f, 0.07f),
            UIFactory.TextSoft, 11, 10f);
        UIFactory.PlaceRight((RectTransform)codexButton.transform, 216f, 12f, 54f, 32f);
        codexButton.onClick.AddListener(ShowCodex);

        pauseButton = UIFactory.IconButton(t, "Pause", "Art/UI/icon_pause", UIFactory.L(1f, 1f, 1f, 0.07f),
            UIFactory.TextSoft, 0f, 0f, 34f);
        UIFactory.PlaceRight((RectTransform)pauseButton.transform, 12f, 11f, 34f, 34f);
        pauseButton.onClick.AddListener(RaisePause);
    }

    private void BuildTransition()
    {
        transitionLayer = UIFactory.Node("Transition", root);
        UIFactory.Stretch(transitionLayer);
        transitionGroup = transitionLayer.gameObject.AddComponent<CanvasGroup>();
        transitionGroup.alpha = 0f;
        transitionGroup.blocksRaycasts = false;
        transitionLayer.gameObject.SetActive(false);

        Image backdrop = UIFactory.Solid(transitionLayer, "Backdrop", UIFactory.L(0.015f, 0.02f, 0.04f, 0.97f));
        UIFactory.Stretch(backdrop.rectTransform);

        transitionTitle = UIFactory.Text(transitionLayer, "Title", "", 42f, UIFactory.Gold,
            TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = transitionTitle.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.5f);
        tr.anchorMax = new Vector2(1f, 0.5f);
        tr.offsetMin = new Vector2(0f, 6f);
        tr.offsetMax = new Vector2(0f, 90f);

        transitionSub = UIFactory.Text(transitionLayer, "Sub", "", 15f, UIFactory.TextSoft, TextAlignmentOptions.Center);
        RectTransform sr = transitionSub.rectTransform;
        sr.anchorMin = new Vector2(0f, 0.5f);
        sr.anchorMax = new Vector2(1f, 0.5f);
        sr.offsetMin = new Vector2(0f, -44f);
        sr.offsetMax = new Vector2(0f, 4f);
    }

    // ------------------------------------------------------------ 转场

    public void ToBattle(int round, string enemyName, Action onBattleShown)
    {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(TransitionRoutine(Loc.T(Loc.L.RoundLabel) + " " + round, enemyName, true,
            onBattleShown));
    }

    public void ToPrep(string title, string sub, Action onPrepShown)
    {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(TransitionRoutine(title, sub, false, onPrepShown));
    }

    private IEnumerator TransitionRoutine(string titleText, string sub, bool toBattle, Action midAction)
    {
        transitionLayer.gameObject.SetActive(true);
        transitionTitle.text = titleText ?? "";
        transitionSub.text = sub ?? "";
        yield return Fade(0f, 1f, 0.16f);

        // 转到全黑那一帧才换界面，屏幕上永远不会闪空
        if (toBattle) { battle.Show(); prep.Hide(); Screen = PhaseScreen.Battle; }
        else { prep.Show(); battle.Hide(); Screen = PhaseScreen.Prep; }
        if (midAction != null) midAction();

        yield return new WaitForSecondsRealtime(0.06f);
        yield return Fade(1f, 0f, 0.2f);
        transitionLayer.gameObject.SetActive(false);
        transitionRoutine = null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            transitionGroup.alpha = Mathf.Lerp(from, to, UIFactory.Anim.Ease(Mathf.Clamp01(t / duration)));
            yield return null;
        }
        transitionGroup.alpha = to;
    }

    public void CancelTransition()
    {
        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = null;
        if (transitionLayer != null) transitionLayer.gameObject.SetActive(false);
    }

    public void ShowPrepImmediate()
    {
        CancelTransition();
        Screen = PhaseScreen.Prep;
        prep.Show();
        battle.Hide();
    }

    public void ShowBattleImmediate()
    {
        CancelTransition();
        Screen = PhaseScreen.Battle;
        battle.Show();
        prep.Hide();
    }

    // ------------------------------------------------------------ 标题

    public void ShowTitle(bool hasSave, int lastRound)
    {
        Screen = PhaseScreen.Title;
        title.Show(hasSave, lastRound);
        SetTopBarVisible(false);
        prep.Hide();
        battle.Hide();
    }

    public void HideTitle()
    {
        title.Hide();
        SetTopBarVisible(true);
        ShowPrepImmediate();
    }

    private void SetTopBarVisible(bool visible)
    {
        if (root == null) return;
        Transform bar = root.Find("TopBar");
        if (bar != null) bar.gameObject.SetActive(visible);
    }

    // ------------------------------------------------------------ 弹层

    private void BuildOverlay()
    {
        overlayDim = UIFactory.Solid(root, "Overlay", UIFactory.Dim);
        UIFactory.Stretch(overlayDim.rectTransform);
        overlayDim.raycastTarget = true;

        Image card = UIFactory.CardPanel(overlayDim.transform, "Card", UIFactory.PanelBg);
        RectTransform cardRt = card.rectTransform;
        cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(600f, 380f);

        overlayTitle = UIFactory.Text(cardRt, "Title", "", 26f, UIFactory.Gold, TextAlignmentOptions.Center,
            FontStyles.Bold);
        RectTransform tr = overlayTitle.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0.5f, 1f);
        tr.offsetMin = new Vector2(UIFactory.S5, -64f);
        tr.offsetMax = new Vector2(-UIFactory.S5, -20f);

        overlayBody = UIFactory.Paragraph(cardRt, "Body", "", 12.5f, UIFactory.TextSoft, TextAlignmentOptions.Top);
        RectTransform br = overlayBody.rectTransform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = new Vector2(UIFactory.S5, 146f);
        br.offsetMax = new Vector2(-UIFactory.S5, -70f);

        overlayStats = UIFactory.Text(cardRt, "Stats", "", 12f, UIFactory.TextMain, TextAlignmentOptions.Center);
        RectTransform st = overlayStats.rectTransform;
        st.anchorMin = new Vector2(0f, 0f);
        st.anchorMax = new Vector2(1f, 0f);
        st.pivot = new Vector2(0.5f, 0f);
        st.offsetMin = new Vector2(UIFactory.S5, 112f);
        st.offsetMax = new Vector2(-UIFactory.S5, 144f);

        overlayFooter = UIFactory.Text(cardRt, "Footer", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Center);
        RectTransform fr = overlayFooter.rectTransform;
        fr.anchorMin = new Vector2(0f, 0f);
        fr.anchorMax = new Vector2(1f, 0f);
        fr.pivot = new Vector2(0.5f, 0f);
        fr.offsetMin = new Vector2(UIFactory.S5, 88f);
        fr.offsetMax = new Vector2(-UIFactory.S5, 110f);

        overlaySecondary = UIFactory.Button(cardRt, "Secondary", "", UIFactory.L(1f, 1f, 1f, 0.09f),
            UIFactory.TextSoft, 14, 18f);
        RectTransform scr = (RectTransform)overlaySecondary.transform;
        scr.anchorMin = new Vector2(0f, 0f);
        scr.anchorMax = new Vector2(0.5f, 0f);
        scr.pivot = new Vector2(0.5f, 0f);
        scr.offsetMin = new Vector2(UIFactory.S5, UIFactory.S5);
        scr.offsetMax = new Vector2(-UIFactory.S2, 60f);
        overlaySecondaryLabel = overlaySecondary.GetComponentInChildren<TextMeshProUGUI>();
        overlaySecondary.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            RunOverlay(overlaySecondaryAction);
        });

        overlayPrimary = UIFactory.Button(cardRt, "Primary", "", UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f),
            15, 18f);
        RectTransform prc = (RectTransform)overlayPrimary.transform;
        prc.anchorMin = new Vector2(0f, 0f);
        prc.anchorMax = new Vector2(1f, 0f);
        prc.pivot = new Vector2(0.5f, 0f);
        prc.offsetMin = new Vector2(UIFactory.S5, UIFactory.S5);
        prc.offsetMax = new Vector2(-UIFactory.S5, 60f);
        overlayPrimaryLabel = overlayPrimary.GetComponentInChildren<TextMeshProUGUI>();
        overlayPrimary.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            RunOverlay(overlayPrimaryAction);
        });

        overlayDim.gameObject.SetActive(false);
    }

    private void RunOverlay(Action action)
    {
        Action copy = action;
        HideOverlay();
        if (copy != null) copy();
    }

    public void ShowOverlay(string titleText, string body, string buttonLabel, Action action)
    {
        ShowOverlay(titleText, body, "", buttonLabel, action, null, null, UIFactory.Gold);
    }

    public void ShowOverlay(string titleText, string body, string buttonLabel, Action action, Color accent)
    {
        ShowOverlay(titleText, body, "", buttonLabel, action, null, null, accent);
    }

    public void ShowOverlay(string titleText, string body, string footer, string buttonLabel, Action action,
        Color accent)
    {
        ShowOverlay(titleText, body, footer, buttonLabel, action, null, null, accent);
    }

    /// <summary>双按钮语义：secondary 为空时收掉左键，避免残留上一次绑定的回调。</summary>
    public void ShowOverlay(string titleText, string body, string footer, string primaryLabel, Action primaryAction,
        string secondaryLabel, Action secondaryAction, Color accent)
    {
        if (overlayDim == null) return;
        overlayTitle.text = titleText;
        overlayTitle.color = accent;
        overlayBody.text = body;
        overlayFooter.text = footer ?? "";
        overlayPrimaryLabel.text = primaryLabel;
        overlayPrimaryAction = primaryAction;
        overlaySecondaryAction = secondaryAction;

        bool two = !string.IsNullOrEmpty(secondaryLabel);
        overlaySecondary.gameObject.SetActive(two);
        RectTransform prc = (RectTransform)overlayPrimary.transform;
        if (two)
        {
            overlaySecondaryLabel.text = secondaryLabel;
            prc.anchorMin = new Vector2(0.5f, 0f);
            prc.offsetMin = new Vector2(UIFactory.S2, UIFactory.S5);
        }
        else
        {
            prc.anchorMin = new Vector2(0f, 0f);
            prc.offsetMin = new Vector2(UIFactory.S5, UIFactory.S5);
        }

        overlayDim.gameObject.SetActive(true);
        UIFocus.Select(overlayPrimary);
    }

    public void HideOverlay()
    {
        if (overlayDim == null) return;
        overlayDim.gameObject.SetActive(false);
        overlayPrimaryAction = null;
        overlaySecondaryAction = null;
    }

    public void SetOverlayStats(string dealt, string taken, string rounds)
    {
        overlayStats.text = Loc.T(Loc.L.DamageDealt) + " " + dealt + "　" +
                            Loc.T(Loc.L.DamageTaken) + " " + taken + "　" +
                            Loc.T(Loc.L.Rounds) + " " + rounds;
    }

    private void BuildPause()
    {
        Image dim = UIFactory.Solid(root, "PauseLayer", UIFactory.Dim);
        UIFactory.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        pauseLayer = dim.rectTransform;
        pauseLayer.gameObject.SetActive(false);

        Image card = UIFactory.CardPanel(pauseLayer, "Card", UIFactory.PanelBg);
        RectTransform cardRt = card.rectTransform;
        cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(420f, 470f);

        TextMeshProUGUI title = UIFactory.Text(cardRt, "Title", Loc.T(Loc.L.PauseTitle), 24f, UIFactory.Gold,
            TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform tr = title.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0.5f, 1f);
        tr.offsetMin = new Vector2(0f, -58f);
        tr.offsetMax = new Vector2(0f, -18f);

        RectTransform buttons = UIFactory.Node("Buttons", cardRt);
        buttons.anchorMin = new Vector2(0f, 1f);
        buttons.anchorMax = new Vector2(1f, 1f);
        buttons.pivot = new Vector2(0.5f, 1f);
        buttons.offsetMin = new Vector2(UIFactory.S5, -352f);
        buttons.offsetMax = new Vector2(-UIFactory.S5, -66f);

        PauseButton(buttons, 0, Loc.T(Loc.L.PauseResume), UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f),
            RaisePause);
        pauseRestart = PauseButton(buttons, 1, Loc.T(Loc.L.PauseRestart), UIFactory.L(1f, 1f, 1f, 0.08f),
            UIFactory.TextSoft, OnRestartPressed);
        pauseRestartLabel = pauseRestart.GetComponentInChildren<TextMeshProUGUI>();
        PauseButton(buttons, 2, Loc.T(Loc.L.PauseHelp), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { HidePauseForModal(); HelpClicked?.Invoke(); });
        PauseButton(buttons, 3, Loc.T(Loc.L.PauseCodex), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { HidePauseForModal(); ShowCodex(); });
        PauseButton(buttons, 4, Loc.T(Loc.L.PauseQuit), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            RaiseQuitToMenu);
        PauseButton(buttons, 5, Loc.T(Loc.L.SettingsTitle), UIFactory.L(1f, 1f, 1f, 0.08f), UIFactory.TextSoft,
            () => { HidePauseForModal(); ShowSettings(); });

        pauseRecords = UIFactory.Paragraph(cardRt, "Records", "", 11f, UIFactory.TextFaint, TextAlignmentOptions.Top);
        RectTransform rr = pauseRecords.rectTransform;
        rr.anchorMin = new Vector2(0f, 0f);
        rr.anchorMax = new Vector2(1f, 0f);
        rr.pivot = new Vector2(0.5f, 0f);
        rr.offsetMin = new Vector2(UIFactory.S5, 74f);
        rr.offsetMax = new Vector2(-UIFactory.S5, 128f);

        Image volumeIcon = UIFactory.Icon(cardRt, "VolIcon", Resources.Load<Sprite>("Art/UI/icon_sound"),
            UIFactory.TextFaint);
        RectTransform vr = volumeIcon.rectTransform;
        vr.anchorMin = vr.anchorMax = new Vector2(0f, 0f);
        vr.pivot = new Vector2(0f, 0f);
        vr.anchoredPosition = new Vector2(UIFactory.S5, 30f);
        vr.sizeDelta = new Vector2(16f, 16f);

        Slider slider = UIFactory.Slider(cardRt, "Volume", UIFactory.Gold, UIFactory.S5 + 24f, 28f,
            420f - UIFactory.S5 * 2f - 24f, 18f, GameAudio.Volume);
        slider.onValueChanged.AddListener(SetVolume);
    }

    private Button PauseButton(RectTransform parent, int index, string label, Color bg, Color fg, Action action)
    {
        Button b = UIFactory.Button(parent, "P" + index, label, bg, fg, 13, 16f);
        RectTransform rt = (RectTransform)b.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, 0f);
        rt.offsetMax = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 36f);
        rt.anchoredPosition = new Vector2(0f, -index * 44f);
        b.onClick.AddListener(() => { GameAudio.Play(Sfx.Click, 0.8f); action(); });
        return b;
    }

    private void HidePauseForModal() { pauseLayer.gameObject.SetActive(false); }
    private void RaiseQuitToMenu() { pauseLayer.gameObject.SetActive(false); QuitToMenuClicked?.Invoke(); }

    /// <summary>重开要点两次：手滑一下不会把整局背包清掉。</summary>
    private void OnRestartPressed()
    {
        if (!restartArmed)
        {
            restartArmed = true;
            if (pauseRestartLabel != null) pauseRestartLabel.text = Loc.T(Loc.L.PauseRestartConfirm);
            return;
        }
        restartArmed = false;
        if (pauseRestartLabel != null) pauseRestartLabel.text = Loc.T(Loc.L.PauseRestart);
        pauseLayer.gameObject.SetActive(false);
        RestartClicked?.Invoke();
    }

    public void SetPaused(bool paused)
    {
        if (pauseLayer != null) pauseLayer.gameObject.SetActive(paused);
        if (paused)
        {
            restartArmed = false;
            if (pauseRestartLabel != null) pauseRestartLabel.text = Loc.T(Loc.L.PauseRestart);
            UIFocus.Select(pauseRestart);
        }
    }

    public void SetRecords(string text) { if (pauseRecords != null) pauseRecords.text = text; }

    // ------------------------------------------------------------ Toast

    private void BuildToast()
    {
        toastRoot = UIFactory.Node("Toast", root);
        UIFactory.Stretch(toastRoot);
        toastRoot.gameObject.SetActive(false);
        toastGroup = toastRoot.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;

        Image pill = UIFactory.Pill(toastRoot, "Pill", UIFactory.A(UIFactory.PanelDeep, 0.96f));
        RectTransform pr = pill.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, 96f);
        pr.sizeDelta = new Vector2(460f, 38f);
        UIFactory.AddStroke(pill, UIFactory.LineStrong);

        toastLabel = UIFactory.Text(pill.transform, "Label", "", 12f, UIFactory.TextMain, TextAlignmentOptions.Center);
        UIFactory.Stretch(toastLabel.rectTransform);
        toastLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
        toastLabel.margin = new Vector4(UIFactory.S4, 0f, UIFactory.S4, 0f);
        toastLabel.overflowMode = TextOverflowModes.Ellipsis;
    }

    public void Toast(string message)
    {
        if (toastRoot == null || string.IsNullOrEmpty(message)) return;
        toastLabel.text = message;
        toastRoot.gameObject.SetActive(true);
        toastUntil = Time.unscaledTime + 2.4f;
        UIFactory.Anim.Fade(toastGroup, 1f, 0.12f);
    }

    private void Update()
    {
        if (toastRoot != null && toastRoot.gameObject.activeSelf && Time.unscaledTime > toastUntil)
        {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, Time.unscaledDeltaTime * 4f);
            if (toastGroup.alpha <= 0.01f) toastRoot.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------ 设置 / 图鉴 / 帮助

    public void ShowSettings()
    {
        if (settings != null) settings.Show(GameSettings.Current);
    }

    public void HideSettings() { if (settings != null) settings.Hide(); }

    /// <summary>设置改动后把音量真正推到音频层。</summary>
    public void ApplySettings()
    {
        GameSettings s = GameSettings.Current;
        GameAudio.Volume = s.masterVolume;
        GameAudio.SfxVolume = s.sfxVolume;
        GameMusic.Volume = s.musicVolume;
    }

    public void SyncVolumeFromAudio() { }
    public void SetMusicMuted(bool muted) { GameMusic.Muted = muted; }

    public void SetVolume(float value)
    {
        GameAudio.Volume = value;
        GameSettings.Current.masterVolume = value;
        GameSettings.Current.Save();
        SettingsChanged?.Invoke();
    }

    public void ShowCodex() { if (codexPanel != null) codexPanel.Show(); }
    public void HideCodex() { if (codexPanel != null) codexPanel.Close(); }

    public void ShowHelp(string title, string body, string label = null, string footer = "")
    {
        if (helpPanel != null) helpPanel.Show(title, body, label, footer);
    }

    public void HideHelp() { if (helpPanel != null) helpPanel.Close(); }

    public void ShowChoices(string title, string body, IList<int> ids)
    {
        if (choiceOverlay != null) choiceOverlay.Show(title, body, ids);
    }

    public void HideChoices() { if (choiceOverlay != null) choiceOverlay.Hide(); }

    public void SetSkipVisible(bool visible)
    {
        skipArmed = visible;
        if (battle != null) battle.SetSkipInteractable(visible);
    }

    private void OnHelpClosed() { }
    private void OnChoiceMade(int index) { }

    // ------------------------------------------------------------ 顶栏数据

    public void SetRound(int current, int total)
    {
        for (int i = 0; i < roundDots.Count; i++)
            roundDots[i].color = i < current - 1 ? UIFactory.Gold
                : i == current - 1 ? UIFactory.Lit(UIFactory.Gold, 0.35f)
                : UIFactory.L(1f, 1f, 1f, 0.10f);
        if (roundLabel != null) roundLabel.text = Loc.T(Loc.L.RoundOf, current, total);
    }

    public void SetGold(int gold)
    {
        if (goldText != null) goldText.text = gold.ToString();
        if (goldPill != null) UIFactory.Anim.Punch(goldPill, 0.09f, 0.16f);
    }

    public void SetPhase(string text, Color color) { SetHeaderHint(text); }
    public void SetHeaderHint(string text) { if (headerHint != null) headerHint.text = text; }

    public void SetBattleStatus(string text) { if (prep != null) prep.SetBattleStatus(text); }

    public void SetBattleButton(string label, bool interactable)
    {
        if (prep != null) prep.SetBattleButton(label, interactable);
    }

    public void SetSpeedLabel(int speed)
    {
        if (speedLabel != null) speedLabel.text = speed + "×";
    }

    public void SetMuted(bool muted)
    {
        if (muteIconImage != null) muteIconImage.color = muted ? UIFactory.Red : UIFactory.TextSoft;
        GameMusic.Muted = muted;
    }

    public void SetTidyEnabled(bool enabled) { if (prep != null) prep.SetTidyEnabled(enabled); }

    public void RefreshCharacter(Character c)
    {
        if (prep == null || c == null) return;
        if (c.IsPlayer) prep.RefreshPlayer(c); else prep.RefreshEnemy(c);
        if (battle != null) battle.RefreshAll();
    }

    public void RefreshAll()
    {
        if (prep != null) { prep.ShowDefaultTooltip(); prep.ClearLog(); }
    }

    /// <summary>战斗界面的引用接线（角色 + CombatManager）。</summary>
    public void SetReferences(Character playerCharacter, Character enemyCharacter, CombatManager combatManager,
        BackpackGridView playerGridView, BackpackGridView enemyGridView)
    {
        if (battle != null) battle.SetReferences(playerCharacter, enemyCharacter, combatManager);
    }

    public void ConfigurePlayerGrid(InventoryGrid grid) { if (prep != null) prep.ConfigurePlayerGrid(grid); }
    public void ConfigureEnemyGrid(InventoryGrid grid) { if (prep != null) prep.ConfigureEnemyGrid(grid); }
    public void RefreshPower() { }
    public void ClearLog() { if (prep != null) prep.ClearLog(); }
    public void AddLog(string line) { if (prep != null) prep.AddLog(line); }

    public void ShowItemTooltip(Item item)
    {
        if (prep != null) prep.ShowItemTooltip(item, PlayerGrid != null ? PlayerGrid.Model : null);
    }

    public void ShowDataTooltip(ItemData d, int stack) { if (prep != null) prep.ShowDataTooltip(d, stack); }
    public void ShowDefaultTooltip() { if (prep != null) prep.ShowDefaultTooltip(); }

    public void FloatDamage(bool onPlayerSide, float amount, bool crit)
    {
        if (battle != null && GameSettings.Current.damageNumbers) battle.FloatDamage(onPlayerSide, amount, crit);
    }

    public void FloatText(bool onPlayerSide, string text, Color color)
    {
        if (battle != null) battle.FloatText(onPlayerSide, text, color);
    }

    public void FlashSide(bool onPlayerSide, bool crit)
    {
        if (battle != null && GameSettings.Current.screenShake) battle.Shake(onPlayerSide, crit);
    }

    public void FocusPrimary() { if (prep != null) prep.FocusDefault(); }

    public void RebuildTexts()
    {
        if (title != null) title.RebuildTexts();
        if (prep != null) prep.RebuildTexts();
        if (battle != null) battle.RebuildTexts();
        if (codexPanel != null) codexPanel.RebuildTexts();
        if (helpPanel != null) helpPanel.RebuildTexts();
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
    private void RaiseQuit() { QuitToMenuClicked?.Invoke(); }

    private void OnPlayerItemHover(Item item, bool enter)
    {
        if (enter) ShowItemTooltip(item); else ShowDefaultTooltip();
    }

    private void OnEnemyItemHover(Item item, bool enter)
    {
        if (!enter) { ShowDefaultTooltip(); return; }
        if (prep != null && EnemyGrid != null) prep.ShowItemTooltip(item, EnemyGrid.Model);
    }

    private void OnShopHover(ItemData data, bool enter)
    {
        if (!enter) { ShowDefaultTooltip(); return; }
        ShowDataTooltip(data, 1);
    }
}

public enum PhaseScreen { Title = 0, Prep = 1, Battle = 2 }
