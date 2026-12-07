using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>一次受击的完整结算：格挡 → 防御减伤 → 战前护盾 → 生命。</summary>
public struct HitResult
{
    public float healthDamage;
    public float blocked;
    public float absorbed;
    public bool dodged;
    public bool crit;

    public float Total { get { return healthDamage + blocked + absorbed; } }
    public bool Landed { get { return !dodged && Total > 0.01f; } }
}

/// <summary>角色基础属性 + 装备加成。</summary>
[System.Serializable]
public class CharacterStats
{
    public float maxHealth = 100f;
    public float currentHealth = 100f;
    public float attack = 10f;
    public float defense = 5f;
    public float attackSpeed = 1f;
    public float critChance = 0.10f;
    public float critDamage = 1.50f;
    public float dodgeChance = 0.05f;
    public float stamina = 100f;

    public int attackBonus;
    public int defenseBonus;
    public int healthBonus;
    public int healOnBattleStart;
    public float attackSpeedBonus;
    public float critChanceBonus;
    public float critDamageBonus;
    public float dodgeChanceBonus;
    public float staminaBonus;

    public float block;
    public float thorns;
    public float regen;
    public float lifesteal;
    public float shield;

    public const float MaxAttackSpeed = 3.5f;
    /// <summary>防御等于它时减伤正好 50%，不会出现「1 点伤害无敌墙」。</summary>
    public const float DefenseK = 20f;

    public bool isAlive = true;

    public float GetFinalAttack() { return attack + attackBonus; }
    public float GetFinalDefense() { return defense + defenseBonus; }
    public float GetFinalMaxHealth() { return maxHealth + healthBonus; }
    public float GetFinalAttackSpeed() { return Mathf.Clamp(attackSpeed + attackSpeedBonus, 0.2f, MaxAttackSpeed); }
    public float GetFinalCritChance() { return Mathf.Clamp(critChance + critChanceBonus, 0f, 1f); }
    public float GetFinalCritDamage() { return Mathf.Max(1f, critDamage + critDamageBonus); }
    public float GetFinalDodgeChance() { return Mathf.Clamp(dodgeChance + dodgeChanceBonus, 0f, 0.75f); }
    public float GetFinalMaxStamina() { return Mathf.Max(20f, stamina + staminaBonus); }
    public float GetStaminaRegen() { return GetFinalMaxStamina() * 0.11f; }
    public float GetMitigation() { return GetFinalDefense() / (GetFinalDefense() + DefenseK); }

    public void Heal(float amount)
    {
        currentHealth = Mathf.Min(currentHealth + amount, GetFinalMaxHealth());
        if (currentHealth > 0f) isAlive = true;
    }

    public void TakeDamage(float damage)
    {
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (currentHealth <= 0f) isAlive = false;
    }

    public void ResetHealth()
    {
        currentHealth = GetFinalMaxHealth();
        isAlive = true;
    }

    public void ClearBonuses()
    {
        attackBonus = defenseBonus = healthBonus = healOnBattleStart = 0;
        attackSpeedBonus = critChanceBonus = critDamageBonus = dodgeChanceBonus = staminaBonus = 0f;
        block = thorns = regen = lifesteal = 0f;
    }

    public CharacterStats Clone()
    {
        return new CharacterStats
        {
            maxHealth = maxHealth,
            currentHealth = maxHealth,
            attack = attack,
            defense = defense,
            attackSpeed = attackSpeed,
            critChance = critChance,
            critDamage = critDamage,
            dodgeChance = dodgeChance,
            stamina = stamina,
            isAlive = true
        };
    }
}

/// <summary>战斗角色：属性 + 背包装备。所有加成都由背包实时重算，不缓存。</summary>
public class Character : MonoBehaviour
{
    [SerializeField] private string characterName = "角色";
    [SerializeField] private CharacterStats baseStats = new CharacterStats();

    private CharacterStats stats;
    private InventoryGrid equipment;
    private bool isPlayer;

    public event Action<Character> StatsChanged;
    public event Action<Character> Died;

    public string CharacterName { get { return characterName; } }
    public CharacterStats Stats { get { return stats; } }
    public bool IsAlive { get { return stats != null && stats.currentHealth > 0f; } }
    public bool IsPlayer { get { return isPlayer; } }
    public int EquipmentSlots { get { return equipment == null ? 0 : equipment.GetUsedSlots(); } }
    public float CurrentShield { get { return stats != null ? stats.shield : 0f; } }

    private void Awake() { Init(); }

    public void Configure(string name, CharacterStats newBaseStats, bool player, int gridSize = 7)
    {
        characterName = name;
        baseStats = newBaseStats;
        isPlayer = player;
        Init(gridSize);
    }

    private void Init(int gridSize = 7)
    {
        stats = baseStats != null ? baseStats.Clone() : new CharacterStats();
        equipment = new InventoryGrid(gridSize, gridSize);
        RecalculateStats();
        stats.ResetHealth();
    }

    public bool EquipItem(Item item, int x, int y)
    {
        if (item == null || !equipment.Place(item, x, y)) return false;
        RecalculateStats();
        return true;
    }

    public bool TryAutoEquip(Item item)
    {
        if (item == null) return false;
        int x, y;
        bool rotated;
        if (!equipment.TryFindPlacement(item, out x, out y, out rotated)) return false;
        if (!equipment.Place(item, x, y, rotated)) return false;
        RecalculateStats();
        return true;
    }

    public Item UnequipItem(int x, int y)
    {
        Item item = equipment.RemoveAt(x, y);
        if (item != null) RecalculateStats();
        return item;
    }

    /// <summary>拖放购买：放不下时尝试叠到同名物品上。</summary>
    public bool PlaceItemAt(Item item, int x, int y, bool rotated)
    {
        if (item == null) return false;
        if (!equipment.Place(item, x, y, rotated)) return TryMergeAt(item, x, y);
        RecalculateStats();
        return true;
    }

    public bool TryMergeAt(Item item, int x, int y)
    {
        if (item == null) return false;
        Item target = equipment.GetItem(x, y);
        if (target == null || !target.CanMergeWith(item)) return false;
        target.Absorb(item);
        RecalculateStats();
        return true;
    }

    public bool AutoArrange()
    {
        if (equipment == null) return false;
        bool ok = equipment.TryAutoArrange();
        if (ok) RecalculateStats();
        return ok;
    }

    /// <summary>
    /// 战力：输出 × 0.7 + 有效生命 × 0.3。有效生命必须与 <see cref="ReceiveHit"/> 用同一条防御曲线，
    /// 否则界面上的强弱对比会骗人。
    /// </summary>
    public float GetPower()
    {
        if (stats == null) return 1f;
        float dps = stats.GetFinalAttack() * stats.GetFinalAttackSpeed() *
                    (1f + stats.GetFinalCritChance() * (stats.GetFinalCritDamage() - 1f));
        float ehp = (stats.GetFinalMaxHealth() + stats.block) * (stats.GetFinalDefense() + CharacterStats.DefenseK) /
                    CharacterStats.DefenseK / Mathf.Max(0.25f, 1f - stats.GetFinalDodgeChance());
        return Mathf.Max(1f, dps * 0.7f + ehp * 0.3f);
    }

    /// <summary>一局内永久加成（祝福）。直接改基础值，装备加成仍按背包重算。</summary>
    public void ApplyPermanentBonus(float attack, float defense, float maxHealth,
        float critChance, float dodgeChance, float attackSpeed)
    {
        if (stats == null) return;
        stats.attack += attack;
        stats.defense += defense;
        stats.maxHealth = Mathf.Max(10f, stats.maxHealth + maxHealth);
        stats.critChance = Mathf.Clamp(stats.critChance + critChance, 0f, 0.95f);
        stats.dodgeChance = Mathf.Clamp(stats.dodgeChance + dodgeChance, 0f, 0.75f);
        stats.attackSpeed = Mathf.Max(0.3f, stats.attackSpeed + attackSpeed);
        if (maxHealth > 0f) stats.currentHealth += maxHealth;
        RecalculateStats();
        if (stats.currentHealth > stats.GetFinalMaxHealth()) stats.currentHealth = stats.GetFinalMaxHealth();
        if (StatsChanged != null) StatsChanged(this);
    }

    public void RecalculateStats()
    {
        float before = stats.GetFinalMaxHealth();
        stats.ClearBonuses();

        CharacterStats b = equipment.CalculateTotalStats();
        stats.attackBonus = b.attackBonus;
        stats.defenseBonus = b.defenseBonus;
        stats.healthBonus = b.healthBonus;
        stats.healOnBattleStart = b.healOnBattleStart;
        stats.attackSpeedBonus = b.attackSpeedBonus;
        stats.critChanceBonus = b.critChanceBonus;
        stats.critDamageBonus = b.critDamageBonus;
        stats.dodgeChanceBonus = b.dodgeChanceBonus;
        stats.staminaBonus = b.staminaBonus;
        stats.block = b.block;
        stats.thorns = b.thorns;
        stats.regen = b.regen;
        stats.lifesteal = b.lifesteal;

        float after = stats.GetFinalMaxHealth();
        if (after > before) stats.currentHealth += after - before;
        if (stats.currentHealth > after) stats.currentHealth = after;

        if (StatsChanged != null) StatsChanged(this);
    }

    /// <summary>
    /// 实时战斗的受击结算。顺序：闪避 → 格挡 → 防御减伤 → 护盾 → 生命。
    /// 格挡必须先于减伤，否则「高格挡低防御」的装备会吃到两次削减。
    /// </summary>
    public HitResult ReceiveHit(float rawDamage, bool crit, float blockPierce = 0f)
    {
        HitResult r = new HitResult();
        if (stats == null || rawDamage <= 0f || !IsAlive) return r;

        if (UnityEngine.Random.value < stats.GetFinalDodgeChance())
        {
            r.dodged = true;
            return r;
        }

        r.crit = crit;
        float remaining = rawDamage;

        if (stats.block > 0.01f)
        {
            float usable = stats.block * Mathf.Clamp01(1f - blockPierce);
            float taken = Mathf.Min(usable, remaining);
            stats.block -= taken;
            remaining -= taken;
            r.blocked = taken;
            if (remaining <= 0.001f) return r;
        }

        float actual = Mathf.Max(1f, remaining * (1f - stats.GetMitigation()));

        if (stats.shield > 0f)
        {
            float absorbed = Mathf.Min(stats.shield, actual);
            stats.shield -= absorbed;
            actual -= absorbed;
            r.absorbed = absorbed;
            if (actual <= 0.001f) return r;
        }

        stats.TakeDamage(actual);
        r.healthDamage = actual;
        if (!IsAlive && Died != null) Died(this);
        return r;
    }

    /// <summary>结算一次伤害：防御曲线减伤 → 护盾吸收 → 生命。</summary>
    public float TakeDamage(float rawDamage)
    {
        float actual = Mathf.Max(1f, rawDamage * (1f - stats.GetMitigation()));
        if (stats.shield > 0f)
        {
            float absorbed = Mathf.Min(stats.shield, actual);
            stats.shield -= absorbed;
            actual -= absorbed;
            if (actual <= 0.001f) return absorbed;
        }
        stats.TakeDamage(actual);
        if (!IsAlive && Died != null) Died(this);
        return actual;
    }

    /// <summary>真实伤害（中毒 / 灼烧 / 荆棘）：不吃防御，但被护盾吸收，也不触发闪避。</summary>
    public float TakePureDamage(float amount)
    {
        if (stats == null || amount <= 0f || !IsAlive) return 0f;
        float remaining = amount;
        if (stats.shield > 0f)
        {
            float absorbed = Mathf.Min(stats.shield, remaining);
            stats.shield -= absorbed;
            remaining -= absorbed;
        }
        if (remaining <= 0.001f) return 0f;
        stats.TakeDamage(remaining);
        if (!IsAlive && Died != null) Died(this);
        return remaining;
    }

    public void AddShield(float amount) { if (amount > 0f && stats != null) stats.shield += amount; }

    public float RestoreHealth(float amount)
    {
        if (stats == null || amount <= 0f || !IsAlive) return 0f;
        float before = stats.currentHealth;
        stats.Heal(amount);
        return stats.currentHealth - before;
    }

    public void Heal(float amount) { if (stats != null) stats.Heal(amount); }

    public void ResetCharacter()
    {
        RecalculateStats();
        stats.shield = 0f;
        stats.ResetHealth();
        if (StatsChanged != null) StatsChanged(this);
    }

    public InventoryGrid GetEquipmentGrid() { return equipment; }
    public List<Item> GetEquippedItems() { return equipment.GetAllItems(); }
    public int GetBattleStartHeal() { return stats.healOnBattleStart; }
}
