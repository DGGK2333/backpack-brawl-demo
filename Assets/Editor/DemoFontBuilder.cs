using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using TMPro;

/// <summary>
/// 构建项目用的中文字体资产（TMP）。
/// 说明：TMP Essentials 自带 LiberationSans 不含中文字形，需要从系统字体生成动态 SDF 图集。
/// </summary>
public static class DemoFontBuilder
{
    private const string FontDir = "Assets/Resources/Fonts";
    private const string SourceFontAssetPath = "Assets/Fonts/GameFontSource.ttf";
    private const string OutputAssetPath = FontDir + "/GameFont SDF.asset";

    [MenuItem("BackpackDemo/1. Build Font Asset")]
    public static void BuildFontAsset()
    {
        EnsureFolder("Assets/Fonts");
        EnsureFolder("Assets/Resources");
        EnsureFolder(FontDir);

        if (!TryCopySourceFont())
        {
            Debug.LogError("[DemoFontBuilder] 找不到可用的系统中文字体，请手动放置一个 ttf 到 " + SourceFontAssetPath);
            return;
        }

        AssetDatabase.ImportAsset(SourceFontAssetPath, ImportAssetOptions.ForceUpdate);
        Font font = AssetDatabase.LoadAssetAtPath<Font>(SourceFontAssetPath);
        if (font == null)
        {
            Debug.LogError("[DemoFontBuilder] 字体导入失败: " + SourceFontAssetPath);
            return;
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            font, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);

        if (fontAsset == null)
        {
            Debug.LogError("[DemoFontBuilder] TMP_FontAsset.CreateFontAsset 返回空");
            return;
        }

        fontAsset.name = "GameFont SDF";

        // 覆盖旧资产
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputAssetPath) != null)
        {
            AssetDatabase.DeleteAsset(OutputAssetPath);
        }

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

        Debug.Log("[DemoFontBuilder] 字体资产已生成: " + OutputAssetPath);
    }

    private static bool TryCopySourceFont()
    {
        string[] candidates =
        {
            "C:/Windows/Fonts/Deng.ttf",      // 等线
            "C:/Windows/Fonts/simhei.ttf",    // 黑体
            "C:/Windows/Fonts/simsun.ttc",    // 宋体
            "C:/Windows/Fonts/msyh.ttc",      // 微软雅黑
        };

        foreach (string src in candidates)
        {
            if (!File.Exists(src)) continue;
            string ext = Path.GetExtension(src).ToLowerInvariant();
            if (ext == ".ttc") continue; // Unity 字体导入只支持 ttf/otf
            File.Copy(src, SourceFontAssetPath, true);
            Debug.Log("[DemoFontBuilder] 使用系统字体: " + src);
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
        if (prop != null)
        {
            prop.objectReferenceValue = fontAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
