namespace MushTown.Shared;

// Where Rope Lift (WZ 400001000) rises to: the nearest platform above the caster at the caster's x, within the WZ reach x (700 px). WZ gives x and y no
// unit and the tooltip names neither; x is taken as the upward reach (700 px, 未核实) and y 20 is not used (未核实). A wall (a vertical foothold) is no
// platform, and the landing must be inside the map. No platform above within reach: null (the cast is refused, nothing paid).
public static class RopeLiftRules
{
    public const int LiftSpeed = 750;  // px per second of the rise (the video of the original: about 700 px/s, +-15%; 未核实: WZ speed 40 has no unit)
    public const int HookMs = 250;     // the hook flies from the hand to the target (the video: 0.25 to 0.3 s)
    public const int HandDy = 30;      // the hand is this far above the feet (未核实: no source; the hand of the rope 0 pose may be higher)
    public const int HookChain = 90;   // WZ ball/0 draws its own chain this many px below its origin; ball/1 (one link) starts right under it
    public const int LinkStep = 21;    // one chain link (ball/1, 29x20) every this many px; ball/2 is three links (64 px, its bottom fades)
    public const int LinkH = 20;
    public const int TailH = 64;

    // One moment of the cast: the hook's origin height, the feet height, and whether the rise (the second part) has started.
    public readonly record struct Moment(float HookY, float FeetY, bool Lifting);

    // The nearest ground above the feet at the caster's x (the largest height below the feet: the first platform the hook reaches), inside
    // VrTop..VrBottom, at least TeleportRules.MinStep up and at most range px up. The x stays the caster's (the hook goes straight up).
    public static TeleportRules.Landing? Target(MapData map, float x, float y, int range)
    {
        int ix = (int)Math.Floor(x);
        FootholdItem? best = null;
        int bestY = 0;
        foreach (var f in map.Footholds)
        {
            if (f.X1 == f.X2 || ix < Math.Min(f.X1, f.X2) || ix > Math.Max(f.X1, f.X2)) continue; // a wall is no platform
            int fy = SceneMath.FootholdY(f, ix);
            int up = (int)y - fy; // positive: above the feet
            if (up < TeleportRules.MinStep || up > range || fy < map.Info.VrTop || fy > map.Info.VrBottom) continue;
            if (best == null || fy > bestY) { best = f; bestY = fy; } // the largest fy under the feet is the nearest above
        }
        return best == null ? null : new TeleportRules.Landing(x, bestY, best);
    }

    // How long the rise takes at LiftSpeed (at least 100 ms).
    public static float LiftMs(int upPx) => Math.Max(100, upPx * 1000f / LiftSpeed);

    // The whole cast: the hook flight, then the rise.
    public static float TotalMs(float startY, float targetY) => HookMs + LiftMs((int)(startY - targetY));

    // The cast at ageMs. First the hook flies up (the feet stay): it starts with its own chain ending at the hand and ends with its origin on the target.
    // Then the hook stays and the feet rise to the target. Past the end it stays at the end.
    public static Moment At(float startY, float targetY, float ageMs)
    {
        if (ageMs < HookMs)
        {
            float from = Math.Max(startY - HandDy - HookChain, targetY); // never start above the target
            return new Moment(from + (targetY - from) * ageMs / HookMs, startY, false);
        }
        float t = Math.Clamp((ageMs - HookMs) / LiftMs((int)(startY - targetY)), 0f, 1f);
        return new Moment(targetY, startY + (targetY - startY) * t, true);
    }

    // The chain from the hook down to the hand: the top heights of the one-link pictures (ball/1) and of the three-link tail (ball/2, null when the chain is shorter than it).
    // fromY is where the hook's own chain ends, toY the hand. The links go from the hook every LinkStep; the last one is pulled up to end where the tail begins (or at the hand),
    // so there is no gap. A chain shorter than one link has none.
    public static (List<int> Links, int? Tail) Chain(float fromY, float toY)
    {
        var links = new List<int>();
        float len = toY - fromY;
        if (len < LinkH) return (links, null);
        int? tail = len >= TailH ? (int)Math.Floor(toY - TailH) : null;
        float stop = tail ?? toY;
        int count = (int)Math.Ceiling((stop - fromY) / LinkStep);
        for (int i = 0; i < count; i++) links.Add((int)Math.Floor(Math.Min(fromY + i * LinkStep, stop - LinkH)));
        return (links, tail);
    }
}
