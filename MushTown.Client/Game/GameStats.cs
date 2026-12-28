using MushTown.Shared;

namespace MushTown.Client;

// The client's only character-stat collection point. Every source becomes a
// StatModifier; the Shared aggregator turns those records into one snapshot
// per frame, and the stat panel, movement and damage all read that snapshot.
public partial class MushTownGame
{
    private StatSnapshot _stats = StatSnapshot.Empty;
    private bool _hasWeapon = true; // a worn weapon; the default passives give ATT too, so the snapshot cannot tell
    private int _arcaneStacksSeen; // the Arcane Aim stack count the last Build carried
    private int _timedBuffsSeen; // the number of timed buffs (Epic Adventure) the last Build carried
    private double _finalDamageSeen; // the final damage % the last Build carried (an Arcane Overdrive stage drops while the timed buff count stays)
    private readonly HashSet<int> _togglesSeen = new(); // the toggle skills that were on in the last Build

    // CLI sessions have no saved character: the old beginner values, but
    // movement must still work (`--host` / `--join` never load a save).
    public static StatSnapshot BeginnerSnapshot() => StatAggregator.Aggregate(new[]
    {
        new StatModifier(StatKey.STR, StatValueType.FLAT, 4, StatSource.Base),
        new StatModifier(StatKey.DEX, StatValueType.FLAT, 4, StatSource.Base),
        new StatModifier(StatKey.INT, StatValueType.FLAT, 4, StatSource.Base),
        new StatModifier(StatKey.LUK, StatValueType.FLAT, 4, StatSource.Base),
        new StatModifier(StatKey.MAX_HP, StatValueType.FLAT, Progression.MaxHp(1), StatSource.Base),
        new StatModifier(StatKey.MAX_MP, StatValueType.FLAT, Progression.MaxMp(1), StatSource.Base),
        new StatModifier(StatKey.ATT, StatValueType.FLAT, Progression.WeaponAtk, StatSource.Base),
        new StatModifier(StatKey.SPEED, StatValueType.FLAT, PlayerMover.WalkSpeed, StatSource.Base),
        new StatModifier(StatKey.JUMP, StatValueType.FLAT, PlayerMover.JumpV0, StatSource.Base),
    });

    private void RefreshStats()
    {
        var chara = _save?.Slots[_slot];
        _weaponType = DetectWeaponType(chara?.Gear);
        if (chara == null)
        {
            _stats = BeginnerSnapshot();
            _hasWeapon = true;
            return;
        }
        var gear = chara.Gear ?? new List<EquipPiece>();
        _hasWeapon = ItemData.EquipBonus(chara.WornIds(), _items).weapon > 0;
        _stats = SnapshotOf(chara, gear);
    }

    // What wearing a piece of the character's (bag or worn) would change, for the equipment tooltip. The numbers come from SnapshotOf and CombatPower.OfGear: the stat panel's own path.
    public EquipCompareResult? CompareEquip(EquipPiece piece) =>
        _save?.Slots[_slot] is { } chara
            ? EquipCompare.Of(chara.Gear ?? new List<EquipPiece>(), piece, _items, gear =>
            {
                var snapshot = SnapshotOf(chara, gear);
                return new GearReading(snapshot, CombatPower.OfGear(snapshot, chara.Job, gear, _items));
            })
            : null;

    // The combat power the character would have if that piece carried this enhancement (the keep/replace screens and the enhancement window's Combat Power Change use the difference):
    // the panel's own snapshot and formula, with the one piece swapped. A bagged piece is counted as worn, in the place of what it would push off (the equipment compare's rule), so its
    // enhancement still counts.
    internal long CombatPowerWith(EquipPiece piece, EquipEnhance enhance)
    {
        if (_save?.Slots[_slot] is not { } chara) return 0;
        var worn = chara.Gear ?? new List<EquipPiece>();
        var wearing = new EquipPiece { Uid = piece.Uid, ItemId = piece.ItemId, Enhance = enhance };
        var gear = worn.Any(p => p.Uid == piece.Uid)
            ? worn.Select(p => p.Uid == piece.Uid ? wearing : p).ToList()
            : worn.Except(Progression.Displaced(worn, _items[piece.ItemId], _items)).Append(wearing).ToList();
        var snapshot = SnapshotOf(chara, gear);
        return CombatPower.OfGear(snapshot, chara.Job, gear, _items);
    }

    // The stat snapshot of a character wearing this gear list: the one path of the stat panel (gear = the worn list) and of the
    // equipment compare (gear = the list after a hypothetical wear). Everything but the gear is the character's own and current.
    private StatSnapshot SnapshotOf(CharaSlot chara, IReadOnlyList<EquipPiece> gear)
    {
        var mods = new List<StatModifier>();

        mods.Add(new(StatKey.STR, StatValueType.FLAT, chara.Str, StatSource.Base));
        mods.Add(new(StatKey.DEX, StatValueType.FLAT, chara.Dex, StatSource.Base));
        mods.Add(new(StatKey.INT, StatValueType.FLAT, chara.Int, StatSource.Base));
        mods.Add(new(StatKey.LUK, StatValueType.FLAT, chara.Luk, StatSource.Base));
        mods.AddRange(StatTables.Vitals(chara.Job, chara.Level)); // base vitals and the job skills that scale with the level
        var (orders, passiveLevels) = LevelBonuses(chara);
        if (chara.Job == StatTables.FirePoisonMage) mods.AddRange(WzSkillStats.Modifiers(_wzSkills, chara.Level, WornWeapon(gear)?.ItemId ?? 0, orders, passiveLevels)); // Magic Armor, MP Boost (and its wand crit), and the 4th-job passives at their effective level (Decent Combat Orders adds 1 while its node has a level)
        // The timed buffs that run (Epic Adventure): the damage % of their WZ indieDamR.
        mods.AddRange(WzSkillStats.TimedBuffs(_combat.Fighter.TimedBuffs.Keys, _wzSkills));
        // Arcane Aim: each stack on the player adds damage % (the stack clock lives in Fighter; the panel and Build read it here).
        if (chara.Job == StatTables.FirePoisonMage && _combat.Fighter.ArcaneStacks > 0 && _wzSkills.ContainsKey(WzSkillData.ArcaneAim))
            mods.Add(new(StatKey.DAMAGE_PCT, StatValueType.FLAT, _combat.Fighter.ArcaneStacks * WzSkillStats.ArcaneAim(_wzSkills).perStack, StatSource.Buff, "Arcane Aim"));

        // A mage has the fixed stage; the others take the stage of the worn weapon (no weapon: no stage).
        if (StatTables.AttackSpeed(StatTables.Job(chara.Job).Main == StatKey.INT, WornWeapon(gear)?.AttackSpeed ?? 0) is { } speed)
            mods.Add(speed);
        // The worn gear: every piece's numbers (its attack too, the weapon's as well), Star Force, flame, potential and the set effects (WornGear).
        mods.AddRange(WornGear.Modifiers(gear, _items, _sets));
        // The summoned pets (T-20261212142948): the numbers of the equipment they wear and their set bonus (PetStats).
        mods.AddRange(PetStats.Modifiers(chara, _items));
        // The equipped Arcane Symbols (T-20261114000523): their ARC and their main stat (SymbolStats).
        if (chara.Arcane is { Count: > 0 } symbols)
            mods.AddRange(SymbolStats.Modifiers(symbols, StatTables.Job(chara.Job)));

        mods.AddRange(DefaultPassives.All);
        mods.Add(DefaultPassives.MapleWarrior(StatKey.STR, chara.Str));
        mods.Add(DefaultPassives.MapleWarrior(StatKey.DEX, chara.Dex));
        mods.Add(DefaultPassives.MapleWarrior(StatKey.INT, chara.Int));
        mods.Add(DefaultPassives.MapleWarrior(StatKey.LUK, chara.Luk));
        mods.AddRange(HyperStat.Modifiers(chara)); // the Hyper Stat levels (a term with no level gives no record)
        mods.AddRange(InnerAbility.Modifiers(chara)); // the three Inner Ability lines
        // The always-on passives of the V Matrix common nodes (the node's WZ common fields at its level): data-driven, no skill id (VMatrixData.NodePassives). They change with the node levels, so they are read here every frame.
        mods.AddRange(VMatrix.NodePassives(chara));
        // The body of the V skills the character has, at their node levels: the always-on passives (Decent Sharp Eyes' crit, Decent Hyper Body's HP/MP %, Decent Speed Infusion's attack speed) and the timed buffs that
        // run (Arcane Overdrive). The node's own WZ common passives above are separate, so no number is added twice.
        mods.AddRange(VSkillBodies(chara));

        mods.Add(new(StatKey.SPEED, StatValueType.FLAT, PlayerMover.WalkSpeed, StatSource.Base));
        mods.Add(new(StatKey.JUMP, StatValueType.FLAT, PlayerMover.JumpV0, StatSource.Base));

        // The stat part of Defense reads the final STR, DEX and LUK, so it is added after a first pass.
        var total = StatAggregator.Aggregate(mods);
        mods.Add(new(StatKey.DEF, StatValueType.FLAT,
            StatTables.BaseDefense(total.IntValue(StatKey.STR), total.IntValue(StatKey.DEX), total.IntValue(StatKey.LUK)), StatSource.Base));
        return StatAggregator.Aggregate(mods);
    }

    // The stat records of the body of every V skill the character has, each at its node's level: the always-on passives (SkillDef.AlwaysOnStats: Decent Sharp Eyes' crit, Decent Hyper Body's HP/MP %, Decent Speed
    // Infusion's attack speed) and, while its buff runs, the timed ones (SkillDef.TimedStats with the clock's elapsed ms: Arcane Overdrive's staged final damage). The node levels change with the Matrix, so they are
    // read here every frame; a level of 0 gives nothing.
    private IEnumerable<StatModifier> VSkillBodies(CharaSlot chara)
    {
        foreach (var (id, wz) in _wzSkills)
        {
            if (!wz.VSkill || SkillRegistry.Default.Find(id) is not { } def) continue;
            int level = VMatrix.SkillLevel(chara, id);
            if (level <= 0) continue;
            foreach (var m in def.AlwaysOnStats(wz, level)) yield return m;
            if (_combat.Fighter.TimedBuffs.TryGetValue(id, out var clock))
                foreach (var m in def.TimedStats(wz, level, clock.TotalMs - clock.LeftMs, chara)) yield return m;
        }
    }

    private WeaponType _weaponType = WeaponType.Default;

    private WeaponType DetectWeaponType(IReadOnlyList<EquipPiece>? gear) => WornWeapon(gear) is { } weapon
        ? StatTables.WeaponTypeOf(weapon.ItemId)
        : WeaponType.Default;

    // The real weapon of a worn list (a cash weapon is only a look), or null.
    private ItemData? WornWeapon(IReadOnlyList<EquipPiece>? gear) =>
        gear != null && WornGear.WeaponPiece(gear, _items) is { } piece ? _items[piece.ItemId] : null;

    // The current class and weapon profile. A saved character with no
    // recognised weapon falls back to the job's table row.
    private JobProfile CurrentJob()
    {
        var chara = _save?.Slots[_slot];
        if (chara == null) return new JobProfile(StatKey.STR, StatKey.DEX, WeaponType.Default);
        var job = StatTables.Job(chara.Job);
        if (_weaponType == WeaponType.Default) return job;
        return job with { Weapon = _weaponType };
    }

    // The Build that goes to the local/server judge. All values come from the
    // one snapshot. CLI has no character, so it always uses Beginner and
    // CurrentJob() is Default there.
    private Build CurrentBuild()
    {
        var chara = _save?.Slots[_slot];
        if (chara == null) return Progression.Beginner;
        var job = CurrentJob(); // the class picks the main and sub stat and physical or magic attack
        return new Build(
            _stats.IntValue(job.Main),
            _stats.IntValue(job.Sub),
            DamageChain.TotalAttack(_stats, job.Main == StatKey.INT),
            (int)_stats.IntValue(StatKey.DAMAGE_PCT),
            (int)_stats.IntValue(StatKey.CRIT_RATE),
            (int)_stats.IntValue(StatKey.BOSS_PCT),
            (int)_stats.IntValue(StatKey.NORMAL_PCT),
            FinalDamagePct(),
            (int)_stats.IntValue(StatKey.CRIT_DAMAGE),
            NormalizePct((1 - DamageChain.IedMultiplier(_stats)) * 100),
            chara.Level,
            (int)job.Weapon,
            (int)_stats.IntValue(StatKey.MASTERY),
            (int)_stats.IntValue(StatKey.IGNORE_ELEMENT_RESISTANCE_PCT), // Elemental Decrease, Insight
            (int)_stats.IntValue(StatKey.MAGIC_DAMAGE_PCT), // Element Amplification
            (int)_stats.IntValue(StatKey.DOT_TIME_PCT), // Burning Magic
            (int)_stats.IntValue(StatKey.DOT_FINAL_PCT),
            Arc: (int)_stats.IntValue(StatKey.ARCANE_POWER), // the map's Arcane Force multiplier (the equipped symbols and the worn gear's ARC)
            Passives: PassiveValues.From(CharaPassives().With(SummonLife.SummonDurationPct, (int)_stats.IntValue(StatKey.SUMMON_DURATION_PCT)).With(StatusDamage.Pct, (int)_stats.IntValue(StatKey.STATUS_DAMAGE_PCT)).With(StatTables.AttackSpeedKey, (int)_stats.IntValue(StatKey.ATTACK_SPEED)).With(SkillBoost.AbilityTargets, InnerAbility.Total(chara, AbilityKind.MultiTarget)).With(WzSkillData.PassiveLevelKey, InnerAbility.Total(chara, AbilityKind.PassiveLevel)).Items.Concat(VMatrix.SkillLevels(chara)).Concat(VMatrix.BoostLevels(chara)).Concat(_combat.Fighter.Toggles.Keys.Select(id => (WzSkillData.OnKey(id), 1))).Concat(WzSkillData.CombatOrdersBonus(CombatOrdersNodeLevel(chara))).Concat(RewardStats.From(_stats))), // the client sends only the character's attributes; the world rates belong to the server.
            Job: chara.Job);
    }

    // The passive numbers of the character's job: read once for a job (the panel asks every frame), and read again when the Decent Combat Orders node level changes (its +1 raises a 4th-job passive's numbers), never every frame.
    private PassiveValues _charaPassives;
    private int _charaPassivesJob = -1;
    private int _charaPassivesOrders = -1;
    private int _charaPassivesLevels = -1;

    private PassiveValues CharaPassives()
    {
        if (_save?.Slots[_slot] is not { } chara) return default;
        var (orders, levels) = LevelBonuses(chara);
        if (_charaPassivesJob != chara.Job || _charaPassivesOrders != orders || _charaPassivesLevels != levels)
        {
            _charaPassives = SkillPassives.For(chara.Job, _wzSkills, orders, levels);
            _charaPassivesJob = chara.Job;
            _charaPassivesOrders = orders;
            _charaPassivesLevels = levels;
        }
        return _charaPassives;
    }

    // The two skill-level bonuses of the character, the one place that reads them: Decent Combat Orders' +1 (its V Matrix node has a level) and the Inner Ability's Passive Skills +Level. The stats, the casts and the skill
    // window pass both to WzSkillData.LevelAt; the Build carries them under CombatOrdersBonusKey and PassiveLevelKey.
    private (int Orders, int Passive) LevelBonuses(CharaSlot chara) => (CombatOrdersNodeLevel(chara) > 0 ? 1 : 0, InnerAbility.Total(chara, AbilityKind.PassiveLevel));

    // The level of the character's Decent Combat Orders V Matrix node (0: not invested, so its +1, its display and its asrR are off).
    private int CombatOrdersNodeLevel(CharaSlot chara) => VMatrix.SkillLevel(chara, WzSkillData.DecentCombatOrders);

    private void ClampPoolsToMax()
    {
        if (_save?.Slots[_slot] is CharaSlot chara) Progression.ClampPools(chara, MaxHpNow(), MaxMpNow());
    }

    private long MaxHpNow() => _stats.IntValue(StatKey.MAX_HP);
    private long MaxMpNow() => _stats.IntValue(StatKey.MAX_MP);
    private double OwnDef() => _stats.Value(StatKey.DEF);
    private int OwnKnockbackResistance() => (int)_stats.IntValue(StatKey.KNOCKBACK_RESISTANCE);
    // Slowed: a share of the base walk speed, whatever speed the character has (Fighter.SlowWalkPct).
    // Ribbon Pig morph (Cygnus 172/1): scales walk and jump down.
    private float OwnWalk()
    {
        float v = _combat.Fighter.Slowed ? PlayerMover.WalkSpeed * Fighter.SlowWalkPct / 100f : (float)_stats.DoubleValue(StatKey.SPEED);
        return _combat.Fighter.Pigged ? v * CygnusData.PigSpeedPct / 100f : v;
    }
    private float OwnJump()
    {
        if (_combat.Fighter.Weakened) return 0f;
        float v = (float)_stats.DoubleValue(StatKey.JUMP);
        return _combat.Fighter.Pigged ? v * CygnusData.PigJumpPct / 100f : v;
    }
    private bool HasWeapon() => _hasWeapon;

    private (int Att, int Mad) _petBuildSeen; // what the pets gave in the last Build

    private void PushBuild()
    {
        RefreshStats(); // buff edges change the snapshot outside the frame start
        if (_save?.Slots[_slot] is { } owner) _petBuildSeen = PetStats.Total(owner, _items);
        if (_mapSession.Local != null) _mapSession.Local.Players.SetBuild(0, CurrentBuild());
        else if (_network.Client != null) _network.SendBuild(CurrentBuild());
    }

    // A reroll changed the Inner Ability lines or the Honor EXP: they live in the save, and their stat records (InnerAbility.Modifiers)
    // change the snapshot, so the Build is sent again like after HyperChanged (T-20261210094712). The Inner Ability page and the reroll window redraw.
    internal void AbilityChanged()
    {
        SaveChara();
        PushBuild();
        foreach (var action in new[] { HotkeyAction.Ability, HotkeyAction.AbilityReset })
            if (WindowFor(action) is { } window) window.Dirty = true;
    }

    // Remove floating-point noise only when the percentage is within a few machine steps of an integer.
    private static double NormalizePct(double value)
    {
        double integer = Math.Round(value);
        double tolerance = 8 * (Math.BitIncrement(1.0) - 1.0) * Math.Max(1.0, Math.Abs(value));
        return Math.Abs(value - integer) <= tolerance ? integer : value;
    }

    // The final damage % the current snapshot gives (what the Build carries). It drops when an Arcane Overdrive stage drops: the timed buff count stays the same, so the count alone cannot tell the judge.
    private double FinalDamagePct() => NormalizePct((DamageChain.FinalDamageMultiplier(_stats) - 1) * 100);

    // The pets change what the Build carries when one is summoned, taken back or swapped, or its equipment goes on or off (the Pet page,
    // the CASH bag and a drop or a sale can each do it): the judge gets the Build again as soon as the pets' numbers differ from the last one sent.
    private void SyncPetBuild()
    {
        if (_save?.Slots[_slot] is { } chara && PetStats.Total(chara, _items) != _petBuildSeen) PushBuild();
    }

    // Arcane Aim stacks, the timed buffs and the toggle skills change what the judge needs (the damage %, the switch of Mana Overload): refresh the snapshot and resend the Build when any number it carries changed. A
    // running timed buff whose final damage drops (Arcane Overdrive, one stage every WZ y seconds) sends a new Build at each drop, not only at the cast (the panel reads the snapshot every frame anyway; a solo session
    // has no server, SendBuild is skipped).
    private void SyncArcaneBuild()
    {
        if (!BuildNeedsSend(_combat.Fighter.ArcaneStacks, _arcaneStacksSeen, _combat.Fighter.TimedBuffs.Count, _timedBuffsSeen, _togglesSeen.SetEquals(_combat.Fighter.Toggles.Keys), FinalDamagePct(), _finalDamageSeen)) return;
        _arcaneStacksSeen = _combat.Fighter.ArcaneStacks;
        _timedBuffsSeen = _combat.Fighter.TimedBuffs.Count;
        _togglesSeen.Clear();
        _togglesSeen.UnionWith(_combat.Fighter.Toggles.Keys);
        PushBuild();
        _finalDamageSeen = FinalDamagePct(); // the value the sent Build carried (PushBuild refreshed the snapshot)
    }

    // The Build the judge keeps must be resent when a number it reads changed: the Arcane Aim stacks, the running timed buffs (their count, or the final damage they give: an Arcane Overdrive stage drops while the
    // count stays) or the set of toggles that are on. Pure, so a test can prove a stage drop resends the Build without a server.
    internal static bool BuildNeedsSend(int stacks, int stacksSeen, int timedBuffs, int timedBuffsSeen, bool sameToggles, double finalDamagePct, double finalDamageSeen)
        => stacks != stacksSeen || timedBuffs != timedBuffsSeen || !sameToggles || finalDamagePct != finalDamageSeen;
}
