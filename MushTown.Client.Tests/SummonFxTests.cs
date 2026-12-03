using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The look of a summon (SummonFx) for Ifrit: summoned plays once and goes to stand; the server's acts turn it, move it and start the attack, which plays once and goes back to what it does
// then (stand or move); in the last part of its time (the length of die) die plays and holds, and the node is dead when the time is over. The art is dummy: only the lists and the times count.
[TestClass]
public class SummonFxTests
{
    private static WzArt Art(int frames, int delay) => new()
    {
        Frames = Enumerable.Range(0, frames).Select(i => $"f{i}").ToList(),
        Origins = Enumerable.Range(0, frames).Select(_ => new[] { 0, 0 }).ToArray(),
        Delays = Enumerable.Repeat(delay, frames).ToArray(),
    };

    // WZ lengths of Ifrit: summoned 800 ms, stand 1200, move 1200, attack1 1800, die 800.
    private static SummonFx Start(int lifeMs, int ageMs = 0, int delayMs = 420)
    {
        var wz = new WzSkillData { SkillId = WzSkillData.Ifrit };
        wz.Art["summoned"] = Art(8, 100);
        wz.Art["stand"] = Art(12, 100);
        wz.Art["move"] = Art(12, 100);
        wz.Art["attack1"] = Art(18, 100);
        wz.Art["die"] = Art(8, 100);
        wz.Art["attack2"] = Art(43, 90); // Elemental Fury's storm: from frame 0 once, then from WZ repeat (27) to the last frame in a loop
        wz.Art["attack2Special"] = Art(15, 90); // its last art
        wz.Info["repeat"] = "27";
        var fx = new GameObject().Add(new SummonFx());
        fx.Start(new SummonEvent(1, WzSkillData.Ifrit, 7, 100, 200, lifeMs, delayMs, false, 3, ageMs), wz);
        return fx;
    }

    private static void Step(SummonFx fx, int ms)
    {
        for (int done = 0; done < ms; done += 10) fx.Update(0.01f);
    }

    // It plays nothing before its wait (420 ms), then summoned (800 ms), then stand.
    [TestMethod]
    public void WaitsThenSummoned_ThenStand()
    {
        var fx = Start(600_000);
        Step(fx, 410);
        Assert.IsFalse(fx.Started);
        Step(fx, 20);
        Assert.IsTrue(fx.Started);
        Assert.AreSame(fx.Summoned, fx.Now);
        Step(fx, 800);
        Assert.AreSame(fx.Stand, fx.Now);
    }

    // A summon that followed its owner to this map (or a client that enters late) is told the time left and the time it has been up: the look goes on from there (no wait, summoned is not played
    // again once it was over, the part of it that is left plays on) and the whole time (the buff bar's countdown) is the two together.
    [TestMethod]
    public void AgeMs_ContinuesTheLook_AndKeepsTheWholeTime()
    {
        var late = Start(590_000, ageMs: 10_000, delayMs: 0);
        Step(late, 10);
        Assert.IsTrue(late.Started);
        Assert.AreSame(late.Stand, late.Now); // summoned (800 ms) was over long ago
        Assert.AreEqual((3, 600_000f), (late.Attacker, late.TotalMs));
        Assert.AreEqual(590_000f - 10, late.LifeMs, 1f);

        var young = Start(599_700, ageMs: 300, delayMs: 0);
        Step(young, 10);
        Assert.AreSame(young.Summoned, young.Now); // 300 ms into summoned: the last 500 ms play
        Assert.AreEqual(3, young.Frame);
        Step(young, 500);
        Assert.AreSame(young.Stand, young.Now);
    }

    // The acts: the look turns, eases to the place the server told, plays move while it flies and goes back to stand; an attack plays once and goes back to what it does.
    [TestMethod]
    public void Acts_Turn_Ease_MoveAndAttackThenBack()
    {
        var fx = Start(600_000);
        Step(fx, 1300); // up and standing
        fx.Act(new SummonActEvent(1, 400, 200, true, (byte)SummonMode.Move));
        Assert.IsTrue(fx.FacingRight);
        Assert.AreSame(fx.Move, fx.Now);
        Step(fx, 1000);
        Assert.AreEqual(400f, fx.X, 1f); // it eased to the place
        fx.Act(new SummonActEvent(1, 400, 200, true, (byte)SummonMode.Stand));
        Assert.AreSame(fx.Stand, fx.Now);
        fx.Act(new SummonActEvent(1, 400, 200, false, (byte)SummonMode.Attack));
        Assert.IsFalse(fx.FacingRight);
        Assert.AreSame(fx.Attack, fx.Now);
        Step(fx, 1700);
        Assert.AreSame(fx.Attack, fx.Now); // still playing
        Step(fx, 200);
        Assert.AreSame(fx.Stand, fx.Now); // back to stand
        // the server says move while the attack still plays on this side: the attack finishes, then it moves
        fx.Act(new SummonActEvent(1, 400, 200, false, (byte)SummonMode.Attack));
        Step(fx, 1000);
        fx.Act(new SummonActEvent(1, 500, 200, true, (byte)SummonMode.Move));
        Assert.AreSame(fx.Attack, fx.Now);
        Step(fx, 900);
        Assert.AreSame(fx.Move, fx.Now);
    }

    // An attack that is told while the last one still plays starts again from frame 0 (the server attacks again as soon as it is free, so this is the normal case).
    [TestMethod]
    public void AttackToldDuringAnAttack_PlaysAgainFromFrame0()
    {
        var fx = Start(600_000);
        Step(fx, 1300);
        fx.Act(new SummonActEvent(1, 400, 200, true, (byte)SummonMode.Attack));
        Step(fx, 1500);
        Assert.AreSame(fx.Attack, fx.Now);
        Assert.IsTrue(fx.Frame >= 10);
        fx.Act(new SummonActEvent(1, 400, 200, true, (byte)SummonMode.Attack));
        Assert.AreEqual((0, 0f), (fx.Frame, fx.Timer));
        Step(fx, 1700);
        Assert.AreSame(fx.Attack, fx.Now); // the new attack plays its whole 1.8 s
    }

    // Elemental Fury's storm: Fury cuts the summoned art that still plays and plays attack2 from frame 0, then loops the frames 27 to the last until FuryEnd comes.
    // FuryEnd plays the last art once; a stand act while it plays does not cut it; when it is over, Ifrit goes back to stand.
    [TestMethod]
    public void Fury_CutsSummoned_LoopsFromRepeat_ThenFuryEndPlaysOnceAndGoesBackToStand()
    {
        var fx = Start(600_000);
        Step(fx, 420 + 300); // 300 ms into summoned
        Assert.AreSame(fx.Summoned, fx.Now);
        fx.Act(new SummonActEvent(1, 100, 200, true, (byte)SummonMode.Fury));
        Assert.AreSame(fx.Fury, fx.Now);
        Assert.AreEqual(0, fx.Frame);
        Step(fx, 27 * 90 + 100); // past the first 27 frames
        Assert.AreSame(fx.Fury, fx.Now);
        Assert.IsTrue(fx.Frame is >= 27 and <= 42, $"frame {fx.Frame}");
        for (int i = 0; i < 10; i++) // 4.5 s more: it never leaves the loop frames
        {
            Step(fx, 450);
            Assert.AreSame(fx.Fury, fx.Now);
            Assert.IsTrue(fx.Frame is >= 27 and <= 42, $"frame {fx.Frame}");
        }
        fx.Act(new SummonActEvent(1, 100, 200, true, (byte)SummonMode.FuryEnd));
        Assert.AreSame(fx.FuryEnd, fx.Now);
        Assert.AreEqual(0, fx.Frame);
        Step(fx, 1000);
        fx.Act(new SummonActEvent(1, 100, 200, true, (byte)SummonMode.Stand));
        Assert.AreSame(fx.FuryEnd, fx.Now); // the last art goes on to its end
        Step(fx, 400); // 15 x 90 = 1350 ms
        Assert.AreSame(fx.Stand, fx.Now);
    }

    // In the last 800 ms (the length of die) die plays and holds its last frame; when the time is over the node is dead. An act does not cut die.
    [TestMethod]
    public void Die_PlaysInTheLastPartOfTheTime_ThenTheNodeIsDead()
    {
        var fx = Start(3000);
        Step(fx, 420 + 2000); // 1000 ms of life left
        Assert.AreNotSame(fx.Die, fx.Now);
        Step(fx, 250); // 750 ms left: die has run since 800 ms left
        Assert.AreSame(fx.Die, fx.Now);
        fx.Act(new SummonActEvent(1, 100, 200, true, (byte)SummonMode.Attack));
        Assert.AreSame(fx.Die, fx.Now);
        Step(fx, 700); // 50 ms left
        Assert.AreEqual(fx.Die.Frames.Count - 1, fx.Frame); // holds the last frame
        Assert.IsFalse(fx.Owner.Dead);
        Step(fx, 100);
        Assert.IsTrue(fx.Owner.Dead);
    }
}
