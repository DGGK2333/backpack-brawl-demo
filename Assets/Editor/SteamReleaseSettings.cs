// ===========================================================================
// SteamReleaseSettings —— 上架相关的工程设置，单一来源
//
// 菜单：BackpackDemo/7. Apply Release Settings
//
// 负责三件 SteamBuild 之外的事：
//   1. 产品身份（公司名 / 产品名 / 正式版本号）
//   2. 应用图标：按 PlayerSettings 要求的每种尺寸程序化渲染并挂上去
//      （之前工程里根本没有 m_Icon，Steam 客户端与任务栏显示的是 Unity 默认图标）
//   3. Auto-Cloud 配置：把 persistentDataPath 下的 JSON 存档登记成云存档
//      （PlayerPrefs 在 Windows 上落在注册表，Steam Cloud 同步不到，所以
//        RunRecords 也必须落到 json 文件里，见 RunRecords.cs）
// ===========================================================================
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
public static class SteamReleaseSettings {
    // 正式版本号。Steamworks 后台的 build 说明应与它一致。
    public const string Version = "1.0.0";
    // 公司名 / 开发者名。决定 persistentDataPath 与 PlayerPrefs 的注册表路径。
    public const string CompanyName = "BackpackBrawl";
    // 产品名。同时是 exe 名、输出目录名与 persistentDataPath 的末级目录。
    public const string ProductName = "BackpackBrawl";
    // 生成出来的图标资产目录（不放进 Resources，避免打进包体）。
    private const string IconDir = "Assets/Art/AppIcon";
    // Auto-Cloud 配置文件名。Steamworks 后台「Steam Cloud → 自动云」里粘贴这份内容即可。
    private const string CloudConfigName = "steam_autocloud.vdf";
    // 云存档要覆盖的文件：局内存档、设置、长期记录。
    private const string CloudPattern = "*.json";
    [MenuItem("BackpackDemo/7. Apply Release Settings", false, 70)]
    public static void ApplyReleaseSettings() {
        ApplyIdentity(); ApplyIcons(); WriteCloudConfig(); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[SteamReleaseSettings] 完成：版本 " + Version + "，图标 " +
                  PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone).Length + " 档，云存档配置 " + CloudConfigName);
    }
    // 产品身份。版本号写死在这里，打包脚本也从这里读，避免两处各写一份。
    public static void ApplyIdentity() {
        PlayerSettings.companyName = CompanyName; PlayerSettings.productName = ProductName; PlayerSettings.bundleVersion = Version;
        // 默认全屏 1920x1080；允许 Alt+Enter 切换、允许拉伸窗口
        PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.defaultIsNativeResolution = false; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.allowFullscreenSwitch = true; PlayerSettings.resizableWindow = true;
        // 切出去不暂停：Steam 覆盖层 / 好友聊天时不打断战斗手感
        PlayerSettings.runInBackground = true;
        Debug.Log("[SteamReleaseSettings] 产品身份：" + CompanyName + " / " + ProductName + " v" + Version);
    }
    // ------------------------------------------------------------------ 图标
    // 按 PlayerSettings 需要的那几种尺寸逐个渲染，挂到 Standalone 目标组。
    public static void ApplyIcons() {
        int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
        if (sizes == null || sizes.Length == 0) sizes = new[] { 1024 }; if (!Directory.Exists(IconDir)) Directory.CreateDirectory(IconDir);
        Texture2D[] icons = new Texture2D[sizes.Length];
        for (int i = 0; i < sizes.Length; i++) {
            // 单边至少 16px，上限 1024：再大也没有平台会读
            int size = Mathf.Clamp(sizes[i], 16, 1024);
            string path = IconDir + "/app_icon_" + size + ".png";
            Texture2D tex = DemoArtBuilder.Render(size, IconShapes()); byte[] png = tex.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(path, png); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null) {
                imp.textureType = TextureImporterType.Default; imp.alphaIsTransparency = true;
                imp.mipmapEnabled = size >= 64; imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.filterMode = FilterMode.Trilinear; imp.maxTextureSize = 1024; imp.isReadable = false; imp.SaveAndReimport();
            }
            icons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, icons);
        Debug.Log("[SteamReleaseSettings] 应用图标已生成：" + sizes.Length + " 档（" + string.Join(",", Array.ConvertAll(sizes, s => s.ToString())) + "）");
    }
    // 图标画面：深色圆角底板 + 金色描边 + 3×3 背包格子（金/红/蓝各一格）。
    // 全部用粗形状，缩到 16px 也能看清是什么。
    private static List<DemoArtBuilder.Shape> IconShapes() {
        Color gold = DemoArtBuilder.Hex("#F0B429"), ink = DemoArtBuilder.Hex("#101622"), inner = DemoArtBuilder.Hex("#1B2437");
        Color tile = DemoArtBuilder.Hex("#39485F"), ruby = DemoArtBuilder.Hex("#C4553F"), sapphire = DemoArtBuilder.Hex("#4A6FA5");
        var shapes = new List<DemoArtBuilder.Shape>(12); Vector2 mid = new Vector2(0.5f, 0.5f);
        // 外圈金边：整块金色圆角方 + 内缩的深色圆角方
        shapes.Add(DemoArtBuilder.Shp(p => DemoArtBuilder.Box(p, mid, new Vector2(0.5f, 0.5f), 0.22f), gold));
        shapes.Add(DemoArtBuilder.Shp(p => DemoArtBuilder.Box(p, mid, new Vector2(0.452f, 0.452f), 0.19f), ink));
        // 底板，比外圈稍亮一点，做出「一层卡面」的感觉
        shapes.Add(DemoArtBuilder.Shp(p => DemoArtBuilder.Box(p, mid, new Vector2(0.40f, 0.40f), 0.15f), inner));
        // 3×3 格：正中金、左上红、右下蓝，其余为普通格子
        float step = 0.215f, half = 0.082f;
        for (int gy = 0; gy < 3; gy++) {
            for (int gx = 0; gx < 3; gx++) {
                Vector2 c = new Vector2(0.5f + (gx - 1) * step, 0.5f + (gy - 1) * step); Color col = tile;
                if (gx == 1 && gy == 1) col = gold; else if (gx == 0 && gy == 2) col = ruby; else if (gx == 2 && gy == 0) col = sapphire;
                shapes.Add(DemoArtBuilder.Shp(p => DemoArtBuilder.Box(p, c, new Vector2(half, half), 0.028f), col));
            }
        }
        return shapes;
    }
    // ------------------------------------------------------------------ 云存档
    // 生成 Auto-Cloud 配置并写到工程根目录。Steamworks 后台把这份内容贴进
    // 「Steam Cloud → 自动云」的规则框即可；打包时 SteamBuild 会一并复制到输出目录。
    public static string WriteCloudConfig() {
        string root = Path.GetDirectoryName(Application.dataPath), path = Path.Combine(root, CloudConfigName), rel = CompanyName + "/" + ProductName;
        // Windows 上 persistentDataPath = %USERPROFILE%\AppData\LocalLow\<company>\<product>
        string text = "\"steam_autocloud.vdf\"" + Environment.NewLine + "{" + Environment.NewLine +
                      "\t\"root\"\t\t\"WinAppDataLocalLow\"" + Environment.NewLine + "\t\"path\"\t\t\"" + rel + "\"" + Environment.NewLine +
                      "\t\"pattern\"\t\"" + CloudPattern + "\"" + Environment.NewLine +
                      "\t\"recursive\"\t\t\"1\"" + Environment.NewLine + "}" + Environment.NewLine;
        try {
            File.WriteAllText(path, text, new System.Text.UTF8Encoding(false));
            Debug.Log("[SteamReleaseSettings] 云存档配置 → " + CloudConfigName + "（路径:" + rel + "，" + CloudPattern + "）");
        } catch (Exception e) { Debug.LogWarning("[SteamReleaseSettings] 写云存档配置失败: " + e.Message); }
        return path;
    }
}
