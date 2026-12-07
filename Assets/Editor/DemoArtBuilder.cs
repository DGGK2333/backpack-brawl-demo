using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 程序化生成 demo 用到的全部美术资源（物品图标、UI 九宫格、背景）。
/// 不依赖任何外部图片，保证离线可复现。
/// </summary>
public static class DemoArtBuilder
{
    private const int IconSize = 128;
    private const int UiSize = 96;
    private const string ArtRoot = "Assets/Resources/Art";
    private const string ItemDir = ArtRoot + "/Items";
    private const string UiDir = ArtRoot + "/UI";

    [MenuItem("BackpackDemo/2. Build Art")]
    public static void BuildArt()
    {
        EnsureFolder("Assets/Resources");
        EnsureFolder(ArtRoot);
        EnsureFolder(ItemDir);
        EnsureFolder(UiDir);

        BuildUiSprites();
        BuildIcons();
        BuildItemIcons();
        BuildBackground();

        AssetDatabase.Refresh();
        Debug.Log("[DemoArtBuilder] 美术资源生成完成");
    }

    // ---------------------------------------------------------------- shapes

    public sealed class Shape
    {
        public System.Func<Vector2, float> Sdf;
        public Color Col;
    }

    private static Shape Shp(System.Func<Vector2, float> sdf, Color c)
    {
        return new Shape { Sdf = sdf, Col = c };
    }

    private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - r;
    }

    private static float Circle(Vector2 p, Vector2 c, float r)
    {
        return (p - c).magnitude - r;
    }

    private static float Ring(Vector2 p, Vector2 c, float radius, float thickness)
    {
        return Mathf.Abs((p - c).magnitude - radius) - thickness;
    }

    private static float Box(Vector2 p, Vector2 c, Vector2 half, float radius)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(radius, radius);
        Vector2 dm = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
        return dm.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
    }

    private static float Poly(Vector2 p, Vector2[] pts, float radius)
    {
        // 凸多边形 SDF：自动判定绕序，保证法线朝外
        float area = 0f;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % pts.Length];
            area += a.x * b.y - b.x * a.y;
        }
        float sign = area >= 0f ? 1f : -1f;

        float d = -1e9f;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % pts.Length];
            Vector2 e = b - a;
            Vector2 n = new Vector2(e.y * sign, -e.x * sign).normalized;
            d = Mathf.Max(d, Vector2.Dot(p - a, n));
        }
        return d - radius;
    }

    private static Vector2[] V(params float[] xy)
    {
        Vector2[] r = new Vector2[xy.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return r;
    }

    private static Color Hex(string hex)
    {
        Color c;
        ColorUtility.TryParseHtmlString(hex, out c);
        return c;
    }

    private static Color A(Color c, float a)
    {
        c.a = a;
        return c;
    }

    // ---------------------------------------------------------------- renderer

    private static Texture2D Render(int size, List<Shape> shapes)
    {
        // 预乘 alpha 累积
        Vector3[] rgb = new Vector3[size * size];
        float[] alpha = new float[size * size];

        for (int i = 0; i < shapes.Count; i++)
        {
            Shape s = shapes[i];
            Color sc = s.Col;
            for (int y = 0; y < size; y++)
            {
                float fy = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float fx = (x + 0.5f) / size;
                    float d = s.Sdf(new Vector2(fx, fy)) * size;   // 像素单位
                    float cov = Mathf.Clamp01(0.5f - d);           // 1px 抗锯齿
                    if (cov <= 0.0005f) continue;
                    float sa = cov * sc.a;
                    int idx = y * size + x;
                    float keep = 1f - sa;
                    // 预乘 alpha 的正确合成顺序：先衰减已累积的颜色，再叠加当前层
                    rgb[idx] *= keep;
                    rgb[idx].x += sc.r * sa;
                    rgb[idx].y += sc.g * sa;
                    rgb[idx].z += sc.b * sa;
                    alpha[idx] = sa + alpha[idx] * keep;
                }
            }
        }

        Color[] px = new Color[size * size];
        for (int i = 0; i < px.Length; i++)
        {
            float a = alpha[i];
            if (a <= 0.0001f) { px[i] = new Color(0, 0, 0, 0); continue; }
            px[i] = new Color(rgb[i].x / a, rgb[i].y / a, rgb[i].z / a, a);
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static void SavePng(Texture2D tex, string path)
    {
        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        File.WriteAllBytes(path, png);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    private static void ConfigureSprite(string path, Vector4 border, bool readable)
    {
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp == null) return;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spriteBorder = border;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.isReadable = readable;
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();
    }

    // ---------------------------------------------------------------- UI sprites

    private static void BuildUiSprites()
    {
        Color white = Color.white;

        // 大面板圆角
        Texture2D panel = Render(96, new List<Shape> { Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0.22f), white) });
        SavePng(panel, UiDir + "/ui_panel.png");
        ConfigureSprite(UiDir + "/ui_panel.png", new Vector4(26, 26, 26, 26), false);

        // 小控件圆角
        Texture2D panelSm = Render(64, new List<Shape> { Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0.16f), white) });
        SavePng(panelSm, UiDir + "/ui_panel_sm.png");
        ConfigureSprite(UiDir + "/ui_panel_sm.png", new Vector4(14, 14, 14, 14), false);

        // 胶囊按钮：圆角半径是 0.42*128 ≈ 54px，九宫格边距必须 ≥ 半径，
        // 否则切片后中段仍带着弧线、上下边距又大于控件高度被压缩，两端会出现折角接缝
        Texture2D pill = Render(128, new List<Shape> { Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.42f), 0.42f), white) });
        SavePng(pill, UiDir + "/ui_pill.png");
        ConfigureSprite(UiDir + "/ui_pill.png", new Vector4(54, 54, 54, 54), false);

        // 网格格子
        Texture2D slot = Render(64, new List<Shape> { Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0.14f), white) });
        SavePng(slot, UiDir + "/ui_slot.png");
        ConfigureSprite(UiDir + "/ui_slot.png", new Vector4(12, 12, 12, 12), false);

        // 圆形底
        Texture2D circle = Render(64, new List<Shape> { Shp(p => Circle(p, new Vector2(0.5f, 0.5f), 0.5f), white) });
        SavePng(circle, UiDir + "/ui_circle.png");
        ConfigureSprite(UiDir + "/ui_circle.png", new Vector4(20, 20, 20, 20), false);

        // 纯白（用于纯色块 / 进度条）
        Texture2D white4 = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] w = new Color[16];
        for (int i = 0; i < 16; i++) w[i] = Color.white;
        white4.SetPixels(w);
        white4.Apply();
        SavePng(white4, UiDir + "/ui_white.png");
        ConfigureSprite(UiDir + "/ui_white.png", Vector4.zero, false);
    }

    // ---------------------------------------------------------------- 符号图标
    // 统一画成白色，运行时由 Image.color 上色。

    private const string IconDir = UiDir;

    private static void BuildIcons()
    {
        BuildIcon("stat_attack", AttackIcon());
        BuildIcon("stat_defense", DefenseIcon());
        BuildIcon("stat_health", HealthIcon());
        BuildIcon("stat_crit", CritIcon());
        BuildIcon("stat_dodge", DodgeIcon());
        BuildIcon("stat_speed", SpeedIcon());

        BuildIcon("icon_coin", CoinIcon());
        BuildIcon("icon_trash", TrashIcon());
        BuildIcon("icon_sound", SoundIcon(true));
        BuildIcon("icon_mute", SoundIcon(false));
        BuildIcon("icon_play", PlayIcon(1f));
        BuildIcon("icon_fast", PlayIcon(2f));
        BuildIcon("icon_pause", PauseIcon());
        BuildIcon("icon_skull", SkullIcon());
    }

    private static void BuildIcon(string name, List<Shape> shapes)
    {
        Texture2D tex = Render(64, shapes);
        string path = IconDir + "/" + name + ".png";
        SavePng(tex, path);
        ConfigureSprite(path, Vector4.zero, false);
    }

    private static Vector2[] StarPoints(int spikes, float rOuter, float rInner)
    {
        float[] xy = new float[spikes * 4];
        for (int i = 0; i < spikes * 2; i++)
        {
            float r = (i % 2 == 0) ? rOuter : rInner;
            float a = Mathf.PI * 0.5f + i * Mathf.PI / spikes;
            xy[i * 2] = 0.5f + Mathf.Cos(a) * r;
            xy[i * 2 + 1] = 0.5f + Mathf.Sin(a) * r;
        }
        return V(xy);
    }

    private static List<Shape> AttackIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.30f, 0.18f), new Vector2(0.70f, 0.72f), 0.055f), Color.white));
        s.Add(Shp(p => Poly(p, V(0.72f, 0.66f, 0.54f, 0.78f, 0.82f, 0.94f), 0.005f), Color.white));
        s.Add(Shp(p => Capsule(p, new Vector2(0.18f, 0.42f), new Vector2(0.44f, 0.20f), 0.038f), Color.white));
        s.Add(Shp(p => Circle(p, new Vector2(0.20f, 0.16f), 0.075f), Color.white));
        return s;
    }

    private static List<Shape> DefenseIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Poly(p, V(0.5f, 0.96f, 0.88f, 0.78f, 0.80f, 0.34f, 0.5f, 0.04f, 0.20f, 0.34f, 0.12f, 0.78f), 0.035f), Color.white));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.78f, 0.72f, 0.68f, 0.5f, 0.20f, 0.28f, 0.68f), 0.02f), A(Color.black, 0.28f)));
        return s;
    }

    private static List<Shape> HealthIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Circle(p, new Vector2(0.31f, 0.68f), 0.215f), Color.white));
        s.Add(Shp(p => Circle(p, new Vector2(0.69f, 0.68f), 0.215f), Color.white));
        s.Add(Shp(p => Poly(p, V(0.10f, 0.62f, 0.90f, 0.62f, 0.5f, 0.06f), 0.02f), Color.white));
        return s;
    }

    private static List<Shape> CritIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Poly(p, StarPoints(4, 0.48f, 0.15f), 0.012f), Color.white));
        return s;
    }

    private static List<Shape> DodgeIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.10f, 0.76f), new Vector2(0.58f, 0.76f), 0.048f), Color.white));
        s.Add(Shp(p => Capsule(p, new Vector2(0.26f, 0.50f), new Vector2(0.86f, 0.50f), 0.048f), Color.white));
        s.Add(Shp(p => Capsule(p, new Vector2(0.08f, 0.24f), new Vector2(0.52f, 0.24f), 0.048f), Color.white));
        return s;
    }

    private static List<Shape> SpeedIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.64f, 0.92f), new Vector2(0.34f, 0.56f), 0.075f), Color.white));
        s.Add(Shp(p => Capsule(p, new Vector2(0.36f, 0.58f), new Vector2(0.64f, 0.44f), 0.075f), Color.white));
        s.Add(Shp(p => Capsule(p, new Vector2(0.64f, 0.44f), new Vector2(0.34f, 0.08f), 0.075f), Color.white));
        return s;
    }

    private static List<Shape> CoinIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Ring(p, new Vector2(0.5f, 0.5f), 0.34f, 0.085f), Color.white));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.5f), 0.125f), A(Color.white, 0.85f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.40f, 0.62f), new Vector2(0.52f, 0.50f), 0.028f), A(Color.black, 0.22f)));
        return s;
    }

    private static List<Shape> TrashIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.80f), new Vector2(0.32f, 0.055f), 0.03f), Color.white));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.91f), new Vector2(0.10f, 0.045f), 0.025f), Color.white));
        s.Add(Shp(p => Poly(p, V(0.24f, 0.66f, 0.76f, 0.66f, 0.67f, 0.08f, 0.33f, 0.08f), 0.03f), Color.white));
        s.Add(Shp(p => Capsule(p, new Vector2(0.42f, 0.56f), new Vector2(0.43f, 0.18f), 0.028f), A(Color.black, 0.26f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.58f, 0.56f), new Vector2(0.57f, 0.18f), 0.028f), A(Color.black, 0.26f)));
        return s;
    }

    private static List<Shape> SoundIcon(bool on)
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.19f, 0.50f), new Vector2(0.11f, 0.13f), 0.02f), Color.white));
        s.Add(Shp(p => Poly(p, V(0.28f, 0.34f, 0.54f, 0.10f, 0.54f, 0.90f, 0.28f, 0.66f), 0.015f), Color.white));
        if (on)
        {
            s.Add(Shp(p => Ring(p, new Vector2(0.52f, 0.50f), 0.24f, 0.035f), Color.white));
            s.Add(Shp(p => Ring(p, new Vector2(0.52f, 0.50f), 0.40f, 0.035f), A(Color.white, 0.7f)));
        }
        else
        {
            s.Add(Shp(p => Capsule(p, new Vector2(0.62f, 0.36f), new Vector2(0.86f, 0.64f), 0.045f), Color.white));
            s.Add(Shp(p => Capsule(p, new Vector2(0.86f, 0.36f), new Vector2(0.62f, 0.64f), 0.045f), Color.white));
        }
        return s;
    }

    private static List<Shape> PlayIcon(float scale)
    {
        List<Shape> s = new List<Shape>();
        float k = 0.34f * Mathf.Clamp(scale, 1f, 2f);
        s.Add(Shp(p => Poly(p, V(0.5f - k * 0.55f, 0.5f + k, 0.5f - k * 0.55f, 0.5f - k, 0.5f + k * 0.95f, 0.5f), 0.03f), Color.white));
        return s;
    }

    private static List<Shape> PauseIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.36f, 0.5f), new Vector2(0.075f, 0.34f), 0.03f), Color.white));
        s.Add(Shp(p => Box(p, new Vector2(0.64f, 0.5f), new Vector2(0.075f, 0.34f), 0.03f), Color.white));
        return s;
    }

    private static List<Shape> SkullIcon()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.58f), new Vector2(0.30f, 0.30f), 0.24f), Color.white));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.22f), new Vector2(0.20f, 0.12f), 0.05f), Color.white));
        s.Add(Shp(p => Circle(p, new Vector2(0.37f, 0.60f), 0.11f), A(Color.black, 0.55f)));
        s.Add(Shp(p => Circle(p, new Vector2(0.63f, 0.60f), 0.11f), A(Color.black, 0.55f)));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.40f, 0.55f, 0.48f, 0.45f, 0.48f), 0.005f), A(Color.black, 0.55f)));
        return s;
    }

    // ---------------------------------------------------------------- background

    private static void BuildBackground()
    {
        const int size = 512;
        Color[] px = new Color[size * size];
        Color top = Hex("#141B33");
        Color bottom = Hex("#070A14");
        Color glow = Hex("#1E2B52");

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                float v = (float)y / (size - 1);
                Color c = Color.Lerp(bottom, top, Mathf.Pow(v, 0.8f));

                // 中央柔光
                float dx = (u - 0.5f) * 1.6f;
                float dy = (v - 0.55f) * 1.6f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float g = Mathf.Clamp01(1f - r) * 0.55f;
                c = Color.Lerp(c, glow, g);

                // 暗角
                float vign = Mathf.Clamp01(Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 1.35f);
                c = Color.Lerp(c, bottom * 0.65f, vign * vign * 0.85f);

                // 细微噪点，避免色带
                float n = (Mathf.PerlinNoise(u * 40f, v * 40f) - 0.5f) * 0.02f;
                c.r += n; c.g += n; c.b += n;
                c.a = 1f;
                px[y * size + x] = c;
            }
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        SavePng(tex, UiDir + "/bg.png");
        ConfigureSprite(UiDir + "/bg.png", Vector4.zero, false);
    }

    // ---------------------------------------------------------------- item icons

    private static void BuildItemIcons()
    {
        BuildItem(1001, Sword(Hex("#CBD6E8"), Hex("#8B99B5"), Hex("#F0B429"), Hex("#5E4A32"), 0.24f, 0.84f, 0.052f));
        BuildItem(1002, Sword(Hex("#AFC7F0"), Hex("#6E87B5"), Hex("#D9E4F5"), Hex("#3D4A66"), 0.22f, 0.86f, 0.052f));
        BuildItem(1003, MagicSword());
        BuildItem(1004, Dagger());
        BuildItem(1005, Axe());
        BuildItem(1006, Bow());
        BuildItem(1007, ThunderBlade());
        BuildItem(1008, Spear());
        BuildItem(1009, Bow());
        BuildItem(1010, Hammer());

        // 实时冷却 / 异常状态这一组新武器
        BuildItem(1011, Dagger());
        BuildItem(1012, Spear());
        BuildItem(1013, MagicSword());
        BuildItem(1014, Sword(Hex("#D9566B"), Hex("#8E2C3D"), Hex("#2B1620"), Hex("#120A10"), 0.24f, 0.84f, 0.050f));

        BuildItem(2001, Armor(Hex("#6F7BB0"), Hex("#4C5580"), false));
        BuildItem(2002, Armor(Hex("#9AA6BF"), Hex("#6A7590"), true));
        BuildItem(2003, DragonArmor());
        BuildItem(2004, Shield());
        BuildItem(2005, Armor(Hex("#9A6A3C"), Hex("#5E3A1F"), false));
        BuildItem(2006, Armor(Hex("#7C8698"), Hex("#4E5768"), true));
        BuildItem(2007, Robe());

        // 格挡 / 荆棘这一组新防具
        BuildItem(2008, Shield());
        BuildItem(2009, Armor(Hex("#7A5A6E"), Hex("#3C2A38"), true));

        BuildItem(3001, RingIcon());
        BuildItem(3002, Amulet());
        BuildItem(3003, Bracer());
        BuildItem(3004, Boots());
        BuildItem(3005, Amulet());
        BuildItem(3006, RingIcon(Hex("#C9D4E6"), Hex("#8FA9D8"), Hex("#FFFFFF")));
        BuildItem(3007, RingIcon(Hex("#E9C15C"), Hex("#B96BFF"), Hex("#FFF3C4")));

        // 体力 / 再生这一组新饰品
        BuildItem(3008, Bracer());
        BuildItem(3009, Amulet());

        BuildItem(4001, Potion(Hex("#FF5C5C"), Hex("#8E2A2A")));
        BuildItem(4002, Potion(Hex("#4DA3FF"), Hex("#1F4E8A")));
        BuildItem(4003, Bread());
        BuildItem(4004, Potion(Hex("#B7373F"), Hex("#5E1418")));

        // 周期触发这一组新消耗品
        BuildItem(4005, Potion(Hex("#FF9A3C"), Hex("#8A3B08")));
        BuildItem(4006, Potion(Hex("#6BE38A"), Hex("#1F6B36")));

        Debug.Log("[DemoArtBuilder] 物品图标生成完成");
    }

    private static void BuildItem(int id, List<Shape> shapes)
    {
        Texture2D tex = Render(IconSize, shapes);
        string path = ItemDir + "/item_" + id + ".png";
        SavePng(tex, path);
        ConfigureSprite(path, Vector4.zero, true);
    }

    private static List<Shape> Sword(Color blade, Color bladeDark, Color gold, Color grip, float hiltY, float tipY, float width)
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.62f), 0.26f), A(blade, 0.16f)));
        // 剑身
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, hiltY + 0.02f), new Vector2(0.5f, tipY - 0.06f), width), blade));
        s.Add(Shp(p => Poly(p, V(0.5f - width, tipY - 0.08f, 0.5f + width, tipY - 0.08f, 0.5f, tipY + 0.10f), 0.005f), blade));
        // 血槽
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, hiltY + 0.08f), new Vector2(0.5f, tipY - 0.10f), 0.014f), A(bladeDark, 0.9f)));
        // 护手
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f - 0.20f, hiltY), new Vector2(0.5f + 0.20f, hiltY), 0.032f), gold));
        // 握柄
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.115f), new Vector2(0.5f, hiltY - 0.02f), 0.030f), grip));
        // 柄头
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.105f), 0.046f), gold));
        return s;
    }

    private static List<Shape> MagicSword()
    {
        Color blade = Hex("#CDA6FF");
        Color glow = Hex("#8A4BFF");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.62f), 0.34f), A(glow, 0.22f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.80f), 0.055f), blade));
        s.Add(Shp(p => Poly(p, V(0.445f, 0.78f, 0.555f, 0.78f, 0.5f, 0.945f), 0.005f), blade));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.32f), new Vector2(0.5f, 0.74f), 0.012f), A(Color.white, 0.85f)));
        // 符文
        for (int i = 0; i < 3; i++)
        {
            float y = 0.40f + i * 0.13f;
            s.Add(Shp(p => Ring(p, new Vector2(0.5f, y), 0.032f, 0.010f), A(Hex("#7BF3FF"), 0.95f)));
        }
        s.Add(Shp(p => Capsule(p, new Vector2(0.31f, 0.22f), new Vector2(0.69f, 0.22f), 0.032f), Hex("#E7C86A")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.115f), new Vector2(0.5f, 0.20f), 0.030f), Hex("#332046")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.105f), 0.048f), Hex("#E7C86A")));
        return s;
    }

    private static List<Shape> Dagger()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.62f), 0.2f), A(Hex("#9FE8C8"), 0.15f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.80f), 0.045f), Hex("#C7E5D8")));
        s.Add(Shp(p => Poly(p, V(0.455f, 0.78f, 0.545f, 0.78f, 0.5f, 0.93f), 0.004f), Hex("#C7E5D8")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.36f, 0.33f), new Vector2(0.64f, 0.33f), 0.026f), Hex("#E7C86A")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.31f), 0.028f), Hex("#5B3A2A")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.17f), 0.042f), Hex("#E7C86A")));
        return s;
    }

    private static List<Shape> Axe()
    {
        Color steel = Hex("#B9C4D8");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.42f, 0.5f), new Vector2(0.42f, 0.62f), 0.28f), A(steel, 0.14f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.42f, 0.12f), new Vector2(0.42f, 0.88f), 0.034f), Hex("#7A5230")));
        s.Add(Shp(p => Poly(p, V(0.44f, 0.58f, 0.80f, 0.64f, 0.88f, 0.88f, 0.58f, 0.94f, 0.44f, 0.84f), 0.012f), steel));
        s.Add(Shp(p => Poly(p, V(0.40f, 0.58f, 0.14f, 0.66f, 0.12f, 0.86f, 0.40f, 0.84f), 0.012f), Hex("#94A1B8")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.42f, 0.76f), new Vector2(0.68f, 0.79f), 0.008f), A(Color.white, 0.45f)));
        return s;
    }

    private static List<Shape> Bow()
    {
        Color wood = Hex("#9A6A3C");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Circle(p, new Vector2(0.64f, 0.50f), 0.26f), A(Hex("#9FE8C8"), 0.12f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.52f, 0.14f), new Vector2(0.74f, 0.36f), 0.028f), wood));
        s.Add(Shp(p => Capsule(p, new Vector2(0.74f, 0.36f), new Vector2(0.74f, 0.64f), 0.028f), wood));
        s.Add(Shp(p => Capsule(p, new Vector2(0.74f, 0.64f), new Vector2(0.52f, 0.86f), 0.028f), wood));
        s.Add(Shp(p => Capsule(p, new Vector2(0.52f, 0.14f), new Vector2(0.52f, 0.86f), 0.007f), A(Color.white, 0.75f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.70f, 0.42f), new Vector2(0.70f, 0.52f), 0.032f), Hex("#E7C86A")));
        return s;
    }


    private static List<Shape> ThunderBlade()
    {
        Color blade = Hex("#9FE8FF");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.62f), 0.34f), A(Hex("#3AC6FF"), 0.22f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.26f), new Vector2(0.5f, 0.78f), 0.062f), blade));
        s.Add(Shp(p => Poly(p, V(0.438f, 0.76f, 0.562f, 0.76f, 0.5f, 0.945f), 0.006f), blade));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.72f), 0.013f), A(Color.white, 0.9f)));
        // 闪电纹
        s.Add(Shp(p => Capsule(p, new Vector2(0.53f, 0.70f), new Vector2(0.46f, 0.58f), 0.013f), A(Hex("#FFF6A8"), 0.95f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.46f, 0.58f), new Vector2(0.54f, 0.46f), 0.013f), A(Hex("#FFF6A8"), 0.95f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.54f, 0.46f), new Vector2(0.47f, 0.36f), 0.013f), A(Hex("#FFF6A8"), 0.95f)));
        // 护手与握柄
        s.Add(Shp(p => Poly(p, V(0.28f, 0.24f, 0.72f, 0.24f, 0.68f, 0.18f, 0.32f, 0.18f), 0.008f), Hex("#D8C067")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.115f), new Vector2(0.5f, 0.19f), 0.034f), Hex("#2A3550")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.105f), 0.050f), Hex("#D8C067")));
        return s;
    }

    private static List<Shape> Armor(Color body, Color trim, bool plates)
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.3f, 0.34f), 0.2f), A(body, 0.14f)));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.46f), new Vector2(0.19f, 0.24f), 0.09f), body));
        s.Add(Shp(p => Circle(p, new Vector2(0.27f, 0.66f), 0.105f), body));
        s.Add(Shp(p => Circle(p, new Vector2(0.73f, 0.66f), 0.105f), body));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.70f), 0.075f), A(Color.black, 0f)));   // 占位，保持图层顺序
        if (plates)
        {
            s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.56f), new Vector2(0.16f, 0.012f), 0.01f), A(trim, 0.9f)));
            s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.44f), new Vector2(0.17f, 0.012f), 0.01f), A(trim, 0.9f)));
            s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.32f), new Vector2(0.15f, 0.012f), 0.01f), A(trim, 0.9f)));
            s.Add(Shp(p => Circle(p, new Vector2(0.27f, 0.66f), 0.03f), A(trim, 0.85f)));
            s.Add(Shp(p => Circle(p, new Vector2(0.73f, 0.66f), 0.03f), A(trim, 0.85f)));
        }
        else
        {
            s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.46f), new Vector2(0.012f, 0.20f), 0.008f), A(trim, 0.55f)));
            s.Add(Shp(p => Capsule(p, new Vector2(0.36f, 0.72f), new Vector2(0.64f, 0.72f), 0.008f), A(trim, 0.45f)));
        }
        return s;
    }

    private static List<Shape> DragonArmor()
    {
        Color body = Hex("#B23A2E");
        Color scale = Hex("#E8774A");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.3f, 0.34f), 0.2f), A(Hex("#FF7A3D"), 0.18f)));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.46f), new Vector2(0.19f, 0.24f), 0.09f), body));
        s.Add(Shp(p => Circle(p, new Vector2(0.27f, 0.66f), 0.105f), body));
        s.Add(Shp(p => Circle(p, new Vector2(0.73f, 0.66f), 0.105f), body));
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                float x = 0.38f + col * 0.12f;
                float y = 0.30f + row * 0.14f;
                s.Add(Shp(p => Circle(p, new Vector2(x, y), 0.045f), A(scale, 0.85f)));
                s.Add(Shp(p => Ring(p, new Vector2(x, y), 0.045f, 0.008f), A(Hex("#5E1712"), 0.8f)));
            }
        }
        return s;
    }

    private static List<Shape> Shield()
    {
        Vector2[] outer = V(0.5f, 0.95f, 0.86f, 0.78f, 0.82f, 0.36f, 0.5f, 0.08f, 0.18f, 0.36f, 0.14f, 0.78f);
        Vector2[] inner = V(0.5f, 0.86f, 0.77f, 0.73f, 0.74f, 0.40f, 0.5f, 0.18f, 0.26f, 0.40f, 0.23f, 0.73f);
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Poly(p, outer, 0f), A(Hex("#8FA3C4"), 0.16f)));
        s.Add(Shp(p => Poly(p, outer, 0.012f), Hex("#A8B6CC")));
        s.Add(Shp(p => Poly(p, inner, 0.01f), Hex("#3E5C8E")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.55f), 0.085f), Hex("#E7C86A")));
        s.Add(Shp(p => Ring(p, new Vector2(0.5f, 0.55f), 0.085f, 0.012f), Hex("#8C6A1E")));
        return s;
    }

    private static List<Shape> RingIcon()
    {
        return RingIcon(Hex("#E9C15C"), Hex("#4FE39A"), Hex("#FFF3C4"));
    }

    private static List<Shape> RingIcon(Color metal, Color gem, Color shine)
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.44f), 0.3f), A(metal, 0.14f)));
        s.Add(Shp(p => Ring(p, new Vector2(0.5f, 0.42f), 0.24f, 0.052f), metal));
        s.Add(Shp(p => Ring(p, new Vector2(0.5f, 0.42f), 0.24f, 0.014f), A(shine, 0.7f)));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.60f, 0.63f, 0.76f, 0.5f, 0.92f, 0.37f, 0.76f), 0.01f), gem));
        s.Add(Shp(p => Capsule(p, new Vector2(0.44f, 0.72f), new Vector2(0.5f, 0.80f), 0.010f), A(Color.white, 0.65f)));
        return s;
    }

    private static List<Shape> Spear()
    {
        Color shaft = Hex("#8B6239");
        Color head = Hex("#CFE0F5");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.62f), 0.22f), A(head, 0.14f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.10f), new Vector2(0.5f, 0.74f), 0.030f), shaft));
        s.Add(Shp(p => Poly(p, V(0.455f, 0.72f, 0.545f, 0.72f, 0.5f, 0.95f), 0.005f), head));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.90f), 0.010f), A(Color.white, 0.7f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.40f, 0.70f), new Vector2(0.60f, 0.70f), 0.020f), Hex("#E7C86A")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.10f), new Vector2(0.5f, 0.16f), 0.024f), Hex("#C8B06A")));
        return s;
    }

    private static List<Shape> Hammer()
    {
        Color steel = Hex("#C3CEE2");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.72f), new Vector2(0.30f, 0.18f), 0.16f), A(Hex("#F0B429"), 0.16f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.10f), new Vector2(0.5f, 0.66f), 0.038f), Hex("#6E4A2C")));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.74f), new Vector2(0.27f, 0.11f), 0.05f), steel));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.74f), new Vector2(0.29f, 0.032f), 0.014f), Hex("#E7C86A")));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.74f), new Vector2(0.20f, 0.010f), 0.005f), A(Hex("#7E8EA8"), 0.9f)));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.61f), 0.048f), Hex("#E7C86A")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.09f), new Vector2(0.5f, 0.14f), 0.026f), Hex("#8C6A1E")));
        return s;
    }

    private static List<Shape> Robe()
    {
        Color body = Hex("#6D5BD0");
        Color trim = Hex("#BDB0FF");
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.48f), new Vector2(0.32f, 0.34f), 0.24f), A(Hex("#8C7BFF"), 0.16f)));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.90f, 0.72f, 0.80f, 0.80f, 0.16f, 0.20f, 0.16f, 0.28f, 0.80f), 0.05f), body));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.82f, 0.66f, 0.74f, 0.71f, 0.26f, 0.29f, 0.26f, 0.34f, 0.74f), 0.035f), A(trim, 0.32f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.5f, 0.20f), new Vector2(0.5f, 0.76f), 0.012f), A(Hex("#D8CEFF"), 0.45f)));
        s.Add(Shp(p => Circle(p, new Vector2(0.40f, 0.62f), 0.030f), Hex("#FFF3A8")));
        s.Add(Shp(p => Circle(p, new Vector2(0.62f, 0.44f), 0.024f), Hex("#FFF3A8")));
        s.Add(Shp(p => Circle(p, new Vector2(0.52f, 0.32f), 0.019f), Hex("#FFF3A8")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.34f, 0.81f), new Vector2(0.66f, 0.81f), 0.014f), Hex("#E7C86A")));
        return s;
    }

    private static List<Shape> Bread()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.46f), new Vector2(0.30f, 0.22f), 0.20f), A(Hex("#E8B25C"), 0.14f)));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.48f), new Vector2(0.29f, 0.19f), 0.17f), Hex("#D79B45")));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.53f), new Vector2(0.26f, 0.09f), 0.13f), A(Hex("#F2C979"), 0.85f)));
        for (int i = 0; i < 3; i++)
        {
            float x = 0.35f + i * 0.15f;
            s.Add(Shp(p => Capsule(p, new Vector2(x, 0.38f), new Vector2(x + 0.04f, 0.58f), 0.012f), A(Hex("#A9712E"), 0.7f)));
        }
        s.Add(Shp(p => Capsule(p, new Vector2(0.26f, 0.42f), new Vector2(0.74f, 0.42f), 0.008f), A(Hex("#8A5A2A"), 0.35f)));
        return s;
    }

    private static List<Shape> Amulet()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.5f), 0.32f), A(Hex("#4FE39A"), 0.12f)));
        s.Add(Shp(p => Ring(p, new Vector2(0.5f, 0.62f), 0.27f, 0.017f), Hex("#C8B06A")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.35f), 0.04f), Hex("#C8B06A")));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.10f, 0.66f, 0.32f, 0.5f, 0.54f, 0.34f, 0.32f), 0.01f), Hex("#3DDC84")));
        s.Add(Shp(p => Poly(p, V(0.5f, 0.18f, 0.58f, 0.32f, 0.5f, 0.46f, 0.42f, 0.32f), 0.006f), A(Hex("#C9FFE2"), 0.55f)));
        return s;
    }

    private static List<Shape> Bracer()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.5f), new Vector2(0.3f, 0.3f), 0.15f), A(Hex("#E9C15C"), 0.12f)));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.48f), new Vector2(0.17f, 0.22f), 0.07f), Hex("#8A5A34")));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.40f), new Vector2(0.18f, 0.022f), 0.010f), Hex("#E7C86A")));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.58f), new Vector2(0.18f, 0.022f), 0.010f), Hex("#E7C86A")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.49f), 0.035f), Hex("#F2D98B")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.36f, 0.70f), new Vector2(0.64f, 0.70f), 0.010f), A(Hex("#3A2416"), 0.7f)));
        return s;
    }

    private static List<Shape> Boots()
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.4f), new Vector2(0.34f, 0.3f), 0.2f), A(Hex("#6FE3B0"), 0.12f)));
        s.Add(Shp(p => Box(p, new Vector2(0.40f, 0.56f), new Vector2(0.11f, 0.28f), 0.06f), Hex("#7A5230")));
        s.Add(Shp(p => Box(p, new Vector2(0.58f, 0.22f), new Vector2(0.24f, 0.09f), 0.06f), Hex("#7A5230")));
        s.Add(Shp(p => Box(p, new Vector2(0.58f, 0.15f), new Vector2(0.26f, 0.03f), 0.010f), Hex("#3A2416")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.32f, 0.44f), new Vector2(0.50f, 0.44f), 0.010f), Hex("#C8B06A")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.32f, 0.54f), new Vector2(0.50f, 0.54f), 0.010f), Hex("#C8B06A")));
        s.Add(Shp(p => Capsule(p, new Vector2(0.32f, 0.64f), new Vector2(0.50f, 0.64f), 0.010f), Hex("#C8B06A")));
        return s;
    }

    private static List<Shape> Potion(Color liquid, Color dark)
    {
        List<Shape> s = new List<Shape>();
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.40f), 0.32f), A(liquid, 0.16f)));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.38f), 0.23f), Hex("#DCE6F5")));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.34f), 0.185f), liquid));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.66f), new Vector2(0.075f, 0.07f), 0.03f), Hex("#DCE6F5")));
        s.Add(Shp(p => Box(p, new Vector2(0.5f, 0.76f), new Vector2(0.06f, 0.045f), 0.02f), Hex("#8A5A34")));
        s.Add(Shp(p => Ring(p, new Vector2(0.5f, 0.38f), 0.23f, 0.012f), A(Color.white, 0.55f)));
        s.Add(Shp(p => Capsule(p, new Vector2(0.41f, 0.30f), new Vector2(0.46f, 0.44f), 0.016f), A(Color.white, 0.45f)));
        s.Add(Shp(p => Circle(p, new Vector2(0.5f, 0.34f), 0.06f), A(dark, 0.75f)));
        return s;
    }

    // ---------------------------------------------------------------- folders

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
