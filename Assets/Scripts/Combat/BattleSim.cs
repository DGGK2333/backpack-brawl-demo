using System;
using System.Collections.Generic;
using UnityEngine;

public enum StatusKind { Poison = 0, Bleed = 1, Burn = 2, Regen = 3, Block = 4 }

/// <summary>一条会自己动手的装备：武器（到点就砍）或周期型消耗品（到点就生效）。</summary>
public class CombatSlot
{
    public Item Item;
    public int Order;
    public bool IsWeapon;
    public float Charge;
    public float EffectiveCooldown = 1f;
    public int FiredCount;
    /// <summary>刚出手时置 1，随时间衰减。界面拿它做「抖一下 + 闪光」。</summary>
    public float Flash;

    public string Name { get { return Item != null && Item.data != null ? Item.data.itemName : "空手"; } }
    public float Progress { get { return Mathf.Clamp01(Charge); } }
    public bool Ready { get { return Charge >= 1f; } }
    public ItemData Data { get { return Item != null ? Item.data : null; } }
    public int Stacks { get { return Item != null ? Mathf.Max(1, Item.stackCount) : 1; } }
}

/// <summary>一方的战斗状态：独立冷却槽、体力、格挡、异常层数。纯数据，可固定步长快进。</summary>
public class BattleUnit
{
    public const float LowStaminaFactor = 0.42f;
    public const float BlockRechargeSeconds = 3.2f;

    public Character Owner;
    public readonly List<CombatSlot> Slots = new List<CombatSlot>();

    public float Stamina;
    public float MaxStamina;
    public float StaminaRegen;

    public float Poison;
    public float Bleed;
    public float Burn;
    public float BurnTimer;

    public float BlockMax;
    public float Regen;
    public float WeaponAttackTotal;

    private float dotAccumulator;

    public bool IsAlive { get { return Owner != null && Owner.IsAlive; } }
    public CharacterStats Stats { get { return Owner != null ? Owner.Stats : null; } }
    public float Block { get { return Stats != null ? Stats.block : 0f; } }

    public float HealthPct
    {
        get
        {
            if (Stats == null) return 0f;
            return Mathf.Clamp01(Stats.currentHealth / Mathf.Max(1f, Stats.GetFinalMaxHealth()));
        }
    }

    private static ItemData fistData;

    /// <summary>
    /// 空手。一件武器都没有时也必须有一条出手线，否则两边都打不出伤害，战斗会僵到快进上限。
    /// </summary>
    public static ItemData FistData()
    {
        if (fistData == null)
        {
            fistData = new ItemData
            {
                id = -1,
                itemName = "空手",
                itemType = ItemType.Weapon,
                rarity = ItemRarity.Common,
                cooldown = 1.5f,
                swings = 1,
                staminaCost = 4f,
                maxStack = 1,
                price = 0
            };
        }
        return fistData;
    }

    /// <summary>从背包重建槽位；顺序按网格坐标（上排靠前、左列靠前），和背包视觉顺序一致。</summary>
    public void Build()
    {
        Slots.Clear();
        if (Owner == null) { WeaponAttackTotal = 0f; return; }

        InventoryGrid grid = Owner.GetEquipmentGrid();
        List<Item> items = grid != null ? grid.GetAllItems() : new List<Item>();
        WeaponAttackTotal = grid != null ? grid.GetWeaponAttackTotal() : 0f;

        List<KeyValuePair<int, Item>> ordered = new List<KeyValuePair<int, Item>>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            if (item == null || item.data == null) continue;
            bool isWeapon = item.data.itemType == ItemType.Weapon;
            bool isPeriodic = item.data.triggerInterval > 0.01f;
            if (!isWeapon && !isPeriodic) continue;

            int ox = 0, oy = 0;
            if (grid != null) grid.TryGetOrigin(item, out ox, out oy);
            ordered.Add(new KeyValuePair<int, Item>((99 - oy) * 100 + ox, item));
        }
        ordered.Sort((a, b) => a.Key.CompareTo(b.Key));

        bool hasWeapon = false;
        for (int i = 0; i < ordered.Count; i++)
        {
            Item item = ordered[i].Value;
            Slots.Add(new CombatSlot
            {
                Item = item,
                Order = ordered[i].Key,
                IsWeapon = item.data.itemType == ItemType.Weapon,
                EffectiveCooldown = SlotCooldown(item)
            });
            if (Slots[Slots.Count - 1].IsWeapon) hasWeapon = true;
        }

        if (!hasWeapon)
            Slots.Add(new CombatSlot { Item = null, Order = int.MaxValue, IsWeapon = true, EffectiveCooldown = SlotCooldown(null) });

        MaxStamina = Stats != null ? Stats.GetFinalMaxStamina() : 100f;
        Stamina = MaxStamina;
        StaminaRegen = Stats != null ? Stats.GetStaminaRegen() : 11f;
        BlockMax = Stats != null ? Stats.block : 0f;
        Regen = Stats != null ? Stats.regen : 0f;
        Poison = Bleed = Burn = BurnTimer = 0f;
        dotAccumulator = 0f;
    }

    public void RefreshCooldowns()
    {
        for (int i = 0; i < Slots.Count; i++) Slots[i].EffectiveCooldown = SlotCooldown(Slots[i].Item);
    }

    private float SlotCooldown(Item item)
    {
        if (item == null || item.data == null) return 1.5f;
        float baseCd = item.data.itemType == ItemType.Weapon
            ? (item.data.cooldown > 0.05f ? item.data.cooldown : 2f)
            : item.data.triggerInterval;
        float speed = Stats != null ? Stats.GetFinalAttackSpeed() : 1f;
        return Mathf.Clamp(baseCd / Mathf.Max(0.25f, speed), 0.25f, 20f);
    }

    /// <summary>每帧通用推进：体力、格挡回充、再生、异常状态、闪光衰减。</summary>
    public void TickPassive(float dt, BattleSim sim)
    {
        for (int i = 0; i < Slots.Count; i++)
            if (Slots[i].Flash > 0f) Slots[i].Flash = Mathf.Max(0f, Slots[i].Flash - dt * 3.4f);

        if (!IsAlive) return;

        Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRegen * dt);

        // 格挡没被打时会自己长回来，所以格挡流是「持续抗压」而不是一次性
        if (Stats != null && BlockMax > 0.01f && Stats.block < BlockMax)
            Stats.block = Mathf.Min(BlockMax, Stats.block + BlockMax / BlockRechargeSeconds * dt);

        if (Regen > 0.01f)
        {
            float healed = Owner.RestoreHealth(Regen * dt);
            if (healed > 0.001f && sim != null) sim.NoteRegen(this, healed);
        }

        dotAccumulator += dt;
        if (dotAccumulator < 0.1f) return;

        float step = dotAccumulator;
        dotAccumulator = 0f;

        if (Poison > 0.01f)
        {
            float dmg = Poison * step;
            Owner.TakePureDamage(dmg);
            if (sim != null) sim.NoteDot(this, StatusKind.Poison, dmg);
        }
        if (Bleed > 0.01f)
        {
            float dmg = Bleed * 0.9f * step;
            Owner.TakePureDamage(dmg);
            if (sim != null) sim.NoteDot(this, StatusKind.Bleed, dmg);
            Bleed = Mathf.Max(0f, Bleed - step * 0.45f);
        }
        if (Burn > 0.01f && BurnTimer > 0f)
        {
            float dmg = Burn * 2.2f * step;
            Owner.TakePureDamage(dmg);
            if (sim != null) sim.NoteDot(this, StatusKind.Burn, dmg);
            BurnTimer -= step;
            Burn = Mathf.Max(0f, Burn - step * 1.6f);
            if (BurnTimer <= 0f) Burn = 0f;
        }
    }

    /// <summary>推进所有槽位，到点的槽位交给 sim 结算。</summary>
    public void TickSlots(float dt, BattleSim sim, BattleUnit foe)
    {
        if (!IsAlive) return;

        for (int i = 0; i < Slots.Count; i++)
        {
            CombatSlot slot = Slots[i];
            if (slot == null) continue;
            Item it = slot.Item;
            if (it != null && it.data == null) continue;
            if (it == null && !slot.IsWeapon) continue;

            // 打空体力也还能打，只是慢下来——比「完全不能出手」更好理解，也不会卡死
            float cost = (it != null ? it.data.staminaCost * Mathf.Max(1, it.stackCount) : FistData().staminaCost) * 0.5f;
            float rate = slot.IsWeapon && Stamina < cost * 0.35f ? LowStaminaFactor : 1f;

            slot.Charge += dt / Mathf.Max(0.15f, slot.EffectiveCooldown) * rate;

            int guard = 0;
            while (slot.Charge >= 1f && guard < 4)
            {
                slot.Charge -= 1f;
                guard++;
                if (!IsAlive || foe == null || !foe.IsAlive) { slot.Charge = Mathf.Clamp01(slot.Charge); break; }
                if (slot.IsWeapon)
                {
                    if (Stamina >= cost) Stamina -= cost;
                    sim.FireWeapon(this, foe, slot);
                }
                else
                {
                    sim.TriggerConsumable(this, foe, slot);
                }
                slot.FiredCount++;
                slot.Flash = 1f;
            }
            if (slot.Charge > 1f) slot.Charge = 1f;
        }
    }

    public void AddPoison(float stacks) { Poison = Mathf.Min(60f, Poison + Mathf.Max(0f, stacks)); }
    public void AddBleed(float stacks) { Bleed = Mathf.Min(60f, Bleed + Mathf.Max(0f, stacks)); }

    public void AddBurn(float stacks, float seconds)
    {
        Burn = Mathf.Min(60f, Burn + Mathf.Max(0f, stacks));
        BurnTimer = Mathf.Max(BurnTimer, seconds);
    }
}

/// <summary>
/// 实时战斗模拟：两方各自按「每件装备自己的冷却」推进，谁先打空谁输。
/// 不碰 Unity 的 Update，由 CombatManager 决定用真实 dt 还是一步步快进。
/// </summary>
public class BattleSim
{
    public const float MaxStep = 0.05f;
    /// <summary>超过这个秒数后伤害开始滚雪球，保证任何构筑都打得完。</summary>
    public const float SuddenDeathAfter = 35f;

    public event Action<BattleUnit, CombatSlot> OnSlotFired;
    public event Action<Character, float, bool> OnDamageDealt;
    public event Action<CombatLog> OnLog;
    public event Action<BattleSim> OnFinished;

    public readonly BattleUnit Player;
    public readonly BattleUnit Enemy;

    public int Rounds;
    public float DamageDealt;
    public float DamageTaken;
    public int MaxCombo;
    public float BestHit;
    public string BestHitBy = "";
    public float Elapsed;

    private int combo;
    private bool silent;
    private bool finished;
    private bool suddenDeathAnnounced;
    private readonly List<CombatLog> logs = new List<CombatLog>(256);

    public bool Finished { get { return finished; } }
    public CombatResult LastResult { get; private set; }
    public IList<CombatLog> Logs { get { return logs; } }

    public float DamageScale
    {
        get
        {
            if (Elapsed <= SuddenDeathAfter) return 1f;
            return 1f + (Elapsed - SuddenDeathAfter) * 0.14f;
        }
    }

    public BattleSim(Character playerCharacter, Character enemyCharacter)
    {
        Player = new BattleUnit { Owner = playerCharacter };
        Enemy = new BattleUnit { Owner = enemyCharacter };
    }

    public void Begin(bool quiet)
    {
        silent = quiet;
        Player.Build();
        Enemy.Build();

        Rounds = 0;
        DamageDealt = DamageTaken = BestHit = Elapsed = 0f;
        MaxCombo = 0;
        BestHitBy = "";
        combo = 0;
        finished = false;
        suddenDeathAnnounced = false;
        logs.Clear();

        // 起手错开一点，避免两边第一帧同时出手糊成一团
        for (int i = 0; i < Player.Slots.Count; i++) Player.Slots[i].Charge = 0.08f * (i + 1);
        for (int i = 0; i < Enemy.Slots.Count; i++) Enemy.Slots[i].Charge = 0.12f * (i + 1);

        Log(Loc.T(Loc.L.LogBattleStart, Player.Owner.CharacterName, Enemy.Owner.CharacterName));
        LogBrief(Player);
        LogBrief(Enemy);
    }

    private void LogBrief(BattleUnit unit)
    {
        if (unit.Slots.Count == 0)
        {
            Log(unit.Owner.CharacterName + " · " + Loc.T(Loc.L.BattleWaiting));
            return;
        }
        List<string> names = new List<string>(6);
        for (int i = 0; i < unit.Slots.Count && i < 6; i++)
        {
            CombatSlot s = unit.Slots[i];
            names.Add(s.Name + "(" + s.EffectiveCooldown.ToString("0.0") + "s)");
        }
        Log(unit.Owner.CharacterName + " → " + string.Join(" · ", names.ToArray()));
    }

    /// <summary>推进一帧（或快进时的一步）。</summary>
    public void Step(float dt)
    {
        if (finished) return;

        float remain = Mathf.Min(dt, MaxStep);
        while (remain > 0.0001f && !finished)
        {
            float slice = Mathf.Min(remain, MaxStep * 0.5f);
            remain -= slice;
            Elapsed += slice;

            if (!suddenDeathAnnounced && Elapsed > SuddenDeathAfter)
            {
                suddenDeathAnnounced = true;
                Log("<color=#FFC94D><b>" + Loc.T(Loc.L.SuddenDeath) + "</b></color>");
            }

            Player.TickPassive(slice, this);
            Enemy.TickPassive(slice, this);
            if (!Player.IsAlive || !Enemy.IsAlive) { Finish(); return; }

            Player.TickSlots(slice, this, Enemy);
            if (!Player.IsAlive || !Enemy.IsAlive) { Finish(); return; }

            Enemy.TickSlots(slice, this, Player);
            if (!Player.IsAlive || !Enemy.IsAlive) { Finish(); return; }
        }
    }

    /// <summary>武器出手：伤害按该武器在总攻击力里的份额分配，异常状态按武器自带数值叠加。</summary>
    public void FireWeapon(BattleUnit attacker, BattleUnit defender, CombatSlot slot)
    {
        if (attacker == null || defender == null || slot == null) return;

        ItemData d = slot.Item != null ? slot.Item.GetModifiedData() : BattleUnit.FistData();
        CharacterStats stats = attacker.Stats;
        if (stats == null) return;

        // 只有空手才拿满额；真实武器份额算成 0 时按件数均分，绝不独吞全部攻击力
        float share = 0f;
        InventoryGrid grid = attacker.Owner.GetEquipmentGrid();
        if (grid != null) share = grid.GetWeaponShare(slot.Item, attacker.WeaponAttackTotal);
        if (slot.Item == null) share = 1f;
        else if (share <= 0.0001f) share = 1f / Mathf.Max(1, WeaponSlotCount(attacker));
        float perHit = stats.GetFinalAttack() * share;

        Rounds++;
        if (OnSlotFired != null) OnSlotFired(attacker, slot);

        bool playerAttacking = attacker == Player;
        int hits = Mathf.Max(1, d.swings);

        for (int h = 0; h < hits; h++)
        {
            if (!defender.IsAlive) break;

            bool crit = UnityEngine.Random.value < stats.GetFinalCritChance();
            float raw = perHit * DamageScale * (crit ? stats.GetFinalCritDamage() : 1f);
            HitResult r = defender.Owner.ReceiveHit(raw, crit);

            if (r.dodged)
            {
                if (playerAttacking) combo = 0;
                if (!silent) GameAudio.Play(Sfx.Dodge, 0.7f);
                Log("<color=#9EB4FF>" + Loc.T(Loc.L.Dodge) + "</color> · " + defender.Owner.CharacterName + " → " + slot.Name);
                continue;
            }

            if (!silent) GameAudio.Play(crit ? Sfx.Crit : Sfx.Hit, crit ? 0.85f : 0.6f);

            if (playerAttacking)
            {
                combo++;
                if (combo > MaxCombo) MaxCombo = combo;
                if (r.healthDamage > BestHit) { BestHit = r.healthDamage; BestHitBy = attacker.Owner.CharacterName; }
                DamageDealt += r.healthDamage;
            }
            else
            {
                DamageTaken += r.healthDamage;
            }

            if (OnDamageDealt != null) OnDamageDealt(defender.Owner, r.healthDamage + r.blocked, crit);

            string tags = "";
            if (crit) tags += " <color=#FFC94D><b>" + Loc.T(Loc.L.Crit) + "</b></color>";
            if (h > 0) tags += " <color=#9EB4FF>(" + Loc.T(Loc.L.Combo) + ")</color>";
            if (r.blocked > 0.5f) tags += " <color=#8FD3FF>" + Loc.T(Loc.L.Blocked) + " " + Mathf.RoundToInt(r.blocked) + "</color>";
            if (r.absorbed > 0.5f) tags += " <color=#53A8FF>" + Loc.T(Loc.L.Absorbed) + " " + Mathf.RoundToInt(r.absorbed) + "</color>";

            Log("· " + attacker.Owner.CharacterName + " · <b>" + slot.Name + "</b> → <b>" +
                Mathf.RoundToInt(r.healthDamage) + "</b>" + tags);

            if (d.poison > 0f) defender.AddPoison(d.poison);
            if (d.bleed > 0f) defender.AddBleed(d.bleed);
            if (d.burn > 0f) defender.AddBurn(d.burn, 4f);

            if (d.lifesteal > 0.01f)
            {
                float heal = r.healthDamage * d.lifesteal;
                if (heal > 0.1f) attacker.Owner.RestoreHealth(heal);
            }

            float thorns = defender.Stats != null ? defender.Stats.thorns : 0f;
            if (thorns > 0.01f)
            {
                attacker.Owner.TakePureDamage(thorns);
                if (OnDamageDealt != null) OnDamageDealt(attacker.Owner, thorns, false);
            }
        }
    }

    private static int WeaponSlotCount(BattleUnit unit)
    {
        int n = 0;
        for (int i = 0; i < unit.Slots.Count; i++)
            if (unit.Slots[i] != null && unit.Slots[i].IsWeapon) n++;
        return Mathf.Max(1, n);
    }

    /// <summary>周期型消耗品到点生效。</summary>
    public void TriggerConsumable(BattleUnit owner, BattleUnit foe, CombatSlot slot)
    {
        if (slot == null || slot.Item == null) return;
        ItemData d = slot.Item.GetModifiedData();

        Rounds++;
        if (OnSlotFired != null) OnSlotFired(owner, slot);

        if (d.healOnTrigger > 0f)
        {
            float healed = owner.Owner.RestoreHealth(d.healOnTrigger);
            if (healed > 0.1f)
                Log("· <color=#4FE090>" + slot.Name + "</color> +" + Mathf.RoundToInt(healed));
        }

        if (d.triggerDamage > 0f && foe != null && foe.IsAlive)
        {
            foe.Owner.TakePureDamage(d.triggerDamage);
            if (OnDamageDealt != null) OnDamageDealt(foe.Owner, d.triggerDamage, false);
            Log("· <color=#FF9A5C>" + slot.Name + "</color> → " + Mathf.RoundToInt(d.triggerDamage));
        }

        if (d.poison > 0f && foe != null && foe.IsAlive)
            foe.AddPoison(d.poison);
    }

    internal void NoteDot(BattleUnit unit, StatusKind kind, float damage)
    {
        if (unit == Player) DamageTaken += damage;
        else DamageDealt += damage;
    }

    internal void NoteRegen(BattleUnit unit, float amount) { }

    private void Log(string text)
    {
        CombatLog entry = new CombatLog { text = text };
        logs.Add(entry);
        if (OnLog != null) OnLog(entry);
    }

    /// <summary>把当前状态收成结算结果。超时按剩余生命比例判胜负，完全一样才算平。</summary>
    public CombatResult Finish()
    {
        if (finished) return BuildResult();
        finished = true;

        CombatResult result = BuildResult();
        if (Player.IsAlive && !Enemy.IsAlive)
        {
            result.isVictory = true;
            result.winner = Player.Owner;
            result.loser = Enemy.Owner;
            Log(Loc.T(Loc.L.LogVictory, Enemy.Owner.CharacterName, Elapsed.ToString("0.0")));
        }
        else if (!Player.IsAlive && Enemy.IsAlive)
        {
            result.winner = Enemy.Owner;
            result.loser = Player.Owner;
            Log(Loc.T(Loc.L.LogDefeat, Enemy.Owner.CharacterName));
        }
        else if (!Player.IsAlive && !Enemy.IsAlive)
        {
            result.isDraw = true;
            result.winner = Player.Owner;
            result.loser = Enemy.Owner;
            Log(Loc.T(Loc.L.LogDraw));
        }
        else
        {
            float mine = Player.HealthPct, theirs = Enemy.HealthPct;
            if (Mathf.Abs(mine - theirs) < 0.001f)
            {
                result.isDraw = true;
                result.winner = Player.Owner;
                result.loser = Enemy.Owner;
                Log(Loc.T(Loc.L.LogDraw));
            }
            else
            {
                bool won = mine > theirs;
                result.isVictory = won;
                result.winner = (won ? Player : Enemy).Owner;
                result.loser = (won ? Enemy : Player).Owner;
                Log(Loc.T(Loc.L.LogTimeoutWin, won ? Player.Owner.CharacterName : Enemy.Owner.CharacterName));
            }
        }

        LastResult = result;
        if (OnFinished != null) OnFinished(this);
        return result;
    }

    public CombatResult BuildResultPublic() { return LastResult != null ? LastResult : BuildResult(); }

    private CombatResult BuildResult()
    {
        return new CombatResult
        {
            isVictory = Player.IsAlive && !Enemy.IsAlive,
            isDraw = !Player.IsAlive && !Enemy.IsAlive,
            winner = Player.IsAlive ? Player.Owner : Enemy.Owner,
            loser = Player.IsAlive ? Enemy.Owner : Player.Owner,
            totalRounds = Mathf.Max(1, Rounds),
            totalDamageDealt = DamageDealt,
            totalDamageTaken = DamageTaken,
            maxCombo = MaxCombo,
            bestHit = BestHit,
            bestHitBy = BestHitBy,
            battleSeconds = Elapsed,
            logs = new List<CombatLog>(logs)
        };
    }
}

[System.Serializable]
public class CombatLog
{
    public string text;
    public override string ToString() { return text; }
}

[System.Serializable]
public class CombatResult
{
    public bool isVictory;
    public bool isDraw;
    public Character winner;
    public Character loser;
    public int totalRounds;
    public float totalDamageDealt;
    public float totalDamageTaken;
    public int maxCombo;
    public float bestHit;
    public string bestHitBy;
    public float battleSeconds;
    public List<CombatLog> logs = new List<CombatLog>();
}

/// <summary>战斗流程控制：Unity 生命周期、事件转接、跳过、给界面查槽位进度。</summary>
public class CombatManager : MonoBehaviour
{
    public event Action<CombatLog> OnCombatLogAdded;
    public event Action<Character, float, bool> OnHit;
    public event Action<CombatResult> OnCombatEnded;
    public event Action<BattleUnit, CombatSlot> OnSlotFired;

    [SerializeField] private float actionDelay = 0.55f;
    [SerializeField] private bool autoMode = true;

    private BattleSim sim;
    private CombatResult result;
    private bool inCombat;

    public bool IsInCombat { get { return inCombat; } }
    public CombatResult LastResult { get { return result; } }
    public BattleSim Sim { get { return sim; } }
    public BattleUnit PlayerUnit { get { return sim != null ? sim.Player : null; } }
    public BattleUnit EnemyUnit { get { return sim != null ? sim.Enemy : null; } }
    public float Elapsed { get { return sim != null ? sim.Elapsed : 0f; } }

    public float ActionDelay
    {
        get { return actionDelay; }
        set { actionDelay = Mathf.Clamp(value, 0.05f, 4f); }
    }

    private float Pacing { get { return 0.55f / Mathf.Max(0.05f, actionDelay); } }

    public void InitializeCombat(Character playerCharacter, Character enemyCharacter)
    {
        if (playerCharacter == null || enemyCharacter == null)
        {
            Debug.LogError("[CombatManager] 角色为空，无法开始战斗");
            return;
        }

        DetachSim();
        playerCharacter.ResetCharacter();
        enemyCharacter.ResetCharacter();

        // 开战前是满血，直接回复没有效果，所以「战前饮用」类物品改成给护盾
        int playerShield = playerCharacter.GetBattleStartHeal();
        if (playerShield > 0) playerCharacter.AddShield(playerShield);
        int enemyShield = enemyCharacter.GetBattleStartHeal();
        if (enemyShield > 0) enemyCharacter.AddShield(enemyShield);

        sim = new BattleSim(playerCharacter, enemyCharacter);
        sim.OnLog += HandleLog;
        sim.OnDamageDealt += HandleDamage;
        sim.OnSlotFired += HandleSlotFired;
        sim.OnFinished += HandleFinished;

        inCombat = true;
        result = null;
        sim.Begin(false);
    }

    public void StopCombat()
    {
        DetachSim();
        inCombat = false;
    }

    private void DetachSim()
    {
        if (sim == null) return;
        sim.OnLog -= HandleLog;
        sim.OnDamageDealt -= HandleDamage;
        sim.OnSlotFired -= HandleSlotFired;
        sim.OnFinished -= HandleFinished;
    }

    /// <summary>直接把这局打完并结算（跳过按钮）。</summary>
    public void SkipToEnd()
    {
        if (!inCombat || sim == null) return;
        int guard = 0;
        while (inCombat && sim != null && !sim.Finished && guard < 6000)
        {
            guard++;
            sim.Step(BattleSim.MaxStep);
        }
        if (inCombat && sim != null) sim.Finish();
    }

    private void Update()
    {
        if (!inCombat || !autoMode || sim == null || sim.Finished) return;
        sim.Step(Time.deltaTime * Pacing);
    }

    private void HandleLog(CombatLog log) { if (OnCombatLogAdded != null) OnCombatLogAdded(log); }
    private void HandleDamage(Character target, float damage, bool crit) { if (OnHit != null) OnHit(target, damage, crit); }
    private void HandleSlotFired(BattleUnit owner, CombatSlot slot) { if (OnSlotFired != null) OnSlotFired(owner, slot); }

    private void HandleFinished(BattleSim finishedSim)
    {
        result = finishedSim.BuildResultPublic();
        inCombat = false;
        if (OnCombatEnded != null) OnCombatEnded(result);
    }
}
