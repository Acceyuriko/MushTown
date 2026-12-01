namespace MushTown.Shared;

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

    // The toggle skills that are on (SkillTraits.Toggle: Inferno Aura), by skill id. Only the player's own client holds it (like the cooldowns and the buffs): the server learns of a toggle only by its pulses, which are casts.
    public Dictionary<int, ToggleClock> Toggles = new();

    // Outputs, fresh every tick: the Client drains them right after.
    public bool InfinityDue; // Infinity's 5s clock fired: restore 10% of each pool
    public List<int> PulsesDue = new(); // TickToggles: the toggles whose pulse came due (the Client casts each one)
    public List<int> TogglesEnded = new(); // TickToggles: the toggles that turned themselves off because the MP was short

    private float _infinityMs = InfinityTickMs; // ms to the next Infinity recovery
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
    }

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
    public bool TryCastTimedBuff(SkillCost cost, CharaSlot? chara, WzSkillData wz, int lv, PassiveValues passives = default, int durationPct = 0)
    {
        if (!cost.Pay(chara, wz, lv, Cooldowns, passives: passives)) return false;
        float ms = (float)wz.Value("time", lv) * 1000f * (100 + durationPct) / 100f;
        TimedBuffs[wz.SkillId] = (ms, ms);
        return true;
    }

    // The key of a toggle skill: on turns it off; off turns it on when the skill is learned (lv > 0; the numbers are WZ's MaxLevel, like TickToggles) and the MP of its first second is there (paid now). Returns whether the state changed.
    public bool Toggle(CharaSlot? chara, WzSkillData wz, int lv)
    {
        if (Toggles.Remove(wz.SkillId)) return true;
        if (chara == null || lv <= 0) return false;
        int mp = (int)wz.Value("mpCon", wz.MaxLevel);
        if (chara.Mp < mp) return false;
        chara.Mp -= mp;
        Toggles[wz.SkillId] = new ToggleClock { PayMs = ToggleMpMs, PulseMs = (float)wz.Value("subTime", wz.MaxLevel) };
        return true;
    }

    // One step of the toggles that are on: every ToggleMpMs the skill pays WZ mpCon (the first second was paid by the key); not enough MP turns it off (TogglesEnded, and no pulse that tick). Every WZ subTime ms
    // a pulse comes due (PulsesDue). The Client calls it after Tick, with the skills it knows by id.
    public void TickToggles(float dtMs, CharaSlot? chara, IReadOnlyDictionary<int, WzSkillData> skills)
    {
        PulsesDue.Clear();
        TogglesEnded.Clear();
        foreach (var (id, clock) in Toggles.ToList())
        {
            var wz = skills[id];
            clock.AgeMs += dtMs;
            clock.PayMs -= dtMs;
            if (clock.PayMs <= 0)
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
            if (clock.PulseMs <= 0)
            {
                clock.PulseMs += (float)wz.Value("subTime", wz.MaxLevel);
                PulsesDue.Add(id);
            }
        }
    }

    // The entry a status asks before it is put on the player: a layer left and WZ x percent of the max MP in the pool (rounded down) make it
    // blocked (true): the MP is paid and a layer is spent; the last layer starts the cooldown. No layer, or not enough MP (WZ does not say
    // what happens then: unverified): not blocked, nothing is paid. No caller yet: no status exists (see IStatusEffect).
    public bool TryBlockStatus(CharaSlot chara, WzSkillData wz, int lv, int maxMp)
    {
        if (StatusShield <= 0) return false;
        int mp = maxMp * (int)wz.Value("x", lv) / 100;
        if (chara.Mp < mp) return false;
        chara.Mp -= mp;
        if (--StatusShield == 0) Cooldowns[wz.SkillId] = SkillCost.CooldownMs(wz, lv);
        return true;
    }

    public void Tick(float dtMs)
    {
        AttackLock = Math.Max(0, AttackLock - dtMs);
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
