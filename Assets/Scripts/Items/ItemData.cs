using System.Collections.Generic;
using UnityEngine;

public enum ItemRarity { Common = 0, Uncommon = 1, Rare = 2, Epic = 3, Legendary = 4 }

public enum ItemType { Weapon = 0, Armor = 1, Accessory = 2, Consumable = 3 }

public enum DamageRider { None = 0, Poison = 1, Bleed = 2, Burn = 3 }

/// <summary>物品静态数据。战斗机制字段挂在物品上，而不是角色上——每件武器独立冷却、独立出手。</summary>
[System.Serializable]
public class ItemData
{
    public int id;
    public string itemName;
    public ItemType itemType;
    public ItemRarity rarity;

    public int gridWidth = 1;
    public int gridHeight = 1;

    public string description;
    public Sprite icon;

    public int attackBonus;
    public int defenseBonus;
    public int healthBonus;
    public float attackSpeedBonus;
    public float critChanceBonus;
    public float critDamageBonus;
    public float dodgeChanceBonus;

    public int price = 3;
    public int goldValue;
    public int sellPrice;

    public int healOnBattleStart;
    public string specialEffect;
    public bool canRotate = true;
    public int maxStack = 1;

    public float cooldown;
    public int swings = 1;
    public float staminaCost = 8f;
    public float poison;
    public float bleed;
    public float burn;
    public float lifesteal;
    public float block;
    public float thorns;
    public float regen;
    public float healOnTrigger;
    public float triggerInterval;
    public float triggerDamage;
    public float stamina;

    public bool IsWeapon { get { return itemType == ItemType.Weapon; } }
    public bool IsPeriodic { get { return triggerInterval > 0.01f; } }

    public string TypeName { get { return Loc.T(Loc.L.TypeWeapon + (int)itemType); } }

    public DamageRider Rider
    {
        get
        {
            if (poison > 0f) return DamageRider.Poison;
            if (bleed > 0f) return DamageRider.Bleed;
            if (burn > 0f) return DamageRider.Burn;
            return DamageRider.None;
        }
    }

    /// <summary>一行摘要，用于商店卡与提示。只列非零项，避免满屏 +0。</summary>
    public string StatsLine()
    {
        List<string> parts = new List<string>(8);
        if (attackBonus != 0) parts.Add(Loc.T(Loc.L.StatAttack) + " +" + attackBonus);
        if (defenseBonus != 0) parts.Add(Loc.T(Loc.L.StatDefense) + " +" + defenseBonus);
        if (healthBonus != 0) parts.Add(Loc.T(Loc.L.StatHealth) + " +" + healthBonus);
        if (critChanceBonus != 0) parts.Add(Pct(Loc.L.StatCrit, critChanceBonus));
        if (critDamageBonus != 0) parts.Add(Pct(Loc.L.StatCritDamage, critDamageBonus));
        if (dodgeChanceBonus != 0) parts.Add(Pct(Loc.L.StatDodge, dodgeChanceBonus));
        if (attackSpeedBonus != 0) parts.Add(Pct(Loc.L.StatSpeed, attackSpeedBonus));
        if (cooldown > 0f) parts.Add(Loc.T(Loc.L.StatCooldown) + " " + cooldown.ToString("0.0") + "s");
        if (swings > 1) parts.Add(Loc.T(Loc.L.StatSwings) + " " + swings);
        if (poison != 0f) parts.Add(Loc.T(Loc.L.StatPoison) + " +" + poison.ToString("0.#"));
        if (bleed != 0f) parts.Add(Loc.T(Loc.L.StatBleed) + " +" + bleed.ToString("0.#"));
        if (burn != 0f) parts.Add(Loc.T(Loc.L.StatBurn) + " +" + burn.ToString("0.#"));
        if (lifesteal != 0f) parts.Add(Pct(Loc.L.StatLifesteal, lifesteal));
        if (block != 0f) parts.Add(Loc.T(Loc.L.StatBlock) + " +" + Mathf.RoundToInt(block));
        if (thorns != 0f) parts.Add(Loc.T(Loc.L.StatThorns) + " +" + Mathf.RoundToInt(thorns));
        if (regen != 0f) parts.Add(Loc.T(Loc.L.StatRegen) + " " + regen.ToString("0.#") + "/s");
        if (healOnTrigger != 0f)
            parts.Add(triggerInterval.ToString("0.#") + "s → " + Loc.T(Loc.L.StatHealOverTime) + " " + Mathf.RoundToInt(healOnTrigger));
        if (triggerDamage != 0f)
            parts.Add(triggerInterval.ToString("0.#") + "s → " + Loc.T(Loc.L.StatDamageOverTime) + " " + Mathf.RoundToInt(triggerDamage));
        if (healOnBattleStart != 0) parts.Add(Loc.T(Loc.L.StatShield) + " +" + healOnBattleStart);
        return string.Join("　", parts.ToArray());
    }

    private static string Pct(Loc.L key, float v)
    {
        return Loc.T(key) + " +" + Mathf.RoundToInt(v * 100f) + "%";
    }

    public override string ToString() { return "[" + rarity + "] " + itemName + " (" + itemType + ")"; }
}

/// <summary>物品实例。叠放只改 stackCount，占格不变，属性按层数放大。</summary>
public class Item
{
    private static int nextInstanceId = 1;

    public ItemData data { get; private set; }
    public int instanceId { get; private set; }
    public int stackCount { get; set; }
    public bool isRotated { get; set; }

    public Item(ItemData itemData)
    {
        data = itemData;
        instanceId = nextInstanceId++;
        stackCount = 1;
    }

    public int GetGridWidth() { return isRotated ? data.gridHeight : data.gridWidth; }
    public int GetGridHeight() { return isRotated ? data.gridWidth : data.gridHeight; }
    public int MaxStack { get { return Mathf.Max(1, data.maxStack); } }
    public bool CanStackUp { get { return MaxStack > 1 && stackCount < MaxStack; } }

    public void Rotate() { if (data.canRotate) isRotated = !isRotated; }

    public bool CanMergeWith(Item other)
    {
        if (other == null || other == this || other.data == null || data == null) return false;
        return other.data.id == data.id && stackCount + other.stackCount <= MaxStack;
    }

    public void Absorb(Item other)
    {
        if (other != null) stackCount = Mathf.Min(MaxStack, stackCount + other.stackCount);
    }

    /// <summary>按层数放大后的数据副本。商店/工具提示都读这一份。</summary>
    public ItemData GetModifiedData()
    {
        int n = stackCount;
        ItemData d = data;
        return new ItemData
        {
            id = d.id,
            itemName = d.itemName,
            itemType = d.itemType,
            rarity = d.rarity,
            gridWidth = d.gridWidth,
            gridHeight = d.gridHeight,
            description = d.description,
            icon = d.icon,
            attackBonus = d.attackBonus * n,
            defenseBonus = d.defenseBonus * n,
            healthBonus = d.healthBonus * n,
            attackSpeedBonus = d.attackSpeedBonus * n,
            critChanceBonus = d.critChanceBonus * n,
            critDamageBonus = d.critDamageBonus * n,
            dodgeChanceBonus = d.dodgeChanceBonus * n,
            price = d.price,
            goldValue = d.goldValue,
            sellPrice = d.sellPrice * n,
            healOnBattleStart = d.healOnBattleStart * n,
            specialEffect = d.specialEffect,
            canRotate = d.canRotate,
            maxStack = d.maxStack,
            cooldown = d.cooldown,
            swings = d.swings,
            staminaCost = d.staminaCost * n,
            poison = d.poison * n,
            bleed = d.bleed * n,
            burn = d.burn * n,
            lifesteal = Mathf.Clamp01(d.lifesteal * n),
            block = d.block * n,
            thorns = d.thorns * n,
            regen = d.regen * n,
            healOnTrigger = d.healOnTrigger * n,
            triggerInterval = d.triggerInterval,
            triggerDamage = d.triggerDamage * n,
            stamina = d.stamina * n
        };
    }

    public override string ToString() { return data.itemName + " x" + stackCount; }
}

/// <summary>物品数据库：40 件装备的静态表 + 按稀有度分层的加权抽取。</summary>
public static class ItemFactory
{
    private static readonly Dictionary<int, ItemData> db = new Dictionary<int, ItemData>();
    private static bool initialized;

    public static void InitializeItemDatabase()
    {
        if (initialized) return;
        db.Clear();

        // 武器
        Add(1001, "铁剑", ItemType.Weapon, ItemRarity.Common, 1, 2, 3, attackBonus: 5, goldValue: 100, cooldown: 2.0f);
        Add(1002, "钢剑", ItemType.Weapon, ItemRarity.Uncommon, 1, 2, 6, attackBonus: 9, critChanceBonus: 0.05f, goldValue: 220, cooldown: 2.1f);
        Add(1003, "魔剑", ItemType.Weapon, ItemRarity.Rare, 1, 2, 10, attackBonus: 16, critDamageBonus: 0.40f, goldValue: 420, cooldown: 2.4f, burn: 1f);
        Add(1004, "匕首", ItemType.Weapon, ItemRarity.Common, 1, 1, 3, attackBonus: 4, attackSpeedBonus: 0.30f, goldValue: 90, cooldown: 1.3f);
        Add(1005, "战斧", ItemType.Weapon, ItemRarity.Uncommon, 1, 2, 7, attackBonus: 13, goldValue: 260, cooldown: 3.0f, bleed: 2f, staminaCost: 12f);
        Add(1006, "长弓", ItemType.Weapon, ItemRarity.Uncommon, 1, 2, 6, attackBonus: 7, critChanceBonus: 0.12f, goldValue: 240, cooldown: 1.9f);
        Add(1007, "雷霆之刃", ItemType.Weapon, ItemRarity.Legendary, 2, 2, 20, attackBonus: 26, critChanceBonus: 0.15f, attackSpeedBonus: 0.25f, goldValue: 900, cooldown: 1.8f, swings: 2, staminaCost: 9f);
        Add(1008, "短矛", ItemType.Weapon, ItemRarity.Common, 1, 3, 4, attackBonus: 7, healthBonus: 6, goldValue: 120, cooldown: 2.3f);
        Add(1009, "猎弓", ItemType.Weapon, ItemRarity.Common, 2, 1, 3, attackBonus: 4, critChanceBonus: 0.06f, goldValue: 100, cooldown: 1.6f);
        Add(1010, "审判之锤", ItemType.Weapon, ItemRarity.Epic, 2, 2, 16, attackBonus: 21, defenseBonus: 4, goldValue: 700, cooldown: 3.4f, staminaCost: 16f);
        Add(1011, "毒牙匕首", ItemType.Weapon, ItemRarity.Uncommon, 1, 1, 7, attackBonus: 5, attackSpeedBonus: 0.15f, goldValue: 240, cooldown: 1.2f, poison: 2f);
        Add(1012, "双刃长枪", ItemType.Weapon, ItemRarity.Rare, 1, 3, 12, attackBonus: 14, goldValue: 480, cooldown: 2.6f, swings: 2, staminaCost: 10f);
        Add(1013, "烈焰法杖", ItemType.Weapon, ItemRarity.Epic, 1, 3, 15, attackBonus: 15, goldValue: 660, cooldown: 2.5f, burn: 3f, staminaCost: 11f);
        Add(1014, "饮血刃", ItemType.Weapon, ItemRarity.Rare, 1, 2, 12, attackBonus: 12, goldValue: 500, cooldown: 2.2f, lifesteal: 0.35f);

        // 防具
        Add(2001, "布甲", ItemType.Armor, ItemRarity.Common, 1, 1, 3, defenseBonus: 3, healthBonus: 8, goldValue: 90, block: 6f);
        Add(2002, "铁甲", ItemType.Armor, ItemRarity.Uncommon, 2, 2, 7, defenseBonus: 7, healthBonus: 20, goldValue: 260, block: 14f);
        Add(2003, "龙鳞甲", ItemType.Armor, ItemRarity.Rare, 2, 3, 12, defenseBonus: 11, healthBonus: 45, critChanceBonus: 0.08f, goldValue: 520, block: 22f, thorns: 3f);
        Add(2004, "骑士盾", ItemType.Armor, ItemRarity.Rare, 2, 2, 10, defenseBonus: 12, healthBonus: 15, dodgeChanceBonus: 0.05f, goldValue: 440, block: 34f);
        Add(2005, "皮甲", ItemType.Armor, ItemRarity.Common, 1, 2, 3, defenseBonus: 4, healthBonus: 10, goldValue: 90, block: 8f);
        Add(2006, "锁子甲", ItemType.Armor, ItemRarity.Uncommon, 1, 2, 5, defenseBonus: 6, healthBonus: 14, goldValue: 200, block: 12f);
        Add(2007, "星光法袍", ItemType.Armor, ItemRarity.Epic, 2, 2, 15, defenseBonus: 9, healthBonus: 30, attackSpeedBonus: 0.10f, goldValue: 660, block: 10f, regen: 1.5f);
        Add(2008, "塔盾", ItemType.Armor, ItemRarity.Epic, 2, 3, 16, defenseBonus: 14, healthBonus: 25, goldValue: 700, block: 58f);
        Add(2009, "荆棘甲", ItemType.Armor, ItemRarity.Rare, 2, 2, 11, defenseBonus: 6, healthBonus: 18, goldValue: 460, block: 10f, thorns: 7f);

        // 饰品
        Add(3001, "幸运戒指", ItemType.Accessory, ItemRarity.Uncommon, 1, 1, 5, critChanceBonus: 0.12f, goldValue: 200);
        Add(3002, "生命项链", ItemType.Accessory, ItemRarity.Uncommon, 1, 1, 5, healthBonus: 22, goldValue: 200);
        Add(3003, "力量护腕", ItemType.Accessory, ItemRarity.Uncommon, 1, 1, 6, attackBonus: 10, goldValue: 220);
        Add(3004, "疾风之靴", ItemType.Accessory, ItemRarity.Uncommon, 1, 1, 5, dodgeChanceBonus: 0.10f, attackSpeedBonus: 0.15f, goldValue: 200);
        Add(3005, "护身符", ItemType.Accessory, ItemRarity.Common, 1, 1, 3, healthBonus: 12, goldValue: 80);
        Add(3006, "锐利指环", ItemType.Accessory, ItemRarity.Common, 1, 1, 4, attackBonus: 3, critChanceBonus: 0.04f, goldValue: 90);
        Add(3007, "命运之戒", ItemType.Accessory, ItemRarity.Epic, 1, 1, 14, critChanceBonus: 0.18f, critDamageBonus: 0.30f, goldValue: 620);
        Add(3008, "耐力腰带", ItemType.Accessory, ItemRarity.Rare, 1, 1, 10, healthBonus: 16, goldValue: 400, stamina: 40f);
        Add(3009, "再生护符", ItemType.Accessory, ItemRarity.Rare, 1, 1, 11, healthBonus: 10, goldValue: 420, regen: 2.6f);

        // 消耗品
        Add(4001, "治疗药水", ItemType.Consumable, ItemRarity.Common, 1, 1, 2, healOnBattleStart: 30, goldValue: 70, healOnTrigger: 18f, triggerInterval: 6f);
        Add(4002, "狂暴药剂", ItemType.Consumable, ItemRarity.Uncommon, 1, 1, 4, attackBonus: 8, goldValue: 160);
        Add(4003, "干粮", ItemType.Consumable, ItemRarity.Common, 1, 1, 2, healthBonus: 6, healOnBattleStart: 12, goldValue: 60, healOnTrigger: 10f, triggerInterval: 7f);
        Add(4004, "龙血药剂", ItemType.Consumable, ItemRarity.Epic, 1, 1, 12, healthBonus: 34, healOnBattleStart: 25, goldValue: 560, healOnTrigger: 34f, triggerInterval: 5f);
        Add(4005, "燃烧油瓶", ItemType.Consumable, ItemRarity.Uncommon, 1, 1, 5, goldValue: 200, triggerDamage: 9f, triggerInterval: 5f);
        Add(4006, "淬毒瓶", ItemType.Consumable, ItemRarity.Rare, 1, 1, 9, goldValue: 360, poison: 1f, triggerDamage: 6f, triggerInterval: 4.5f);

        initialized = true;
    }

    private static void Add(int id, string name, ItemType type, ItemRarity rarity, int w, int h, int price,
        int attackBonus = 0, int defenseBonus = 0, int healthBonus = 0, float attackSpeedBonus = 0f,
        float critChanceBonus = 0f, float critDamageBonus = 0f, float dodgeChanceBonus = 0f,
        int healOnBattleStart = 0, int goldValue = 0, string specialEffect = null, int maxStack = 0,
        float cooldown = 0f, int swings = 1, float staminaCost = 8f, float poison = 0f, float bleed = 0f,
        float burn = 0f, float lifesteal = 0f, float block = 0f, float thorns = 0f, float regen = 0f,
        float healOnTrigger = 0f, float triggerInterval = 0f, float triggerDamage = 0f, float stamina = 0f)
    {
        db[id] = new ItemData
        {
            id = id,
            itemName = name,
            itemType = type,
            rarity = rarity,
            gridWidth = w,
            gridHeight = h,
            description = name,
            attackBonus = attackBonus,
            defenseBonus = defenseBonus,
            healthBonus = healthBonus,
            attackSpeedBonus = attackSpeedBonus,
            critChanceBonus = critChanceBonus,
            critDamageBonus = critDamageBonus,
            dodgeChanceBonus = dodgeChanceBonus,
            healOnBattleStart = healOnBattleStart,
            price = price,
            goldValue = goldValue > 0 ? goldValue : price * 30,
            sellPrice = Mathf.Max(1, Mathf.RoundToInt(price * 0.6f)),
            specialEffect = specialEffect,
            maxStack = maxStack > 0 ? maxStack : DefaultStack(rarity),
            cooldown = cooldown,
            swings = Mathf.Max(1, swings),
            staminaCost = staminaCost,
            poison = poison,
            bleed = bleed,
            burn = burn,
            lifesteal = lifesteal,
            block = block,
            thorns = thorns,
            regen = regen,
            healOnTrigger = healOnTrigger,
            triggerInterval = triggerInterval,
            triggerDamage = triggerDamage,
            stamina = stamina
        };
    }

    /// <summary>普通 3 件、罕见 2 件可叠；稀有及以上不可叠，终局强度才可控。</summary>
    private static int DefaultStack(ItemRarity rarity)
    {
        return rarity == ItemRarity.Common ? 3 : rarity == ItemRarity.Uncommon ? 2 : 1;
    }

    public static ItemData GetData(int id)
    {
        if (!initialized) InitializeItemDatabase();
        ItemData d;
        return db.TryGetValue(id, out d) ? d : null;
    }

    public static Item CreateItemById(int itemId)
    {
        ItemData d = GetData(itemId);
        if (d == null)
        {
            Debug.LogWarning("[ItemFactory] 物品ID不存在: " + itemId);
            return null;
        }
        if (d.icon == null) d.icon = ItemArt.Get(itemId);
        return new Item(d);
    }

    public static Item CreateItemByName(string itemName)
    {
        if (!initialized) InitializeItemDatabase();
        foreach (ItemData d in db.Values)
            if (d.itemName == itemName) return CreateItemById(d.id);
        return null;
    }

    public static Dictionary<int, ItemData> GetAllItems()
    {
        if (!initialized) InitializeItemDatabase();
        return db;
    }

    public static List<ItemData> GetShopPool()
    {
        if (!initialized) InitializeItemDatabase();
        return new List<ItemData>(db.Values);
    }

    /// <summary>
    /// 先按稀有度权重抽档，再在档内均匀抽一件。
    /// 若按「每件物品加一次权重」，稀有度阶梯会被物品数量改写（12 件罕见会把 1 件传奇稀释到 0.3%）。
    /// </summary>
    public static ItemData RollRandom(System.Random rng, int round)
    {
        if (!initialized) InitializeItemDatabase();

        int total = 0;
        int[] weights = new int[5];
        for (int r = 0; r < 5; r++)
        {
            weights[r] = WeightOf((ItemRarity)r, round);
            total += Mathf.Max(0, weights[r]);
        }
        if (total <= 0) return Fallback();

        int roll = rng != null ? rng.Next(total) : Random.Range(0, total);
        ItemRarity picked = ItemRarity.Common;
        for (int r = 0; r < 5; r++)
        {
            roll -= Mathf.Max(0, weights[r]);
            if (roll < 0) { picked = (ItemRarity)r; break; }
        }

        List<ItemData> bucket = new List<ItemData>(16);
        foreach (ItemData d in db.Values)
            if (d.rarity == picked) bucket.Add(d);
        if (bucket.Count == 0) return Fallback();
        return bucket[rng != null ? rng.Next(bucket.Count) : Random.Range(0, bucket.Count)];
    }

    private static ItemData Fallback()
    {
        ItemData d = GetData(1001);
        if (d != null) return d;
        foreach (ItemData any in db.Values) return any;
        return null;
    }

    private static int WeightOf(ItemRarity r, int round)
    {
        switch (r)
        {
            case ItemRarity.Common: return Mathf.Max(18, 58 - round * 4);
            case ItemRarity.Uncommon: return 34;
            case ItemRarity.Rare: return round >= 2 ? 12 + round * 2 : 0;
            case ItemRarity.Epic: return round >= 4 ? 4 + (round - 4) * 3 : 0;
            case ItemRarity.Legendary: return round >= 5 ? 3 : 0;
            default: return 20;
        }
    }
}
