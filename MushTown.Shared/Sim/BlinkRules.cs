namespace MushTown.Shared;

// Where Blink (WZ 400001007) lands on the ground: a random spot on any floor of the map, never inside a wall. Pure numbers in,
// a landing out (TeleportRules.Landing): the client picks the spot before it pays, and moves the feet only when it has one.
// The floor is picked by length, so a long platform is more likely than a short one (not proven; the user judges it).
public static class BlinkRules
{
    // The attempts before giving up: a map whose floors are all inside walls has no landing (the cast is refused, costs nothing).
    public const int Tries = 100;

    public static TeleportRules.Landing? RandomLanding(MapData map, Random rng)
    {
        var floors = map.Footholds.Where(f => f.X1 != f.X2).ToList();
        int total = floors.Sum(f => Math.Abs(f.X2 - f.X1) + 1);
        if (total == 0) return null;
        for (int tries = 0; tries < Tries; tries++)
        {
            int pick = rng.Next(total);
            FootholdItem floor = floors[^1];
            foreach (var f in floors)
            {
                int length = Math.Abs(f.X2 - f.X1) + 1;
                if (pick < length) { floor = f; break; }
                pick -= length;
            }
            int minX = Math.Min(floor.X1, floor.X2), maxX = Math.Max(floor.X1, floor.X2);
            int x = rng.Next(minX, maxX + 1);
            int y = SceneMath.FootholdY(floor, x);
            if (x < map.Info.VrLeft || x > map.Info.VrRight || y < map.Info.VrTop || y > map.Info.VrBottom) continue;
            if (InWall(map.Footholds, x, y)) continue;
            return new TeleportRules.Landing(x, y, floor);
        }
        return null;
    }

    // The feet at (x, y) are inside a wall (a vertical foothold at that x whose span holds y). The same rule as SceneMath.StopBeforeWall:
    // a wall's top is above the feet and its bottom at or below them.
    private static bool InWall(List<FootholdItem> footholds, int x, int y)
    {
        foreach (var w in footholds)
        {
            if (w.X1 != w.X2 || Math.Abs(w.X1 - x) > 1) continue;
            int top = Math.Min(w.Y1, w.Y2), bottom = Math.Max(w.Y1, w.Y2);
            if (top < y && y <= bottom) return true;
        }
        return false;
    }
}
