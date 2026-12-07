using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 回合祝福：每打赢一名对手后有一定概率三选一，给这一局永久加一点基础属性。
/// 目的是让 8 个回合不只是「买装备 → 摆格子」，而是每两回合多一次构筑决策。
/// </summary>
public static class Blessings
{
    public const int Money = 6;
    public const float Chance = 0.6f;

    /// <summary>每条祝福在 Loc 里的键对（名称 / 说明），顺序即 id。</summary>
    private static readonly Loc.L[] nameKeys =
    {
        Loc.L.BlessingAttack, Loc.L.BlessingDefense, Loc.L.BlessingHealth, Loc.L.BlessingCrit,
        Loc.L.BlessingSpeed, Loc.L.BlessingDodge, Loc.L.BlessingMoney
    };

    private static readonly Loc.L[] descKeys =
    {
        Loc.L.BlessingAttackDesc, Loc.L.BlessingDefenseDesc, Loc.L.BlessingHealthDesc, Loc.L.BlessingCritDesc,
        Loc.L.BlessingSpeedDesc, Loc.L.BlessingDodgeDesc, Loc.L.BlessingMoneyDesc
    };


    private static readonly Color[] colors =
    {
        UIFactory.L(1f, 0.45f, 0.42f),
        UIFactory.L(0.42f, 0.68f, 1f),
        UIFactory.L(0.36f, 0.90f, 0.58f),
        UIFactory.L(0.98f, 0.76f, 0.28f),
        UIFactory.L(0.55f, 0.88f, 1f),
        UIFactory.L(0.72f, 0.52f, 1f),
        UIFactory.L(0.98f, 0.74f, 0.22f)
    };

    public static int Count { get { return nameKeys.Length; } }

    public static string NameOf(int id)
    {
        return id >= 0 && id < nameKeys.Length ? Loc.T(nameKeys[id]) : "?";
    }

    public static string DescOf(int id)
    {
        return id >= 0 && id < descKeys.Length ? Loc.T(descKeys[id]) : "";
    }

    public static Color ColorOf(int id)
    {
        return id >= 0 && id < colors.Length ? colors[id] : UIFactory.Gold;
    }

    /// <summary>把祝福效果作用到角色身上（财运由调用方加金币）。</summary>
    public static void Apply(int id, Character target)
    {
        if (target == null) return;
        switch (id)
        {
            case 0: target.ApplyPermanentBonus(4f, 0f, 0f, 0f, 0f, 0f); break;
            case 1: target.ApplyPermanentBonus(0f, 3f, 0f, 0f, 0f, 0f); break;
            case 2: target.ApplyPermanentBonus(0f, 0f, 25f, 0f, 0f, 0f); break;
            case 3: target.ApplyPermanentBonus(0f, 0f, 0f, 0.05f, 0f, 0f); break;
            case 4: target.ApplyPermanentBonus(0f, 0f, 0f, 0f, 0f, 0.12f); break;
            case 5: target.ApplyPermanentBonus(0f, 0f, 0f, 0f, 0.04f, 0f); break;
            default: break; // 财运只加金币
        }
    }

    /// <summary>抽 3 个不重复的祝福。</summary>
    public static List<int> PickThree(System.Random rng)
    {
        List<int> pool = new List<int>();
        for (int i = 0; i < nameKeys.Length; i++) pool.Add(i);

        List<int> picked = new List<int>(3);
        for (int i = 0; i < 3 && pool.Count > 0; i++)
        {
            int index = rng != null ? rng.Next(pool.Count) : Random.Range(0, pool.Count);
            picked.Add(pool[index]);
            pool.RemoveAt(index);
        }
        return picked;
    }

    /// <summary>「本局祝福」的单行摘要，用于暂停面板与 Tooltip。</summary>
    public static string Summarize(List<int> owned)
    {
        if (owned == null || owned.Count == 0) return "";
        List<string> parts = new List<string>();
        for (int i = 0; i < owned.Count; i++) parts.Add(NameOf(owned[i]));
        return string.Join(" · ", parts.ToArray());
    }
}
