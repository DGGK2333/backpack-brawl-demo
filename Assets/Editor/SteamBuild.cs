// ===========================================================================
// SteamBuild —— 一键打 Windows（Steam）包
//
// 菜单：BackpackDemo/9. Build for Steam
//
// 这个脚本不引用 Steamworks SDK / Steamworks.NET，没有装它们的机器上照样编译、
// 照样出包。它只负责：设好 PlayerSettings → BuildPipeline 出 exe →
// 把 steam_appid.txt 一起复制到输出目录 → 生成上传说明。
// ===========================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Steam 平台打包入口。</summary>
public static class SteamBuild
{
    private const string MenuPath = "BackpackDemo/9. Build for Steam";

    /// <summary>公司名。Steam 后台的开发者名可以不同，这里只影响 exe 属性与存档目录。</summary>
    private const string CompanyName = "BackpackBrawl";
    /// <summary>产品名，同时是 exe 名与输出文件夹名。</summary>
    private const string ProductName = "BackpackBrawl";
    /// <summary>ProjectSettings 里没写版本时的兜底版本号。</summary>
    private const string DefaultVersion = "0.9.0";

    /// <summary>输出目录（工程根目录下的相对路径）。</summary>
    private const string OutputDirRelative = "Build/Steam/BackpackBrawl";
    private const string ExeName = "BackpackBrawl.exe";
    /// <summary>Steam 相关附属文件放在上一级，方便连同说明一起上传。</summary>
    private const string SteamRootRelative = "Build/Steam";
    private const string AppIdFileName = "steam_appid.txt";
    /// <summary>480 是 Spacewar，Valve 官方给的测试用 AppID。</summary>
    private const string PlaceholderAppId = "480";

    private const int DefaultWidth = 1920;
    private const int DefaultHeight = 1080;

    /// <summary>工程根目录（Assets 的上一级）。</summary>
    private static string ProjectRoot
    {
        get { return Path.GetDirectoryName(Application.dataPath); }
    }

    // =======================================================================
    // 菜单入口
    // =======================================================================

    [MenuItem(MenuPath, false, 90)]
    public static void BuildForSteam()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("背包乱斗", "请先退出播放模式再打包。", "好");
            return;
        }

        if (BuildPipeline.isBuildingPlayer)
        {
            EditorUtility.DisplayDialog("背包乱斗", "已经在打包中，请等当前构建结束。", "好");
            return;
        }

        string[] scenes = CollectScenes();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("背包乱斗",
                "Build Settings 里没有启用的场景，打包中止。\n请先把主场景加进去并勾选。", "好");
            return;
        }

        string version = ReadProjectVersion();
        ApplyPlayerSettings(version);

        string outputDir = Path.GetFullPath(Path.Combine(ProjectRoot, OutputDirRelative));
        string exePath = Path.Combine(outputDir, ExeName);

        try
        {
            if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("背包乱斗", "创建输出目录失败：\n" + e.Message, "好");
            return;
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        Debug.Log("[SteamBuild] 开始打包 → " + exePath + "（版本 " + version + "）");
        BuildReport report = BuildPipeline.BuildPlayer(options);

        if (report == null || report.summary.result != BuildResult.Succeeded)
        {
            string err = report == null ? "BuildPipeline 返回 null" : report.summary.result.ToString();
            Debug.LogError("[SteamBuild] 打包失败: " + err);
            EditorUtility.DisplayDialog("背包乱斗", "打包失败：" + err + "\n详见 Console。", "好");
            return;
        }

        // 出包成功才复制 AppID，避免留下半成品目录
        CopyAppIdFile(outputDir);
        string readmePath = WriteUploadReadme();
        AssetDatabase.Refresh();

        Debug.Log("[SteamBuild] 打包完成 → " + exePath);
        Debug.Log("[SteamBuild] 上传说明 → " + readmePath);

        EditorUtility.DisplayDialog("背包乱斗",
            "打包完成\n\n" + exePath +
            "\n\nsteam_appid.txt 已复制到输出目录。" +
            "\n上传步骤见 " + SteamRootRelative + "/README.txt", "好");

        EditorUtility.RevealInFinder(outputDir);
    }

    // =======================================================================
    // 设置
    // =======================================================================

    /// <summary>设置 PlayerSettings 里 Steam 版本需要的项。</summary>
    private static void ApplyPlayerSettings(string version)
    {
        PlayerSettings.companyName = CompanyName;
        PlayerSettings.productName = ProductName;
        PlayerSettings.bundleVersion = string.IsNullOrEmpty(version) ? DefaultVersion : version;

        // 默认全屏 1920x1080
        PlayerSettings.defaultScreenWidth = DefaultWidth;
        PlayerSettings.defaultScreenHeight = DefaultHeight;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.allowFullscreenSwitch = true;

        // 切出去不暂停（Steam 覆盖层 / 语音时体验更好），并且允许改窗口大小
        PlayerSettings.runInBackground = true;
        PlayerSettings.resizableWindow = true;
    }

    /// <summary>
    /// 从 ProjectSettings/ProjectSettings.asset 里读 bundleVersion。
    /// 读不到就用 <see cref="DefaultVersion"/>。
    /// </summary>
    private static string ReadProjectVersion()
    {
        try
        {
            string path = Path.Combine(ProjectRoot, "ProjectSettings/ProjectSettings.asset");
            if (!File.Exists(path)) return DefaultVersion;

            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimStart();
                if (!line.StartsWith("bundleVersion:", StringComparison.Ordinal)) continue;

                string value = line.Substring("bundleVersion:".Length).Trim().Trim('"').Trim();
                if (!string.IsNullOrEmpty(value)) return value;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SteamBuild] 读取工程版本失败，使用默认版本 " + DefaultVersion + ": " + e.Message);
        }

        return DefaultVersion;
    }

    /// <summary>取 Build Settings 里已启用的场景。</summary>
    private static string[] CollectScenes()
    {
        List<string> scenes = new List<string>();
        EditorBuildSettingsScene[] all = EditorBuildSettings.scenes;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || !all[i].enabled) continue;
            if (string.IsNullOrEmpty(all[i].path)) continue;
            scenes.Add(all[i].path);
        }
        return scenes.ToArray();
    }

    // =======================================================================
    // 附属文件
    // =======================================================================

    /// <summary>
    /// 把工程根目录的 steam_appid.txt 复制到 exe 同目录。
    /// 文件里只有 AppID 数字：Steam 是按整数解析这一行的，写注释会解析失败。
    /// 根目录没有该文件时，这里补一个占位版。
    /// </summary>
    private static void CopyAppIdFile(string outputDir)
    {
        try
        {
            string source = Path.Combine(ProjectRoot, AppIdFileName);
            string target = Path.Combine(outputDir, AppIdFileName);

            if (File.Exists(source))
            {
                File.Copy(source, target, true);
                Debug.Log("[SteamBuild] 已复制 " + AppIdFileName + " → " + target);
                return;
            }

            File.WriteAllText(target, PlaceholderAppId + Environment.NewLine);
            Debug.LogWarning("[SteamBuild] 工程根目录没有 " + AppIdFileName +
                             "，已在输出目录写入占位 AppID " + PlaceholderAppId + "（Spacewar，仅测试用）");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SteamBuild] 复制 " + AppIdFileName + " 失败: " + e.Message);
        }
    }

    /// <summary>生成上传 Steam 的中文说明。</summary>
    private static string WriteUploadReadme()
    {
        string steamRoot = Path.GetFullPath(Path.Combine(ProjectRoot, SteamRootRelative));
        string path = Path.Combine(steamRoot, "README.txt");

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("背包乱斗 / BackpackBrawl —— Steam 上传说明");
        sb.AppendLine("==========================================");
        sb.AppendLine();
        sb.AppendLine("本目录由 Unity 菜单 BackpackDemo/9. Build for Steam 生成。");
        sb.AppendLine("直接上传的目录是：" + OutputDirRelative + "/");
        sb.AppendLine();
        sb.AppendLine("1. 先改 AppID");
        sb.AppendLine("   - " + OutputDirRelative + "/" + AppIdFileName + " 当前内容多为 480（Spacewar 测试 ID）。");
        sb.AppendLine("   - 换成自己在 Steamworks 后台的真实 AppID，**只留数字，不要写注释**：");
        sb.AppendLine("     Steam 按整数解析这个文件，多一行注释会读成 0。");
        sb.AppendLine();
        sb.AppendLine("2. 建 Depots（Steamworks 后台 → SteamPipe → Depots）");
        sb.AppendLine("   - 新建一个 Windows depot，建议命名 BackpackBrawl_win64。");
        sb.AppendLine("   - 语言选 All languages，Content Root 指向本机打包目录。");
        sb.AppendLine();
        sb.AppendLine("3. 写 depot 配置文件 app_build_<AppID>.vdf");
        sb.AppendLine("   \"AppBuild\"");
        sb.AppendLine("   {");
        sb.AppendLine("     \"AppID\" \"<你的AppID>\"");
        sb.AppendLine("     \"Desc\"  \"BackpackBrawl build\"");
        sb.AppendLine("     \"BuildOutput\" \"..\\\\output\\\\\"");
        sb.AppendLine("     \"ContentRoot\" \"<本机 Build/Steam/BackpackBrawl 的绝对路径>\"");
        sb.AppendLine("     \"Depots\"");
        sb.AppendLine("     {");
        sb.AppendLine("       \"<DepotID>\" \"depot_build_<DepotID>.vdf\"");
        sb.AppendLine("     }");
        sb.AppendLine("   }");
        sb.AppendLine();
        sb.AppendLine("4. 上传（SteamCMD）");
        sb.AppendLine("   steamcmd +login <账号> +run_app_build <app_build_<AppID>.vdf 的绝对路径> +quit");
        sb.AppendLine("   上传完成后在后台把该 build 设为 default branch，并 Set Build Live。");
        sb.AppendLine();
        sb.AppendLine("5. 启动项");
        sb.AppendLine("   - Launch Options 填 " + ExeName + "（工作目录留空即 exe 同级）。");
        sb.AppendLine("   - 若要指定运行库，可改成 \"" + ExeName + "\" %command%。");
        sb.AppendLine();
        sb.AppendLine("6. 发布前自检");
        sb.AppendLine("   - exe 同目录必须同时有：" + ExeName + "、" + ProductName + "_Data\\、" +
                      "UnityPlayer.dll、MonoBleedingEdge\\、" + AppIdFileName + "。");
        sb.AppendLine("   - 正式包请删掉 " + AppIdFileName + "：走 Steam 客户端启动时 AppID 由客户端给，");
        sb.AppendLine("     留 480 会让游戏以 Spacewar 身份跑，成就写不进你的 App。");
        sb.AppendLine("   - 确认 PlayerSettings 里的版本号与 Steamworks 后台 build 说明一致。");
        sb.AppendLine();
        sb.AppendLine("注意：所有数值（AppID / DepotID / 账号）都要换成自己的，上面的 <尖括号> 都是占位。");

        try
        {
            if (!Directory.Exists(steamRoot)) Directory.CreateDirectory(steamRoot);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SteamBuild] 写上传说明失败: " + e.Message);
        }

        return path;
    }
}
