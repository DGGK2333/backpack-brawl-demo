using UnityEditor;
using UnityEngine;

/// <summary>一键重建全部资源与场景（字体 / 美术 / 场景）。</summary>
public static class DemoBuildAll
{
    [MenuItem("BackpackDemo/0. Build All", false, 0)]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("背包乱斗 Demo", "请先退出播放模式再重建。", "好");
            return;
        }

        DemoFontBuilder.BuildFontAsset();
        DemoArtBuilder.BuildArt();
        DemoSceneBuilder.BuildScene();
        Debug.Log("[DemoBuildAll] 字体 / 美术 / 场景 已全部重建完成");
    }
}
