using MushTown.Shared;

namespace MushTown.Client;

// Where the meteors of Meteor Shower (WZ 2121007 tile/0..8) land. WZ gives the nine meteors only as frame lists with origins, no layout (the leader's design, 2026-11-29, 未核实): the cast
// plays all nine at once, one per tile, and each lands on a target. The targets are the mobs inside the cast box (the skill's lt..rb, mirrored by facing, the same box the server judges), the
// nearest to the caster first; what is left over lands at a random place of the box at the caster's feet. A meteor's picture is placed so that the bottom middle of its impact frame
// (WzSkillData.MeteorImpactFrame, the big explosion) is on the target.
public static class MeteorLayout
{
    // A mob as the layout sees it: its feet, and how tall its body is (the box is judged against the body, like the server does).
    public readonly record struct Target(float X, float Y, int BodyH);

    // The places the meteors land: the mobs in the box nearest the caster first, at most `count`, then random places of the box (x anywhere in it, y at the caster's feet).
    public static List<(float X, float Y)> Targets(WzSkillData wz, float x, float y, bool facingRight, IEnumerable<Target> mobs, int count, Random rng)
    {
        var inBox = mobs.Where(m => wz.InBodyRect(m.X - x, m.Y - y, m.BodyH, facingRight))
            .OrderBy(m => (m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y))
            .Take(count)
            .Select(m => (m.X, m.Y))
            .ToList();
        var lt = wz.Vectors["lt"];
        var rb = wz.Vectors["rb"];
        float left = facingRight ? x - rb[0] : x + lt[0], right = facingRight ? x - lt[0] : x + rb[0];
        while (inBox.Count < count) inBox.Add((left + rng.NextSingle() * (right - left), y));
        return inBox;
    }

    // The anchor (where the node sits) that puts the bottom middle of a picture of size w x h with the WZ origin on (targetX, targetY). The art faces left; facing right mirrors it
    // (the draw takes origin x as w - x), so the middle of the picture is on the other side of the anchor.
    public static (float X, float Y) Anchor(int[] origin, int w, int h, float targetX, float targetY, bool facingRight) =>
        (facingRight ? targetX - (origin[0] - w / 2f) : targetX + (origin[0] - w / 2f), targetY - (h - origin[1]));
}
