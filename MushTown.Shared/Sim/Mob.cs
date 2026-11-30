namespace MushTown.Shared;

// One live mob: body state plus the movement AI (chase/wander, edges,
// falls, touch). Moved from the Server in S5, behavior kept. The server's
// Mobs container holds it on an object beside LiveMob: Step takes the map
// and the players, which the Update pass cannot pass, so LiveMob makes the call.
public sealed class Mob : Component
{
    private const int TouchX = 35; // touch box half-size (mob feet vs player feet)
    private const int TouchY = 45;
    private const int BossTouchX = 60; // Mushmom is ~120px wide: the small box would miss edge touches
    private const int BossTouchY = 60;
    private const int ChaseDy = 150; // chase only reaches nearby platforms
    private const int TouchCdMs = 1000; // one touch per mob per second max
    private const float FallV = 700f; // airborne mobs fall at the client MaxFall

    public int Uid;
    public int MobId;
    public int Map;
    public float X;
    public float Y;
    public float HomeX; // spawn feet: graves re-plant here, void falls land here
    public float HomeY;
    public int BodyH; // standing frame height (drop source is the body centre)
    public bool FacingRight;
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

    // One AI step: run the statuses down, cool the touch down, then walk the line or fall off it. A stunned mob does not walk (it still falls off the line).
    public void Step(int ms, MapData map, List<(int id, int map, float x, float y)> players)
    {
        Statuses.Step(ms);
        if (TouchMs > 0) TouchMs = Math.Max(0, TouchMs - ms);
        float dt = ms / 1000f;
        if (SceneMath.StepTo(map.Footholds, (int)Math.Floor(X), (int)Math.Floor(Y)) == null)
            Fall(map, dt); // off the line (pushed off, spawn offset): fall
        else if (!Statuses.Has(MobStatusKind.Stun))
            Walk(map, players, dt);
    }

    // Touch test for one player: inside the box and cooled down. Sets the
    // cooldown on a hit; the caller builds the Hurt event. A stunned mob does not attack.
    public bool TryTouch(float px, float py)
    {
        if (TouchMs > 0 || Statuses.Has(MobStatusKind.Stun)) return false;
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
    private void Walk(MapData map, List<(int id, int map, float x, float y)> players, float dt)
    {
        float best = float.MaxValue;
        foreach (var p in players)
        {
            if (p.map != Map) continue;
            float dx = Math.Abs(p.x - X);
            if (dx > Aggro || Math.Abs(p.y - Y) > ChaseDy || dx >= best) continue;
            best = dx;
            if (p.x != X) FacingRight = p.x > X;
        }
        float rawX = X + (FacingRight ? 1 : -1) * Speed * SlowFactor() * dt;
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
