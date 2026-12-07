using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 构建项目用的中文字体资产（TMP）。
/// 随包字体是 Noto Sans SC（SIL OFL 1.1，可随商业二进制分发，见 NOTICE.md）。
/// 图集 2048²、动态补充，并在构建期把 Loc 里出现过的字全部预烘，运行期不会再缺字形。
/// </summary>
public static class DemoFontBuilder
{
    private const string FontDir = "Assets/Resources/Fonts";
    private const string SourceFontAssetPath = "Assets/Fonts/GameFontSource.ttf";
    private const string OutputAssetPath = FontDir + "/GameFont SDF.asset";
    private const int AtlasSize = 2048;
    private const int SamplingPointSize = 64;
    private const int Padding = 5;

    [MenuItem("BackpackDemo/1. Build Font Asset")]
    public static void BuildFontAsset()
    {
        EnsureFolder("Assets/Fonts");
        EnsureFolder("Assets/Resources");
        EnsureFolder(FontDir);

        if (!EnsureSourceFont())
        {
            Debug.LogError("[DemoFontBuilder] 找不到可用字体，请手动放置一个 ttf 到 " + SourceFontAssetPath);
            return;
        }

        AssetDatabase.ImportAsset(SourceFontAssetPath, ImportAssetOptions.ForceUpdate);
        Font font = AssetDatabase.LoadAssetAtPath<Font>(SourceFontAssetPath);
        if (font == null)
        {
            Debug.LogError("[DemoFontBuilder] 字体导入失败: " + SourceFontAssetPath);
            return;
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, SamplingPointSize, Padding,
            GlyphRenderMode.SDFAA, AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null)
        {
            Debug.LogError("[DemoFontBuilder] TMP_FontAsset.CreateFontAsset 返回空");
            return;
        }

        fontAsset.name = "GameFont SDF";
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;

        int missing = Prebake(fontAsset);
        if (missing > 0) Debug.LogWarning("[DemoFontBuilder] 有 " + missing + " 个字符在字体里没有字形");

        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputAssetPath) != null) AssetDatabase.DeleteAsset(OutputAssetPath);
        AssetDatabase.CreateAsset(fontAsset, OutputAssetPath);

        if (fontAsset.material != null)
        {
            fontAsset.material.name = "GameFont SDF Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }
        if (fontAsset.atlasTexture != null)
        {
            fontAsset.atlasTexture.name = "GameFont SDF Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        ApplyAsDefaultFont(fontAsset);
        Debug.Log("[DemoFontBuilder] 字体资产已生成: " + OutputAssetPath + "（已烘 " + fontAsset.characterTable.Count + " 字符）");
    }

    /// <summary>把界面文案（中/英）用到的字符 + 数字标点送进图集。</summary>
    private static int Prebake(TMP_FontAsset fontAsset)
    {
        StringBuilder sb = new StringBuilder(4096);
        for (int i = 32; i < 127; i++) sb.Append((char)i);
        sb.Append("，。、；：？！“”‘’（）《》【】—…·×→←↑↓±≥≤%‰℃");

        List<string> all = Loc.AllStrings();
        for (int i = 0; i < all.Count; i++) sb.Append(all[i]);

        // 装备名不在 Loc 里，单独收一遍（商店卡片、提示、图鉴都会印）
        ItemFactory.InitializeItemDatabase();
        foreach (ItemData d in ItemFactory.GetAllItems().Values)
        {
            sb.Append(d.itemName);
            sb.Append(d.StatsLine());
        }
        sb.Append(Loc.T(Loc.L.You));
        sb.Append(Loc.T(Loc.L.Enemy));

        HashSet<char> uniq = new HashSet<char>(sb.ToString());
        List<char> chars = new List<char>(uniq);

        int missingCount = 0;
        const int chunk = 400;
        for (int i = 0; i < chars.Count; i += chunk)
        {
            string part = new string(chars.GetRange(i, Mathf.Min(chunk, chars.Count - i)).ToArray());
            string missing = null;
            if (!fontAsset.TryAddCharacters(part, out missing) && !string.IsNullOrEmpty(missing)) missingCount += missing.Length;
        }
        return missingCount;
    }

    /// <summary>随包字体优先；没有才去系统里找。</summary>
    private static bool EnsureSourceFont()
    {
        if (File.Exists(SourceFontAssetPath)) return true;

        string[] candidates =
        {
            "C:/Windows/Fonts/NotoSansSC-VF.ttf",
            "C:/Windows/Fonts/msyh.ttc",
            "C:/Windows/Fonts/simhei.ttf",
            "C:/Windows/Fonts/Deng.ttf",
        };
        foreach (string src in candidates)
        {
            if (!File.Exists(src)) continue;
            if (Path.GetExtension(src).ToLowerInvariant() == ".ttc") continue;
            File.Copy(src, SourceFontAssetPath, true);
            Debug.Log("[DemoFontBuilder] 使用字体: " + src);
            return true;
        }
        return false;
    }

    private static void ApplyAsDefaultFont(TMP_FontAsset fontAsset)
    {
        TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
        if (settings == null) return;

        SerializedObject so = new SerializedObject(settings);
        SerializedProperty prop = so.FindProperty("m_defaultFontAsset");
        if (prop == null) return;
        prop.objectReferenceValue = fontAsset;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
