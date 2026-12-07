using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// UI 设计系统与布局原语。
/// 三层高度（底/面/浮）+ 8px 间距栅格 + 一档圆角 + 一套字阶，是整块界面的唯一来源。
/// 所有容器走锚点 + 边距，因此在 1280×720 到 3440×1440 之间都能铺开。
/// </summary>
public static class UIFactory
{
    // ---------------------------------------------------------------- 间距 / 圆角 / 字阶

    public const float S1 = 4f, S2 = 8f, S3 = 12f, S4 = 16f, S5 = 24f, S6 = 32f, S7 = 48f;
    public const float Radius = 6f;

    /// <summary>字阶。正文 13，次级 11.5，标题 18/24/32。</summary>
    public const float F_Caption = 11f;
    public const float F_Body = 13f;
    public const float F_BodyLg = 15f;
    public const float F_Title = 18f;
    public const float F_Head = 24f;
    public const float F_Display = 34f;
    /// <summary>小字号正文的可读底线（WCAG AA 对 4.5:1 的要求覆盖到 18.66px 以下）。</summary>
    public const float F_MinReadable = 11f;

    // ---------------------------------------------------------------- 色板

    /// <summary>最底：场景压在后面的那层。</summary>
    public static readonly Color Void = L(0.039f, 0.047f, 0.071f, 1f);
    /// <summary>面板底。</summary>
    public static readonly Color PanelBg = L(0.071f, 0.086f, 0.126f, 0.97f);
    public static readonly Color PanelBgSoft = L(0.090f, 0.110f, 0.161f, 0.95f);
    /// <summary>更沉的一层：日志、商店背槽。</summary>
    public static readonly Color PanelDeep = L(0.047f, 0.059f, 0.090f, 0.92f);
    /// <summary>浮起的一层：卡片、可交互块。</summary>
    public static readonly Color Card = L(0.106f, 0.129f, 0.184f, 1f);
    public static readonly Color CardHover = L(0.133f, 0.161f, 0.227f, 1f);
    /// <summary>所有模态遮罩统一这一档。</summary>
    public static readonly Color Dim = L(0.008f, 0.012f, 0.024f, 0.78f);
    public static readonly Color Scrim = L(0.008f, 0.012f, 0.024f, 0.52f);
    public static readonly Color PanelHeader = L(0.114f, 0.141f, 0.200f, 0.98f);
    public static readonly Color Sunken = L(0f, 0f, 0f, 0.28f);
    public static readonly Color Line = L(1f, 1f, 1f, 0.08f);
    public static readonly Color LineStrong = L(1f, 1f, 1f, 0.16f);

    public static readonly Color TextMain = L(0.941f, 0.953f, 0.980f, 1f);   // 13.1:1 on PanelBg
    public static readonly Color TextSoft = L(0.792f, 0.827f, 0.886f, 1f);   // 9.4:1
    public static readonly Color TextMuted = L(0.639f, 0.682f, 0.769f, 1f);  // 6.6:1
    /// <summary>次级提示文字，仍要过小字号 4.5:1。</summary>
    public static readonly Color TextFaint = L(0.549f, 0.596f, 0.686f, 1f);  // 4.6:1

    public static readonly Color Gold = L(0.961f, 0.729f, 0.180f, 1f);
    public static readonly Color GoldDim = L(0.686f, 0.506f, 0.125f, 1f);
    public static readonly Color Green = L(0.310f, 0.878f, 0.565f, 1f);
    public static readonly Color Red = L(1f, 0.455f, 0.455f, 1f);
    public static readonly Color RedDim = L(0.616f, 0.235f, 0.263f, 1f);
    public static readonly Color Blue = L(0.325f, 0.659f, 1f, 1f);
    public static readonly Color Violet = L(0.667f, 0.451f, 1f, 1f);

    public static readonly Color BuyReadyBg = L(0.145f, 0.451f, 0.286f, 1f);  // 5.6:1 白字
    public static readonly Color BuyReadyFg = L(1f, 1f, 1f, 1f);
    public static readonly Color BuyPoorBg = L(0.114f, 0.263f, 0.184f, 1f);
    public static readonly Color BuyPoorFg = L(0.749f, 0.827f, 0.769f, 1f);
    public static readonly Color BuyLockedBg = L(0.129f, 0.149f, 0.200f, 1f);
    public static readonly Color BuyLockedFg = L(0.706f, 0.741f, 0.812f, 1f);
    public static readonly Color BuySoldBg = L(0.110f, 0.129f, 0.176f, 1f);
    public static readonly Color BuySoldFg = L(0.612f, 0.651f, 0.729f, 1f);
    public static readonly Color BadgeBg = L(0.035f, 0.055f, 0.043f, 0.96f);

    public const string HexGreen = "#4FE090";
    public const string HexGold = "#F5B92E";
    public const string HexRed = "#FF7474";
    public const string HexBlue = "#53A8FF";
    public const string HexMuted = "#A3AEC4";
    public const string HexFaint = "#8C97AC";
    public const string HexViolet = "#AA73FF";

    public static Color L(float r, float g, float b, float a = 1f) { return new Color(r, g, b, a); }
    public static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }
    public static Color Lit(Color c, float t) { return Color.Lerp(c, Color.white, t); }

    /// <summary>WCAG 相对亮度对比。UI 配色靠它在构建期自检，不靠肉眼。</summary>
    public static float Contrast(Color a, Color b)
    {
        float la = RelativeLuminance(a), lb = RelativeLuminance(b);
        if (la < lb) { float t = la; la = lb; lb = t; }
        return (la + 0.05f) / (lb + 0.05f);
    }

    private static float RelativeLuminance(Color c)
    {
        return 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);
    }

    private static float Channel(float v)
    {
        return v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
    }

    // ---------------------------------------------------------------- 资源

    private static TMP_FontAsset font;

    public static TMP_FontAsset Font
    {
        get
        {
            if (font == null)
            {
                font = Resources.Load<TMP_FontAsset>("Fonts/GameFont SDF");
                if (font == null) font = TMP_Settings.defaultFontAsset;
            }
            return font;
        }
    }

    private static Sprite _panel, _panelSm, _pill, _slot, _circle, _white, _bg;

    public static Sprite PanelSprite { get { if (_panel == null) _panel = Load("Art/UI/ui_panel"); return _panel; } }
    public static Sprite PanelSmSprite { get { if (_panelSm == null) _panelSm = Load("Art/UI/ui_panel_sm"); return _panelSm; } }
    public static Sprite PillSprite { get { if (_pill == null) _pill = Load("Art/UI/ui_pill"); return _pill; } }
    public static Sprite SlotSprite { get { if (_slot == null) _slot = Load("Art/UI/ui_slot"); return _slot; } }
    public static Sprite CircleSprite { get { if (_circle == null) _circle = Load("Art/UI/ui_circle"); return _circle; } }
    public static Sprite WhiteSprite { get { if (_white == null) _white = Load("Art/UI/ui_white"); return _white; } }
    public static Sprite BgSprite { get { if (_bg == null) _bg = Load("Art/UI/bg"); return _bg; } }

    private static readonly string[] StatIconNames = { "stat_attack", "stat_defense", "stat_health", "stat_crit", "stat_dodge", "stat_speed" };
    private static readonly Sprite[] StatIcons = new Sprite[6];

    public static Sprite StatIcon(int index)
    {
        if (index < 0 || index >= StatIcons.Length) return null;
        if (StatIcons[index] == null) StatIcons[index] = Load("Art/UI/" + StatIconNames[index]);
        return StatIcons[index];
    }

    private static Sprite Load(string path)
    {
        Sprite s = Resources.Load<Sprite>(path);
        if (s == null) Debug.LogWarning("[UIFactory] 缺少精灵: " + path);
        return s;
    }


    public static Color RarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Uncommon: return Green;
            case ItemRarity.Rare: return Blue;
            case ItemRarity.Epic: return Violet;
            case ItemRarity.Legendary: return Gold;
            default: return L(0.667f, 0.706f, 0.780f);
        }
    }

    public static string RarityName(ItemRarity rarity) { return Loc.T(Loc.L.RarityCommon + (int)rarity); }

    // ---------------------------------------------------------------- 布局

    public static RectTransform Node(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(100f, 100f);
        return rt;
    }

    public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static RectTransform PlaceRight(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static RectTransform PlaceCenter(RectTransform rt, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>居中并按需偏移（模态框的常用摆法）。</summary>
    public static RectTransform CenterAt(RectTransform rt, float w, float h, float dx = 0f, float dy = 0f)
    {
        PlaceCenter(rt, w, h);
        rt.anchoredPosition = new Vector2(dx, dy);
        return rt;
    }

    /// <summary>铺满父级（等价于 FillRegion 的四边全 0）。</summary>
    public static RectTransform Fill(RectTransform rt) { return FillRegion(rt, 0f, 0f, 0f, 0f); }

    /// <summary>水平拉伸并留边距，垂直固定高度（顶部为基准）。</summary>
    public static RectTransform StretchX(RectTransform rt, float left, float right, float top, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        Vector2 min = rt.offsetMin, max = rt.offsetMax;
        min.x = left; max.x = -right;
        min.y = -top - h; max.y = -top;
        rt.offsetMin = min; rt.offsetMax = max;
        return rt;
    }

    /// <summary>铺满父级并留四边距（负 t 表示越过顶部）。</summary>
    public static RectTransform FillRegion(RectTransform rt, float left, float top, float right, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    public static RectTransform InsetTop(RectTransform rt, float left, float right, float top, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - h);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }



    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // ---------------------------------------------------------------- 图元

    public static Image Image(Transform parent, string name, Sprite sprite, Color color, bool sliced = true)
    {
        RectTransform rt = Node(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        img.raycastTarget = false;
        return img;
    }

    public static Image Panel(Transform parent, string name, Color color) { return Image(parent, name, PanelSprite, color); }
    public static Image Solid(Transform parent, string name, Color color) { return Image(parent, name, WhiteSprite, color, false); }
    public static Image PanelSm(Transform parent, string name, Color color) { return Image(parent, name, PanelSmSprite, color); }
    public static Image Circle(Transform parent, string name, Color color) { return Image(parent, name, CircleSprite, color, false); }
    public static Image Pill(Transform parent, string name, Color color) { return Image(parent, name, PillSprite, color); }

    /// <summary>浮起的面板：面板底 + 1px 内描边 + 落影，是整个界面「有层次」的来源。</summary>
    public static Image CardPanel(Transform parent, string name, Color fill)
    {
        Image img = Panel(parent, name, fill);
        AddStroke(img, Line);
        AddShadow(img);
        return img;
    }

    /// <summary>贴一层内描边（不是外描边，不会改变布局尺寸）。幂等：重复调用只改颜色。</summary>
    public static void AddStroke(Graphic target, Color color)
    {
        if (target == null) return;
        Outline o = null;
        Outline[] all = target.GetComponents<Outline>();
        if (all.Length > 0) o = all[0];
        if (o == null) o = target.gameObject.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(1f, -1f);
        o.useGraphicAlpha = true;
    }

    /// <summary>柔光落影，压出高度差。幂等：重复调用只改浓度。</summary>
    public static void AddShadow(Graphic target, float alpha = 0.5f)
    {
        if (target == null) return;
        Shadow s = null;
        Shadow[] all = target.GetComponents<Shadow>();
        for (int i = 0; i < all.Length; i++)
            if (all[i].GetType() == typeof(Shadow)) { s = all[i]; break; }
        if (s == null) s = target.gameObject.AddComponent<Shadow>();
        s.effectColor = L(0f, 0f, 0f, alpha);
        s.effectDistance = new Vector2(0f, -3f);
        s.useGraphicAlpha = true;
    }


    public static Image Divider(Transform parent, string name, float y, float inset = S4, Color? color = null)
    {
        Image img = Solid(parent, name, color.HasValue ? color.Value : Line);
        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(inset, -y - 1f);
        rt.offsetMax = new Vector2(-inset, -y);
        return img;
    }

    public static Image AccentBar(Transform parent, string name, Color color, float x, float y, float h, float w = 3f)
    {
        Image img = Solid(parent, name, color);
        img.type = UnityEngine.UI.Image.Type.Simple;
        Place(img.rectTransform, x, y, w, h);
        return img;
    }

    // ---------------------------------------------------------------- 文字

    public static TextMeshProUGUI Text(Transform parent, string name, string content, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
    {
        RectTransform rt = Node(name, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = Font;
        t.text = content;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.margin = Vector4.zero;
        t.richText = true;
        return t;
    }

    public static TextMeshProUGUI Paragraph(Transform parent, string name, string content, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.TopLeft, float lineSpacing = 3f)
    {
        TextMeshProUGUI t = Text(parent, name, content, size, color, align);
        t.enableWordWrapping = true;
        t.lineSpacing = lineSpacing;
        return t;
    }

    /// <summary>文字投影：压在亮色物品图与场景上也能读清。</summary>
    public static void AddTextShadow(TextMeshProUGUI t, float alpha = 0.75f)
    {
        if (t == null) return;
        Shadow shadow = t.gameObject.AddComponent<Shadow>();
        shadow.effectColor = L(0f, 0f, 0f, alpha);
        shadow.effectDistance = new Vector2(1f, -2f);
        shadow.useGraphicAlpha = true;
    }

    /// <summary>小节标题：大写化 + 次级色 + 可选右侧说明。整屏统一靠它分节。</summary>
    public static TextMeshProUGUI SectionTitle(Transform parent, string name, string label, float y, string right = null)
    {
        TextMeshProUGUI t = Text(parent, name, label, F_Caption, TextFaint, TextAlignmentOptions.Left, FontStyles.Bold);
        Place(t.rectTransform, S4, y, 220f, 16f);
        t.verticalAlignment = VerticalAlignmentOptions.Middle;
        if (!string.IsNullOrEmpty(right))
        {
            TextMeshProUGUI r = Text(parent, name + "Right", right, F_Caption, TextFaint, TextAlignmentOptions.Right);
            PlaceRight(r.rectTransform, S4, y, 220f, 16f);
            r.verticalAlignment = VerticalAlignmentOptions.Middle;
            r.overflowMode = TextOverflowModes.Ellipsis;
        }
        return t;
    }

    // ---------------------------------------------------------------- 交互控件

    /// <summary>
    /// 通用按钮。状态由 Animator 之外的代码统一给：normal / hover / pressed / selected / disabled。
    /// <paramref name="radius"/> 只有两档：≤16 走 6px 圆角，&gt;16 走胶囊。
    /// </summary>
    public static Button Button(Transform parent, string name, string label, Color bg, Color labelColor,
        int fontSize = 22, float radius = 0f)
    {
        RectTransform rt = Node(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = radius > 16f ? PillSprite : PanelSmSprite;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.color = bg;
        img.raycastTarget = true;

        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = L(1.18f, 1.18f, 1.18f, 1f);
        cb.pressedColor = L(0.86f, 0.86f, 0.86f, 1f);
        cb.selectedColor = L(1.10f, 1.06f, 0.92f, 1f);
        cb.disabledColor = L(1f, 1f, 1f, 0.34f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.transition = Selectable.Transition.ColorTint;

        TextMeshProUGUI t = Text(rt, name + "Label", label, fontSize, labelColor, TextAlignmentOptions.Center, FontStyles.Bold);
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.margin = new Vector4(S2, 0f, S2, 0f);
        Stretch(t.rectTransform);
        return b;
    }

    public static Button IconButton(Transform parent, string name, string iconPath, Color bg, Color iconColor,
        float x, float y, float size)
    {
        Button b = Button(parent, name, "", bg, iconColor, 12);
        Place((RectTransform)b.transform, x, y, size, size);
        Image ico = Image(b.transform, "Icon", Resources.Load<Sprite>(iconPath), iconColor, false);
        ico.type = UnityEngine.UI.Image.Type.Simple;
        ico.preserveAspect = true;
        float pad = size * 0.28f;
        PlaceCenter(ico.rectTransform, size - pad * 2f, size - pad * 2f);
        return b;
    }

    /// <summary>建文字并一次摆好位置（默认垂直居中），替代「创建 + Place + 设对齐」三行。</summary>
    public static TextMeshProUGUI Label(Transform parent, string name, string content, float size, Color color,
        float x, float y, float w, float h, TextAlignmentOptions align = TextAlignmentOptions.Left,
        FontStyles style = FontStyles.Normal, bool middle = true)
    {
        TextMeshProUGUI t = Text(parent, name, content, size, color, align, style);
        Place(t.rectTransform, x, y, w, h);
        if (middle) t.verticalAlignment = VerticalAlignmentOptions.Middle;
        return t;
    }

    /// <summary>建图标并一次摆好位置。</summary>
    public static Image IconAt(Transform parent, string name, Sprite sprite, Color color, float x, float y, float w, float h)
    {
        Image img = Icon(parent, name, sprite, color);
        Place(img.rectTransform, x, y, w, h);
        return img;
    }

    /// <summary>建按钮并一次摆好位置。</summary>
    public static Button Btn(Transform parent, string name, string label, Color bg, Color labelColor,
        float x, float y, float w, float h, int fontSize = 22, float radius = 0f)
    {
        Button b = Button(parent, name, label, bg, labelColor, fontSize, radius);
        Place((RectTransform)b.transform, x, y, w, h);
        return b;
    }

    public static Image Icon(Transform parent, string name, Sprite sprite, Color color)
    {
        Image img = Image(parent, name, sprite, color, false);
        img.type = UnityEngine.UI.Image.Type.Simple;
        img.preserveAspect = true;
        return img;
    }


    /// <summary>整行可点的开关。</summary>
    public static Toggle ToggleRow(Transform parent, string name, string label, bool value,
        float y, Action<bool> onChanged)
    {
        RectTransform row = Node(name, parent);
        InsetTop(row, S4, S4, y, 32f);

        Toggle tg = row.gameObject.AddComponent<Toggle>();
        Image track = PanelSm(row, "Track", value ? A(Green, 0.35f) : L(1f, 1f, 1f, 0.10f));
        PlaceRight(track.rectTransform, 0f, 4f, 44f, 24f);
        Image knob = Circle(track.transform, "Knob", value ? Green : TextMuted);
        Place(knob.rectTransform, value ? 22f : 3f, 3f, 18f, 18f);

        TextMeshProUGUI t = Text(row, "Label", label, F_Body, TextSoft);
        Place(t.rectTransform, 0f, 0f, 420f, 32f);
        t.verticalAlignment = VerticalAlignmentOptions.Middle;

        tg.targetGraphic = track;
        tg.graphic = knob;
        tg.isOn = value;
        tg.onValueChanged.AddListener(v =>
        {
            track.color = v ? A(Green, 0.35f) : L(1f, 1f, 1f, 0.10f);
            knob.color = v ? Green : TextMuted;
            Anim.SlideTo(knob.rectTransform, new Vector2(v ? 22f : 3f, 3f), 0.12f);
            GameAudio.Play(Sfx.Click, 0.6f);
            if (onChanged != null) onChanged(v);
        });
        return tg;
    }


    /// <summary>带标签与读数的滑条行。</summary>
    public static Slider SliderRow(Transform parent, string name, string label, float y,
        float value, Action<float> onChanged)
    {
        RectTransform row = Node(name, parent);
        InsetTop(row, S4, S4, y, 44f);

        TextMeshProUGUI t = Text(row, "Label", label, F_Body, TextSoft);
        Place(t.rectTransform, 0f, 0f, 300f, 18f);
        t.verticalAlignment = VerticalAlignmentOptions.Middle;

        TextMeshProUGUI readout = Text(row, "Value", Mathf.RoundToInt(value * 100f) + "%", F_Caption, TextFaint,
            TextAlignmentOptions.Right);
        PlaceRight(readout.rectTransform, 0f, 1f, 60f, 16f);
        readout.verticalAlignment = VerticalAlignmentOptions.Middle;

        Slider s = Slider(row, "Slider", Gold, 0f, 22f, 420f, 18f, value);
        s.onValueChanged.AddListener(v =>
        {
            readout.text = Mathf.RoundToInt(v * 100f) + "%";
            if (onChanged != null) onChanged(v);
        });
        return s;
    }

    public class StatCell
    {
        public Image Root;
        public Image Icon;
        public TextMeshProUGUI Label;
        public TextMeshProUGUI Value;
    }

    public static StatCell StatPill(Transform parent, string name, string label, Color dotColor,
        Sprite icon, float x, float y, float w, float h)
    {
        StatCell cell = new StatCell();
        Image bg = PanelSm(parent, name, L(1f, 1f, 1f, 0.055f));
        Place(bg.rectTransform, x, y, w, h);
        cell.Root = bg;

        if (icon != null)
        {
            Image ico = Icon(bg.rectTransform, "Icon", icon, dotColor);
            Place(ico.rectTransform, S2 + 1f, (h - 15f) * 0.5f, 15f, 15f);
            cell.Icon = ico;
        }
        else
        {
            Image dot = Circle(bg.rectTransform, "Dot", dotColor);
            Place(dot.rectTransform, S2 + 1f, (h - 10f) * 0.5f, 10f, 10f);
        }

        cell.Label = Text(bg.rectTransform, "Label", label, 11.5f, TextMuted);
        Place(cell.Label.rectTransform, 27f, 0f, 48f, h);
        cell.Label.verticalAlignment = VerticalAlignmentOptions.Middle;

        cell.Value = Text(bg.rectTransform, "Value", "-", 14f, TextMain, TextAlignmentOptions.Right, FontStyles.Bold);
        Place(cell.Value.rectTransform, 27f, 0f, w - 37f, h);
        cell.Value.verticalAlignment = VerticalAlignmentOptions.Middle;
        return cell;
    }

    /// <summary>进度条：血条 / 体力 / 战力共用。fillAmount 只有 Filled 才生效。</summary>
    public static Image Bar(Transform parent, string name, Color fillColor, float x, float y, float w, float h,
        out TextMeshProUGUI valueLabel)
    {
        Image bg = Image(parent, name, PanelSmSprite, L(0f, 0f, 0f, 0.46f));
        Place(bg.rectTransform, x, y, w, h);

        Image fill = Solid(bg.rectTransform, "Fill", fillColor);
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        RectTransform frt = fill.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(2f, 2f);
        frt.offsetMax = new Vector2(-2f, -2f);
        fill.fillAmount = 1f;

        valueLabel = Text(bg.rectTransform, "Value", "", 13f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(valueLabel.rectTransform);
        valueLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
        AddTextShadow(valueLabel, 0.8f);

        bg.gameObject.AddComponent<RectMask2D>();
        return fill;
    }

    public static Slider Slider(Transform parent, string name, Color fillColor,
        float x, float y, float w, float h, float value)
    {
        RectTransform rt = Node(name, parent);
        Place(rt, x, y, w, h);

        UnityEngine.UI.Slider slider = rt.gameObject.AddComponent<UnityEngine.UI.Slider>();
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;

        Image track = PanelSm(rt, "Track", L(0f, 0f, 0f, 0.46f));
        Place(track.rectTransform, 0f, h * 0.5f - 4f, w, 8f);

        RectTransform fillArea = Node("FillArea", rt);
        Place(fillArea, 7f, h * 0.5f - 3f, w - 14f, 6f);
        Image fill = Solid(fillArea, "Fill", fillColor);
        Stretch(fill.rectTransform);

        RectTransform handleArea = Node("HandleSlideArea", rt);
        Place(handleArea, 8f, 0f, w - 16f, h);
        Image handle = Circle(handleArea, "Handle", Color.white);
        handle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        handle.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        handle.rectTransform.sizeDelta = new Vector2(18f, 18f);

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = Mathf.Clamp01(value);
        return slider;
    }

    public static Button ChoiceButton(Transform parent, string name, string title, string desc,
        Color accent, float x, float y, float w, float h)
    {
        Button b = Button(parent, name, "", L(1f, 1f, 1f, 0.10f), TextMain, 12);
        Place((RectTransform)b.transform, x, y, w, h);
        Image bar = Solid(b.transform, "Accent", accent);
        Place(bar.rectTransform, 0f, 0f, 4f, h);

        TextMeshProUGUI heading = Text(b.transform, "Heading", title, F_Title, accent, TextAlignmentOptions.Left, FontStyles.Bold);
        Place(heading.rectTransform, S4 + 2f, S2, w - S5, 24f);
        heading.verticalAlignment = VerticalAlignmentOptions.Middle;

        TextMeshProUGUI body = Text(b.transform, "Desc", desc, F_Body, TextSoft, TextAlignmentOptions.TopLeft);
        body.enableWordWrapping = true;
        Place(body.rectTransform, S4 + 2f, 34f, w - S5, h - 40f);
        return b;
    }

    /// <summary>把数值格式化成「总数 (+加成)」，加成为正绿、为负红。</summary>
    public static string ValueWithDelta(string total, float delta, string suffix = "")
    {
        total = (total ?? "-") + suffix;
        if (Mathf.Abs(delta) < 0.001f) return total;
        string color = delta > 0f ? HexGreen : HexRed;
        string sign = delta > 0f ? "+" : "-";
        float abs = Mathf.Abs(delta);
        string shown = abs >= 10f ? Mathf.RoundToInt(abs).ToString() : abs.ToString("0.#");
        return total + "<size=11><color=" + color + "> " + sign + shown + suffix + "</color></size>";
    }

    // ---------------------------------------------------------------- 动效

    /// <summary>统一的缓动与时长（120–220ms，二次缓出）。界面反馈全部走这里，节奏才一致。</summary>
    public static class Anim
    {
        private const float DefaultDuration = 0.16f;
        private static AnimHost host;

        private class AnimHost : MonoBehaviour { }

        private static AnimHost Host
        {
            get
            {
                if (host == null)
                {
                    GameObject go = new GameObject("__UIAnim");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    host = go.AddComponent<AnimHost>();
                }
                return host;
            }
        }

        public static float Ease(float t) { return 1f - (1f - t) * (1f - t); }

        public static void Fade(CanvasGroup group, float to, float duration = DefaultDuration)
        {
            if (group == null || !Host) return;
            host.StopAllCoroutines();
            host.StartCoroutine(FadeRoutine(group, to, duration));
        }

        private static IEnumerator FadeRoutine(CanvasGroup group, float to, float duration)
        {
            float from = group.alpha;
            float t = 0f;
            while (t < duration && group != null)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Ease(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            if (group != null) group.alpha = to;
        }

        public static void SlideTo(RectTransform rt, Vector2 target, float duration = DefaultDuration)
        {
            if (rt == null || !Host) return;
            host.StartCoroutine(SlideRoutine(rt, target, duration));
        }

        private static IEnumerator SlideRoutine(RectTransform rt, Vector2 target, float duration)
        {
            Vector2 from = rt.anchoredPosition;
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                rt.anchoredPosition = Vector2.Lerp(from, target, Ease(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = target;
        }

        /// <summary>按下/点击的「弹一下」，只缩放不改布局。</summary>
        public static void Punch(RectTransform rt, float amount = 0.04f, float duration = 0.12f)
        {
            if (rt == null || !Host) return;
            host.StartCoroutine(PunchRoutine(rt, amount, duration));
        }

        private static IEnumerator PunchRoutine(RectTransform rt, float amount, float duration)
        {
            float t = 0f;
            while (t < duration && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI) * amount;
                rt.localScale = Vector3.one * (1f + k);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        /// <summary>面板入场：从下方 12px 滑入并淡入。</summary>
        public static void Enter(CanvasGroup group, RectTransform rt)
        {
            if (group == null) return;
            group.alpha = 0f;
            Fade(group, 1f, 0.2f);
            if (rt != null)
            {
                Vector2 target = rt.anchoredPosition;
                rt.anchoredPosition = target + new Vector2(0f, -12f);
                SlideTo(rt, target, 0.2f);
            }
        }
    }
}
