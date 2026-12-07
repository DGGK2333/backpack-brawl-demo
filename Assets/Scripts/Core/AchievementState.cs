using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
// 成就的本地状态。 之前成就只往 Steam 上报，没装 steam_api64.dll 时等于完全不存在：既不进包、也不落盘，
// 玩家在离线或演示版里拿不到任何反馈。这里把「解锁了什么」落到 persistentDataPath 的 json，
// Steam 在线时再一并转发给 SteamBridge，因此本地进度、云存档与平台成就三者一致。
public static class AchievementState {
    private const string FileName = "achievements.json";
    // 写入中转文件：先写它再替换正式档，中途崩溃不会留下半截 JSON。
    private const string TempSuffix = ".tmp";
    [Serializable]
    private class Data {
        public int version = 1;
        public List<string> unlocked = new List<string>();
    }
    private static Data data;
    private static bool loaded;
    // 新解锁一项时触发，参数是成就 ID。界面层据此弹提示。
    public static event Action<string> Unlocked;
    // 名称键，次序与 Achievements.All 一一对应。描述键紧随名称键之后（Loc 里就是这么排的）。
    private static readonly Loc.L[] TitleKeys = {
        Loc.L.AchFirstWin, Loc.L.AchClearRun, Loc.L.AchFullBag, Loc.L.AchLegendary, Loc.L.AchCombo, Loc.L.AchCodex
    };
    // 全部成就数量。
    public static int Total => Achievements.All.Length;
    public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);
    public static int UnlockedCount {
        get { Load(); return data.unlocked.Count; }
    }
    public static bool IsUnlocked(string id) {
        Load(); return !string.IsNullOrEmpty(id) && data.unlocked.Contains(id);
    }
    // 解锁一项。已解锁的直接返回，不会重复触发事件或重复上报。
    public static void Unlock(string id) {
        if (string.IsNullOrEmpty(id)) return; Load(); if (data.unlocked.Contains(id)) return; data.unlocked.Add(id); Save(); SteamBridge.Unlock(id);
        if (Unlocked != null) Unlocked(id);
    }
    // 启动时把本地已解锁的重新推一次 Steam。解锁那一刻如果没装 steam_api64.dll、没联网或
    // Steam 没在跑，这一项就永远补不上去 —— 本地档是唯一可信来源。
    public static void ReplayToSteam() {
        if (!SteamBridge.Available) return; Load(); for (int i = 0; i < data.unlocked.Count; i++) SteamBridge.Unlock(data.unlocked[i]);
        SteamBridge.Store();
    }
    // 名字 / 描述文案：ID 在 <see cref="Achievements.All"/> 里的次序对应 Loc 里的一对相邻键。
    public static string NameOf(string id) { return Loc.T(KeyOf(id)); }
    public static string DescOf(string id) { return Loc.T((Loc.L)((int)KeyOf(id) + 1)); }
    private static Loc.L KeyOf(string id) { return TitleKeys[IndexOf(id)]; }
    private static int IndexOf(string id) {
        for (int i = 0; i < Achievements.All.Length; i++)
            if (Achievements.All[i] == id) return i;
        return 0;
    }
    private static void Load() {
        if (loaded) return; loaded = true; data = new Data();
        try {
            if (!File.Exists(Path)) return; Data read = JsonUtility.FromJson<Data>(File.ReadAllText(Path));
            if (read == null || read.unlocked == null) return; data = read;
        } catch (Exception e) {
            Debug.LogWarning("[AchievementState] 读取失败，已隔离为 .bad 并按全未解锁处理: " + e.Message);
            try {
                if (File.Exists(Path)) {
                    // 上一次隔离留下的 .bad 还在时 File.Move 会抛，坏档就永远留在原地每次都踩
                    string bad = Path + ".bad"; if (File.Exists(bad)) File.Delete(bad);
                    File.Move(Path, bad);
                }
            } catch (Exception) { }
        }
    }
    private static bool Save() {
        string target = Path, temp = target + TempSuffix;
        try {
            File.WriteAllText(temp, JsonUtility.ToJson(data));
            if (File.Exists(target)) {
                try { File.Replace(temp, target, null); } catch (Exception) { File.Delete(target); File.Move(temp, target); }
            } else {
                File.Move(temp, target);
            }
            return true;
        } catch (Exception e) {
            Debug.LogWarning("[AchievementState] 保存失败: " + e.Message);
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            return false;
        }
    }
}
