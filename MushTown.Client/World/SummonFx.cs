using MushTown.Shared;

namespace MushTown.Client;

// The look of one summon (Creeping Toxin's totem, Ifrit). It is built from the same SummonEvent on every client; the server owns the summon, this only draws.
// A summon's WZ has frame lists: summoned (plays once when it comes up), stand (loops while it stands), die (plays once at the end: it starts when the time left
// is as long as die, so the last frame ends with the summon), and for Ifrit move (loops while it flies), attack1 (plays once, then it goes back to stand or move) and attack2 (Elemental Fury's storm: it plays
// from frame 0 once, then loops from WZ repeat to its last frame until the server says it is over) and special (the last art of the storm, plays once). Each frame sits on its
// WZ origin at the feet of the summon; the art faces left, FacingRight mirrors it. WaitMs is the time before it comes up.
// Ifrit moves: the server tells its place, facing and mode when they change (SummonActEvent, Act) and the look eases to that place. The totem has no act: it stays where it is.
// A client that enters later, and the client of a map a summon followed its owner to, gets the time left and the time it has been up (AgeMs): the look goes on from there (the summoned list is
// played from that time, not again). Known limit (已知限制): that client does not know Ifrit's facing until the next act.
public sealed class SummonFx : Component
{
    private const float EaseRate = 12f; // how fast the look closes on the place the server told (1/s)

    public int Uid;
    public int Skill;
    public int Attacker; // the player whose cast it is
    public float TotalMs; // the whole time it stays (the time left and the time up when this look started): the buff bar's countdown
    public float X; // the feet
    public float Y;
    public float TargetX; // the place the server told: X, Y ease to it
    public float TargetY;
    public bool FacingRight;
    public SummonMode Mode; // what the server said it does (a finished attack goes back to this)
    public float WaitMs;
    public float LifeMs; // the time left once up
    public WzArt Summoned = null!;
    public WzArt Stand = null!;
    public WzArt Die = null!;
    public WzArt? Move; // Ifrit only
    public WzArt? Attack;
    public WzArt? Fury; // Ifrit only: the storm
    public WzArt? FuryEnd; // Ifrit only: the last art of the storm
    public int FuryLoop; // the frame the storm goes back to at its end (WZ repeat)
    public WzArt Now = null!; // the list that plays now
    public int Frame;
    public float Timer;
    public bool Started => WaitMs <= 0;

    // A pooled node comes back clean.
    public void Start(SummonEvent e, WzSkillData wz)
    {
        Uid = e.Uid;
        Skill = e.Skill;
        Attacker = e.Attacker;
        TotalMs = e.LifeMs + e.AgeMs;
        X = TargetX = e.X;
        Y = TargetY = e.Y;
        FacingRight = false;
        Mode = SummonMode.Stand;
        WaitMs = e.DelayMs;
        LifeMs = e.LifeMs;
        Summoned = wz.Art["summoned"];
        Stand = wz.Art["stand"];
        Die = wz.Art["die"];
        Move = wz.Art.GetValueOrDefault("move");
        Attack = wz.Art.GetValueOrDefault("attack1");
        Fury = wz.Art.GetValueOrDefault("attack2");
        FuryEnd = wz.Art.GetValueOrDefault("attack2Special");
        if (Fury != null) FuryLoop = int.Parse(wz.Info["repeat"], System.Globalization.CultureInfo.InvariantCulture);
        Now = Summoned;
        Frame = 0;
        Timer = e.AgeMs; // the frames it has already played are skipped by the first Update
        Owner.Dead = false;
    }

    // The server told where it is and what it does: it eases to the place, turns, and starts the attack (a finished attack goes back to what it does then). Die and the summoned list are not cut.
    public void Act(SummonActEvent e)
    {
        TargetX = e.X;
        TargetY = e.Y;
        FacingRight = e.FacingRight;
        Mode = (SummonMode)e.Mode;
        if (Now == Die || Now == Summoned && Mode != SummonMode.Fury) return; // the storm starts over the summoned art, nothing cuts die
        if (Mode == SummonMode.Fury) Play(Fury!);
        else if (Mode == SummonMode.FuryEnd) Play(FuryEnd!);
        else if (Mode == SummonMode.Attack) // an attack that comes while the last one still plays starts again from frame 0
        {
            Now = Attack!;
            Frame = 0;
            Timer = 0;
        }
        else if (Now != Attack && Now != FuryEnd) Play(Idle()); // an attack or the end of the storm that plays goes on to the end
    }

    private WzArt Idle() => Mode == SummonMode.Move && Move != null ? Move : Stand;

    private void Play(WzArt art)
    {
        if (Now == art) return; // a loop that already plays goes on
        Now = art;
        Frame = 0;
        Timer = 0;
    }

    private static int Total(WzArt art) => art.Delays.Sum();

    public override void Update(float dt)
    {
        float ms = dt * 1000f;
        if (WaitMs > 0)
        {
            WaitMs -= ms;
            if (WaitMs > 0) return;
            ms = -WaitMs; // the part of this step after the start
            WaitMs = 0;
        }
        float ease = Math.Min(1f, dt * EaseRate);
        X += (TargetX - X) * ease;
        Y += (TargetY - Y) * ease;
        LifeMs -= ms;
        if (LifeMs <= 0)
        {
            Owner.Dead = true;
            return;
        }
        if (Now != Die && LifeMs <= Total(Die)) // the time left is the length of die: it plays now
        {
            Now = Die;
            Frame = 0;
            Timer = 0;
        }
        Timer += ms;
        while (Timer >= Now.Delays[Frame])
        {
            Timer -= Now.Delays[Frame];
            if (Frame + 1 < Now.Frames.Count) Frame++;
            else if (Now == Fury) Frame = FuryLoop;
            else if (Now == Summoned || Now == Attack || Now == FuryEnd) { Now = Idle(); Frame = 0; }
            else if (Now == Stand || Now == Move) Frame = 0;
            else break; // die holds its last frame
        }
    }
}
