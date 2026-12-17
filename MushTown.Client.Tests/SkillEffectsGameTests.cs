using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// How the game uses its SkillEffects: the sweep of a frame (the landing of a ball is made before the sweep takes the ball away), Poison Chain's crystal events and the map change.
// A game without a graphics device (a shot game that is never run): the art is dummy lists.
[TestClass]
public class SkillEffectsGameTests
{
    private const int Ball = 1_234_567; // a skill id the registry does not know: a plain ball with a straight flight

    private static WzArt Art(int frames = 2) => new()
    {
        Frames = Enumerable.Range(0, frames).Select(i => $"f{i}").ToList(),
        Origins = Enumerable.Range(0, frames).Select(_ => new[] { 0, 0 }).ToArray(),
        Delays = Enumerable.Repeat(100, frames).ToArray(),
    };

    private static MushTownGame NewGame(string shotName)
    {
        var game = TestGame.Loaded(shotName, new CharaSlot { Level = 10 });
        var skills = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills");
        var ball = new WzSkillData { SkillId = Ball, BallFrames = Art().Frames, SpecialFrames = new List<string> { "s0", "s1" }, HitFrames = Art().Frames };
        ball.Art["ball"] = Art();
        ball.Art["special"] = Art();
        skills[Ball] = ball;
        var chain = new WzSkillData { SkillId = WzSkillData.PoisonChain };
        foreach (var key in new[] { "crystalStart", "crystal", "crystalEnd", "crystalEnd2" }) chain.Art[key] = Art();
        skills[WzSkillData.PoisonChain] = chain;
        return game;
    }

    // A ball that arrived this step is dead (the projectile ends its node): the landing special must be made at the end point before the sweep takes the ball away, so the explosion is there
    // in the same frame and the ball is not.
    [TestMethod]
    public void SweepAndLand_AnArrivedBall_LandsItsSpecialAtTheEnd_AndTheBallIsGone()
    {
        using var game = NewGame("effects-sweep.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var ball = fx.SpawnBall(Ball, 10, 20, 210, 120, 0);
        TreeUpdate.UpdateObject(ball.Owner, 5f); // far longer than the flight: it arrives and its node ends
        Assert.IsTrue(ball.Flight!.Arrived);
        Assert.IsTrue(ball.Owner.Dead);
        Assert.AreEqual(0, fx.Fx.Count);
        TestGame.Call(game, "SweepAndLand");
        Assert.AreEqual(0, fx.Balls.Count);
        Assert.AreEqual(1, fx.Fx.Count);
        var spark = fx.Fx[0];
        Assert.AreEqual((210f, 120f), (spark.X, spark.Y));
        CollectionAssert.AreEqual(new[] { "s0", "s1" }, spark.Frames);
        Assert.IsTrue(spark.FacingRight);
        Assert.IsFalse(spark.Owner.Dead);
    }

    // A ball in the air stays through the sweep and makes nothing.
    [TestMethod]
    public void SweepAndLand_ABallInTheAir_StaysAndMakesNothing()
    {
        using var game = NewGame("effects-sweep-air.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        fx.SpawnBall(Ball, 10, 20, 210, 120, 0);
        TestGame.Call(game, "SweepAndLand");
        Assert.AreEqual(1, fx.Balls.Count);
        Assert.AreEqual(0, fx.Fx.Count);
    }

    // A crystal that comes up (state 1) plays its start art and stands (two nodes, one of them kept by its number); state 0 takes it away: the standing node ends and the end art plays; state 2 plays the other end art.
    [TestMethod]
    public void ApplyChainCrystal_Up_StandsAndIsKept_Down_EndsItAndPlaysTheEnd()
    {
        using var game = NewGame("effects-crystal.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        int map = TestGame.Get<MapSession>(game, "_mapSession").Id;
        TestGame.Call(game, "ApplyChainCrystal", new ChainCrystalEvent(9, map, 100, 200, 1));
        Assert.AreEqual(2, fx.Fx.Count); // the start art and the stand node
        var stand = fx.Fx[1];
        Assert.IsTrue(stand.Loop);
        Assert.AreEqual(200f, stand.WaitMs); // it stands when the start art is over
        Assert.AreEqual((100f, 200f), (stand.X, stand.Y));
        Assert.IsFalse(stand.Owner.Dead);
        TestGame.Call(game, "ApplyChainCrystal", new ChainCrystalEvent(9, map, 100, 200, 0));
        Assert.IsTrue(stand.Owner.Dead); // it was kept by its number: the state 0 found it
        Assert.AreEqual(3, fx.Fx.Count); // the end art
        TestGame.Call(game, "ApplyChainCrystal", new ChainCrystalEvent(9, map, 100, 200, 0)); // one this client never saw stand: nothing
        Assert.AreEqual(3, fx.Fx.Count);
        TestGame.Call(game, "ApplyChainCrystal", new ChainCrystalEvent(10, map + 1, 100, 200, 1)); // another map's crystal is not shown
        Assert.AreEqual(3, fx.Fx.Count);
    }

    // The map goes (DropFx): our Rope Lift is cancelled first and every pool is empty, the crystals too.
    [TestMethod]
    public void DropFx_CancelsTheRopeLift_AndEmptiesEveryPool()
    {
        using var game = NewGame("effects-dropfx.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        int map = TestGame.Get<MapSession>(game, "_mapSession").Id;
        TestGame.Call(game, "ApplyChainCrystal", new ChainCrystalEvent(9, map, 100, 200, 1));
        var rope = fx.TakeRope(50, 300, 100);
        TestGame.Set(game, "_ropeLift", true);
        TestGame.Set(game, "_ropeFx", rope);
        TestGame.Call(game, "DropFx");
        Assert.IsFalse(TestGame.Get<bool>(game, "_ropeLift"));
        Assert.IsNull(typeof(MushTownGame).GetField("_ropeFx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(game));
        Assert.IsFalse(fx.TakeCrystal(9, out _));
        Assert.AreEqual(0, fx.Fx.Count);
        Assert.AreEqual(0, fx.Ropes.Count);
    }
}
