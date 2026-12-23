namespace MushTown.Shared;

// One character's hurt state: a landed touch starts it and it runs 60 game
// frames (1/60 s each, the MonoGame default step, so one second). Invincibility
// is what the state grants: every touch inside it is ignored, so there is one
// timer for both.
//
// There are two kinds of invincibility (user 2026-12-23):
// - passive: the state here, started by a mob's touch (or the dodge of one). It
//   blocks later touches. The Zakum ground fire is judged like a touch: blocked
//   by it and starting it. A boss attack that takes a share of the max HP (the
//   arms' slam and clap) goes through it and starts none.
// - active: an invincible buff the character casts (Ethereal Form), or the time
//   after a revive in a boss room (the map gives it: user 2026-12-23). Both are
//   Fighter.Invincible. It blocks both.
public sealed class HurtGuard : Component
{
    public const int HurtFrames = 60;
    public const int FlashFrames = 6; // purple / normal swap: 100ms

    public int LeftFrames { get; private set; }
    public bool Invincible => LeftFrames > 0;
    public bool Dodged { get; private set; } // the window was started by a dodge: invincible, but no hit pose, flash or shove
    public bool HitShown => Invincible && !Dodged; // the hit pose and the purple flash run
    public int ElapsedFrames => HurtFrames - LeftFrames;

    // Can a touch of a mob hurt him at all: not when he is dead, in the invincible second after a hit, or in the active invincibility (Fighter.Invincible). MushTownGame.ApplyHurt asks it before the dodge roll.
    public bool CanBeHit(bool dead, bool activeInvincible) => !dead && !Invincible && !activeInvincible;

    public void Tick() => LeftFrames = Math.Max(0, LeftFrames - 1);

    public void Clear()
    {
        LeftFrames = 0;
        Dodged = false;
    }

    // A touch that missed: the same window as a hit (one timer), without the hit.
    public void Dodge()
    {
        LeftFrames = HurtFrames;
        Dodged = true;
    }

    // Returns the damage actually dealt. A blocked touch returns 0 and does
    // not change HP or restart the window. mpPct is Magic Guard (see Progression.ApplyHurt).
    public long Apply(CharaSlot chara, long damage, int mpPct = 0)
    {
        if (Invincible) return 0;
        long dealt = Progression.ApplyHurt(chara, damage, mpPct);
        if (dealt > 0)
        {
            LeftFrames = HurtFrames;
            Dodged = false;
        }
        return dealt;
    }

    // The shove goes away from the source, whichever way the victim faces:
    // -1 = left (source on the right), 1 = right.
    public static int KnockDir(float victimX, float sourceX) => sourceX > victimX ? -1 : 1;

    // roll is 0..99. The panel stores Knockback Resistance; the chance to
    // be pushed is its complement, so this takes the push chance.
    public static bool KnocksBack(int chancePct, int roll) =>
        roll < Math.Clamp(chancePct, 0, 100);
}
