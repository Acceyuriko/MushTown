namespace MushTown.Shared;

// One live mob: body state plus the movement AI (chase/wander, edges,
// falls, flight, touch). Moved from the Server in S5, behavior kept. The server's
// Mobs container holds it on an object beside LiveMob: Step takes the map
// and the players, which the Update pass cannot pass, so LiveMob makes the call.
public sealed class Mob : Component
{
    private const int TouchX = 35; // a mob without a WZ box (TouchBox): half-size of the box around its feet the player's feet must be in
    private const int TouchY = 45;
    private const int BossTouchX = 60; // a boss is ~120px wide: the small box would miss edge touches
    private const int BossTouchY = 60;
    private const int ChaseDy = 150; // chase only reaches nearby platforms
    private const int TouchCdMs = 1000; // one touch per mob per second max
    private const float FallV = 700f; // airborne mobs fall at the client MaxFall
    private const int PauseChancePct = 35; // a wander decision pauses instead of turning
    private const int PauseMinMs = 500; // a pause must outlast two client ticks to show idle
    private const int PauseMaxMs = 2500;
    private const int TurnMinMs = 1500; // wander decision spacing
    private const int TurnMaxMs = 4000;
    // A chasing mob goes past the player it hunts until its touch box is just clear of him on the other side, then comes back, with no stop between.
    private const int PassMax = 40; // and up to this much further, its own draw each time, so mobs that set out together do not run as one
    private const int DriftUp = 40; // a flyer passes from his feet up to this far above them, as far as its box still reaches him

    private int _dir; // the way it is passing him: 1 right, -1 left, 0 not chasing
    private int _pass; // how far past its box's end this pass goes
    private int _up; // a flyer: the height over his feet this pass wants (negative: above)
    private float? _wallX; // where the ground or the map ended: with him beyond it, the way back is measured from here
    public int Uid;
    public int MobId;
    public int Map;
    public float X;
    public float Y;
    public float HomeX; // spawn feet: graves re-plant here, void falls land here
    public float HomeY;
    public int BodyH; // standing frame height (drop source is the body centre)
    public bool FacingRight;
    public MobTouchBox? TouchBox; // the WZ body box, px from the feet, facing left (null: none, see TouchX)
    public MobPose? Pose; // the action its art is in: the box of that moment is what attacks and touches meet. null: no box in its data (MobBox.HasBoxes), a line at X from Y - BodyH up to Y
    public bool Untouchable; // no attack can pick it (the Zakum ground flame, its remnant, the stone wall, the petrified arm placeholders)
    public bool Harmless; // its body hurts nobody (no WZ info/bodyAttack; the flame, the stone wall and the petrified arm placeholders)
    public long FixedDamage; // WZ info/fixedDamage: each direct hit deals exactly this damage (Gollux reward heart 9601461)
    public bool Invincible; // WZ info/invincible: immune to all damage and statuses (purified reward heart 9601463)
    public bool Rooted; // planted in place, never walks off it (the Zakum arms and their petrified regens, at the shared body origin since T-20261222174839): statuses still tick. Kept even though the place is grounded now: without it Move's wander flips FacingRight on its turn clock even at Speed 0, and the arms' snapshot/move facing must stay the spawn facing.
    public Random Rng = new(0); // this mob's own random source: Plant seeds it with Uid
    public int StartWaitMs; // spawn delay before it walks (wander only)
    public int PauseMs; // remaining idle pause (wander only)
    public int TurnMs = int.MaxValue; // ms until the next wander decision
    public float SpeedPct = 1f; // this mob's walk speed scale (fixed at spawn)
    public float TouchMs; // ms until this mob may touch again
    public bool Acting; // it plays an attack of its own (the server's MinionBrain): it stands where it is
    public bool NoGrave; // a death child (WZ info/revive): its death leaves no grave, so it never respawns
    public long SelfDestructHp; // WZ selfDestruction.hp: at this HP or less it dies (0: none)
    public int PowerPct; // MobSkill 110: its body damage, in percent, while PowerMs runs
    public int PowerMs;
    public long BodyDamage => PowerMs > 0 ? Touch * PowerPct / 100 : Touch; // what a touch of it does now
    public int Level;
    public string ElemAttr = "";
    public long Hp;
    public bool SilentDeath; // A replaced boss bar leaves via MobTake without playing a death animation.
    public long MaxHp;
    public long Mp; // current MP: MP Eater absorbs from it (plants full, never regenerates in v1)
    public long MaxMp; // WZ maxMP (0 = the mob has no MP to absorb)
    public double Def;
    public long Exp;
    public long Touch;
    public int Speed;
    public int Aggro;
    public bool Boss;
    public bool Flies; // heads straight for a player, off the footholds (the Zakum summons with a fly action)
    public readonly MobStatuses Statuses = new(); // marks and DoTs from skills: they run out on the AI steps

    // Whether an attack's rectangle meets this mob (MobBox.Meets). Every hit is judged with this.
    public bool Overlaps(float left, float top, float right, float bottom) =>
        MobBox.Meets(Pose != null, Pose?.Box, X, Y, BodyH, Pose?.Mirrored(FacingRight) == true, left, top, right, bottom);

    // For the attacks that look only at the feet height of a mob without a box (the swing, a single-target skill).
    public bool OverlapsFeet(float left, float top, float right, float bottom) =>
        Pose == null ? X >= left && X <= right && Y >= top && Y <= bottom : Overlaps(left, top, right, bottom);

    // Its data has boxes and this moment has none: no attack can pick it, and it touches nobody. A DoT already on it goes on.
    public bool Boxless => Pose != null && Pose.Box == null;

    // The frame around its box of this moment, in map px (null: no box).
    public (float Left, float Top, float Right, float Bottom)? Bounds =>
        Pose?.Box is { } box ? MobBox.Bounds(box, X, Y, Pose.Mirrored(FacingRight)) : null;

    // That frame for aim points and places: not under the feet (MobBox.AboveFeet).
    public (float Left, float Top, float Right, float Bottom)? AimBounds => Bounds is { } b ? MobBox.AboveFeet(b, Y) : null;

    // Where things aim at it: the middle of that box, without one the middle of its body.
    public (float X, float Y) Aim => AimBounds is { } b ? ((b.Left + b.Right) / 2, (b.Top + b.Bottom) / 2) : (X, Y - BodyH / 2f);

    // How far a point is from the mob: from the frame of its box (0 inside it), without one from the middle of its body.
    public float DistanceTo(float x, float y)
    {
        float dx, dy;
        if (Bounds is { } b)
        {
            dx = Math.Max(0, Math.Max(b.Left - x, x - b.Right));
            dy = Math.Max(0, Math.Max(b.Top - y, y - b.Bottom));
        }
        else
        {
            dx = X - x;
            dy = Y - BodyH / 2f - y;
        }
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    // Seed this mob's wander state from its Uid: the same body always gets the
    // same delay, speed scale, first turn time and facing, so two worlds match.
    public void SeedWander(int uid)
    {
        Rng = new Random(uid);
        StartWaitMs = Rng.Next(0, 1501);
        SpeedPct = 0.85f + (float)Rng.NextDouble() * 0.3f;
        TurnMs = Rng.Next(TurnMinMs, TurnMaxMs);
        FacingRight = Rng.Next(2) == 0;
    }

    // One AI step: run the statuses down, cool the touch down, then move or fall off the line. A stunned or bound mob neither walks nor flies (a walker still falls off the line).
    // isProne: who of the players lies down (null: none), for the hit box the chase aims to meet.
    public void Step(int ms, MapData map, List<(int id, int map, float x, float y)> players, Func<int, bool>? isProne = null)
    {
        Statuses.Step(ms);
        if (TouchMs > 0) TouchMs = Math.Max(0, TouchMs - ms);
        if (PowerMs > 0) PowerMs = Math.Max(0, PowerMs - ms);
        if (Rooted) return; // rooted in the air: no walk, no fall — the place is the spawn, permanently
        float dt = ms / 1000f;
        if (!Flies && SceneMath.StepTo(map.Footholds, (int)Math.Floor(X), (int)Math.Floor(Y)) == null)
            Fall(map, dt); // off the line (pushed off, spawn offset): fall
        else if (!Statuses.Immobilized && !Acting)
            Move(map, players, isProne, dt, ms);
    }

    // Its body box, px from the feet, ahead of it and behind it (it faces the way it goes), above and below them.
    private (int Ahead, int Behind, int Top, int Bottom) Reach =>
        TouchBox is { } box ? (-box.Left, box.Right, box.Top, box.Bottom)
        : Boss ? (BossTouchX, BossTouchX, -BossTouchY, BossTouchY)
        : (TouchX, TouchX, -TouchY, TouchY);

    // Touch test for one player: his hit box (CharaBox) meets its body box (of this moment, when the mob's data has boxes) and it is cooled down. Sets the
    // cooldown on a hit; the caller builds the Hurt event. A stunned or bound mob does not attack.
    public bool TryTouch(float px, float py, bool prone = false)
    {
        if (Harmless || TouchMs > 0 || Statuses.Immobilized) return false;
        var you = CharaBox.At(px, py, prone);
        var r = Reach;
        float left = X - (FacingRight ? r.Behind : r.Ahead), right = X + (FacingRight ? r.Ahead : r.Behind);
        if (Pose != null ? !Overlaps(you.Left, you.Top, you.Right, you.Bottom) : !you.Meets(left, Y + r.Top, right, Y + r.Bottom)) return false;
        TouchMs = TouchCdMs;
        return true;
    }

    // The move-speed scale of a slowed mob: the Slow status holds the percent the cast took (WZ x), so the mob walks at (100 - it)%. No Slow: 1.
    private float SlowFactor()
    {
        return 1f - (float)Statuses.Value(MobStatusKind.Slow) / 100f;
    }

    // The way every mob moves. With a player to hunt it goes past him and back, over and over: a walker along the footholds, turning where they or the map end,
    // a flyer straight through the air. With nobody to hunt a walker keeps its wander line and a flyer hangs where it is.
    private void Move(MapData map, List<(int id, int map, float x, float y)> players, Func<int, bool>? isProne, float dt, int ms)
    {
        float step = Speed * SpeedPct * SlowFactor() * dt;
        if (!Hunt(players, out int him, out float tx, out float ty))
        {
            _dir = 0;
            if (!Flies && Wander(ms) && !Walk(map, FacingRight ? step : -step))
                FacingRight = !FacingRight; // VR wall or a lost edge: turn around
            return;
        }
        StartWaitMs = 0; // a chasing mob never waits, idles or turns on its own
        if (PauseMs > 0) { PauseMs = 0; TurnMs = Rng.Next(TurnMinMs, TurnMaxMs); }
        if (step <= 0) { FacingRight = tx > X; return; } // one that cannot move only turns to face him
        if (_dir == 0) NewPass(X < tx ? 1 : X > tx ? -1 : Rng.Next(2) * 2 - 1); // the first chase: over to his other side

        var r = Reach;
        var you = CharaBox.At(0, 0, isProne?.Invoke(him) == true); // his box as he is now, from his feet
        float from = _wallX is { } wall ? (_dir < 0 ? Math.Min(tx, wall) : Math.Max(tx, wall)) : tx;
        float dx = from + _dir * (r.Behind + you.Right + _pass) - X; // past him until the two boxes are apart
        float dy = Flies ? ty + Math.Clamp(_up, -r.Bottom + you.Top, -r.Top) - Y : 0; // and no higher or lower than the boxes meet
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        bool there = dist <= step;
        if (dx != 0) FacingRight = dx > 0;
        if (Flies)
        {
            X += there ? dx : dx / dist * step;
            Y += there ? dy : dy / dist * step;
        }
        else if (!Walk(map, there ? dx : Math.Sign(dx) * step))
        {
            float end = X;
            NewPass(-Math.Sign(dx));
            _wallX = end;
            return;
        }
        if (there) NewPass(-_dir);
    }

    private void NewPass(int dir)
    {
        _dir = dir;
        _pass = Rng.Next(1, PassMax + 1);
        _up = -Rng.Next(0, DriftUp + 1);
        _wallX = null;
    }

    // The nearest player in chase range on this map. A walker only hunts one it can nearly walk to: in height within ChaseDy, nearest by x.
    private bool Hunt(List<(int id, int map, float x, float y)> players, out int id, out float px, out float py)
    {
        float best = float.MaxValue;
        id = 0;
        px = py = 0;
        foreach (var p in players)
        {
            if (p.map != Map) continue;
            float dx = Math.Abs(p.x - X), dy = Math.Abs(p.y - Y);
            if (dx > Aggro || !Flies && dy > ChaseDy) continue;
            float d = Flies ? dx * dx + dy * dy : dx;
            if (d >= best) continue;
            best = d;
            id = p.id;
            px = p.x;
            py = p.y;
        }
        return best < float.MaxValue;
    }

    // One grounded step of moveX px. Pixel-by-pixel like the client (one stride would skip
    // slope joints). A clean walk keeps the float stride (16ms local ticks move 0.64px:
    // truncating to ints would freeze them); only an edge stop plants int feet.
    // False: a VR wall or a lost edge stopped it.
    private bool Walk(MapData map, float moveX)
    {
        float rawX = X + moveX;
        float nx = Math.Clamp(rawX, map.Info.VrLeft, map.Info.VrRight);
        if (nx != rawX) return false;
        int gx = moveX > 0 ? (int)Math.Ceiling(X) : (int)Math.Floor(X);
        int x1 = moveX > 0 ? (int)Math.Ceiling(nx) : (int)Math.Floor(nx);
        int stepX = Math.Sign(x1 - gx);
        while (true)
        {
            var step = SceneMath.StepTo(map.Footholds, gx, (int)Math.Floor(Y));
            if (step == null) return false;
            Y = SceneMath.FootholdY(step, gx);
            X = gx;
            if (gx == x1) break;
            gx += stepX;
        }
        X = nx;
        return true;
    }

    // The wander clock for a mob with no player in range: wait out the spawn
    // delay, idle out a pause, then either start one or turn. Returns false when
    // this tick must not move.
    private bool Wander(int ms)
    {
        if (StartWaitMs > 0)
        {
            StartWaitMs = Math.Max(0, StartWaitMs - ms);
            return false;
        }
        if (PauseMs > 0)
        {
            PauseMs = Math.Max(0, PauseMs - ms);
            if (PauseMs == 0) Turn();
            return false;
        }
        TurnMs -= ms;
        if (TurnMs > 0) return true;
        if (Rng.Next(100) < PauseChancePct)
        {
            PauseMs = Rng.Next(PauseMinMs, PauseMaxMs + 1);
            return false;
        }
        Turn();
        return false;
    }

    // A wander turn: flip around and space out the next decision.
    private void Turn()
    {
        FacingRight = !FacingRight;
        TurnMs = Rng.Next(TurnMinMs, TurnMaxMs);
    }

    // One airborne step: pushed-off mobs fall straight down, land on the
    // first ground below, or pop home when the void eats them.
    private void Fall(MapData map, float dt)
    {
        float ny = Y + FallV * dt;
        int ix = (int)Math.Floor(X);
        var g = SceneMath.GroundBelow(map.Footholds, ix, (int)Math.Ceiling(Y));
        if (g != null && ny >= SceneMath.FootholdY(g, ix))
        {
            Y = SceneMath.FootholdY(g, ix);
            return;
        }
        Y = ny;
        if (Y >= map.Info.VrBottom)
        {
            X = HomeX; // fell out of the world: pop home
            Y = HomeY;
        }
    }
}
