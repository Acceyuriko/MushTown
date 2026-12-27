namespace MushTown.Shared;

// The abnormal statuses a boss puts on a player (Zakum, T-20261222220531 and T-20261222220539).
// Stun: MobSkill 123 level 3 (WZ time = 3): no walk, jump, ladder, portal, attack or skill; potions can still be drunk.
// Slow: MobSkill 126 level 18 (WZ time = 4, limitMoveSkill = 1, x = 50): no movement skill (Teleport, Blink, Mana Wave, Rope Lift), and
// the walk speed is x % of the base walk speed (PlayerMover.WalkSpeed), whatever speed the character has; the jump does not change.
// Reverse: MobSkill 132 level 3 (WZ time = 3; the Opachu summon): the Left and Right keys swap [inferred].
public enum PlayerStatus { Stun, Slow, Reverse, Poison, Blind }

// Combat clocks: the swing lock, skill cooldowns, the timed buffs (Epic Adventure), the toggle skills that are on (Inferno Aura)
// and the Infinity and Arcane Aim timers. Moved from the Client in S3, behavior kept.
// Held directly like SkillCost (never added to an object): the Client calls
// Tick at frame-top, the exact old spot. Riding the world step instead would
// sample every gate one phase late (the S2 facing/lock lesson), so Tick stays
// manual and Update stays a no-op.
public sealed class Fighter : Component
{
    private const int InfinityTickMs = 5000; // Infinity restores HP/MP every 5s (WZ x = 5)
    private const int ArcaneAimTimeMs = 5000; // Arcane Aim's stacks all leave after 5s without a hit (WZ time = 5)
    private const int ToggleMpMs = 1000; // a toggle skill pays its mpCon once for every second it is on (WZ: "MP Cost: mpCon per second")

    public float AttackLock; // ms of swing left: movement frozen until it hits 0
    public float AttackScale = 1f; // the time scale the lock was set with (StatTables.DelayScale): the swing frames run by it
    public Dictionary<int, float> Cooldowns = new(); // ms left per cooling skill (clamped, never removed)
    public int StatusShield; // Elemental Adaptation's layers left: each blocks one abnormal status (no timer, only the cast gives them; the last one spent starts the cooldown)
    public int ArcaneStacks; // Arcane Aim's stacks on the player: each adds damage % (0 when the skill is not learned or the time ran out)
    public Dictionary<int, (float LeftMs, float TotalMs)> TimedBuffs = new(); // the timed self buffs that run (SkillTraits.TimedBuff: Epic Adventure): the time left and the whole time, by skill id; a buff is removed when its time is up

    public const int StunMs = 3000;
    public const int SlowMs = 4000;
    public const int SlowWalkPct = 50;
    public const int ReverseMs = 3000;
    public const int PoisonMs = 5000; // MobSkill 125 level 32: time
    public const int PoisonDamage = 100; // its x: what each second takes, never the last HP (user 2026-12-25)
    public const int BlindMs = 3000; // MobSkill 136 level 9: time; WZ ignoreResist: status resistance does not shorten it
    private const int PoisonTickMs = 1000;
    public float StunLeftMs; // ms left of each status (0 = not on)
    public float SlowLeftMs;
    public float ReverseLeftMs;
    public float PoisonLeftMs;
    public float BlindLeftMs;
    private int _poisonMs, _blindMs; // the whole time the running Poison and Blind were put on with
    public int PoisonDue; // fresh every tick, like InfinityDue: how many times the poison takes HP now
    public bool Poisoned => PoisonLeftMs > 0;
    public bool Blinded => BlindLeftMs > 0;
    public float BlindAgeMs => _blindMs - BlindLeftMs; // the cloth over the eyes plays from the start
    public bool Stunned => StunLeftMs > 0;
    public bool Slowed => SlowLeftMs > 0;
    public bool Reversed => ReverseLeftMs > 0;
    public float PotionLeftMs; // ms left of the map's potion cooldown (DrinkPotion)

    private bool AnyTimedBuff(SkillTraits flag) => TimedBuffs.Keys.Any(id => SkillRegistry.Default.Find(id)!.Traits.HasFlag(flag));

    // The active invincibility a revive in a boss room gives (WZ info/ReviveCurFieldOfNoTransferNotDamaged): the time left.
    public float ReviveInvincibleMs;

    // Active invincibility (HurtGuard): no damage and no skill effect gets through. An invincible buff, or the time after a revive in a boss room.
    public bool Invincible => ReviveInvincibleMs > 0 || BuffInvincible;

    // True while a timed buff that makes the caster invincible runs (SkillTraits.Invincible: Ethereal Form). It is also drawn see-through.
    public bool BuffInvincible => AnyTimedBuff(SkillTraits.Invincible);

    // True while a timed buff that makes the caster immune to abnormal statuses runs (SkillTraits.StatusImmune: Will of Erda).
    public bool StatusImmune => AnyTimedBuff(SkillTraits.StatusImmune);

    // The toggle skills that are on (SkillTraits.Toggle: Inferno Aura, Mana Overload), by skill id. Only the player's own client holds it (like the cooldowns and the buffs): the server learns the state of a toggle by its pulses (which are casts) and by the On switch in the Build (WzSkillData.OnKey: Mana Overload).
    public Dictionary<int, ToggleClock> Toggles = new();

    // Outputs, fresh every tick: the Client drains them right after.
    public bool InfinityDue; // Infinity's 5s clock fired: restore 10% of each pool
    public bool FamiliarDue; // the Familiar bonus clock fired (FamiliarBonus.RegenIntervalMs): restore FamiliarBonus.RegenPct of each pool
    public List<int> PulsesDue = new(); // TickToggles: the toggles whose pulse came due (the Client casts each one)
    public List<int> TogglesEnded = new(); // TickToggles: the toggles that turned themselves off because the MP was short

    private float _infinityMs = InfinityTickMs; // ms to the next Infinity recovery
    private float _familiarMs = FamiliarBonus.RegenIntervalMs; // ms to the next Familiar recovery: it runs on its own, whatever the pools are (full pools waste nothing: the tick just adds nothing)
    private float _arcaneMs; // ms left on the Arcane Aim stacks (0 = none)

    // Arcane Aim: a hit adds a stack (up to max) and restarts the 5s clock (a hit at the cap only restarts the clock).
    public void AddArcaneStack(int max)
    {
        if (ArcaneStacks < max) ArcaneStacks++;
        _arcaneMs = ArcaneAimTimeMs;
    }

    // Starts a swing or a cast: the lock is the base time x the scale (stage 4 = 1.0).
    public void StartAttack(float baseMs, float scale)
    {
        AttackLock = baseMs * scale;
        AttackScale = scale;
    }

    // A new session or character: no cooldown, no shield layer, no Arcane Aim stack.
    public void Reset()
    {
        Cooldowns.Clear();
        StatusShield = 0;
        TimedBuffs.Clear();
        Toggles.Clear();
        ArcaneStacks = 0;
        _arcaneMs = 0;
        ReviveInvincibleMs = 0;
        ClearStatuses();
        PotionLeftMs = 0;
    }

    // Death takes the statuses off.
    public void ClearStatuses() => StunLeftMs = SlowLeftMs = ReverseLeftMs = PoisonLeftMs = BlindLeftMs = 0;

    // Puts a status on for ms (what TryApplyStatus let through); one that already runs starts again.
    public void SetStatus(PlayerStatus status, int ms)
    {
        switch (status)
        {
            case PlayerStatus.Stun: StunLeftMs = ms; break;
            case PlayerStatus.Slow: SlowLeftMs = ms; break;
            case PlayerStatus.Reverse: ReverseLeftMs = ms; break;
            case PlayerStatus.Poison: PoisonLeftMs = _poisonMs = ms; break;
            case PlayerStatus.Blind: BlindLeftMs = _blindMs = ms; break;
        }
    }

    // Drinks one potion under the map's potion cooldown (WZ consumeItemCoolTime; cooldownMs is 0 on a map without it): while it runs
    // nothing is drunk, and a drink starts it. HP and MP potions share it, and the pets' drinks are held by it too.
    public bool DrinkPotion(CharaSlot chara, ItemData item, long maxHp, long maxMp, int cooldownMs)
    {
        if (PotionLeftMs > 0 || !Progression.UsePotion(chara, item, maxHp, maxMp)) return false;
        PotionLeftMs = cooldownMs;
        return true;
    }

    // The user's rule (2026-12-04): a swing drops every buff and every toggle skill, the cast of a buff and the switch on or off of a toggle alike (nothing changes, no MP, no cooldown, no pose, no effect).
    // One predicate for both, no skill id in it. Teleport and the damage skills have their own rules.
    public bool SwingDrops(WzSkillData wz) => AttackLock > 0 && (wz.Kind == WzSkillData.KindBuff || wz.Traits.HasFlag(SkillTraits.Toggle));

    // Elemental Adaptation's cast: refused while layers remain, else the usual pay (MP, level, cooldown check) and WZ y layers. The cast
    // starts no cooldown: it starts when the last layer is spent.
    public bool TryCastShield(SkillCost cost, CharaSlot? chara, WzSkillData wz, int lv)
    {
        if (StatusShield > 0 || !cost.Pay(chara, wz, lv, Cooldowns)) return false;
        StatusShield = (int)wz.Value("y", lv);
        return true;
    }

    // A timed buff's cast (Epic Adventure): the usual pay (MP, level, cooldown check; the cooldown starts now), then the buff runs for WZ time seconds, longer by the buff duration % of the character
    // (durationPct: StatKey.BUFF_DURATION_PCT, Buff Mastery's bufftimeR and the other sources; the same (100 + %) / 100 as SummonLife).
    // An Invincible buff (Ethereal Form) that runs is ended by the same key, free; WZ notIncBuffDuration keeps the duration % off its time.
    public bool TryCastTimedBuff(SkillCost cost, CharaSlot? chara, WzSkillData wz, int lv, PassiveValues passives = default, int durationPct = 0, CooldownSkip skip = default)
    {
        if (wz.Traits.HasFlag(SkillTraits.Invincible) && TimedBuffs.Remove(wz.SkillId)) return true;
        if (!cost.Pay(chara, wz, lv, Cooldowns, passives: passives, skip: skip)) return false;
        if (wz.NotIncBuffDuration) durationPct = 0;
        var def = SkillRegistry.Default.Find(wz.SkillId);
        float ms = def!.TimedBuffMs(wz, lv, durationPct);
        TimedBuffs[wz.SkillId] = (ms, ms);
        return true;
    }

    // The key of a toggle skill: on turns it off (always, whatever the cooldown); off turns it on when the skill is learned (lv > 0), its cooldown is over and the MP of its first second is there (paid now; a skill with no mpCon, Mana Overload, costs none,
    // and one with a WZ cooltime starts it now). The MP and pulse numbers are WZ's MaxLevel, like TickToggles. Returns whether the state changed.
    public bool Toggle(CharaSlot? chara, WzSkillData wz, int lv, PassiveValues passives = default, CooldownSkip skip = default)
    {
        if (Toggles.Remove(wz.SkillId)) return true;
        if (chara == null || lv <= 0 || Cooldowns.GetValueOrDefault(wz.SkillId) > 0) return false;
        int mp = wz.Common.ContainsKey("mpCon") ? (int)wz.Value("mpCon", wz.MaxLevel) : 0;
        if (chara.Mp < mp) return false;
        chara.Mp -= mp;
        Cooldowns[wz.SkillId] = SkillCost.Cooldown(wz, SkillCost.CooldownMs(wz, lv, passives), skip);
        Toggles[wz.SkillId] = new ToggleClock { PayMs = ToggleMpMs, PulseMs = wz.Common.ContainsKey("subTime") ? (float)wz.Value("subTime", wz.MaxLevel) : 0 };
        return true;
    }

    // A cast of a skill whose WZ skillList names toggle skills that are on (Mana Overload) pays the extra MP of each of them: its percent of the max MP (SkillDef.ListedCastMpPct, at the level the caller gives), rounded down, on top of the
    // skill's own MP. A toggle the MP is short for is turned off and costs nothing (the cast itself still goes). Returns the toggles that were turned off.
    public List<int> PayListedCast(CharaSlot chara, WzSkillData cast, IReadOnlyDictionary<int, WzSkillData> skills, long maxMp, Func<WzSkillData, int> level)
    {
        var off = new List<int>();
        foreach (int id in cast.SkillList.Where(Toggles.ContainsKey).ToList())
        {
            long mp = maxMp * SkillRegistry.Default.Find(id)!.ListedCastMpPct(skills[id], level(skills[id])) / 100;
            if (chara.Mp >= mp) chara.Mp -= mp;
            else
            {
                Toggles.Remove(id);
                off.Add(id);
            }
        }
        return off;
    }

    // One step of the toggles that are on: every ToggleMpMs the skill pays WZ mpCon (the first second was paid by the key); not enough MP turns it off (TogglesEnded, and no pulse that tick). Every WZ subTime ms
    // a pulse comes due (PulsesDue). A toggle with no mpCon or no subTime (Mana Overload has neither) pays or pulses nothing. The Client calls it after Tick, with the skills it knows by id.
    public void TickToggles(float dtMs, CharaSlot? chara, IReadOnlyDictionary<int, WzSkillData> skills)
    {
        PulsesDue.Clear();
        TogglesEnded.Clear();
        foreach (var (id, clock) in Toggles.ToList())
        {
            var wz = skills[id];
            clock.AgeMs += dtMs;
            clock.PayMs -= dtMs;
            if (clock.PayMs <= 0 && wz.Common.ContainsKey("mpCon"))
            {
                int mp = (int)wz.Value("mpCon", wz.MaxLevel);
                if (chara == null || chara.Mp < mp)
                {
                    Toggles.Remove(id);
                    TogglesEnded.Add(id);
                    continue;
                }
                chara.Mp -= mp;
                clock.PayMs += ToggleMpMs;
            }
            clock.PulseMs -= dtMs;
            if (clock.PulseMs <= 0 && wz.Common.ContainsKey("subTime"))
            {
                clock.PulseMs += (float)wz.Value("subTime", wz.MaxLevel);
                PulsesDue.Add(id);
            }
        }
    }

    // The one entry an abnormal status asks before it is put on the player: false = it was blocked (nothing is put on); true = it goes on,
    // and ms is the time it really lasts (the caller sets that status' time left). The order is active invincibility and Will of Erda's
    // immunity (no shield layer is spent), then Elemental Adaptation's shield (TryBlockStatus), then the status resistance cut
    // (StatDisplay.StatusReductionPct: the share the panel shows, not a chance).
    public bool TryApplyStatus(int statusResistance, int baseMs, CharaSlot chara, WzSkillData? shieldWz, int shieldLv, int maxMp, out int ms, PassiveValues passives = default, CooldownSkip skip = default, bool ignoreResist = false, bool ignoreShield = false)
    {
        ms = 0;
        if (StatusImmune || Invincible) return false;
        if (!ignoreShield && shieldWz != null && TryBlockStatus(chara, shieldWz, shieldLv, maxMp, passives, skip)) return false;
        ms = ignoreResist ? baseMs : baseMs * (100 - StatDisplay.StatusReductionPct(statusResistance)) / 100;
        return true;
    }

    // The Elemental Adaptation shield layer TryApplyStatus asks for after Will of Erda's immunity: a layer left and WZ x percent of the max MP
    // in the pool (rounded down) make it blocked (true): the MP is paid and a layer is spent; the last layer starts the cooldown. No layer, or
    // not enough MP (WZ does not say what happens then: unverified): not blocked, nothing is paid.
    public bool TryBlockStatus(CharaSlot chara, WzSkillData wz, int lv, int maxMp, PassiveValues passives = default, CooldownSkip skip = default)
    {
        if (StatusShield <= 0) return false;
        int mp = maxMp * (int)wz.Value("x", lv) / 100;
        if (chara.Mp < mp) return false;
        chara.Mp -= mp;
        if (--StatusShield == 0) Cooldowns[wz.SkillId] = SkillCost.Cooldown(wz, SkillCost.CooldownMs(wz, lv, passives), skip);
        return true;
    }

    public void Tick(float dtMs)
    {
        AttackLock = Math.Max(0, AttackLock - dtMs);
        ReviveInvincibleMs = Math.Max(0, ReviveInvincibleMs - dtMs);
        StunLeftMs = Math.Max(0, StunLeftMs - dtMs);
        SlowLeftMs = Math.Max(0, SlowLeftMs - dtMs);
        ReverseLeftMs = Math.Max(0, ReverseLeftMs - dtMs);
        BlindLeftMs = Math.Max(0, BlindLeftMs - dtMs);
        float poison = PoisonLeftMs;
        PoisonLeftMs = Math.Max(0, PoisonLeftMs - dtMs);
        PoisonDue = (int)((_poisonMs - PoisonLeftMs) / PoisonTickMs) - (int)((_poisonMs - poison) / PoisonTickMs); // one for each whole second it has run
        PotionLeftMs = Math.Max(0, PotionLeftMs - dtMs);
        foreach (int id in Cooldowns.Keys.ToList())
            Cooldowns[id] = Math.Max(0, Cooldowns[id] - dtMs);
        foreach (int id in TimedBuffs.Keys.ToList())
        {
            var (left, total) = TimedBuffs[id];
            if (left - dtMs <= 0) TimedBuffs.Remove(id);
            else TimedBuffs[id] = (left - dtMs, total);
        }
        InfinityDue = false;
        _infinityMs -= dtMs;
        if (_infinityMs <= 0)
        {
            _infinityMs += InfinityTickMs;
            InfinityDue = true;
        }
        FamiliarDue = false;
        _familiarMs -= dtMs;
        if (_familiarMs <= 0)
        {
            _familiarMs += FamiliarBonus.RegenIntervalMs;
            FamiliarDue = true;
        }
        if (ArcaneStacks > 0)
        {
            _arcaneMs -= dtMs;
            if (_arcaneMs <= 0) ArcaneStacks = 0;
        }
    }
}

// One toggle skill that is on: the ms to its next MP payment and to its next pulse, and how long it has been on (the aura art plays by it).
public sealed class ToggleClock
{
    public float PayMs;
    public float PulseMs;
    public float AgeMs;
}
