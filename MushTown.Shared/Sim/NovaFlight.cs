namespace MushTown.Shared;

// The clouds of Poison Nova (WZ 40002.img 400021028/shootobj): Clouds of them leave the caster's chest (info/start) and each flies in a straight line to its own end (moveList p1..p15, a point round the start at 550 px: the
// ring) at its own speed (v 3, 4 or 5), after the body action's attack frame (moveList step 0 waits 540 ms, the same number as the action's). A cloud is a box of info/bodyWH (120 x 120) round its centre. Every
// number is the exporter's copy of WZ in the skill's json: the end of cloud n is Vectors["p<n>"] (x, y from the caster's feet), its speed Info["p<n>v"], the start Vectors["start"], the box Vectors["bodyWH"].
// A pure function of those numbers, the caster's feet and the time since the clouds set off: the server judges with it and every client draws with it, so the network carries no cloud (the zone event of the
// cast is all it takes).
// The unit of v and how long a cloud lives come from the video (.dsh/research/poison-nova-visual.md, T-20261201161934): a cloud of v 3, 4, 5 flies about 90, 120, 150 px a second (30 px a second for each v: SpeedPerV), so the
// 550 px take 6.1, 4.6 and 3.7 s, and it is gone about LingerMs after it has come to its end (the measures, how sure they are and what is still 未核实 are in that file).
public static class NovaFlight
{
    public const int Clouds = 15; // WZ moveList p1..p15
    public const float SpeedPerV = 30f; // px a second for each unit of WZ v (the video: 29 to 33)
    public const int LingerMs = 700; // how long a cloud stands at its end before it is gone (the video: about 0.6 s standing, then it fades)

    public static (float X, float Y) Start(WzSkillData wz, float feetX, float feetY) => (feetX + wz.Vectors["start"][0], feetY + wz.Vectors["start"][1]);

    // The end of cloud i (0 to 14).
    public static (float X, float Y) End(WzSkillData wz, int i, float feetX, float feetY) => (feetX + wz.Vectors[$"p{i + 1}"][0], feetY + wz.Vectors[$"p{i + 1}"][1]);

    // The path of one cloud, worked out once from WZ (a client that draws the clouds every frame keeps these: PathOf reads strings).
    public readonly record struct CloudPath(float StartX, float StartY, float EndX, float EndY, float FlyMs)
    {
        // How long the cloud lives after it set off, in ms: its flight and the time it stands at its end.
        public float LifeMs => FlyMs + LingerMs;

        // The centre of the cloud, ageMs after it set off (on its end from FlyMs on).
        public (float X, float Y) Center(float ageMs)
        {
            float f = Math.Clamp(ageMs / FlyMs, 0f, 1f);
            return (StartX + (EndX - StartX) * f, StartY + (EndY - StartY) * f);
        }
    }

    public static CloudPath PathOf(WzSkillData wz, int i, float feetX, float feetY)
    {
        var (sx, sy) = Start(wz, feetX, feetY);
        var (ex, ey) = End(wz, i, feetX, feetY);
        float speed = int.Parse(wz.Info[$"p{i + 1}v"], System.Globalization.CultureInfo.InvariantCulture) * SpeedPerV / 1000f;
        return new CloudPath(sx, sy, ex, ey, MathF.Sqrt((ex - sx) * (ex - sx) + (ey - sy) * (ey - sy)) / speed);
    }

    // How long cloud i flies, in ms.
    public static float FlyMs(WzSkillData wz, int i, float feetX, float feetY) => PathOf(wz, i, feetX, feetY).FlyMs;

    // How long cloud i lives after it set off, in ms: its flight and the time it stands at its end.
    public static float LifeMs(WzSkillData wz, int i, float feetX, float feetY) => PathOf(wz, i, feetX, feetY).LifeMs;

    // How long the zone lives: until the last cloud is gone (the flights do not depend on where the caster stands).
    public static int ZoneLifeMs(WzSkillData wz) => (int)MathF.Ceiling(Enumerable.Range(0, Clouds).Max(i => LifeMs(wz, i, 0, 0)));

    // The centre of cloud i, ageMs after it set off (on its end from FlyMs on).
    public static (float X, float Y) Center(WzSkillData wz, int i, float feetX, float feetY, float ageMs) => PathOf(wz, i, feetX, feetY).Center(ageMs);

    // Half the width and half the height of a cloud's box.
    public static (float W, float H) Half(WzSkillData wz) => (wz.Vectors["bodyWH"][0] / 2f, wz.Vectors["bodyWH"][1] / 2f);

    // The box that holds every cloud in every moment (lt and rb from the caster's feet): what the zone of the cast is, for the places that look at a zone's box.
    public static (int[] Lt, int[] Rb) Bounds(WzSkillData wz)
    {
        var (hw, hh) = Half(wz);
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        for (int i = 0; i <= Clouds; i++)
        {
            var (x, y) = i == Clouds ? Start(wz, 0, 0) : End(wz, i, 0, 0);
            left = Math.Min(left, x - hw);
            right = Math.Max(right, x + hw);
            top = Math.Min(top, y - hh);
            bottom = Math.Max(bottom, y + hh);
        }
        return (new[] { (int)MathF.Floor(left), (int)MathF.Floor(top) }, new[] { (int)MathF.Ceiling(right), (int)MathF.Ceiling(bottom) });
    }
}
