namespace MushTown.Shared;

// The box of a mob at one moment, what every attack and touch meets (user 2026-12-24: every hit is judged by hitbox): a polygon, x y pairs from the mob's feet in map orientation
// as the art faces (left). A frame's WZ lt/rb is four points, a Spine rig's bounding box has its own points (BossSpineAnimator.BoundingBox). The server and the client's meteors
// use the same functions.
public static class MobBox
{
    public static float[]? Of(MobFrame frame) =>
        frame.Box is { } b ? [b.Left, b.Top, b.Right, b.Top, b.Right, b.Bottom, b.Left, b.Bottom] : null;

    // Whether the mob's data has boxes at all. One without any (the invisible remnants and placeholders, which nothing can pick anyway) is judged as the line at its feet.
    public static bool HasBoxes(MobData data, SpineRigData? rig) =>
        rig != null ? rig.Skins.Values.Any(skin => skin.Values.Any(slot => slot.Values.Any(a => a.Type == 1))) : data.Actions.Any(a => a.Frames.Any(f => f.Box != null));

    // Whether the rectangle left..right, top..bottom (map px) meets a mob at (x, y). With boxes the polygon of this moment must touch it (none this moment: nothing does);
    // without, the line at x from y - bodyH up to y. Edges count as inside. mirrored: the art faces right.
    public static bool Meets(bool hasBoxes, float[]? box, float x, float y, int bodyH, bool mirrored, float left, float top, float right, float bottom)
    {
        if (!hasBoxes) return x >= left && x <= right && y - bodyH <= bottom && y >= top;
        if (box == null) return false;
        if (mirrored) (left, right) = (2 * x - right, 2 * x - left); // the rectangle mirrored instead of the polygon
        (left, right, top, bottom) = (left - x, right - x, top - y, bottom - y);
        // They meet when an edge of the polygon passes through the rectangle, or the rectangle lies wholly inside the polygon.
        bool inside = false;
        for (int i = 0, j = box.Length - 2; i < box.Length; j = i, i += 2)
        {
            float ax = box[j], ay = box[j + 1], bx = box[i], by = box[i + 1];
            if (EdgeInRect(ax, ay, bx, by, left, top, right, bottom)) return true;
            if ((ay > top) != (by > top) && left < ax + (top - ay) * (bx - ax) / (by - ay)) inside = !inside; // even-odd rule at the rectangle's top left corner
        }
        return inside;
    }

    // That frame for what only needs a place, not a judgement (aim points, where a meteor comes down, where an explosion starts): its bottom is not under the feet. The box of the dug down
    // Zakum body reaches 325 px into the ground.
    public static (float Left, float Top, float Right, float Bottom) AboveFeet((float Left, float Top, float Right, float Bottom) frame, float feetY) =>
        (frame.Left, frame.Top, frame.Right, Math.Min(frame.Bottom, feetY));

    // The frame around the polygon, in map px.
    public static (float Left, float Top, float Right, float Bottom) Bounds(float[] box, float x, float y, bool mirrored)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        for (int i = 0; i < box.Length; i += 2)
        {
            float px = mirrored ? -box[i] : box[i];
            left = Math.Min(left, px);
            right = Math.Max(right, px);
            top = Math.Min(top, box[i + 1]);
            bottom = Math.Max(bottom, box[i + 1]);
        }
        return (x + left, y + top, x + right, y + bottom);
    }

    // Liang-Barsky: cuts the edge down to the part inside the rectangle; something left = it passes through.
    private static bool EdgeInRect(float ax, float ay, float bx, float by, float left, float top, float right, float bottom)
    {
        float from = 0, to = 1;
        bool Cut(float speed, float room) // the edge goes towards one side at this speed and has this much room before it is outside
        {
            if (speed == 0) return room >= 0;
            float at = room / speed;
            if (speed < 0) from = Math.Max(from, at);
            else to = Math.Min(to, at);
            return from <= to;
        }
        return Cut(ax - bx, ax - left) && Cut(bx - ax, right - ax) && Cut(ay - by, ay - top) && Cut(by - ay, bottom - ay);
    }
}
