using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
// 生成 Steam 商店页需要的图片素材（胶囊图 / 头图 / 截图）。
// 素材来源是游戏自己的截图（`Screenshots/` 与 `Assets/Screenshots/`），按目标比例做「铺满裁切 + 渐变压暗 + 边框」， 输出到 `Build/Steam/store/`。真实上架时可以把这些当底图再挂美术，尺寸与命名已经对上 Steamworks 的要求。
public static class SteamStoreAssets {
    private const string OutDir = "Build/Steam/store";
    private struct Spec {
        public string Name;
        public int W, H;
        public string Source;
        public float Vignette;
        public Spec(string name, int w, int h, string source, float vignette) {
            Name = name;
            W = w;
            H = h;
            Source = source;
            Vignette = vignette;
        }
    }
    private static readonly Spec[] Capsules = {
        new Spec("header_capsule", 460, 215, "Screenshots/ui_prep.png", 0.55f), new Spec("header_capsule", 231, 87, "Screenshots/ui_prep.png", 0.5f),
        new Spec("main_capsule", 1232, 706, "Screenshots/ui_prep.png", 0.45f), new Spec("main_capsule", 748, 896, "Screenshots/ui_prep.png", 0.6f),
        new Spec("library_capsule", 600, 900, "Screenshots/ui_prep.png", 0.62f),
        new Spec("library_hero", 3840, 1240, "Screenshots/ui_prep.png", 0.7f), new Spec("library_hero", 1438, 810, "Screenshots/ui_prep.png", 0.75f),
    };
    private static readonly string[] ScreenshotSources = {
        "Screenshots/ui_prep.png", "Screenshots/ui_battle.png", "Screenshots/v03_result.png",
        "Screenshots/v04_pause.png", "Assets/Screenshots/shot_main.png", "Assets/Screenshots/shot_choice.png",
        "Assets/Screenshots/shot_help.png"
    };
    [MenuItem("BackpackDemo/8. Build Store Assets")]
    public static void BuildStoreAssets() {
        Directory.CreateDirectory(OutDir);
        string root = Directory.GetParent(Application.dataPath).FullName;
        int made = 0;
        foreach (Spec spec in Capsules) {
            byte[] png = Compose(root, spec);
            if (png == null) continue;
            File.WriteAllBytes(Path.Combine(root, OutDir, spec.Name + ".png"), png);
            made++;
        }
        List<string> shots = new List<string>();
        int index = 1;
        foreach (string rel in ScreenshotSources) {
            string path = Path.Combine(root, rel);
            if (!File.Exists(path)) continue;
            byte[] png = Compose(root, new Spec("screenshot_" + index, 1920, 1080, rel, 0.18f));
            if (png == null) continue;
            File.WriteAllBytes(Path.Combine(root, OutDir, "screenshot_" + index + ".png"), png);
            shots.Add("store/screenshot_" + index + ".png");
            index++;
            made++;
        }
        WriteManifest(Path.Combine(root, OutDir), shots);
        AssetDatabase.Refresh();
        Debug.Log("[SteamStoreAssets] 已生成 " + made + " 张素材到 " + OutDir + "（清单 store_manifest.json）");
    }
    // 铺满 + 中心向外压暗 + 1px 描边。任何源图都能得到目标尺寸。
    private static byte[] Compose(string root, Spec spec) {
        string path = Path.Combine(root, spec.Source);
        if (!File.Exists(path)) {
            Debug.LogWarning("[SteamStoreAssets] 缺素材: " + spec.Source);
            return null;
        }
        Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!src.LoadImage(File.ReadAllBytes(path))) {
            UnityEngine.Object.DestroyImmediate(src);
            return null;
        }
        Texture2D outTex = new Texture2D(spec.W, spec.H, TextureFormat.RGBA32, false);
        Color accent = new Color(0.96f, 0.73f, 0.18f);
        float aspectSrc = src.width / (float)src.height;
        float aspectDst = spec.W / (float)spec.H;
        for (int y = 0; y < spec.H; y++) {
            for (int x = 0; x < spec.W; x++) {
                float u = (x + 0.5f) / spec.W;
                float v = (y + 0.5f) / spec.H;
                // 保持比例地「铺满」：多出来的一边裁掉
                if (aspectSrc > aspectDst) u = 0.5f + (u - 0.5f) * (aspectDst / aspectSrc); else v = 0.5f + (v - 0.5f) * (aspectSrc / aspectDst);
                Color c = src.GetPixelBilinear(Mathf.Clamp01(u), Mathf.Clamp01(v));
                float dx = u - 0.5f, dy = v - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 1.42f;
                c *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(d) * spec.Vignette);
                if (x < 2 || y < 2 || x >= spec.W - 2 || y >= spec.H - 2)
                    c = Color.Lerp(c, accent, 0.55f);
                c.a = 1f;
                outTex.SetPixel(x, y, c);
            }
        }
        outTex.Apply(false, false);
        byte[] png = outTex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(src);
        UnityEngine.Object.DestroyImmediate(outTex);
        return png;
    }
    private static void WriteManifest(string dir, List<string> screenshots) {
        List<string> lines = new List<string>();
        lines.Add("{");
        lines.Add("  \"note\": \"尺寸按 Steamworks 商店页要求生成；正式上架建议请美术在这些底图上重绘。\",");
        lines.Add("  \"capsules\": [");
        foreach (Spec spec in Capsules)
            lines.Add("    { \"file\": \"store/" + spec.Name + ".png\", \"size\": \"" + spec.W + "x" + spec.H + "\" },");
        if (lines[lines.Count - 1].EndsWith(",")) lines[lines.Count - 1] = lines[lines.Count - 1].TrimEnd(',');
        lines.Add("  ],");
        lines.Add("  \"screenshots\": [");
        for (int i = 0; i < screenshots.Count; i++) {
            string comma = i < screenshots.Count - 1 ? "," : "";
            lines.Add("    { \"file\": \"" + screenshots[i] + "\", \"size\": \"1920x1080\" }" + comma);
        }
        lines.Add("  ],");
        lines.Add("  \"checklist\": [");
        lines.Add("    \"商店页至少 5 张 1920x1080 截图（已生成 %N%，替换成实机新图即可）\",");
        lines.Add("    \"宣传片 30-60 秒，1920x1080 H.264\",");
        lines.Add("    \"把 steam_appid.txt 换成真实 AppID\",");
        lines.Add("    \"上传前跑一遍 BackpackDemo/9. Build for Steam\"");
        lines.Add("  ]");
        lines.Add("}");
        File.WriteAllText(Path.Combine(dir, "store_manifest.json"), string.Join("\n", lines.ToArray()) + "\n");
    }
}
