namespace MushTown.Shared;

// What a summon that moves (Ifrit) does now; the number goes on the wire (SummonActEvent). Fury: Elemental Fury's storm (it holds still and plays WZ attack2), FuryEnd: the last art of the storm (WZ special).
public enum SummonMode : byte { Stand, Move, Attack, Fury, FuryEnd }

// A summoned object (Creeping Toxin's totem, Ifrit): it belongs to the player who cast it and stays for a while. A totem stands where it was cast; Ifrit follows its owner (Follow).
// It knows no skill and no damage, and does nothing to mobs: what a summon does (a pool, an attack) belongs to the skill that made it, and its look to the client
// (SummonFx plays the WZ summoned, stand, move, attack1 and die art). WaitMs is the time before it comes up. The server holds it on the summon's object beside LiveSummon (its first component, so it runs its time before the summon's own step).
public sealed class SummonUnit : SimComponent
{
    public int Uid;
    public int Map;
    public int Attacker; // the player whose cast it is
    public int Skill;
    public float X; // where it stands: the feet of the totem
    public float Y;
    public int LifeMs; // the whole time it stays, once up
    public int WaitMs; // time left before it comes up
    public int AgeMs; // time it has been up
    public bool FacingRight; // a summon that moves turns to where it goes or attacks
    public SummonMode Mode;
    public int BusyMs; // time left of the attack animation that plays (it holds still then)
    public bool Hidden; // the owner is dead: a summon that follows its owner is not shown and does nothing, its time runs on (the clients were told it is gone)

    public const float FollowSpeed = 300f; // px per second (未核实: WZ has no speed for Ifrit)
    public const float FollowGap = 70f; // it stops this far (px) across from the point it follows (未核实)
    public const float StartDx = 60f; // a summon that follows comes up this far (px) behind its caster (未核实: WZ has no place)

    // Where a summon that follows comes up, or comes to when its owner has changed map: StartDx behind the owner (the way he faces).
    public static float StartX(float ownerX, bool facingRight) => ownerX + (facingRight ? -StartDx : StartDx);

    public bool Over => WaitMs <= 0 && AgeMs >= LifeMs;
    public int MsLeft => Math.Max(0, LifeMs - AgeMs);

    // Runs ms: the wait first, then the life.
    public override void Step(int ms)
    {
        if (Over) return;
        if (WaitMs > 0)
        {
            int wait = Math.Min(WaitMs, ms);
            WaitMs -= wait;
            ms -= wait;
        }
        AgeMs = Math.Min(LifeMs, AgeMs + ms);
        BusyMs = Math.Max(0, BusyMs - ms);
        if (BusyMs == 0 && Mode is SummonMode.Attack or SummonMode.Fury or SummonMode.FuryEnd) Mode = SummonMode.Stand;
    }

    // A summon that moves flies straight at FollowSpeed to the place that is FollowGap (px, across) from the point (tx, ty) on its own side and on the point's line (the same y): it stays where it is when it is
    // already that close across, but still goes up or down to the line. So it stands on the line of the point it follows (the caster's feet) and never hangs above it. It does not move before it is up or during an attack.
    public void Follow(int ms, float tx, float ty)
    {
        if (WaitMs > 0 || BusyMs > 0) return;
        float dx = tx - X;
        float mx = MathF.Abs(dx) <= FollowGap ? 0f : dx - MathF.Sign(dx) * FollowGap, my = ty - Y;
        float dist = MathF.Sqrt(mx * mx + my * my);
        if (dist < 0.01f)
        {
            Mode = SummonMode.Stand;
            return;
        }
        float step = Math.Min(FollowSpeed * ms / 1000f, dist);
        X += mx / dist * step;
        Y += my / dist * step;
        if (MathF.Abs(mx) > 1f) FacingRight = mx > 0;
        Mode = SummonMode.Move;
    }
}
