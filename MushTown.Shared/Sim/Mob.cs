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
    private const int PlayerHeight = 64; // against a WZ box the player is a line from his feet this far up
    private const int ChaseDy = 150; // chase only reaches nearby platforms
    private const int TouchCdMs = 1000; // one touch per mob per second max
    private const float FallV = 700f; // airborne mobs fall at the client MaxFall
    private const int PauseChancePct = 35; // a wander decision pauses instead of turning
    private const int PauseMinMs = 500; // a pause must outlast two client ticks to show idle
    private const int PauseMaxMs = 2500;
    private const int TurnMinMs = 1500; // wander decision spacing
    private const int TurnMaxMs = 4000;
    // A chasing mob roams about the player it hunts: a point beside him, a hang there, the next one on his other side. All inferred from the video
    // (roughly measured: the mobs sit 50~100 px off him, not on him); WZ has no field for it.
    private const int BossDriftNear = 50; // a boss's points lie this far left or right of him, at least
    private const int BossDriftX = 100; // and at most
    private const int DriftNear = 40; // a small mob's (its picture is narrower)
    private const int DriftX = 80;
    private const int DriftUp = 40; // a flyer's also lie from his feet up to this far above them
    private const int HangMinMs = 500; // it hangs at a reached point this long before it takes the next one
    private const int HangMaxMs = 1200;

    private float _driftX; // the point a chasing mob heads for, from the hunted player's feet
    private float _driftY;
    private int _hangMs; // ms it still hangs where it is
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
    public bool Untouchable; // no attack can pick it (the Zakum ground flame, its remnant, the stone wall, the petrified arm placeholders)
    public bool Harmless; // its body hurts nobody (the stone wall, the flame's remnant, the petrified arm placeholders)
    public bool Rooted; // planted in place, never walks off it (the Zakum arms and their petrified regens, at the shared body origin since T-20261222174839): statuses still tick. Kept even though the place is grounded now: without it Move's wander flips FacingRight on its turn clock even at Speed 0, and the arms' snapshot/move facing must stay the spawn facing.
    public Random Rng = new(0); // this mob's own random source: Plant seeds it with Uid
    public int StartWaitMs; // spawn delay before it walks (wander only)
    public int PauseMs; // remaining idle pause (wander only)
    public int TurnMs = int.MaxValue; // ms until the next wander decision
    public float SpeedPct = 1f; // this mob's walk speed scale (fixed at spawn)
    public float TouchMs; // ms until this mob may touch again
    public int Level;
    public string ElemAttr = "";
    public long Hp;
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
    public void Step(int ms, MapData map, List<(int id, int map, float x, float y)> players)
    {
        Statuses.Step(ms);
        if (TouchMs > 0) TouchMs = Math.Max(0, TouchMs - ms);
        if (Rooted) return; // rooted in the air: no walk, no fall — the place is the spawn, permanently
        float dt = ms / 1000f;
        if (!Flies && SceneMath.StepTo(map.Footholds, (int)Math.Floor(X), (int)Math.Floor(Y)) == null)
            Fall(map, dt); // off the line (pushed off, spawn offset): fall
        else if (!Statuses.Immobilized)
            Move(map, players, dt, ms);
    }

    // Touch test for one player: inside the box and cooled down. Sets the
    // cooldown on a hit; the caller builds the Hurt event. A stunned or bound mob does not attack.
    public bool TryTouch(float px, float py)
    {
        if (Harmless || TouchMs > 0 || Statuses.Immobilized) return false;
        if (TouchBox is { } box)
        {
            // The box is mirrored on a mob that faces right. The player's line, feet to PlayerHeight above, must reach into it.
            var (left, right) = FacingRight ? (-box.Right, -box.Left) : (box.Left, box.Right);
            if (px - X < left || px - X > right || py - Y < box.Top || py - Y > box.Bottom + PlayerHeight) return false;
        }
        else
        {
            int tx = Boss ? BossTouchX : TouchX, ty = Boss ? BossTouchY : TouchY;
            if (Math.Abs(px - X) > tx || Math.Abs(py - Y) > ty) return false;
        }
        TouchMs = TouchCdMs;
        return true;
    }

    // The move-speed scale of a slowed mob: the Slow status holds the percent the cast took (WZ x), so the mob walks at (100 - it)%. No Slow: 1.
    private float SlowFactor()
    {
        return 1f - (float)Statuses.Value(MobStatusKind.Slow) / 100f;
    }

    // The way every mob moves. With a player to hunt it heads for a point about him (chosen before it first sets out, so it never stops on him), hangs on reaching it, then heads for the next; a walker gets there
    // along the footholds, a flyer straight through the air. With nobody to hunt a walker keeps its wander line and a flyer hangs where it is.
    private void Move(MapData map, List<(int id, int map, float x, float y)> players, float dt, int ms)
    {
        float step = Speed * SpeedPct * SlowFactor() * dt;
        if (!Hunt(players, out float tx, out float ty))
        {
            if (!Flies && Wander(ms) && !Walk(map, FacingRight ? step : -step))
                FacingRight = !FacingRight; // VR wall or a lost edge: turn around
            return;
        }
        StartWaitMs = 0; // a chasing mob never waits, idles or turns on its own
        if (PauseMs > 0) { PauseMs = 0; TurnMs = Rng.Next(TurnMinMs, TurnMaxMs); }
        if (step > 0) // one that cannot move only turns to face him
        {
            // A hang holds only while he is still about it (plus one step: it stopped up to that short of its point): one that got away is chased at once.
            if (Math.Abs(tx - X) > Side + step || Flies && Math.Abs(ty - Y) > DriftUp + step) _hangMs = 0;
            if (_hangMs > 0) { _hangMs -= ms; return; }
            if (_driftX == 0) PickPoint(); // the first chase
            tx += _driftX;
            ty += _driftY;
        }
        float dx = tx - X, dy = Flies ? ty - Y : 0;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist <= step) { Hang(); return; } // there: no step past it, so its facing does not flip to and fro
        if (dx != 0) FacingRight = dx > 0;
        if (Flies)
        {
            X += dx / dist * step;
            Y += dy / dist * step;
        }
        else if (!Walk(map, FacingRight ? step : -step))
            Hang(); // it cannot get there: stay, and try another point
    }

    // The nearest player in chase range on this map. A walker only hunts one it can nearly walk to: in height within ChaseDy, nearest by x.
    private bool Hunt(List<(int id, int map, float x, float y)> players, out float px, out float py)
    {
        float best = float.MaxValue;
        px = py = 0;
        foreach (var p in players)
        {
            if (p.map != Map) continue;
            float dx = Math.Abs(p.x - X), dy = Math.Abs(p.y - Y);
            if (dx > Aggro || !Flies && dy > ChaseDy) continue;
            float d = Flies ? dx * dx + dy * dy : dx;
            if (d >= best) continue;
            best = d;
            px = p.x;
            py = p.y;
        }
        return best < float.MaxValue;
    }

    private int Side => Boss ? BossDriftX : DriftX; // how far left and right of the hunted player its points lie, at most

    // The next point about the hunted player: on his other side from the last one, so it is seen going to and fro. The first is on either side, and
    // each mob draws its own, so those summoned together do not all head for one point.
    private void PickPoint()
    {
        int side = _driftX > 0 ? -1 : _driftX < 0 ? 1 : Rng.Next(2) * 2 - 1;
        _driftX = side * Rng.Next(Boss ? BossDriftNear : DriftNear, Side + 1);
        _driftY = -Rng.Next(0, DriftUp + 1);
    }

    // Stay here a while, with the next point already chosen.
    private void Hang()
    {
        PickPoint();
        _hangMs = Rng.Next(HangMinMs, HangMaxMs + 1);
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
        int x1 = (int)Math.Floor(nx);
        int stepX = Math.Sign(x1 - (int)Math.Floor(X));
        int gx = (int)Math.Floor(X);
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
