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
// the world replants it at full HP and calls ArmRegenerated. Arms come back in
// stage 1 only: the click into stage 2 cancels every pending return (wiki, Petrified
// Regeneration: "this pattern will be cancelled"), and at stage 3 the world takes
// every arm and petrified mob away (ClearArms).
//
// The ground flame (T-20261222193254): 8800117 Fury's Flame is the wiki's Arm Clap
// ground fire, so it belongs to stage 1 only. It takes turns with the arm part of
// stage 1 (the arms slam in that part, see below): the fight opens
// with ArmPhaseMs of no flame, then the flame stands for FlameMs, and so on. It
// goes by itself; leaving stage 1 takes it at once. Where it went, its WZ revive
// target 8800120 (invisible) stays until the next flame. The map's six side
// platforms stand exactly while 8800117 stands (user decision 2026-12-21; WZ has no
// visibility field for them — the official-hidden claim is unverified, the switch
// is ours). MobSkill 201/175's Stone Wall (8800118, invisible) is planted once.
// No attack can pick the flame, its remnant, the wall or a petrified mob; the last
// three (all invisible) hurt nobody on touch.
//
// The flame burns (T-20261222220528): no body touch of its own; every FlameJudgeMs
// after it appears everyone whose feet are in its WZ frame box (8800117 stand: lt(-787,-73)
// rb(774,5), the whole floor; the platforms are above it) is hurt like by a touch:
// FlameDamagePct of the max HP (wiki), past Magic Guard, the passive second blocks
// it and starts from it (user 2026-12-23).
//
// The arm clap (T-20261222220528): in the flame part of stage 1 the arms beside
// the platforms fire one row every ClapEveryMs: Arm 5 (8800107) the upper row,
// Arm 6 the middle, Arm 7 the lower. The first starts ClapFirstMs after the flame
// stands, so its laser is at 6.5 s (video: the first beam 6~7 s after the flame);
// none starts that would land after the flame's time. The row is picked at random
// among the arms that can, by the slam's rules (user 2026-12-23). ClapHitMs after
// the start everyone whose feet are in the row's box (from the arm's x and the
// row's floor) loses ClapDamagePct of the max HP, as with the slam. The box is WZ
// MobSkill 176/27 lt(-560,-60) rb(560,0) widened to 580 each way: the wiki has the
// whole side platforms hit, and the right middle one ends at 589, 19 px past the
// WZ box from the arm's x of 10.
//
// The arm slam (T-20261222220526): in the arm part of stage 1 the arms hit the
// ground in waves. A round is 2, 3, 4 and 6 arms, each size 3 times, and a part
// has 2 rounds (wiki; video 104.8-169.8 s). Waves of one size come SlamGapMs apart
// (6 arms: SlamGapSixMs), the next size SlamSizeGapMs after the last wave (video).
// The first wave comes SlamFirstMs after the fight opens (video 33.5 s) and
// SlamAfterFlameMs after the flame goes (video). The arms of a wave are picked at
// random (user 2026-12-22), never more than the arms that can (wiki); a down arm,
// a bound one or one still shaping after its regeneration (RegenPlayMs) cannot,
// and a slam or clap whose arm goes down or is bound before it lands is dropped
// (user 2026-12-23).
//
// The statues (stage 2 only: wiki, Destroyed Arm Patterns): the body's WZ MobSkill
// 201/172 lists 8800111..8800115 twice each. The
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

    // Stage 1's ground-flame cycle (user decision 2026-12-22, the videos agree): the
    // fight opens with the arm part for ArmPhaseMs, the flame then stands for FlameMs,
    // and the next arm part is counted from the moment the flame goes. FlameMs is also
    // 8800117's WZ selfDestruction removeAfter (read here as seconds).
    public const int ArmPhaseMs = 70000;
    public const int FlameMs = 50000;

    public const int SlamFirstMs = 2500;
    public const int SlamAfterFlameMs = 2000;
    public const int SlamGapMs = 2200;
    public const int SlamGapSixMs = 1700;
    public const int SlamSizeGapMs = 4500;

    // The hit: SlamHitMs after the slam starts (the arm rig: the hands reach the
    // ground at 1.63 s) everyone whose feet are in the box around the arm's ground
    // circle loses SlamDamagePct of the max HP. The box is WZ MobSkill 176/25
    // lt(-83,-180) rb(80,26), the share its fixDamR.
    public const int SlamHitMs = 1630;
    public const int SlamDamagePct = 100;

    // The ground circle's x from the arm's origin, arms 1..8 (8800103..8800110):
    // where each arm rig's slam effect draws it.
    private static readonly float[] SlamCircleXs = { -100, -224, -349, -475, 48, 191, 337, 484 };

    public static float SlamCircleX(int slot) => SlamCircleXs[slot];

    public static bool InSlamBox(float circleX, float groundY, float x, float y) =>
        x >= circleX - 83 && x <= circleX + 80 && y >= groundY - 180 && y <= groundY + 26;

    public const int ClapFirstMs = 4400;
    public const int ClapEveryMs = 4500;
    public const int ClapHitMs = 2100; // the arm rig: the laser starts
    public const int ClapDamagePct = 100;
    private const int ClapFirstSlot = 4; // Arm 5 (8800107): the upper row; the next two slots are the rows under it
    private static readonly float[] ClapRowYs = { -198, -113, -19 }; // map 280030000: the floor of each platform row (the upper row's right side is 3 px higher)

    public static float ClapRowY(int slot) => ClapRowYs[slot - ClapFirstSlot];

    public static bool InClapBox(float armX, float rowY, float x, float y) =>
        x >= armX - 580 && x <= armX + 580 && y >= rowY - 60 && y <= rowY; // 580, not WZ's 560: the whole platforms (wiki)

    public const int FlameMobId = 8800117;
    public const int FlameDamagePct = 40;
    public const int FlameJudgeMs = 100;

    public static bool InFlameBox(float flameX, float flameY, float x, float y) =>
        x >= flameX - 787 && x <= flameX + 774 && y >= flameY - 73 && y <= flameY + 5;

    // A part's waves: when (from the first wave) and how many arms.
    private static readonly (long AtMs, int Arms)[] SlamWaves = BuildSlamWaves();

    private static (long AtMs, int Arms)[] BuildSlamWaves()
    {
        var waves = new List<(long AtMs, int Arms)>();
        long at = 0;
        for (int round = 0; round < 2; round++)
            foreach (int arms in new[] { 2, 3, 4, 6 })
            {
                for (int i = 0; i < 3; i++)
                {
                    waves.Add((at, arms));
                    at += i == 2 ? SlamSizeGapMs : arms == 6 ? SlamGapSixMs : SlamGapMs;
                }
            }
        return waves.ToArray();
    }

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
    private long _flameSwitchAtMs = ArmPhaseMs; // the clock moment of the next flame change: it appears, or (while one stands) it goes
    private long _slamStartMs = SlamFirstMs; // the clock moment of this arm part's first wave
    private int _nextWave; // the next of SlamWaves
    private readonly List<(int Slot, int ArmUid, long HitAtMs)> _slams = new(); // started, not landed yet
    private long _clapAtMs; // the clock moment of the standing flame's next clap
    private readonly List<(int Slot, int ArmUid, long HitAtMs)> _claps = new(); // started, not landed yet
    private long _flameJudgeAtMs; // the clock moment the flame next burns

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

    public int ArmUidOf(int slot) => _arms[slot].ArmUid;
    public int PetrifiedUidOf(int slot) => _arms[slot].PetrifiedUid;
    public (float X, float Y) ArmPlace(int slot) => (_arms[slot].X, _arms[slot].Y);

    // The world planted slot's petrified regen mob in the dead arm's place.
    public void PetrifiedPlanted(int slot, int uid) => _arms[slot].PetrifiedUid = uid;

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

    // Slots whose regen time has come (the world replants each at full HP). Stage 1
    // only: entering stage 2 cancels the pending returns, and at stage 3 the arms are
    // gone for good.
    public List<int> DueRegens()
    {
        var due = new List<int>();
        if (Stage > 1) return due;
        for (int i = 0; i < _arms.Length; i++)
            if (_arms[i].Down && _arms[i].RegenAtMs >= 0 && _arms[i].RegenAtMs <= NowMs) due.Add(i);
        return due;
    }

    // The world replanted slot's arm at full HP: the slot stands again and its
    // petrified mob is gone with it. The first return also sets AnyRegenerated,
    // which bars the stage-2 click for the rest of the fight.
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
    // call is gated StatueCallDelayMs after it starts (callSkillWithData). Stage 2
    // only (wiki): stage 3 casts nothing, the statues already out stay.
    public bool StatueCastDue(int liveStatues)
    {
        if (Stage != 2) return false;
        if (_nextStatueCallMs < 0) _nextStatueCallMs = NowMs;
        if (_statueCallAtMs < 0 && NowMs >= _nextStatueCallMs) _statueCallAtMs = NowMs + StatueCallDelayMs;
        if (_statueCallAtMs < 0 || NowMs < _statueCallAtMs) return false;
        _statueCallAtMs = -1;
        _nextStatueCallMs = NowMs + Attack2CooltimeMs;
        return TryCastStatues(NowMs, BodyHp, liveStatues);
    }

    // The standing ground flame 8800117 (0 = none: the platforms follow it), the
    // remnant 8800120 the last one left, and the stone wall.
    public int FlameUid { get; private set; }
    public bool FlameAlive => FlameUid != 0;
    public int RevivedFlameUid { get; private set; }
    public int WallUid { get; private set; }
    public bool WallAlive => WallUid != 0;

    // The world's per-tick flame calls: plant it now / take it now.
    public bool FlameDue => Stage == 1 && !FlameAlive && NowMs >= _flameSwitchAtMs;
    public bool FlameOver => FlameAlive && (Stage != 1 || NowMs >= _flameSwitchAtMs);

    public void FlamePlanted(int uid)
    {
        FlameUid = uid;
        _flameSwitchAtMs = NowMs + FlameMs;
        _clapAtMs = NowMs + ClapFirstMs;
        _flameJudgeAtMs = NowMs + FlameJudgeMs; // not on the tick it appears: the clients must have the flame before its first burn
    }

    // True every FlameJudgeMs while the flame stands: the world burns who stands in it then.
    public bool FlameJudgeDue()
    {
        if (!FlameAlive || NowMs < _flameJudgeAtMs) return false;
        _flameJudgeAtMs = NowMs + FlameJudgeMs;
        return true;
    }

    // The flame went and its revive target stands in its place; the arm part starts.
    public void FlameEnded(int revivedUid)
    {
        FlameUid = 0;
        RevivedFlameUid = revivedUid;
        _flameSwitchAtMs = NowMs + ArmPhaseMs;
        _slamStartMs = NowMs + SlamAfterFlameMs;
        _nextWave = 0;
    }

    // The wave due now: the uids of the arms that start a slam (none when no wave is due).
    public List<int> SlamWaveDue(Func<int, bool> bound, Random rng)
    {
        var picked = new List<int>();
        if (Stage != 1 || FlameAlive || _nextWave >= SlamWaves.Length || NowMs < _slamStartMs + SlamWaves[_nextWave].AtMs) return picked;
        int want = SlamWaves[_nextWave++].Arms;
        var free = new List<int>();
        for (int i = 0; i < _arms.Length; i++)
            if (CanStart(i, bound)) free.Add(i);
        while (picked.Count < want && free.Count > 0)
        {
            int at = rng.Next(free.Count);
            int slot = free[at];
            free.RemoveAt(at);
            _slams.Add((slot, _arms[slot].ArmUid, NowMs + SlamHitMs));
            picked.Add(_arms[slot].ArmUid);
        }
        return picked;
    }

    // The clap due now: the uid of the arm that starts one (0 = none).
    public int ClapDue(Func<int, bool> bound, Random rng)
    {
        if (!FlameAlive || NowMs < _clapAtMs) return 0;
        _clapAtMs += ClapEveryMs;
        if (NowMs + ClapHitMs > _flameSwitchAtMs) return 0; // it would land after the flame's time
        var free = Enumerable.Range(ClapFirstSlot, ClapRowYs.Length).Where(i => CanStart(i, bound)).ToList();
        if (free.Count == 0) return 0;
        int slot = free[rng.Next(free.Count)];
        _claps.Add((slot, _arms[slot].ArmUid, NowMs + ClapHitMs));
        return _arms[slot].ArmUid;
    }

    // The slams that land now: the ground point of each one's circle.
    public List<(float X, float Y)> SlamHitsDue(Func<int, bool> bound) =>
        Landing(_slams, bound).Select(slot => (_arms[slot].X + SlamCircleX(slot), _arms[slot].Y)).ToList();

    // The claps that land now: each one's arm x and the floor of its row.
    public List<(float X, float Y)> ClapHitsDue(Func<int, bool> bound) =>
        Landing(_claps, bound).Select(slot => (_arms[slot].X, ClapRowY(slot))).ToList();

    private bool CanStart(int slot, Func<int, bool> bound) =>
        !_arms[slot].Down && !bound(_arms[slot].ArmUid) && RegenProgressMs(_arms[slot].ArmUid) < 0;

    // The slots of the started blows that land now, taken off the list. One whose arm went down or was bound since it started is dropped without a hit.
    private List<int> Landing(List<(int Slot, int ArmUid, long HitAtMs)> started, Func<int, bool> bound)
    {
        started.RemoveAll(s => _arms[s.Slot].Down || _arms[s.Slot].ArmUid != s.ArmUid || bound(s.ArmUid));
        var slots = started.Where(s => s.HitAtMs <= NowMs).Select(s => s.Slot).ToList();
        started.RemoveAll(s => s.HitAtMs <= NowMs);
        return slots;
    }

    public void StoneWallPlanted(int uid) => WallUid = uid;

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
        if (RevivedFlameUid != 0) uids.Add(RevivedFlameUid);
        if (WallUid != 0) uids.Add(WallUid);
        return uids;
    }
}
