using System.Collections.Generic;
using UnityEngine;

/// <summary>某件物品四周同类邻居的计数。</summary>
public struct SynergyInfo
{
    public int weapons, armors, accessories, consumables;
    public int Total { get { return weapons + armors + accessories + consumables; } }

    public string Describe()
    {
        List<string> parts = new List<string>(4);
        if (weapons > 0) parts.Add(Loc.T(Loc.L.TypeWeapon) + " " + weapons);
        if (armors > 0) parts.Add(Loc.T(Loc.L.TypeArmor) + " " + armors);
        if (accessories > 0) parts.Add(Loc.T(Loc.L.TypeAccessory) + " " + accessories);
        if (consumables > 0) parts.Add(Loc.T(Loc.L.TypeConsumable) + " " + consumables);
        return string.Join(" · ", parts.ToArray());
    }
}

/// <summary>矩形网格背包（纯数据模型）：放置校验、移动、旋转、相邻共鸣、一键整理。</summary>
[System.Serializable]
public class InventoryGrid
{
    public const int WeaponSynergyAttack = 2;
    public const int ArmorSynergyDefense = 1;
    public const int ArmorSynergyHealth = 5;
    public const int ConsumableSynergyHealth = 6;
    public const float AccessorySynergyCrit = 0.01f;
    public const float AccessorySynergyDodge = 0.01f;
    public const float ArmorSynergyBlock = 2.5f;
    public const float ArmorSynergyThorns = 0.6f;
    public const float AccessorySynergyRegen = 0.3f;

    private readonly Item[,] cells;
    private readonly List<Item> items = new List<Item>();

    public int Width { get; private set; }
    public int Height { get; private set; }
    public int TotalSlots { get { return Width * Height; } }

    public InventoryGrid(int width, int height)
    {
        Width = Mathf.Max(1, width);
        Height = Mathf.Max(1, height);
        cells = new Item[Width, Height];
    }

    private static void Size(Item item, bool rotated, out int w, out int h)
    {
        w = rotated ? item.data.gridHeight : item.data.gridWidth;
        h = rotated ? item.data.gridWidth : item.data.gridHeight;
    }

    public bool CanPlace(Item item, int x, int y, bool rotated) { return CanPlace(item, x, y, rotated, null); }

    /// <summary>ignore 指定的物品视为不存在，拖动中的物品才不会因为压到自己而判定失败。</summary>
    public bool CanPlace(Item item, int x, int y, bool rotated, Item ignore)
    {
        if (item == null) return false;
        int w, h;
        Size(item, rotated, out w, out h);
        if (x < 0 || y < 0 || x + w > Width || y + h > Height) return false;
        for (int px = x; px < x + w; px++)
            for (int py = y; py < y + h; py++)
            {
                Item occupant = cells[px, py];
                if (occupant != null && occupant != ignore) return false;
            }
        return true;
    }

    public bool Place(Item item, int x, int y, bool rotated = false)
    {
        if (!CanPlace(item, x, y, rotated, item)) return false;
        ClearCells(item);
        item.isRotated = rotated;
        int w = item.GetGridWidth(), h = item.GetGridHeight();
        for (int px = x; px < x + w; px++)
            for (int py = y; py < y + h; py++)
                cells[px, py] = item;
        if (!items.Contains(item)) items.Add(item);
        return true;
    }

    public Item GetItem(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return null;
        return cells[x, y];
    }

    /// <summary>物品左上角坐标。</summary>
    public bool TryGetOrigin(Item item, out int ox, out int oy)
    {
        ox = -1; oy = -1;
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (cells[x, y] == item && (x == 0 || cells[x - 1, y] != item) && (y == 0 || cells[x, y - 1] != item))
                {
                    ox = x; oy = y;
                    return true;
                }
        return false;
    }

    public Item RemoveAt(int x, int y)
    {
        Item item = GetItem(x, y);
        if (item == null) return null;
        ClearCells(item);
        items.Remove(item);
        return item;
    }

    public bool RemoveItem(Item item)
    {
        if (item == null || !items.Contains(item)) return false;
        ClearCells(item);
        items.Remove(item);
        return true;
    }

    public bool Move(Item item, int toX, int toY, bool rotated)
    {
        if (item == null) return false;
        int ox, oy;
        bool had = TryGetOrigin(item, out ox, out oy);
        bool wasRotated = item.isRotated;
        if (had) ClearCells(item);
        if (Place(item, toX, toY, rotated)) return true;
        if (had) Place(item, ox, oy, wasRotated);
        return false;
    }

    private void ClearCells(Item item)
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (cells[x, y] == item) cells[x, y] = null;
    }

    public List<Item> GetAllItems() { return new List<Item>(items); }

    // ------------------------------------------------------------ 共鸣

    /// <summary>统计上下左右四个方向上的同类物品（同一件物品只算一次）。</summary>
    public SynergyInfo GetSynergy(Item item)
    {
        SynergyInfo info = new SynergyInfo();
        if (item == null || item.data == null) return info;

        int ox, oy;
        if (!TryGetOrigin(item, out ox, out oy)) return info;

        int w = item.GetGridWidth(), h = item.GetGridHeight();
        List<Item> neighbours = new List<Item>(8);
        for (int px = ox; px < ox + w; px++)
        {
            AddNeighbour(neighbours, item, px, oy - 1);
            AddNeighbour(neighbours, item, px, oy + h);
        }
        for (int py = oy; py < oy + h; py++)
        {
            AddNeighbour(neighbours, item, ox - 1, py);
            AddNeighbour(neighbours, item, ox + w, py);
        }

        for (int i = 0; i < neighbours.Count; i++)
        {
            switch (neighbours[i].data.itemType)
            {
                case ItemType.Weapon: info.weapons++; break;
                case ItemType.Armor: info.armors++; break;
                case ItemType.Accessory: info.accessories++; break;
                case ItemType.Consumable: info.consumables++; break;
            }
        }
        return info;
    }

    private void AddNeighbour(List<Item> list, Item self, int x, int y)
    {
        Item other = GetItem(x, y);
        if (other == null || other == self || other.data == null || self.data == null) return;
        if (other.data.itemType != self.data.itemType) return;
        if (!list.Contains(other)) list.Add(other);
    }

    /// <summary>整包共鸣加成（只有加成部分，不含装备基础值）。</summary>
    public CharacterStats CalculateSynergyStats()
    {
        CharacterStats s = new CharacterStats();
        for (int i = 0; i < items.Count; i++)
        {
            SynergyInfo n = GetSynergy(items[i]);
            if (n.Total == 0) continue;
            s.attackBonus += n.weapons * WeaponSynergyAttack;
            s.defenseBonus += n.armors * ArmorSynergyDefense;
            s.healthBonus += n.armors * ArmorSynergyHealth + n.consumables * ConsumableSynergyHealth;
            s.critChanceBonus += n.accessories * AccessorySynergyCrit;
            s.dodgeChanceBonus += n.accessories * AccessorySynergyDodge;
            s.block += n.armors * ArmorSynergyBlock;
            s.thorns += n.armors * ArmorSynergyThorns;
            s.regen += n.accessories * AccessorySynergyRegen;
        }
        return s;
    }

    /// <summary>一件物品的共鸣加成 + 一句话说明（提示面板用）。</summary>
    public void DescribeSynergy(Item item, out string summary, out CharacterStats bonus)
    {
        bonus = new CharacterStats();
        SynergyInfo n = GetSynergy(item);
        if (n.Total == 0)
        {
            summary = Loc.T(Loc.L.SynergyHint);
            return;
        }

        bonus.attackBonus = n.weapons * WeaponSynergyAttack;
        bonus.defenseBonus = n.armors * ArmorSynergyDefense;
        bonus.healthBonus = n.armors * ArmorSynergyHealth + n.consumables * ConsumableSynergyHealth;
        bonus.critChanceBonus = n.accessories * AccessorySynergyCrit;
        bonus.dodgeChanceBonus = n.accessories * AccessorySynergyDodge;
        bonus.block = n.armors * ArmorSynergyBlock;
        bonus.thorns = n.armors * ArmorSynergyThorns;
        bonus.regen = n.accessories * AccessorySynergyRegen;

        List<string> parts = new List<string>(4);
        if (n.weapons > 0) parts.Add(Loc.T(Loc.L.StatAttack) + " +" + bonus.attackBonus);
        // GetSynergy 只统计同类邻居，所以防具行与消耗品行天然互斥
        if (n.armors > 0)
            parts.Add(Loc.T(Loc.L.StatDefense) + " +" + bonus.defenseBonus + " " +
                      Loc.T(Loc.L.StatHealth) + " +" + bonus.healthBonus + " " +
                      Loc.T(Loc.L.StatBlock) + " +" + Mathf.RoundToInt(bonus.block));
        if (n.accessories > 0)
            parts.Add(Loc.T(Loc.L.StatCrit) + " +" + Mathf.RoundToInt(bonus.critChanceBonus * 100f) + "% " +
                      Loc.T(Loc.L.StatDodge) + " +" + Mathf.RoundToInt(bonus.dodgeChanceBonus * 100f) + "%");
        if (n.consumables > 0) parts.Add(Loc.T(Loc.L.StatHealth) + " +" + (n.consumables * ConsumableSynergyHealth));

        summary = Loc.T(Loc.L.SynergyHint) + "（" + n.Describe() + "）" + string.Join("　", parts.ToArray());
    }

    // ------------------------------------------------------------ 汇总

    public CharacterStats CalculateTotalStats()
    {
        CharacterStats s = new CharacterStats();
        for (int i = 0; i < items.Count; i++)
        {
            ItemData d = items[i].GetModifiedData();
            s.attackBonus += d.attackBonus;
            s.defenseBonus += d.defenseBonus;
            s.healthBonus += d.healthBonus;
            s.attackSpeedBonus += d.attackSpeedBonus;
            s.critChanceBonus += d.critChanceBonus;
            s.critDamageBonus += d.critDamageBonus;
            s.dodgeChanceBonus += d.dodgeChanceBonus;
            s.healOnBattleStart += d.healOnBattleStart;
            s.staminaBonus += d.stamina;
            s.block += d.block;
            s.thorns += d.thorns;
            s.regen += d.regen;
            s.lifesteal += d.lifesteal;
        }

        CharacterStats n = CalculateSynergyStats();
        s.attackBonus += n.attackBonus;
        s.defenseBonus += n.defenseBonus;
        s.healthBonus += n.healthBonus;
        s.critChanceBonus += n.critChanceBonus;
        s.dodgeChanceBonus += n.dodgeChanceBonus;
        s.block += n.block;
        s.thorns += n.thorns;
        s.regen += n.regen;
        return s;
    }

    /// <summary>背包内所有武器的攻击加成之和。</summary>
    public float GetWeaponAttackTotal()
    {
        float total = 0f;
        for (int i = 0; i < items.Count; i++)
            if (items[i].data != null && items[i].data.itemType == ItemType.Weapon)
                total += items[i].GetModifiedData().attackBonus;
        return total;
    }

    public int GetWeaponCount()
    {
        int n = 0;
        for (int i = 0; i < items.Count; i++)
            if (items[i].data != null && items[i].data.itemType == ItemType.Weapon) n++;
        return n;
    }

    private int GetZeroAttackWeaponCount()
    {
        int n = 0;
        for (int i = 0; i < items.Count; i++)
            if (items[i].data != null && items[i].data.itemType == ItemType.Weapon &&
                items[i].GetModifiedData().attackBonus <= 0.0001f) n++;
        return n;
    }

    /// <summary>
    /// 该武器在角色总攻击力里的份额（0..1）。零攻击武器折成「平均攻击力」当权重，
    /// 再对权重和统一归一，保证任意构成下所有武器份额之和恰好是 1——既不会独吞，也不会凭空放大。
    /// </summary>
    public float GetWeaponShare(Item weapon, float weaponTotal)
    {
        if (weapon == null || weapon.data == null || weapon.data.itemType != ItemType.Weapon) return 0f;
        int count = Mathf.Max(1, GetWeaponCount());
        if (weaponTotal <= 0.001f) return 1f / count;

        float average = weaponTotal / count;
        float weightSum = weaponTotal + GetZeroAttackWeaponCount() * average;
        if (weightSum <= 0.001f) return 1f / count;

        float own = weapon.GetModifiedData().attackBonus;
        return (own > 0.0001f ? own : average) / weightSum;
    }

    public int GetHealOnBattleStart()
    {
        int heal = 0;
        for (int i = 0; i < items.Count; i++) heal += items[i].GetModifiedData().healOnBattleStart;
        return heal;
    }

    public bool IsEmpty() { return items.Count == 0; }

    public int GetUsedSlots()
    {
        int used = 0;
        for (int i = 0; i < items.Count; i++) used += items[i].GetGridWidth() * items[i].GetGridHeight();
        return used;
    }

    public float GetUsagePercentage() { return TotalSlots <= 0 ? 0f : (float)GetUsedSlots() / TotalSlots; }

    public void Clear()
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                cells[x, y] = null;
        items.Clear();
    }

    public bool TryFindPlacement(Item item, out int x, out int y)
    {
        bool rotated;
        return TryFindPlacement(item, out x, out y, out rotated);
    }

    /// <summary>从下往上、从左往右找第一个放得下的位置。调用方必须把 rotated 传回 Place。</summary>
    public bool TryFindPlacement(Item item, out int x, out int y, out bool rotated)
    {
        x = -1; y = -1; rotated = false;
        if (item == null) return false;

        for (int py = Height - 1; py >= 0; py--)
            for (int px = 0; px < Width; px++)
                if (CanPlace(item, px, py, false)) { x = px; y = py; return true; }

        if (!item.data.canRotate) return false;
        for (int py = Height - 1; py >= 0; py--)
            for (int px = 0; px < Width; px++)
                if (CanPlace(item, px, py, true)) { x = px; y = py; rotated = true; return true; }
        return false;
    }

    /// <summary>
    /// 一键整理：先「同类相邻 + 面积大到小」，再退回纯面积排，尽量不打散玩家搭好的共鸣。
    /// 两条路都失败时从快照原样还原，绝不把背包清空。
    /// </summary>
    public bool TryAutoArrange()
    {
        List<Item> all = GetAllItems();
        if (all.Count <= 1) return true;

        List<Item> snapshot = new List<Item>(all);
        List<int> sx = new List<int>(all.Count), sy = new List<int>(all.Count);
        List<bool> sr = new List<bool>(all.Count);
        for (int i = 0; i < snapshot.Count; i++)
        {
            int ox, oy;
            if (!TryGetOrigin(snapshot[i], out ox, out oy)) continue;
            sx.Add(ox); sy.Add(oy); sr.Add(snapshot[i].isRotated);
        }

        all.Sort((a, b) => CompareForPack(a, b, true));
        if (TryRebuildGreedy(all) || TryRebuildSearch(all)) return true;

        all.Sort((a, b) => CompareForPack(a, b, false));
        if (TryRebuildGreedy(all) || TryRebuildSearch(all)) return true;

        Restore(snapshot, sx, sy, sr);
        return false;
    }

    private static int CompareForPack(Item a, Item b, bool groupByType)
    {
        if (groupByType && a.data.itemType != b.data.itemType)
            return ((int)a.data.itemType) - ((int)b.data.itemType);
        int areaA = a.data.gridWidth * a.data.gridHeight, areaB = b.data.gridWidth * b.data.gridHeight;
        if (areaA != areaB) return areaB - areaA;
        if (a.data.gridHeight != b.data.gridHeight) return b.data.gridHeight - a.data.gridHeight;
        return a.instanceId - b.instanceId;
    }

    private void Restore(List<Item> snapshot, List<int> xs, List<int> ys, List<bool> rots)
    {
        Clear();
        for (int i = 0; i < snapshot.Count; i++)
        {
            Item item = snapshot[i];
            if (i < xs.Count && Place(item, xs[i], ys[i], rots[i])) continue;
            int x, y;
            bool rotated;
            if (TryFindPlacement(item, out x, out y, out rotated)) { Place(item, x, y, rotated); continue; }
            Debug.LogError("[InventoryGrid] 整理还原失败，物品无处安放: " + item.data.id);
        }
    }

    private bool TryRebuildGreedy(List<Item> ordered)
    {
        Clear();
        for (int i = 0; i < ordered.Count; i++)
        {
            int x, y;
            bool rotated;
            if (!TryFindPlacement(ordered[i], out x, out y, out rotated) || !Place(ordered[i], x, y, rotated))
            {
                Clear();
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 带预算的回溯装填。贪心每件只有一次机会，密集背包里会把自己摆死，
    /// 而原布局本身就是合法解——这种「塞得很满」一定是误报，回溯兜住它。
    /// </summary>
    private bool TryRebuildSearch(List<Item> ordered)
    {
        Clear();
        int budget = 30000;
        if (PackFrom(ordered, 0, ref budget)) return true;
        Clear();
        return false;
    }

    private bool PackFrom(List<Item> ordered, int index, ref int budget)
    {
        if (index >= ordered.Count) return true;
        Item item = ordered[index];
        if (item == null || item.data == null) return PackFrom(ordered, index + 1, ref budget);

        for (int pass = 0; pass < 2; pass++)
        {
            bool rotated = pass == 1;
            if (rotated && !item.data.canRotate) break;
            for (int py = Height - 1; py >= 0; py--)
                for (int px = 0; px < Width; px++)
                {
                    if (--budget <= 0) return false;
                    if (!CanPlace(item, px, py, rotated) || !Place(item, px, py, rotated)) continue;
                    if (PackFrom(ordered, index + 1, ref budget)) return true;
                    ClearCells(item);
                    items.Remove(item);
                    item.isRotated = false;
                }
        }
        return false;
    }
}
