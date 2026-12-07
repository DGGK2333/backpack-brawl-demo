using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>成就 ID。必须与 Steamworks 后台的 API Name 一字不差，否则客户端静默丢弃。</summary>
public static class Achievements
{
    public const string FirstWin = "ACH_FIRST_WIN";
    public const string ClearRun = "ACH_CLEAR_RUN";
    public const string PerfectBackpack = "ACH_PERFECT_BACKPACK";
    public const string LegendaryFound = "ACH_LEGENDARY_FOUND";
    public const string Combo20 = "ACH_COMBO_20";
    public const string AllCodex = "ACH_ALL_CODEX";

    public static readonly string[] All =
    {
        FirstWin, ClearRun, PerfectBackpack, LegendaryFound, Combo20, AllCodex
    };
}

/// <summary>
/// 平台桥：用反射探测 Steamworks.NET，装上就上报成就与统计，没装就全部安全 no-op。
/// 因此工程不依赖 Steamworks 程序集也能编译/运行——把 steam_api64.dll 放到 exe 同目录、
/// steam_appid.txt 写真实 AppID 即自动启用。
/// </summary>
public static class SteamBridge
{
    private static readonly object Gate = new object();
    private static bool resolved;
    private static bool ready;
    private static MethodInfo unlock, setStatInt, store, runCallbacks, shutdown, getStatFloat;

    public static bool Available { get { Ensure(); return ready; } }
    public static bool Detected { get { return Assembly() != null; } }
    public static string PlayerName
    {
        get
        {
            try
            {
                Type t = Resolve("Steamworks.SteamFriends");
                MethodInfo m = t != null ? t.GetMethod("GetPersonaName", Type.EmptyTypes) : null;
                return m != null ? m.Invoke(null, null) as string : null;
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>启动时调用一次。失败只记一次日志，之后所有调用都是空操作。</summary>
    public static void Initialize()
    {
        Ensure();
        if (ready) return;
        try
        {
            Type api = Resolve("Steamworks.SteamAPI");
            MethodInfo init = api != null ? api.GetMethod("Init", Type.EmptyTypes) : null;
            if (init == null) { ready = false; return; }
            ready = init.Invoke(null, null) is bool ok && ok;
            if (ready) Debug.Log("[SteamBridge] Steam 已连接：" + (PlayerName ?? "unknown"));
        }
        catch (Exception e) { ready = false; Debug.Log("[SteamBridge] 初始化失败（按离线处理）: " + e.GetType().Name); }
    }

    public static void Shutdown()
    {
        Ensure();
        try { if (ready && shutdown != null) shutdown.Invoke(null, null); }
        catch (Exception) { }
        ready = false;
    }

    /// <summary>每帧调用，Steam 才能回执成就写入。</summary>
    public static void RunCallbacks()
    {
        if (!ready || runCallbacks == null) return;
        try { runCallbacks.Invoke(null, null); }
        catch (Exception) { ready = false; }
    }

    public static void Unlock(string achievementId)
    {
        Ensure();
        if (!ready || unlock == null || string.IsNullOrEmpty(achievementId)) return;
        try
        {
            unlock.Invoke(null, new object[] { achievementId });
            if (store != null) store.Invoke(null, null);
            Debug.Log("[SteamBridge] 解锁成就 " + achievementId);
        }
        catch (Exception e) { Debug.LogWarning("[SteamBridge] 解锁失败 " + achievementId + ": " + e.GetType().Name); }
    }

    public static void SetStat(string name, int value)
    {
        Ensure();
        if (!ready || setStatInt == null) return;
        try { setStatInt.Invoke(null, new object[] { name, value }); }
        catch (Exception) { }
    }

    public static void Store()
    {
        if (!ready || store == null) return;
        try { store.Invoke(null, null); }
        catch (Exception) { }
    }

    public static float GetStatFloat(string name)
    {
        Ensure();
        if (!ready || getStatFloat == null) return 0f;
        try
        {
            object[] args = { name, 0f };
            getStatFloat.Invoke(null, args);
            return (float)args[1];
        }
        catch (Exception) { return 0f; }
    }

    private static void Ensure()
    {
        if (resolved) return;
        lock (Gate)
        {
            if (resolved) return;
            resolved = true;
            try
            {
                Type stats = Resolve("Steamworks.SteamUserStats");
                Type api = Resolve("Steamworks.SteamAPI");
                if (stats != null)
                {
                    unlock = Find(stats, "SetAchievement", 1);
                    setStatInt = Find(stats, "SetStat", 2, typeof(int));
                    getStatFloat = Find(stats, "GetStat", 2, typeof(float));
                    store = Find(stats, "StoreStats", 0);
                }
                if (api != null)
                {
                    runCallbacks = Find(api, "RunCallbacks", 0);
                    shutdown = Find(api, "Shutdown", 0);
                }
            }
            catch (Exception) { }
        }
    }

    /// <summary>按名字找重载；给了类型就精确匹配第二个参数，避免 AmbiguousMatchException。</summary>
    private static MethodInfo Find(Type type, string name, int paramCount, Type second = null)
    {
        MethodInfo[] all = type.GetMethods(BindingFlags.Public | BindingFlags.Static);
        for (int i = 0; i < all.Length; i++)
        {
            ParameterInfo[] ps = all[i].GetParameters();
            if (all[i].Name != name || ps.Length != paramCount) continue;
            if (second != null && ps[1].ParameterType != second) continue;
            return all[i];
        }
        return null;
    }

    private static Assembly Assembly()
    {
        Type t = TypeName();
        return t != null ? t.Assembly : null;
    }

    private static Type TypeName() { return Resolve("Steamworks.SteamAPI"); }

    private static Type Resolve(string fullName)
    {
        try
        {
            Type direct = Type.GetType(fullName + ", Steamworks.NET");
            if (direct != null) return direct;
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++)
            {
                Type found = loaded[i].GetType(fullName, false);
                if (found != null) return found;
            }
        }
        catch (Exception) { }
        return null;
    }

    /// <summary>云存档：不可用时返回 false / null，调用方回落本地。</summary>
    public static bool CloudSave(string fileName, byte[] data)
    {
        Ensure();
        if (!ready || data == null) return false;
        try
        {
            Type rs = Resolve("Steamworks.SteamRemoteStorage");
            MethodInfo write = rs != null ? Find(rs, "FileWrite", 2) : null;
            if (write == null) return false;
            return write.Invoke(null, new object[] { fileName, data }) is bool ok && ok;
        }
        catch (Exception) { return false; }
    }

    public static byte[] CloudLoad(string fileName)
    {
        Ensure();
        if (!ready) return null;
        try
        {
            Type rs = Resolve("Steamworks.SteamRemoteStorage");
            if (rs == null) return null;
            MethodInfo exists = Find(rs, "FileExists", 1);
            MethodInfo size = Find(rs, "GetFileSize", 1);
            if (exists == null || size == null) return null;
            if (!(exists.Invoke(null, new object[] { fileName }) is bool ok && ok)) return null;

            int bytes = (int)size.Invoke(null, new object[] { fileName });
            if (bytes <= 0) return null;

            MethodInfo read = null;
            MethodInfo[] all = rs.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < all.Length; i++)
                if (all[i].Name == "FileRead" && all[i].GetParameters().Length == 2 &&
                    all[i].GetParameters()[1].ParameterType == typeof(byte[])) read = all[i];
            if (read == null) return null;

            object[] args = { fileName, new byte[bytes] };
            read.Invoke(null, args);
            return args[1] as byte[];
        }
        catch (Exception) { return null; }
    }
}
