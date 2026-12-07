using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>存档里的一件背包物品（只存 ID 与摆放信息，属性从数据库还原）。</summary>
[Serializable]
public class SavedItem
{
    public int id;
    public int x;
    public int y;
    public int stack = 1;
    public bool rotated;
}

/// <summary>一局的存档快照。</summary>
[Serializable]
public class SavedRun
{
    public int version = 1;
    public int round = 1;
    public int gold = 15;
    public int speed = 1;
    /// <summary>本局累计高光（最高连击 / 最强一击 / 击败数）。旧存档没有这三个字段，读出来是 0。</summary>
    public int runCombo;
    public float runBestHit;
    public int runKills;
    public List<SavedItem> items = new List<SavedItem>();
    public List<int> offers = new List<int>();
    /// <summary>已售出货位的序号（对应 offers 里非空项的次序）。不存的话读档会把买过的再卖一遍。</summary>
    public List<int> soldOffers = new List<int>();
    public List<int> blessings = new List<int>();
    public bool hasOffers;
    /// <summary>货架是否被冻结（旧存档没有这个字段，读出来是 false，行为等同未冻结）。</summary>
    public bool shopFrozen;
    public int language;
}

/// <summary>
/// 局内存档：把回合、金币、背包摆位、商店货位写到 persistentDataPath。
/// 中途退出游戏后下次进来自动提示「继续上一局」。
/// </summary>
public static class RunSave
{
    private const string FileName = "run_save.json";
    /// <summary>写入中转文件。先写它再替换正式档，中途崩溃不会留下半截 JSON。</summary>
    private const string TempSuffix = ".tmp";
    /// <summary>解析失败时把坏档改名留档，方便事后排查，也不会每局都弹一次「继续上一局？」。</summary>
    private const string BadSuffix = ".bad";

    public static string Path
    {
        get { return System.IO.Path.Combine(Application.persistentDataPath, FileName); }
    }

    public static bool HasSave
    {
        get
        {
            try { return File.Exists(Path); }
            catch (Exception) { return false; }
        }
    }

    /// <summary>不完整解析，只读回合数用于标题界面显示（读不到返回 0）。</summary>
    public static int PeekRound()
    {
        SavedRun data = Load();
        return data != null ? data.round : 0;
    }

    public static bool Save(SavedRun data)
    {
        if (data == null) return false;

        string target = Path;
        string temp = target + TempSuffix;
        try
        {
            string json = JsonUtility.ToJson(data);
            File.WriteAllText(temp, json);

            // 原子替换：正式档要么是旧的完整内容，要么是新的完整内容
            if (File.Exists(target))
            {
                try { File.Replace(temp, target, null); }
                catch (Exception)
                {
                    // 部分文件系统不支持 Replace（FAT / 网络盘），退回删除后改名
                    File.Delete(target);
                    File.Move(temp, target);
                }
            }
            else
            {
                File.Move(temp, target);
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RunSave] 保存失败: " + e.Message);
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            return false;
        }
    }

    public static SavedRun Load()
    {
        string json;
        try
        {
            if (!File.Exists(Path)) return null;
            json = File.ReadAllText(Path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RunSave] 读取失败: " + e.Message);
            return null;
        }

        // 空档 / 坏档：留一份 .bad 供排查，然后当成没有存档。
        // 以前这里静默返回 null，坏档会一直躺在磁盘上，之后的每一局都会先白问一次「继续上一局？」。
        if (string.IsNullOrEmpty(json))
        {
            Quarantine();
            return null;
        }

        SavedRun data = null;
        try { data = JsonUtility.FromJson<SavedRun>(json); }
        catch (Exception e)
        {
            Debug.LogWarning("[RunSave] 存档解析失败: " + e.Message);
        }
        if (data == null)
        {
            Quarantine();
            return null;
        }

        // 版本不符不动文件：将来做迁移时还要读它
        if (data.version != 1) return null;
        if (data.round < 1 || data.round > GameFlow.MaxRounds) return null;
        return data;
    }

    /// <summary>把读不出来的存档改名成 .bad，避免它一直挡住「新开一局」。</summary>
    private static void Quarantine()
    {
        try
        {
            string bad = Path + BadSuffix;
            if (File.Exists(bad)) File.Delete(bad);
            File.Move(Path, bad);
            Debug.LogWarning("[RunSave] 存档无法解析，已移动到 " + bad);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RunSave] 隔离坏档失败: " + e.Message);
        }
    }

    public static void Clear()
    {
        try
        {
            if (File.Exists(Path)) File.Delete(Path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RunSave] 删除失败: " + e.Message);
        }
    }
}
