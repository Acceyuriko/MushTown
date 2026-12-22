namespace MushTown.Shared;

// One live mob: body state plus the movement AI (chase/wander, edges,
// falls, touch). Moved from the Server in S5, behavior kept. The server's
// Mobs container holds it on an object beside LiveMob: Step takes the map
// and the players, which the Update pass cannot pass, so LiveMob makes the call.
public sealed class Mob : Component
{
    private const int TouchX = 35; // touch box half-size (mob feet vs player feet)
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

    public int Uid;
    public int MobId;
    public int Map;
    public float X;
    public float Y;
    public float HomeX; // spawn feet: graves re-plant here, void falls land here
    public float HomeY;
    public int BodyH; // standing frame height (drop source is the body centre)
    public bool FacingRight;
    public bool Untouchable; // no attack can pick it (the Zakum ground flame, its remnant, the stone wall, the petrified arm placeholders)
    public bool Harmless; // its body hurts nobody (the stone wall, the flame's remnant, the petrified arm placeholders)
    public bool Rooted; // planted in place, never walks off it (the Zakum arms and their petrified regens, at the shared body origin since T-20261222174839): statuses still tick. Kept even though the place is grounded now: without it Walk's wander flips FacingRight on its turn clock even at Speed 0, and the arms' snapshot/move facing must stay the spawn facing.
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

    // One AI step: run the statuses down, cool the touch down, then walk the line or fall off it. A stunned or bound mob does not walk (it still falls off the line).
    public void Step(int ms, MapData map, List<(int id, int map, float x, float y)> players)
    {
        Statuses.Step(ms);
        if (TouchMs > 0) TouchMs = Math.Max(0, TouchMs - ms);
        if (Rooted) return; // rooted in the air: no walk, no fall — the place is the spawn, permanently
        float dt = ms / 1000f;
        if (SceneMath.StepTo(map.Footholds, (int)Math.Floor(X), (int)Math.Floor(Y)) == null)
            Fall(map, dt); // off the line (pushed off, spawn offset): fall
        else if (!Statuses.Immobilized)
            Walk(map, players, dt, ms);
    }

    // Touch test for one player: inside the box and cooled down. Sets the
    // cooldown on a hit; the caller builds the Hurt event. A stunned or bound mob does not attack.
    public bool TryTouch(float px, float py)
    {
        if (Harmless || TouchMs > 0 || Statuses.Immobilized) return false;
        int tx = Boss ? BossTouchX : TouchX, ty = Boss ? BossTouchY : TouchY;
        if (Math.Abs(px - X) > tx || Math.Abs(py - Y) > ty) return false;
        TouchMs = TouchCdMs;
        return true;
    }

    // The move-speed scale of a slowed mob: the Slow status holds the percent the cast took (WZ x), so the mob walks at (100 - it)%. No Slow: 1.
    private float SlowFactor()
    {
        return 1f - (float)Statuses.Value(MobStatusKind.Slow) / 100f;
    }

    // One grounded step: chase the nearest in-range player, else keep the
    // wander line. Pixel-by-pixel like the client (one stride would skip
    // slope joints): a lost edge or a VR wall turns the mob around. A clean
    // walk keeps the float stride (16ms local ticks move 0.64px: truncating
    // to ints would freeze them); only an edge stop plants int feet.
    private void Walk(MapData map, List<(int id, int map, float x, float y)> players, float dt, int ms)
    {
        float best = float.MaxValue;
        bool chasing = false;
        foreach (var p in players)
        {
            if (p.map != Map) continue;
            float dx = Math.Abs(p.x - X);
            if (dx > Aggro || Math.Abs(p.y - Y) > ChaseDy || dx >= best) continue;
            best = dx;
            chasing = true;
            if (p.x != X) FacingRight = p.x > X;
        }
        if (chasing) // a chased mob never waits, idles or turns on its own
        {
            StartWaitMs = 0;
            if (PauseMs > 0) { PauseMs = 0; TurnMs = Rng.Next(TurnMinMs, TurnMaxMs); }
        }
        else if (!Wander(ms)) return;
        float rawX = X + (FacingRight ? 1 : -1) * Speed * SpeedPct * SlowFactor() * dt;
        float nx = Math.Clamp(rawX, map.Info.VrLeft, map.Info.VrRight);
        if (nx != rawX)
        {
            FacingRight = !FacingRight; // VR wall: turn in place, next tick walks away
            return;
        }
        int x1 = (int)Math.Floor(nx);
        int stepX = Math.Sign(x1 - (int)Math.Floor(X));
        int gx = (int)Math.Floor(X);
        bool stopped = false;
        while (true)
        {
            var step = SceneMath.StepTo(map.Footholds, gx, (int)Math.Floor(Y));
            if (step == null)
            {
                FacingRight = !FacingRight; // walked off the edge: turn around
                stopped = true;
                break;
            }
            Y = SceneMath.FootholdY(step, gx);
            X = gx;
            if (gx == x1) break;
            gx += stepX;
        }
        if (!stopped) X = nx;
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
