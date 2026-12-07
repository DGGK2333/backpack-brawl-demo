using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
// 成就 ID。必须与 Steamworks 后台的 API Name 一字不差，否则客户端静默丢弃。
public static class Achievements {
    public const string FirstWin = "ACH_FIRST_WIN", ClearRun = "ACH_CLEAR_RUN", PerfectBackpack = "ACH_PERFECT_BACKPACK";
    public const string LegendaryFound = "ACH_LEGENDARY_FOUND", Combo20 = "ACH_COMBO_20", AllCodex = "ACH_ALL_CODEX";
    public static readonly string[] All = {
        FirstWin, ClearRun, PerfectBackpack, LegendaryFound, Combo20, AllCodex
    };
}
// 平台桥：用反射探测 Steamworks.NET，装上就上报成就与统计，没装就全部安全 no-op。 因此工程不依赖 Steamworks 程序集也能编译/运行——把 steam_api64.dll 放到 exe 同目录、 steam_appid.txt 写真实 AppID 即自动启用。
public static class SteamBridge {
    private static readonly object Gate = new object();
    private static bool resolved, ready;
    private static MethodInfo unlock, store, runCallbacks, shutdown;
    public static bool Available { get { Ensure(); return ready; } }
    public static string PlayerName {
        get {
            try {
                Type t = Resolve("Steamworks.SteamFriends");
                MethodInfo m = t != null ? t.GetMethod("GetPersonaName", Type.EmptyTypes) : null;
                return m != null ? m.Invoke(null, null) as string : null;
            } catch (Exception) { return null; }
        }
    }
    // 启动时调用一次。失败只记一次日志，之后所有调用都是空操作。
    public static void Initialize() {
        Ensure(); if (ready) return;
        try {
            Type api = Resolve("Steamworks.SteamAPI");
            MethodInfo init = api != null ? api.GetMethod("Init", Type.EmptyTypes) : null;
            if (init == null) { ready = false; return; }
            ready = init.Invoke(null, null) is bool ok && ok;
            if (ready) Debug.Log("[SteamBridge] Steam 已连接：" + (PlayerName ?? "unknown"));
        } catch (Exception e) { ready = false; Debug.Log("[SteamBridge] 初始化失败（按离线处理）: " + e.GetType().Name); }
    }
    public static void Shutdown() {
        Ensure();
        try { if (ready && shutdown != null) shutdown.Invoke(null, null); } catch (Exception) { }
        ready = false;
    }
    // 每帧调用，Steam 才能回执成就写入。
    public static void RunCallbacks() {
        if (!ready || runCallbacks == null) return;
        // 单次回调抛异常不该把整个 Steam 会话判定为不可用：成就与统计都还指望着它
        try { runCallbacks.Invoke(null, null); } catch (Exception) { }
    }
    public static void Unlock(string achievementId) {
        Ensure(); if (!ready || unlock == null || string.IsNullOrEmpty(achievementId)) return;
        try {
            unlock.Invoke(null, new object[] { achievementId }); if (store != null) store.Invoke(null, null);
            Debug.Log("[SteamBridge] 解锁成就 " + achievementId);
        } catch (Exception e) { Debug.LogWarning("[SteamBridge] 解锁失败 " + achievementId + ": " + e.GetType().Name); }
    }
    public static void Store() {
        if (!ready || store == null) return;
        try { store.Invoke(null, null); } catch (Exception) { }
    }
    private static void Ensure() {
        if (resolved) return;
        lock (Gate) {
            if (resolved) return; resolved = true;
            try {
                Type stats = Resolve("Steamworks.SteamUserStats");
                Type api = Resolve("Steamworks.SteamAPI");
                if (stats != null) {
                    unlock = Find(stats, "SetAchievement", 1);
                    store = Find(stats, "StoreStats", 0);
                }
                if (api != null) {
                    runCallbacks = Find(api, "RunCallbacks", 0);
                    shutdown = Find(api, "Shutdown", 0);
                }
            } catch (Exception) { }
        }
    }
    // 按名字找重载；给了类型就精确匹配第二个参数，避免 AmbiguousMatchException。
    private static MethodInfo Find(Type type, string name, int paramCount, Type second = null) {
        MethodInfo[] all = type.GetMethods(BindingFlags.Public | BindingFlags.Static);
        for (int i = 0; i < all.Length; i++) {
            ParameterInfo[] ps = all[i].GetParameters(); if (all[i].Name != name || ps.Length != paramCount) continue;
            if (second != null && ps[1].ParameterType != second) continue; return all[i];
        }
        return null;
    }
    private static Type Resolve(string fullName) {
        try {
            Type direct = Type.GetType(fullName + ", Steamworks.NET");
            if (direct != null) return direct; Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++) {
                Type found = loaded[i].GetType(fullName, false); if (found != null) return found;
            }
        } catch (Exception) { }
        return null;
    }
}
