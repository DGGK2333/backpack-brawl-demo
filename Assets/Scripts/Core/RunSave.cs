using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
// 存档里的一件背包物品（只存 ID 与摆放信息，属性从数据库还原）。
[Serializable]
public class SavedItem {
    public int id, x, y, stack = 1;
    public bool rotated;
}
// 一局的存档快照。
[Serializable]
public class SavedRun {
    public int version = 1, round = 1, gold = 15, speed = 1;
    // 本局累计高光（最高连击 / 最强一击 / 击败数）。旧存档没有这三个字段，读出来是 0。
    public int runCombo;
    public float runBestHit;
    public int runKills;
    public List<SavedItem> items = new List<SavedItem>();
    // 对手的装备：不存的话读档会重新随机一个对手，可以反复刷到软柿子的那个
    public List<SavedItem> enemyItems = new List<SavedItem>();
    // 打赢后待选的三选一祝福。不存的话「打赢→切后台/退出」会永久丢掉一次成长机会。
    public bool hasPendingBlessing;
    public List<int> pendingBlessing = new List<int>();
    public List<int> offers = new List<int>();
    // 已售出货位的序号（对应 offers 里非空项的次序）。不存的话读档会把买过的再卖一遍。
    public List<int> soldOffers = new List<int>();
    public List<int> blessings = new List<int>();
    // 货架是否被冻结（旧存档没有这个字段，读出来是 false，行为等同未冻结）。
    public bool shopFrozen;
}
// 局内存档：把回合、金币、背包摆位、商店货位写到 persistentDataPath。 中途退出游戏后下次进来自动提示「继续上一局」。
public static class RunSave {
    private const string FileName = "run_save.json";
    // 写入中转文件。先写它再替换正式档，中途崩溃不会留下半截 JSON。
    private const string TempSuffix = ".tmp";
    // 解析失败时把坏档改名留档，方便事后排查，也不会每局都弹一次「继续上一局？」。
    private const string BadSuffix = ".bad";
    public static string Path {
        get { return System.IO.Path.Combine(Application.persistentDataPath, FileName); }
    }
    // 「有没有存档」以能否读出合法回合为准：光看文件存在的话，一个版本不符的档
    // 会让标题亮着「继续 0 回合」，点进去才发现读不出。
    public static bool HasSave => PeekRound() > 0;
    // 只读回合数用于标题界面显示（读不到返回 0）。这里绝不碰文件：
    // 光是打开标题界面就把玩家的存档改名成 .bad 是不可接受的副作用。
    public static int PeekRound() {
        try {
            if (!File.Exists(Path)) return 0; SavedRun data = JsonUtility.FromJson<SavedRun>(File.ReadAllText(Path));
            if (data == null || data.version != 1) return 0; return data.round >= 1 && data.round <= GameFlow.MaxRounds ? data.round : 0;
        } catch (Exception) { return 0; }
    }
    public static bool Save(SavedRun data) {
        if (data == null) return false; string target = Path, temp = target + TempSuffix;
        try {
            string json = JsonUtility.ToJson(data); File.WriteAllText(temp, json);
            // 原子替换：正式档要么是旧的完整内容，要么是新的完整内容
            if (File.Exists(target)) {
                try { File.Replace(temp, target, null); } catch (Exception) {
                    // 部分文件系统不支持 Replace（FAT / 网络盘），退回删除后改名
                    File.Delete(target); File.Move(temp, target);
                }
            } else {
                File.Move(temp, target);
            }
            return true;
        } catch (Exception e) {
            Debug.LogWarning("[RunSave] 保存失败: " + e.Message);
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            return false;
        }
    }
    public static SavedRun Load() {
        string json;
        try {
            if (!File.Exists(Path)) return null; json = File.ReadAllText(Path);
        } catch (Exception e) {
            Debug.LogWarning("[RunSave] 读取失败: " + e.Message);
            return null;
        }
        // 空档 / 坏档：留一份 .bad 供排查，然后当成没有存档。
        // 以前这里静默返回 null，坏档会一直躺在磁盘上，之后的每一局都会先白问一次「继续上一局？」。
        if (string.IsNullOrEmpty(json)) {
            Quarantine(); return null;
        }
        SavedRun data = null;
        try { data = JsonUtility.FromJson<SavedRun>(json); } catch (Exception e) {
            Debug.LogWarning("[RunSave] 存档解析失败: " + e.Message);
        }
        if (data == null) {
            Quarantine(); return null;
        }
        // 版本不符 / 回合越界不动文件：将来做迁移时还要读它，删了才是真的丢档。
        if (data.version != 1 || data.round < 1 || data.round > GameFlow.MaxRounds) return null; return data;
    }
    // 把读不出来的存档改名成 .bad，避免它一直挡住「新开一局」。
    private static void Quarantine() {
        try {
            string bad = Path + BadSuffix; if (File.Exists(bad)) File.Delete(bad); File.Move(Path, bad);
            Debug.LogWarning("[RunSave] 存档无法解析，已移动到 " + bad);
        } catch (Exception e) {
            Debug.LogWarning("[RunSave] 隔离坏档失败: " + e.Message);
        }
    }
    public static void Clear() {
        try {
            if (File.Exists(Path)) File.Delete(Path);
        } catch (Exception e) {
            Debug.LogWarning("[RunSave] 删除失败: " + e.Message);
        }
    }
}
