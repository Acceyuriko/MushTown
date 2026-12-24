using MushTown.Shared;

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
// the world replants it at full HP and calls ArmRegenerated. That 20 s return is
// stage 1 only: the click into stage 2 cancels every pending one (wiki, Petrified
// Regeneration: "this pattern will be cancelled"), stage 2 brings arms back with its
// charges (below), and at stage 3 the world takes every arm and petrified mob away
// (ClearArms).
//
// The ground flame (T-20261222193254): 8800117 Fury's Flame is the wiki's Arm Clap
// ground fire, so it belongs to stage 1 only. It takes turns with the arm part of
// stage 1 (the arms slam in that part, see below): the fight opens
// with ArmPhaseMs of no flame, then the flame stands for FlameMs, and so on. It
// goes by itself; leaving stage 1 takes it at once. Where it went, its WZ revive
// target 8800120 (invisible) stays until the next flame. The map's six side
// platforms stand while 8800117 stands, and in stage 2's charges (user decision 2026-12-21; WZ has no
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
// The arm slam (T-20261222220526): in the arm part of stage 1, and in stage 2 with
// the arms its charges brought back, the arms hit the ground every SlamGapMs, and each time the number of arms is drawn at random from
// SlamSizes (2, 3, 4, 6: the wiki's numbers; drawing them, the same one twice in a
// row too, and the one gap are the user's choice of 2026-12-23, T-20261223194333:
// the original runs a fixed order). The first one comes SlamFirstMs after the fight
// opens (video 33.5 s) and SlamAfterFlameMs after the flame goes (video); none
// starts that would land after the arm part's time. The arms are picked at random
// (user 2026-12-22), never more than the arms that can (wiki); a down arm, a bound
// one or one still shaping after its regeneration (RegenPlayMs) cannot, and a slam
// or clap whose arm goes down or is bound before it lands is dropped (user
// 2026-12-23).
//
// The arm grab (T-20261222220539; wiki, Arm patterns: "the arms will now be able to grab and hold players if the party size is 2 or more; a player being
// held will be killed if held for too long, but damaging the arm will release the player"): stage 2, at least two living players on the map (user
// 2026-12-23), arms 103/104/105/107/108/109 (the ones with WZ MobSkill 123/75). The box at the arm's left is that skill's lt(-344,-40) rb(-134,0); the
// right arms' is its mirror [inferred]. An arm that can act and has a player in its box reaches out (attack1); GrabCatchMs in (WZ callSkillWithData
// delay) it takes one of the players in the box (MobSkill count 1), never one who is invincible, and if none is there it comes back empty (holdFail).
// Its next reach is GrabCooldownMs after this one started (WZ cooltime). At most one player is held at a time: while one is held, or an arm is
// reaching and may still catch, no other arm reaches (user 2026-12-24). The held player is let go when a teammate's swing or skill hits that arm
// (not a DoT tick, not a summon's hit, and nothing of his own: user 2026-12-24, see ArmStruck), when the arm goes, or when he dies or leaves;
// after GrabHoldMs (user 2026-12-23) he dies. A grabbing arm starts no slam, and an arm in its slam starts no grab.
//
// The statues (stage 2 only: wiki, Destroyed Arm Patterns): the body's WZ MobSkill
// 201/172 lists 8800111..8800115 twice each. They step out as each charge below starts,
// whatever the body's HP, and on no clock of their own (user 2026-12-23): WZ's own
// gates of 201/172 (the body's HP <= 99%, an 11 s interval, 5000 alive) are not used.
//
// The Area Explosion (T-20261222220536, stage 2 only; wiki, Destroyed Arm Patterns):
// the body charges and stands still; the first charge starts at the click into stage 2.
// As a charge starts, arms come back with half their HP, random ones, up to two standing
// (wiki; the user's research: they slam, never clap, and do not stack), the side
// platforms stand, and the statues step out. The platforms go ChargePlatformsMs in
// (video), the explosion comes ChargeMs in (WZ attackAfter; video) and takes
// ExplosionDamagePct of the max HP and stuns whoever is in WZ's box around the body.
// The next charge starts ChargeEveryMs after this one started. Stage 3 cuts a running
// charge off.
//
// Stage 3's body moves (T-20261222220534): the jump with the ground slam, the dive (teleport) and the falling rocks. The times in a move are those of its rig
// animation; the box the body can be hit in follows them (.dsh/research/zakum-body-hitbox-20261224.md, user 2026-12-24: the hitbox decides).
// The slam: the first SlamBodyFirstMs after stage 3 clicks, then every 7~14 s from one start to the next (ticket; drawn evenly). The body jumps, a box drops
// at one of its places, and SlamBodyHitMs later (WZ attackAfter) everyone whose feet are outside it loses the whole HP.
// The dive: every DiveEveryMs (WZ cooltime) the body burrows and comes out at the x of a random living player; for DiveForbidMs from its start (WZ
// skillForbid) no other move starts. The rocks: every RockEveryMs (WZ cooltime) RockCount of the rock places, each RockSpreadMs late at most, each judged
// RockHitMs after it appears. The places are a row of the WZ box's width, the whole row moved right of the body by the WZ rb.x of the attack's range
// (SlamAnchorX, RockAnchorX; video: .dsh/research/zakum-slam-landing-20261224.md); one past the map's view bounds is not used [inferred].
// A bind takes the slam and the rocks that are coming (WZ clearAreaWarningOnBind, user 2026-12-24): a jump that has not left the ground is given up (the
// body stands), one that has left the ground comes down without the hit, a dive that has started runs to its end (WZ: attack9 has no stopByBind), and nothing new starts
// until the bind ends.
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

    // Stage 2's Area Explosion (WZ body info/attack/3: attackAfter, cooltime, fixDamR; the platforms' time is the video's).
    public const int ChargeMs = 19980;
    public const int ChargePlatformsMs = 18000;
    public const int ChargeEveryMs = 35000; // from one charge's start to the next: the 30 s animation + WZ cooltime 5000 (user 2026-12-23)
    public const int ExplosionDamagePct = 99;
    private const int ChargeArms = 2; // the arms a charge brings the field back up to

    // Stage 1's ground-flame cycle (user decision 2026-12-22, the videos agree): the
    // fight opens with the arm part for ArmPhaseMs, the flame then stands for FlameMs,
    // and the next arm part is counted from the moment the flame goes. FlameMs is also
    // 8800117's WZ selfDestruction removeAfter (read here as seconds).
    public const int ArmPhaseMs = 70000;
    public const int FlameMs = 50000;

    public const int SlamFirstMs = 2500;
    public const int SlamAfterFlameMs = 2000;
    // From one slam's start to the next (user 2026-12-23, T-20261222220533): the next circle comes about 0.6 s after the hands are back up; they are back
    // 1.07 s after they land (measured), so 1630 + 1070 + 600.
    public const int SlamGapMs = 3300;
    private static readonly int[] SlamSizes = { 2, 3, 4, 6 };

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
        x >= armX - 600 && x <= armX + 600 && y >= rowY - 60 && y <= rowY; // 600, not WZ's 560: the whole platforms (wiki), which end at 589 with the arm at x -10

    public static bool InExplosionBox(float bodyX, float bodyY, float x, float y) =>
        x >= bodyX - 700 && x <= bodyX + 700 && y >= bodyY - 800 && y <= bodyY + 50;

    public const int GrabCatchMs = 500; // WZ attack/0 callSkillWithData delay
    public const int GrabReachMs = 1333; // the arm rig: the hold animation
    public const int GrabReturnMs = 1167; // the arm rig: hold_fail, the way back
    public const int GrabHoldMs = 20000; // user 2026-12-23
    public const int GrabCooldownMs = 20000; // WZ attack/0 cooltime
    private const int SlamEndMs = SlamHitMs + 1070; // the hands are back up (see SlamGapMs)
    private static readonly int[] GrabSlots = { 0, 1, 2, 4, 5, 6 };

    public static bool InGrabBox(int slot, float armX, float armY, float x, float y) =>
        (slot < 4 ? x >= armX - 344 && x <= armX - 134 : x >= armX + 134 && x <= armX + 344) && y >= armY - 40 && y <= armY;

    // What a grab does in a tick: the arm plays Action (null: none), Player is caught (Held) or let go; Dies: he was held too long.
    public readonly record struct GrabStep(int ArmUid, string? Action, int Player = 0, bool Held = false, bool Dies = false);

    public const int FlameMobId = 8800117;
    public const int FlameDamagePct = 40;
    public const int FlameJudgeMs = 100;

    public static bool InFlameBox(float flameX, float flameY, float x, float y) =>
        x >= flameX - 787 && x <= flameX + 774 && y >= flameY - 73 && y <= flameY + 5;

    public const int SlamBodyFirstMs = 4000; // ticket (videos V2, V3)
    public const int SlamBodyGapMinMs = 7000; // WZ attack7 cooltime
    public const int SlamBodyGapMaxMs = 14000;
    public const int SlamBodyHitMs = 2220; // WZ attack7 attackAfter: the body is on the ground again
    public const int SlamBodyDamagePct = 100; // WZ fixDamR
    private const int JumpGoneMs = 1233; // the jump rig: the body leaves the ground
    private const int LandMs = SlamBodyHitMs - 167; // the landing animation starts: its feet touch 167 ms in (its "hit" event)
    private const int JumpEndMs = LandMs + 1333; // the landing animation is over
    public const int DiveEveryMs = 10000; // WZ attack9 cooltime; the first one this long after stage 3 clicks (unverified)
    public const int DiveForbidMs = 3000; // WZ skillForbid
    public const int EmergeMs = 1700; // the dive animation (1.37 s) and the video's short wait (about 0.3 s; no WZ field)
    private const int DiveLowMs = 667, DiveGoneMs = 1367, EmergeLowMs = EmergeMs + 167, DiveEndMs = EmergeMs + 1500;
    public const int RockEveryMs = 3000; // WZ attack8 cooltime; the first round this long after stage 3 clicks (unverified)
    public const int RockSpreadMs = 4800; // WZ randDelayAttack
    public const int RockHitMs = 1530; // WZ attackAfter
    public const int RockCount = 10; // WZ attackCount
    public const int RockDamagePct = 30; // WZ fixDamR
    // The body's hit box: the rig's box_body while it stands, px from the body's feet (the rig is noFlip). What moves in it is only the top.
    public const int BodyBoxLeft = -149, BodyBoxRight = 128, BodyBoxBottom = -8;
    public const int BodyBoxHeight = 372; // its top over the feet
    public const int BodyLowHeight = 39; // what is left of it above the ground as the body sinks or comes out

    public static bool InBodySlamBox(float boxX, float groundY, float x, float y) => // WZ attack7 range
        x >= boxX - 170 && x <= boxX + 154 && y >= groundY - 218 && y <= groundY;

    public static bool InRockBox(float rockX, float groundY, float x, float y) => // WZ attack8 range
        x >= rockX - 67 && x <= rockX + 59 && y >= groundY - 85 && y <= groundY + 4;

    // The places of a slam box (WZ start -2, areaCount 5, 324 wide) and of the rocks (start -5, areaCount 11, 126 wide) round a body at bodyX. A place is where
    // the picture is put and what the WZ box is read from: the body + WZ rb.x + i * width. The video shows a slam cube 144.5 px and a rock's ring 58 px right of
    // the body (and i * width); the formula with rb.x is inferred from that.
    private const int SlamAnchorX = 154, RockAnchorX = 59;
    public static List<float> BodySlamPlaces(float bodyX, int left, int right) => Places(bodyX + SlamAnchorX, -2, 5, 324, left, right);
    public static List<float> RockPlaces(float bodyX, int left, int right) => Places(bodyX + RockAnchorX, -5, 11, 126, left, right);

    private static List<float> Places(float bodyX, int start, int count, int width, int left, int right) =>
        Enumerable.Range(start, count).Select(i => bodyX + i * width).Where(x => x >= left && x <= right).ToList();

    public enum BodyMoveKind { Jump, Land, SlamHit, JumpGivenUp, Dive, Emerge, RockStart, RockHit }

    // What the body's moves do in a tick. X: the place of the slam box (Jump, SlamHit) or of the rock, the body's new x (Emerge).
    public readonly record struct BodyStep(BodyMoveKind Kind, float X = 0);

    private enum BodyMove { None, Jump, Dive }

    private BodyMove _bodyMove;
    private int _bodyMoveMs; // how far the running move's animation is
    private float _bodySlamX;
    private long _bodySlamAtMs, _diveAtMs, _rockAtMs, _forbidUntilMs;
    private readonly List<(float X, long AtMs, bool Shown)> _rocks = new(); // AtMs: when it appears; Shown: it did

    // The body is off the ground or under it: nothing hits it.
    public bool BodyGone => _bodyMove == BodyMove.Jump && _bodyMoveMs >= JumpGoneMs && _bodyMoveMs < SlamBodyHitMs
        || _bodyMove == BodyMove.Dive && _bodyMoveMs >= DiveGoneMs && _bodyMoveMs < EmergeMs;

    // How high over its feet the body can be hit now.
    public int BodyHeight => _bodyMove == BodyMove.Dive && (_bodyMoveMs >= DiveLowMs && _bodyMoveMs < DiveGoneMs || _bodyMoveMs >= EmergeMs && _bodyMoveMs < EmergeLowMs)
        ? BodyLowHeight : BodyBoxHeight;

    public MobHitBox BodyHitBox => new(BodyBoxLeft, -BodyHeight, BodyBoxRight, BodyBoxBottom);

    // Stage 3's turn of the body, once a tick. living: the x of the players who can be dived at; left, right: the map's view bounds.
    public List<BodyStep> TickBody(int ms, bool bound, float bodyX, IReadOnlyList<float> living, int left, int right, Random rng)
    {
        var steps = new List<BodyStep>();
        if (Stage != 3) return steps;
        if (bound) _rocks.Clear();
        if (_bodyMove == BodyMove.Jump)
        {
            int was = _bodyMoveMs;
            _bodyMoveMs += ms;
            if (bound && was < JumpGoneMs)
            {
                _bodyMove = BodyMove.None;
                steps.Add(new BodyStep(BodyMoveKind.JumpGivenUp));
            }
            else
            {
                if (was < LandMs && _bodyMoveMs >= LandMs) steps.Add(new BodyStep(BodyMoveKind.Land));
                if (was < SlamBodyHitMs && _bodyMoveMs >= SlamBodyHitMs && !bound) steps.Add(new BodyStep(BodyMoveKind.SlamHit, _bodySlamX));
                if (_bodyMoveMs >= JumpEndMs) _bodyMove = BodyMove.None;
            }
        }
        else if (_bodyMove == BodyMove.Dive) // a bind does not stop a dive that has started (WZ: attack9 has no stopByBind)
        {
            int was = _bodyMoveMs;
            _bodyMoveMs += ms;
            if (was < EmergeMs && _bodyMoveMs >= EmergeMs)
                steps.Add(new BodyStep(BodyMoveKind.Emerge, living.Count > 0 ? living[rng.Next(living.Count)] : bodyX));
            if (_bodyMoveMs >= DiveEndMs) _bodyMove = BodyMove.None;
        }

        for (int i = _rocks.Count - 1; i >= 0; i--)
        {
            var (x, at, shown) = _rocks[i];
            if (!shown && NowMs >= at)
            {
                _rocks[i] = (x, at, true);
                steps.Add(new BodyStep(BodyMoveKind.RockStart, x));
            }
            if (NowMs >= at + RockHitMs)
            {
                _rocks.RemoveAt(i);
                steps.Add(new BodyStep(BodyMoveKind.RockHit, x));
            }
        }

        if (bound || NowMs < _forbidUntilMs) return steps; // a move that is due waits
        if (_bodyMove == BodyMove.None && NowMs >= _diveAtMs)
        {
            (_bodyMove, _bodyMoveMs) = (BodyMove.Dive, 0);
            _diveAtMs = NowMs + DiveEveryMs;
            _forbidUntilMs = NowMs + DiveForbidMs;
            steps.Add(new BodyStep(BodyMoveKind.Dive));
            return steps;
        }
        if (_bodyMove == BodyMove.None && NowMs >= _bodySlamAtMs)
        {
            var places = BodySlamPlaces(bodyX, left, right);
            _bodySlamX = places[rng.Next(places.Count)];
            (_bodyMove, _bodyMoveMs) = (BodyMove.Jump, 0);
            _bodySlamAtMs = NowMs + rng.Next(SlamBodyGapMinMs, SlamBodyGapMaxMs + 1);
            steps.Add(new BodyStep(BodyMoveKind.Jump, _bodySlamX));
        }
        if (NowMs >= _rockAtMs)
        {
            _rockAtMs = NowMs + RockEveryMs;
            var places = RockPlaces(bodyX, left, right);
            for (int n = 0; n < RockCount && places.Count > 0; n++)
            {
                int i = rng.Next(places.Count);
                _rocks.Add((places[i], NowMs + rng.Next(RockSpreadMs + 1), false));
                places.RemoveAt(i);
            }
        }
        return steps;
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
        public long BusyUntilMs; // in a slam, or on the way back from a grab
        public long NextGrabMs; // its grab's cooldown
        public int GrabUid; // the arm mob whose grab is running (0 = none)
        public long GrabStartMs;
        public bool GrabTried; // the catch moment has passed
        public int Held; // the player in its hand (0 = none)
        public long HeldAtMs;
        public bool Freed; // a teammate hit the arm that holds him (ArmStruck)
        public bool HoldShown; // holdStand has been played
    }

    private readonly ArmSlot[] _arms;
    private readonly List<int> _pendingDowns = new(); // arm deaths not yet settled (this tick's)
    private readonly List<int> _statueUids = new();
    private long _chargeStartMs = -1; // the clock moment the running charge started (-1 = none)
    private long _nextChargeMs; // the clock moment of stage 2's next charge (0 = the first is due at once)
    private bool _chargePlatforms; // the running charge's side platforms stand
    private long _flameSwitchAtMs = ArmPhaseMs; // the clock moment of the next flame change: it appears, or (while one stands) it goes
    private long _slamAtMs = SlamFirstMs; // the clock moment of this arm part's next slam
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
            (_bodySlamAtMs, _diveAtMs, _rockAtMs) = (NowMs + SlamBodyFirstMs, NowMs + DiveEveryMs, NowMs + RockEveryMs);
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
            _slamAtMs = NowMs; // stage 2's slam clock starts here (the arm part's one stood still or ran under the flame)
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

    // The world replanted slot's arm (full HP after its 20 s return, half HP when a
    // charge brings it back): the slot stands again and its petrified mob is gone with
    // it. The first return also sets AnyRegenerated, which bars the stage-2 click for
    // the rest of the fight.
    public void ArmRegenerated(int slot, int armUid)
    {
        AnyRegenerated = true;
        var s = _arms[slot];
        s.Down = false;
        s.RegenAtMs = -1;
        s.RegenStartedMs = NowMs; // the shaping starts now, on this clock: snapshots inside the window carry it
        s.BusyUntilMs = 0;
        s.NextGrabMs = 0;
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

    // True from a charge's start to its explosion.
    public bool Charging => _chargeStartMs >= 0;

    // The side platforms stand: with the flame, or in a charge.
    public bool PlatformsUp => FlameAlive || _chargePlatforms;

    // The world's per-tick charge calls, each true once: a charge starts now.
    public bool ChargeDue()
    {
        if (Stage != 2 || Charging || NowMs < _nextChargeMs) return false;
        _chargeStartMs = NowMs;
        _nextChargeMs = NowMs + ChargeEveryMs;
        _chargePlatforms = true;
        return true;
    }

    // The running charge's platforms go now.
    public bool ChargePlatformsOver()
    {
        if (!_chargePlatforms || NowMs - _chargeStartMs < ChargePlatformsMs) return false;
        _chargePlatforms = false;
        return true;
    }

    // It explodes now.
    public bool ExplosionDue()
    {
        if (!Charging || NowMs - _chargeStartMs < ChargeMs) return false;
        _chargeStartMs = -1;
        return true;
    }

    // Stage 3 cuts the running charge off: no explosion, no platforms.
    public void CancelCharge()
    {
        _chargeStartMs = -1;
        _chargePlatforms = false;
    }

    // The down arms a starting charge brings back: random ones, until ChargeArms stand.
    public List<int> ChargeArmSlots(Random rng)
    {
        var down = Enumerable.Range(0, _arms.Length).Where(i => _arms[i].Down).ToList();
        var picked = new List<int>();
        for (int want = ChargeArms - ArmsAlive; picked.Count < want && down.Count > 0;)
        {
            int at = rng.Next(down.Count);
            picked.Add(down[at]);
            down.RemoveAt(at);
        }
        return picked;
    }

    // The standing ground flame 8800117 (0 = none: the platforms stand with it), the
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
        _slamAtMs = NowMs + SlamAfterFlameMs;
    }

    // The slam due now: the uids of the arms that start it (none when no slam is due).
    public List<int> SlamWaveDue(Func<int, bool> bound, Random rng)
    {
        var picked = new List<int>();
        if (Stage == 3 || FlameAlive || NowMs < _slamAtMs) return picked;
        _slamAtMs += SlamGapMs;
        if (Stage == 1 && NowMs + SlamHitMs > _flameSwitchAtMs) return picked; // it would land after the arm part's time
        int want = SlamSizes[rng.Next(SlamSizes.Length)];
        var free = new List<int>();
        for (int i = 0; i < _arms.Length; i++)
            if (CanStart(i, bound)) free.Add(i);
        while (picked.Count < want && free.Count > 0)
        {
            int at = rng.Next(free.Count);
            int slot = free[at];
            free.RemoveAt(at);
            _arms[slot].BusyUntilMs = NowMs + SlamEndMs;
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

    public bool Holds(int player) => player != 0 && _arms.Any(a => a.Held == player); // 0: no one in the hand, and also the id of the local world's player

    // A swing or a skill of a player hit an arm (not a DoT tick, not a summon's hit): it lets go of the one it holds, unless he is the attacker.
    public void ArmStruck(int armUid, int attacker)
    {
        foreach (var s in _arms)
            if (s.ArmUid == armUid && s.Held != 0 && s.Held != attacker) s.Freed = true;
    }

    // The grabs' turn: the running ones go on, then the free arms with a player in their box reach out. living: the players of the map who are not dead.
    public List<GrabStep> TickGrabs(IReadOnlyList<(int Id, float X, float Y)> living, Func<int, bool> invincible, Func<int, bool> bound, Random rng)
    {
        var steps = new List<GrabStep>();
        List<int> Targets(int slot) => living
            .Where(p => !invincible(p.Id) && InGrabBox(slot, _arms[slot].X, _arms[slot].Y, p.X, p.Y))
            .Select(p => p.Id).ToList();
        foreach (int slot in GrabSlots)
        {
            var s = _arms[slot];
            int uid = s.GrabUid;
            if (uid == 0)
            {
                if (Stage != 2 || NowMs < s.NextGrabMs || living.Count < 2 || !CanStart(slot, bound) || Targets(slot).Count == 0) continue;
                if (_arms.Any(a => a.GrabUid != 0 && (a.Held != 0 || !a.GrabTried))) continue; // one held at a time
                s.GrabUid = s.ArmUid;
                s.GrabStartMs = NowMs;
                s.NextGrabMs = NowMs + GrabCooldownMs;
                s.GrabTried = false;
                s.HoldShown = false;
                steps.Add(new GrabStep(s.ArmUid, "attack1"));
                continue;
            }
            bool gone = s.Down || s.ArmUid != uid;
            if (s.Held != 0)
            {
                bool freed = gone || s.Freed || living.All(p => p.Id != s.Held);
                bool dies = !freed && NowMs - s.HeldAtMs >= GrabHoldMs;
                if (freed || dies)
                {
                    steps.Add(new GrabStep(uid, gone ? null : "holdFail", s.Held, Dies: dies));
                    EndGrab(s);
                }
                else if (!s.HoldShown && NowMs - s.GrabStartMs >= GrabReachMs)
                {
                    s.HoldShown = true;
                    steps.Add(new GrabStep(uid, "holdStand"));
                }
            }
            else if (gone) EndGrab(s);
            else if (!s.GrabTried && NowMs - s.GrabStartMs >= GrabCatchMs)
            {
                s.GrabTried = true;
                if (living.Count < 2 || bound(uid) || Targets(slot) is not { Count: > 0 } targets) continue;
                s.Held = targets[rng.Next(targets.Count)];
                s.HeldAtMs = NowMs;
                s.Freed = false;
                steps.Add(new GrabStep(uid, null, s.Held, Held: true));
            }
            else if (NowMs - s.GrabStartMs >= GrabReachMs)
            {
                steps.Add(new GrabStep(uid, "holdFail"));
                EndGrab(s);
            }
        }
        return steps;
    }

    private void EndGrab(ArmSlot s)
    {
        s.GrabUid = 0;
        s.Held = 0;
        s.BusyUntilMs = NowMs + GrabReturnMs;
    }

    private bool CanStart(int slot, Func<int, bool> bound) =>
        !_arms[slot].Down && _arms[slot].GrabUid == 0 && NowMs >= _arms[slot].BusyUntilMs && !bound(_arms[slot].ArmUid) && RegenProgressMs(_arms[slot].ArmUid) < 0;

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
