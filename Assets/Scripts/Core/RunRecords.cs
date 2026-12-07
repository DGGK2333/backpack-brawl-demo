using UnityEngine;

/// <summary>
/// 本地纪录：最高回合、通关次数、累计开局数。存于 PlayerPrefs。
/// </summary>
public static class RunRecords
{
    private const string KeyBest = "bp_best_round";
    private const string KeyClears = "bp_clears";
    private const string KeyRuns = "bp_runs";
    private const string KeyCombo = "bp_max_combo";
    private const string KeyHit = "bp_best_hit";
    private const string KeyKills = "bp_kills";

    private static bool loaded;

    public static int BestRound { get; private set; }
    public static int Clears { get; private set; }
    public static int Runs { get; private set; }
    public static int MaxCombo { get; private set; }
    public static float BestHit { get; private set; }
    public static int Kills { get; private set; }

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        BestRound = PlayerPrefs.GetInt(KeyBest, 0);
        Clears = PlayerPrefs.GetInt(KeyClears, 0);
        Runs = PlayerPrefs.GetInt(KeyRuns, 0);
        MaxCombo = PlayerPrefs.GetInt(KeyCombo, 0);
        BestHit = PlayerPrefs.GetFloat(KeyHit, 0f);
        Kills = PlayerPrefs.GetInt(KeyKills, 0);
    }

    public static void BeginRun()
    {
        Load();
        Runs++;
        PlayerPrefs.SetInt(KeyRuns, Runs);
        PlayerPrefs.Save();
    }

    /// <summary>提交一局成绩，返回是否刷新了最高回合纪录。</summary>
    public static bool Submit(int roundReached, bool cleared)
    {
        return Submit(roundReached, cleared, 0, 0f, 0);
    }

    /// <summary>提交一局成绩（含本局最佳连击 / 最高单次伤害 / 击杀数）。</summary>
    public static bool Submit(int roundReached, bool cleared, int runCombo, float runBestHit, int runKills)
    {
        Load();
        bool record = roundReached > BestRound;

        if (record)
        {
            BestRound = roundReached;
            PlayerPrefs.SetInt(KeyBest, BestRound);
        }
        if (cleared)
        {
            Clears++;
            PlayerPrefs.SetInt(KeyClears, Clears);
        }
        if (runCombo > MaxCombo)
        {
            MaxCombo = runCombo;
            PlayerPrefs.SetInt(KeyCombo, MaxCombo);
        }
        if (runBestHit > BestHit)
        {
            BestHit = runBestHit;
            PlayerPrefs.SetFloat(KeyHit, BestHit);
        }
        if (runKills > 0)
        {
            Kills += runKills;
            PlayerPrefs.SetInt(KeyKills, Kills);
        }
        PlayerPrefs.Save();
        return record;
    }

    public static void ClearAll()
    {
        loaded = true;
        BestRound = 0;
        Clears = 0;
        Runs = 0;
        MaxCombo = 0;
        BestHit = 0f;
        Kills = 0;
        PlayerPrefs.DeleteKey(KeyBest);
        PlayerPrefs.DeleteKey(KeyClears);
        PlayerPrefs.DeleteKey(KeyRuns);
        PlayerPrefs.DeleteKey(KeyCombo);
        PlayerPrefs.DeleteKey(KeyHit);
        PlayerPrefs.DeleteKey(KeyKills);
        PlayerPrefs.Save();
    }
}
