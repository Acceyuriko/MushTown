namespace MushTown.Server;

// One boss fight on one map: the body mob and its phase (Chaos Zakum today: the
// 8800102 body the altar spawns, T-20261220213446; its eight arms and the statues,
// T-20261220213447).
// The phases (user decision 2026-12-20; stage-2 entry tightened 2026-12-21 by
// T-20261220213447's review): stage 1 is the opening (the body has its arms);
// stage 2 is "all eight arms down, before any of them has come back, while the
// body is still above 20%"; stage 3 is the body at or below 20% HP, when the arms
// that remain let go. Once any arm has regenerated, all eight down later clicks
// nothing: the fight stays in stage 1 until the body reaches 20% (AnyRegenerated;
// the user and the wiki agree an arm that has come back skips stage 2). A stage change never touches the body's HP — there is one HP
// pool for the whole fight (no revive chain, no finalMaxHP). The methods report
// whether the stage clicked over; the world turns that into the BossStateEvent the
// clients look at.
//
// The arms: ArmCount slots, one per arm. A slot holds the live arm's uid while the
// arm stands. When the arm dies the world plants the petrified regen mob (the arm
// data's WZ revive target, 8800130..8800137) in its place and calls ArmDown; the
// death settles at the end of that tick (SettleArmDeaths) — after the world has
// seen the body's HP, so a same-tick crossing of 20% wins and no stage-2 flash
// reaches the clients (the P-4 rule from T-20261220213446's review). Each settled
// death schedules the arm's return RegenMs later on this fight's clock (DueRegens);
// the world replants it at full HP and calls ArmRegenerated. Stage 2 never rewinds
// when arms come back inside it: it runs until the body reaches 20%. At stage 3 the
// world takes every arm and petrified mob away (ClearArms) and nothing regenerates.
//
// The flame and the stone wall (T-20261220213448): MobSkill 201/162 summons one
// Fury's Flame (8800117 at its fixedPos, interval 60, limit 1; its revive target
// 8800120 is the second stage), and 201/175 summons one Stone Wall (8800118,
// interval 60, limit 1, no fixedPos). Neither has an HP gate or a Chaos attack that
// calls it, so when the FSM picks them is OURS (FlameCastDue/StoneWallCastDue below;
// T-20261220213449 will own the body's attack choice and must reuse these same
// entries, never a second summon path). The map's six side platforms stand exactly
// while a flame entity stands (user decision 2026-12-21; WZ has no visibility
// field for them — the official-hidden claim is unverified, the switch is ours).
//
// The statues: the body's WZ MobSkill 201/172 lists 8800111..8800115 twice each. The
// skill is onlyFsm (the body calls it from its attack 2: cooltime 30000, delay 500),
// gated on the body's HP <= 99%, an 11 s interval since the last cast, and fewer than
// 5000 statues alive — and it can cast again (no summonOnce in WZ). StatueCastDue is
// that call chain's clock; TryCastStatues is the gate. When the FSM picks attack 2 is
// not in WZ: the selection rule below is ours (T-20261220213449 will own the body's
// attack choice and must reuse this same entry, never a second summon path).
//
// Before the body exists the fight waits (T-20261221213322, user decision 2026-12-21,
// shortened to 1 s by T-20261221230603: the Eye fades on the ground 1 s, then the
// server plants the body — no WZ delay field, this is an implementation value):
// PendingMs counts the wait down in TickPending, the world
// plants the body on the tick it runs out (BodyArrives), and only then do the stage
// rules below apply.
public sealed class BossFight
{
    // A downed arm's way back: WZ 214/13 (the petrified mob's skill) carries a
    // castingTime of 19500, read here as ~20 s. The exact meaning of that field is
    // unverified (the wiki says ~15 s); this is the project's value, from the ticket.
    public const int RegenMs = 20000;

    // A regenerated arm's opening shaping on the clients (the rig's arm_create,
    // 2 s): the window a snapshot still carries "regen" + the ms already played
    // (T-20261222174839). Past it the arm is just standing, and snapshots carry
    // nothing.
    public const int RegenPlayMs = 2000;

    // The statues' call chain (WZ, body info/attack/2 + MobSkill 201/172): attack 2's
    // cooltime and its callSkillWithData delay, then 201/172's own interval (seconds)
    // and limit (statues alive at once; 5000 is never reached, it reads as unlimited).
    public const int Attack2CooltimeMs = 30000;
    public const int StatueCallDelayMs = 500;
    public const int StatueIntervalMs = 11000;
    public const int StatueLimit = 5000;

    // The flame/wall call chains (WZ MobSkill 201/162 and 201/175, read from the
    // exported mobskill.json): a 60 s interval since the last successful cast and
    // one alive at a time. 201/162's fixedPos (-60, 70) is a map-absolute point
    // (the same reading as the arms' fixedPos, T-20261222174839); 201/175 has none.
    public const int FlameIntervalMs = 60000;
    public const int FlameLimit = 1;
    public const int StoneWallIntervalMs = 60000;
    public const int StoneWallLimit = 1;

    public int Map { get; }
    public int MobId { get; } // the body's mob id (the map's BossMobId)
    public int BodyUid { get; private set; } // the body's live uid: the one mob of the fight (0 while awaiting)
    public int Stage { get; private set; } = 1;
    public long BodyHp { get; private set; } // the body HP the fight last saw (full at the arrival)
    public long BodyMaxHp { get; private set; }
    public int PendingMs { get; private set; } // ms until the body is planted (0 = in)
    public long NowMs { get; private set; } // this fight's clock: ticks since the body arrived (regen deadlines read it)
    public bool AnyRegenerated { get; private set; } // some arm has come back at least once: stage 2 can no longer click

    // One arm's place in the fight: its live mob uid while it stands, the petrified
    // mob's uid while it regens, where it stands (and returns), and when — on this
    // fight's clock — it comes back.
    private sealed class ArmSlot
    {
        public int ArmUid;
        public int PetrifiedUid;
        public float X, Y;
        public bool Down; // destroyed, waiting out its regen (or let go at stage 3)
        public long RegenAtMs = -1; // the clock moment it returns (-1 = none scheduled)
        public long RegenStartedMs = -1; // the clock moment this incarnation's regen shaping began (-1 = not regenerating)
    }

    private readonly ArmSlot[] _arms;
    private readonly List<int> _pendingDowns = new(); // arm deaths not yet settled (this tick's)
    private readonly List<int> _statueUids = new();
    private long _nextStatueCallMs = -1; // next attack-2 statue call on this clock (-1 = the attack-2 clock has not started)
    private long _statueCallAtMs = -1; // a started call lands its gates this many ms in (-1 = none in flight)
    private long _lastStatueCastMs; // when 201/172 last actually cast (the interval gate)
    private bool _hasStatueCast;
    private long _lastFlameCastMs; // when 201/162 last actually cast (its interval gate)
    private bool _hasFlameCast;
    private long _lastStoneWallCastMs; // when 201/175 last actually cast (its interval gate)
    private bool _hasStoneWallCast;

    public BossFight(int map, int mobId, int bodyUid, int armsAlive, long bodyMaxHp, int pendingMs = 0)
    {
        Map = map;
        MobId = mobId;
        BodyUid = bodyUid;
        BodyMaxHp = bodyMaxHp;
        BodyHp = bodyMaxHp;
        PendingMs = pendingMs;
        _arms = new ArmSlot[armsAlive];
        for (int i = 0; i < _arms.Length; i++) _arms[i] = new ArmSlot();
    }

    // The arms still standing (a down arm stops counting the moment it dies).
    public int ArmsAlive => _arms.Count(s => !s.Down);
    public int SlotCount => _arms.Length;
    public IReadOnlyList<int> StatueUids => _statueUids;

    // One tick of the wait before the body is planted: true exactly on the tick the
    // wait runs out (the world plants the body then). Past zero it stays false, so
    // the arrival happens once.
    public bool TickPending(int ms)
    {
        if (PendingMs <= 0) return false;
        PendingMs -= ms;
        return PendingMs <= 0;
    }

    // The body is planted at full HP: the wait is over and the pool opens.
    public void BodyArrives(int bodyUid, long bodyMaxHp)
    {
        BodyUid = bodyUid;
        BodyMaxHp = bodyMaxHp;
        BodyHp = bodyMaxHp;
        PendingMs = 0;
    }

    // At or below 20% of the pool (integer form: hp * 5 <= max, no rounding games).
    public bool AtOrBelow20(long hp) => hp * 5 <= BodyMaxHp;

    // The world's per-tick look at the body's HP: true when this sighting clicks
    // the fight into stage 3 (from stage 1 or 2; stage 3 never goes back).
    public bool ObserveBodyHp(long hp)
    {
        BodyHp = hp;
        if (Stage < 3 && AtOrBelow20(hp))
        {
            Stage = 3;
            return true;
        }
        return false;
    }

    // The fight clock advances (the world ticks it once a tick after the arrival).
    public void TickClock(int ms) => NowMs += ms;

    // The world planted slot's arm (the arrival tick): remember its uid and place.
    public void ArmPlanted(int slot, int uid, float x, float y)
    {
        var s = _arms[slot];
        s.ArmUid = uid;
        s.X = x;
        s.Y = y;
    }

    // The slot of a live arm mob (or -1): the death settlement's lookup.
    public int ArmSlotOf(int uid)
    {
        for (int i = 0; i < _arms.Length; i++)
            if (!_arms[i].Down && _arms[i].ArmUid == uid) return i;
        return -1;
    }

    // The slot of a live petrified regen mob (or -1).
    public int PetrifiedSlotOf(int uid)
    {
        for (int i = 0; i < _arms.Length; i++)
            if (uid != 0 && _arms[i].PetrifiedUid == uid) return i;
        return -1;
    }

    public int ArmUidOf(int slot) => _arms[slot].ArmUid;
    public int PetrifiedUidOf(int slot) => _arms[slot].PetrifiedUid;
    public (float X, float Y) ArmPlace(int slot) => (_arms[slot].X, _arms[slot].Y);

    // The world planted slot's petrified regen mob in the dead arm's place.
    public void PetrifiedPlanted(int slot, int uid) => _arms[slot].PetrifiedUid = uid;

    // The petrified mob died before its time: the slot forgets it, but the arm's
    // return still waits for the regen clock (whether a slain regen delays the arm
    // is unverified; the timer is the simple reading).
    public void PetrifiedKilled(int slot) => _arms[slot].PetrifiedUid = 0;

    // One arm died (the world calls this from the death settlement): the slot reads
    // down at once, but the stage rule and the regen deadline wait for the settle —
    // the world settles queued deaths after its HP sighting, so at-or-below-20%
    // always beats the last arm down in the same tick (no stage-2 flash).
    public void ArmDown(int slot)
    {
        var s = _arms[slot];
        if (s.Down) return;
        s.Down = true;
        s.RegenStartedMs = -1; // a shaping cut short by death is no longer carried in snapshots
        _pendingDowns.Add(slot);
    }

    // The queued arm deaths, settled: each schedules its arm's return RegenMs from
    // now. True when the last arm going down clicks the fight into stage 2 — which
    // needs the body still above 20% (at or below it the fight is stage 3's, arms
    // or not; the world only calls this when ObserveBodyHp did not click stage 3)
    // and no arm has regenerated yet (once one has come back, all eight down later
    // never clicks stage 2 — the fight runs stage 1 straight to the body's 20%).
    public bool SettleArmDeaths()
    {
        if (_pendingDowns.Count == 0) return false;
        foreach (int slot in _pendingDowns) _arms[slot].RegenAtMs = NowMs + RegenMs;
        _pendingDowns.Clear();
        if (Stage == 1 && ArmsAlive == 0 && !AnyRegenerated && !AtOrBelow20(BodyHp))
        {
            Stage = 2;
            return true;
        }
        return false;
    }

    // Slots whose regen time has come (the world replants each at full HP). Never
    // at stage 3: the arms let go there for good.
    public List<int> DueRegens()
    {
        var due = new List<int>();
        if (Stage >= 3) return due;
        for (int i = 0; i < _arms.Length; i++)
            if (_arms[i].Down && _arms[i].RegenAtMs >= 0 && _arms[i].RegenAtMs <= NowMs) due.Add(i);
        return due;
    }

    // The world replanted slot's arm at full HP: the slot stands again and its
    // petrified mob is gone with it. Stage 2 does not rewind — regenerated arms
    // fight on inside it until the body reaches 20%. The first return also sets
    // AnyRegenerated, which bars the stage-2 click for the rest of the fight.
    public void ArmRegenerated(int slot, int armUid)
    {
        AnyRegenerated = true;
        var s = _arms[slot];
        s.Down = false;
        s.RegenAtMs = -1;
        s.RegenStartedMs = NowMs; // the shaping starts now, on this clock: snapshots inside the window carry it
        s.PetrifiedUid = 0;
        s.ArmUid = armUid;
    }

    // How far into its regen shaping the standing arm uid is, in ms on this
    // clock (-1 = no shaping in progress: never regenerated, window past, or
    // cut short). Entry snapshots carry it so a newcomer poses the view
    // mid-shaping instead of replaying it from zero (T-20261222174839).
    public int RegenProgressMs(int uid)
    {
        foreach (var s in _arms)
        {
            if (s.Down || s.ArmUid != uid || s.RegenStartedMs < 0) continue;
            long elapsed = NowMs - s.RegenStartedMs;
            return elapsed < RegenPlayMs ? (int)elapsed : -1;
        }
        return -1;
    }

    // Stage 3 takes the arms: every slot lets go (the world removes the mobs) and
    // no regen is ever due again.
    public void ClearArms()
    {
        foreach (var s in _arms)
        {
            s.ArmUid = 0;
            s.PetrifiedUid = 0;
            s.Down = true;
            s.RegenAtMs = -1;
            s.RegenStartedMs = -1;
        }
        _pendingDowns.Clear();
    }

    // The one statue-summon entry: 201/172's three gates at the moment the body's
    // attack 2 calls it — the body at or below 99% HP, at least StatueIntervalMs since
    // the last cast, and fewer than StatueLimit statues alive. A cast that passes is
    // remembered (its moment starts the interval); a refused call changes nothing.
    public bool TryCastStatues(long nowMs, long bodyHp, int liveStatues)
    {
        if (BodyMaxHp <= 0) return false;
        if (bodyHp * 100 > BodyMaxHp * 99) return false;
        if (_hasStatueCast && nowMs - _lastStatueCastMs < StatueIntervalMs) return false;
        if (liveStatues >= StatueLimit) return false;
        _hasStatueCast = true;
        _lastStatueCastMs = nowMs;
        return true;
    }

    // The world's per-tick statue clock: true on the tick a cast passes its gates (the
    // world plants the ten). The selection rule is OURS, not WZ (when the FSM picks
    // attack 2 is server logic WZ does not carry; T-20261220213449 owns the body's
    // attacks and must drive this same entry): stage 2's start opens the attack-2
    // clock with a first call at once, then one call every Attack2CooltimeMs; each
    // call is gated StatueCallDelayMs after it starts (callSkillWithData). The calls
    // run on in stage 3 — there is no stage gate on the skill, only the three gates
    // above (landing in stage 3 is how the statues are still there under 20%).
    public bool StatueCastDue(int liveStatues)
    {
        if (Stage < 2) return false;
        if (_nextStatueCallMs < 0) _nextStatueCallMs = NowMs;
        if (_statueCallAtMs < 0 && NowMs >= _nextStatueCallMs) _statueCallAtMs = NowMs + StatueCallDelayMs;
        if (_statueCallAtMs < 0 || NowMs < _statueCallAtMs) return false;
        _statueCallAtMs = -1;
        _nextStatueCallMs = NowMs + Attack2CooltimeMs;
        return TryCastStatues(NowMs, BodyHp, liveStatues);
    }

    // The flame and the stone wall (T-20261220213448): the live flame's uid whatever
    // its stage (8800117 first, its revive target 8800120 after), and the wall's.
    // 0 = none standing (the platforms follow the flame: shown exactly while one stands).
    public int FlameUid { get; private set; }
    public bool FlameStage2 { get; private set; } // the standing flame is the revive stage (8800120)
    public bool FlameAlive => FlameUid != 0;
    public int WallUid { get; private set; }
    public bool WallAlive => WallUid != 0;

    // The world's per-tick flame call: true when 201/162 casts now (the world plants
    // the flame). The gates are WZ's (limit one alive, 60 s since the last successful
    // cast); that the call is attempted from the fight's first tick is OURS — WZ has
    // no field for when the FSM picks 201/162 (T-20261220213449 drives this same entry).
    public bool FlameCastDue()
    {
        if (FlameAlive) return false;
        if (_hasFlameCast && NowMs - _lastFlameCastMs < FlameIntervalMs) return false;
        _hasFlameCast = true;
        _lastFlameCastMs = NowMs;
        return true;
    }

    // The world's per-tick stone-wall call (201/175): the same shape as FlameCastDue.
    public bool StoneWallCastDue()
    {
        if (WallAlive) return false;
        if (_hasStoneWallCast && NowMs - _lastStoneWallCastMs < StoneWallIntervalMs) return false;
        _hasStoneWallCast = true;
        _lastStoneWallCastMs = NowMs;
        return true;
    }

    public void FlamePlanted(int uid)
    {
        FlameUid = uid;
        FlameStage2 = false;
    }

    // The first-stage flame died and its revive target stands in its place.
    public void FlameRevived(int uid)
    {
        FlameUid = uid;
        FlameStage2 = true;
    }

    public void FlameKilled()
    {
        FlameUid = 0;
        FlameStage2 = false;
    }

    public void StoneWallPlanted(int uid) => WallUid = uid;
    public void StoneWallKilled() => WallUid = 0;

    public void AddStatue(int uid) => _statueUids.Add(uid);
    public void RemoveStatue(int uid) => _statueUids.Remove(uid);
    public bool IsStatue(int uid) => _statueUids.Contains(uid);

    // Every mob uid the fight owns besides the body (standing arms, petrified
    // regens, statues): the body's death takes them all away with it.
    public List<int> FightUids()
    {
        var uids = new List<int>();
        foreach (var s in _arms)
        {
            if (s.ArmUid != 0) uids.Add(s.ArmUid);
            if (s.PetrifiedUid != 0) uids.Add(s.PetrifiedUid);
        }
        uids.AddRange(_statueUids);
        if (FlameUid != 0) uids.Add(FlameUid);
        if (WallUid != 0) uids.Add(WallUid);
        return uids;
    }
}
