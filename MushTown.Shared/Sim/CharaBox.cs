namespace MushTown.Shared;

// The character's hit box, at his feet (x, y). Everything that hurts him (a mob's body, every boss attack, a summon's attack) is judged by whether it meets this
// box (user 2026-12-24). Standing 29 x 50, prone 56 x 25: a little smaller than his picture (user 2026-12-24; numbers: .dsh/research/hitbox-all-20261224.md).
// Climbing has no number and counts as standing. Centred on the feet's x (no source says where it sits).
public readonly record struct CharaBox(float Left, float Top, float Right, float Bottom)
{
    public const float StandHalfW = 14.5f;
    public const float StandH = 50;
    public const float ProneHalfW = 28;
    public const float ProneH = 25;

    public static CharaBox At(float x, float y, bool prone = false) =>
        prone ? new(x - ProneHalfW, y - ProneH, x + ProneHalfW, y) : new(x - StandHalfW, y - StandH, x + StandHalfW, y);

    // Whether it meets a rectangle (edges inclusive).
    public bool Meets(float left, float top, float right, float bottom) => Left <= right && Right >= left && Top <= bottom && Bottom >= top;

    // Whether it meets a circle: its point nearest the centre is inside it (the edge counts).
    public bool MeetsCircle(float x, float y, float r)
    {
        float dx = Math.Clamp(x, Left, Right) - x, dy = Math.Clamp(y, Top, Bottom) - y;
        return dx * dx + dy * dy <= r * r;
    }
}
