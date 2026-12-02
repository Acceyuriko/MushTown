namespace MushTown.Shared;

// The motion numbers of a force atom (Etc ForceAtomInfo.img/<n>, kept by the exporter in the skill's Info, WzSkillData.Motion): an orb starts at a speed in [FirstMin, FirstMax] pixels a tick
// towards a random angle in [AngleMin, AngleMax] degrees, and every tick it gains a speed in [SecondMin, SecondMax] pixels a tick towards its target. StartDelayMs is the wait between the orb coming up and going.
public sealed record AtomMotion(int FirstMin, int FirstMax, int SecondMin, int SecondMax, int AngleMin, int AngleMax, int StartDelayMs);

// The flight of one orb of a force atom (DoT Punisher; Megiddo Flame after it), a pure function of its numbers: the same motion, start, target and seed give the same ticks on the server (when the orb lands) and on the
// client (where the orb is), so the network only carries the seed. The path is the position after each tick, [0] the start and the last one the target.
// 未核实 (WZ has no number for them): TickMs (the WZ speeds are pixels a tick, the length of a tick is a guess: with 30 ms 40 px a tick is about 1300 px a second, which fits the video), and the shape of the speed-up:
// WZ says only "first impact" and "second impact", so here the second impact is a pull towards the target that adds to the speed every tick, and the part of the speed that is not towards the target keeps SideKeep of itself each
// tick (a pull alone would circle the target and never hit it). The orb hits when one more step would reach it. The loop ends only if secondImpactMin > 0 (the pull must grow the speed): check the numbers before another atom uses this.
public static class AtomFlight
{
    public const int TickMs = 30;
    public const float SideKeep = 0.7f;

    public static (float X, float Y)[] Path(AtomMotion m, float fromX, float fromY, float toX, float toY, int seed)
    {
        var rng = new Random(seed);
        float speed = Between(rng, m.FirstMin, m.FirstMax);
        float pull = Between(rng, m.SecondMin, m.SecondMax);
        double angle = Between(rng, m.AngleMin, m.AngleMax) * Math.PI / 180;
        float vx = speed * (float)Math.Cos(angle), vy = speed * (float)Math.Sin(angle);
        float x = fromX, y = fromY;
        var path = new List<(float X, float Y)> { (x, y) };
        while (true)
        {
            float dx = toX - x, dy = toY - y, dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist <= MathF.Sqrt(vx * vx + vy * vy)) break;
            float ux = dx / dist, uy = dy / dist;
            float along = vx * ux + vy * uy; // the part of the speed towards the target
            float sideX = (vx - along * ux) * SideKeep, sideY = (vy - along * uy) * SideKeep;
            along += pull;
            vx = along * ux + sideX;
            vy = along * uy + sideY;
            x += vx;
            y += vy;
            path.Add((x, y));
        }
        path.Add((toX, toY));
        return path.ToArray();
    }

    // The time from setting off to hitting.
    public static int LandMs((float X, float Y)[] path) => (path.Length - 1) * TickMs;

    public static int LandMs(AtomMotion m, float fromX, float fromY, float toX, float toY, int seed) => LandMs(Path(m, fromX, fromY, toX, toY, seed));

    // Where the orb is ms after it set off (between two ticks on the line between them; at LandMs and after it, on the target).
    public static (float X, float Y) At((float X, float Y)[] path, float ms)
    {
        float tick = Math.Clamp(ms / TickMs, 0, path.Length - 1);
        int i = Math.Min((int)tick, path.Length - 2);
        float f = tick - i;
        return (path[i].X + (path[i + 1].X - path[i].X) * f, path[i].Y + (path[i + 1].Y - path[i].Y) * f);
    }

    private static float Between(Random rng, int min, int max) => min + (float)rng.NextDouble() * (max - min);
}
