using System;
using System.IO;
using UnityEngine;
// 长期纪录：最高回合、通关次数、累计开局数、最高连击、最强一击、总击杀。
// 存在 persistentDataPath/records.json 而不是 PlayerPrefs——PlayerPrefs 在 Windows 上落到注册表，
// Steam 自动云同步不到，换台机器进度就没了。旧版 PlayerPrefs 里的值会在首次读取时迁移过来。
public static class RunRecords {
    private const string FileName = "records.json";
    // 写入中转文件：先写它再替换正式档，中途崩溃不会留下半截 JSON。
    private const string TempSuffix = ".tmp";
    // 旧版键名，只用于一次性迁移。
    private const string KeyBest = "bp_best_round", KeyClears = "bp_clears", KeyRuns = "bp_runs", KeyCombo = "bp_max_combo";
    private const string KeyHit = "bp_best_hit", KeyKills = "bp_kills", MigratedKey = "bp_records_migrated_v1";
    [Serializable]
    private class Data {
        public int version = 1;
        public int bestRound, clears, runs, maxCombo, kills;
        public float bestHit;
    }
    private static Data data;
    private static bool loaded;
    public static int BestRound { get { Ensure(); return data.bestRound; } }
    public static int Clears { get { Ensure(); return data.clears; } }
    public static int Runs { get { Ensure(); return data.runs; } }
    public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);
    public static void Load() { Ensure(); }
    private static void Ensure() {
        if (loaded) return; loaded = true; data = Read(); if (data != null) return; data = new Data();
        // 首次运行且还没迁移过：把旧的 PlayerPrefs 纪录搬过来
        if (PlayerPrefs.GetInt(MigratedKey, 0) != 1) {
            data.bestRound = PlayerPrefs.GetInt(KeyBest, 0); data.clears = PlayerPrefs.GetInt(KeyClears, 0);
            data.runs = PlayerPrefs.GetInt(KeyRuns, 0); data.maxCombo = PlayerPrefs.GetInt(KeyCombo, 0);
            data.bestHit = PlayerPrefs.GetFloat(KeyHit, 0f); data.kills = PlayerPrefs.GetInt(KeyKills, 0);
            PlayerPrefs.SetInt(MigratedKey, 1); PlayerPrefs.Save(); // 不 Save 的话进程被掐掉就会再迁移一次
        }
        if (data.bestRound > 0 || data.clears > 0 || data.runs > 0) Save();
    }
    private static Data Read() {
        try {
            if (!File.Exists(Path)) return null;
            Data read = JsonUtility.FromJson<Data>(File.ReadAllText(Path));
            if (read != null) return read;
        } catch (Exception e) {
            Debug.LogWarning("[RunRecords] 读取失败，已隔离为 .bad 并按空纪录处理: " + e.Message);
        }
        // 文件在但读不出来：先留档再当空纪录，否则下一次 Save() 会用全 0 覆盖掉历史最好成绩
        Quarantine(); return null;
    }
    private static void Quarantine() {
        try {
            string target = Path; if (!File.Exists(target)) return;
            string bad = target + ".bad"; if (File.Exists(bad)) File.Delete(bad);
            File.Move(target, bad);
        } catch (Exception e) { Debug.LogWarning("[RunRecords] 隔离坏纪录文件失败: " + e.Message); }
    }
    public static void BeginRun() {
        Ensure(); data.runs++; Save();
    }
    // 提交一局成绩（含本局最佳连击 / 最高单次伤害 / 击杀数）。
    public static bool Submit(int roundReached, bool cleared, int runCombo, float runBestHit, int runKills) {
        Ensure(); bool record = roundReached > data.bestRound; if (record) data.bestRound = roundReached; if (cleared) data.clears++;
        if (runCombo > data.maxCombo) data.maxCombo = runCombo; if (runBestHit > data.bestHit) data.bestHit = runBestHit;
        if (runKills > 0) data.kills += runKills; Save(); return record;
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
            Debug.LogWarning("[RunRecords] 保存失败: " + e.Message);
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            return false;
        }
    }
}
