namespace MushTown.Shared;

// Where Rope Lift (WZ 400001000) rises to: the nearest platform above the caster at the caster's x, within the WZ reach x (700 px). WZ gives x and y no
// unit and the tooltip names neither; x is taken as the upward reach (700 px, 未核实) and y 20 is not used (未核实). A wall (a vertical foothold) is no
// platform, and the landing must be inside the map. No platform above within reach: null (the cast is refused, nothing paid).
public static class RopeLiftRules
{
    public const int LiftSpeed = 1500; // px per second of the rise: a hand-tuned "quick" speed (未核实: WZ speed 40 has no unit)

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
}
