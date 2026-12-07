using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>一键生成可运行的 Main 场景。</summary>
public static class DemoSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("BackpackDemo/3. Build Scene")]
    public static void BuildScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[DemoSceneBuilder] 请先退出播放模式");
            return;
        }

        UnityEngine.SceneManagement.Scene scene =
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 相机
        GameObject camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        Camera cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 1f);
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGO.transform.position = new Vector3(0f, 0f, -10f);
        camGO.AddComponent<AudioListener>();

        // EventSystem
        GameObject esGO = new GameObject("EventSystem");
        esGO.AddComponent<EventSystem>();
        esGO.AddComponent<StandaloneInputModule>();

        // Canvas
        GameObject canvasGO = new GameObject("GameCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        MainUIManager hud = canvasGO.AddComponent<MainUIManager>();
        hud.BuildUI();

        // 游戏流程根节点
        GameObject gameGO = new GameObject("Game");
        GameFlow flow = gameGO.AddComponent<GameFlow>();

        SerializedObject so = new SerializedObject(flow);
        SerializedProperty hudProp = so.FindProperty("hud");
        if (hudProp != null) hudProp.objectReferenceValue = hud;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        AddSceneToBuildSettings(ScenePath);

        Debug.Log("[DemoSceneBuilder] 场景已生成: " + ScenePath);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(ScenePath);
    }

    private static void AddSceneToBuildSettings(string path)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
            if (scenes[i].path == path) return;

        EditorBuildSettingsScene[] next = new EditorBuildSettingsScene[scenes.Length + 1];
        next[0] = new EditorBuildSettingsScene(path, true);
        for (int i = 0; i < scenes.Length; i++) next[i + 1] = scenes[i];
        EditorBuildSettings.scenes = next;
    }
}
