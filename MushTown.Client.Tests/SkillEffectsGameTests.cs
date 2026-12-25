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
        try
        {
            var skills = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills");
            var ball = new WzSkillData { SkillId = Ball, BallFrames = Art().Frames, SpecialFrames = new List<string> { "s0", "s1" }, HitFrames = Art().Frames };
            ball.Art["ball"] = Art();
            ball.Art["special"] = Art();
            skills[Ball] = ball;
            var chain = new WzSkillData { SkillId = WzSkillData.PoisonChain };
            foreach (var key in new[] { "crystalStart", "crystal", "crystalEnd", "crystalEnd2" }) chain.Art[key] = Art();
            skills[WzSkillData.PoisonChain] = chain;
            var haze = new WzSkillData { SkillId = WzSkillData.FlameHaze, BallFrames = Art().Frames, SpecialFrames = Art().Frames };
            haze.Art["ball"] = Art();
            haze.Art["special"] = Art();
            skills[WzSkillData.FlameHaze] = haze;
            var floatSkill = new WzSkillData { SkillId = WzSkillData.ManaWaveFloat };
            for (int i = 0; i < WzSkillData.FloatLists; i++) floatSkill.Art[$"special{i}"] = new WzArt { Frames = new List<string> { $"fs{i}" }, Origins = new[] { new[] { i, 0 } }, Delays = new[] { 100 } };
            skills[WzSkillData.ManaWave] = new WzSkillData { SkillId = WzSkillData.ManaWave, Children = { floatSkill } };
            return game;
        }
        catch { game.Dispose(); throw; }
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

    // SpawnImpacts: a ball still in the air makes nothing; an arrived one plays its special at its end point.
    [TestMethod]
    public void SpawnImpacts_ABallInTheAir_MakesNothing()
    {
        using var game = NewGame("effects-impacts-air.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        fx.SpawnBall(Ball, 10, 20, 210, 120, 0);
        fx.SpawnImpacts();
        Assert.AreEqual(0, fx.Fx.Count);
    }

    [TestMethod]
    public void SpawnImpacts_AnArrivedBall_PlaysItsSpecialAtTheEnd()
    {
        using var game = NewGame("effects-impacts.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var ball = fx.SpawnBall(Ball, 10, 20, 210, 120, 0);
        TreeUpdate.UpdateObject(ball.Owner, 5f); // far longer than the flight: it arrives
        Assert.IsTrue(ball.Flight!.Arrived);
        fx.SpawnImpacts();
        Assert.AreEqual(1, fx.Fx.Count);
        var spark = fx.Fx[0];
        Assert.AreEqual((210f, 120f), (spark.X, spark.Y));
        CollectionAssert.AreEqual(new[] { "s0", "s1" }, spark.Frames);
        Assert.IsTrue(spark.FacingRight);
    }

    // Flame Haze shows its own landing (the bursts on the mob): with no mob there, neither the bursts nor the plain special.
    [TestMethod]
    public void SpawnImpacts_AFlameHazeBallArrivedWithNoMob_PlaysNeitherTheSpecialNorTheBursts()
    {
        using var game = NewGame("effects-impacts-haze.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs").Clear();
        var ball = fx.SpawnBall(WzSkillData.FlameHaze, 10, 20, 210, 120, 0);
        TreeUpdate.UpdateObject(ball.Owner, 5f);
        Assert.IsTrue(ball.Flight!.Arrived);
        fx.SpawnImpacts();
        Assert.AreEqual(0, fx.Fx.Count); // the view answered true: the plain special was not played either
        Assert.AreEqual(0, fx.Haze.Count);
    }

    // SpawnFloatEnds: our own float ended by the Jump key (or the time limit) plays the end at the feet, facing the mover's way; a landing does not.
    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SpawnFloatEnds_Released_PlaysTheEndAtTheFeet(bool facingRight)
    {
        using var game = NewGame("effects-float-released.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var air = TestGame.Get<AirMovement>(game, "_air");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.X = 123; mover.Y = 456; mover.FacingRight = facingRight;
        mover.Input = new PlayerInput { JumpHeld = false };
        air.Float(5, 10, 10);
        air.Update(0.01f);
        Assert.AreEqual(FloatEnd.Released, air.EndedBy);
        EndBubble(game);
        TestGame.Call(game, "SpawnFloatEnds");
        Assert.AreEqual(WzSkillData.FloatLists, fx.Fx.Count);
        foreach (var f in fx.Fx)
        {
            Assert.AreEqual((123f, 456f), (f.X, f.Y));
            Assert.AreEqual(facingRight, f.FacingRight);
        }
    }

    [TestMethod]
    public void SpawnFloatEnds_TimedOut_PlaysTheEnd()
    {
        using var game = NewGame("effects-float-timeout.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var air = TestGame.Get<AirMovement>(game, "_air");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Input = new PlayerInput { JumpHeld = true };
        air.Float(0.001f, 10, 10);
        air.Update(0.01f);
        air.Update(0.01f);
        Assert.AreEqual(FloatEnd.TimedOut, air.EndedBy);
        EndBubble(game);
        TestGame.Call(game, "SpawnFloatEnds");
        Assert.AreEqual(WzSkillData.FloatLists, fx.Fx.Count);
    }

    [TestMethod]
    public void SpawnFloatEnds_Landed_DoesNotPlayTheEnd()
    {
        using var game = NewGame("effects-float-landed.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var air = TestGame.Get<AirMovement>(game, "_air");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Ground = new FootholdItem();
        air.Float(5, 10, 10);
        air.Update(0.01f); // the feet touch ground: the float ends as a landing
        Assert.AreEqual(FloatEnd.Landed, air.EndedBy);
        EndBubble(game);
        TestGame.Call(game, "SpawnFloatEnds");
        Assert.AreEqual(0, fx.Fx.Count);
    }

    // A peer has no FloatEnd reason (the pose is all it sends): its end plays only when its fly pose ended into a jump.
    [TestMethod]
    public void SpawnFloatEnds_APeer_OnlyWhenItsActionIsJump()
    {
        using var game = NewGame("effects-float-peer.png");
        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var remotes = TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes");
        var peerObj = new GameObject();
        var peer = peerObj.Add(new PeerArt(2, new Dictionary<int, AppearanceEvent>()));
        peerObj.Add(new FloatBubble());
        remotes[2] = peer;
        peer.X = 50; peer.Y = 60; peer.FacingRight = true; peer.Action = Net.ActJump;
        PeerBubbleEnded(peer);
        TestGame.Call(game, "SpawnFloatEnds");
        Assert.AreEqual(WzSkillData.FloatLists, fx.Fx.Count);
        Assert.AreEqual((50f, 60f), (fx.Fx[0].X, fx.Fx[0].Y));
        Assert.IsTrue(fx.Fx[0].FacingRight);
        peer.Action = Net.ActStand;
        PeerBubbleEnded(peer);
        TestGame.Call(game, "SpawnFloatEnds");
        Assert.AreEqual(WzSkillData.FloatLists, fx.Fx.Count); // a stand pose: no end
    }

    // The bubble's one-time end, as the actor's frame step makes it (Active on, then off).
    private static void EndBubble(MushTownGame game)
    {
        var bubble = TestGame.Get<FloatBubble>(game, "_bubble");
        bubble.Active = true;
        bubble.Active = false;
    }

    private static void PeerBubbleEnded(PeerArt peer)
    {
        peer.Bubble.Active = true;
        peer.Bubble.Active = false;
    }
}
