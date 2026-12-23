using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The two skill effect opacity sliders (T-20261223111659): every effect node knows whose it is, and the tint takes the slider of that owner.
[TestClass]
public class SkillEffectOpacityTests
{
    [TestMethod]
    public void TheTintTakesTheSliderOfTheOwner_AndOnlyItsAlpha()
    {
        using var game = TestGame.Loaded("skill-fx-opacity.png", new CharaSlot());
        var effects = TestGame.Get<SkillEffects>(game, "_effects");
        var solid = effects.Tint(0.9f, SkillFx.LocalActor);

        TestGame.Set(game, "_ownFxPct", 0);
        TestGame.Set(game, "_otherFxPct", 100);
        Assert.AreEqual(0, effects.Tint(1f, SkillFx.LocalActor).A);
        Assert.AreEqual(0, effects.Tint(1f, 0).A, "offline the world names me 0");
        Assert.AreEqual(255, effects.Tint(1f, 2).A);
        Assert.AreEqual(255, effects.Tint(1f, SkillFx.OtherActor).A);

        TestGame.Set(game, "_ownFxPct", 100);
        TestGame.Set(game, "_otherFxPct", 0);
        Assert.AreEqual(solid, effects.Tint(0.9f, SkillFx.LocalActor), "100%: as before");
        Assert.AreEqual(0, effects.Tint(1f, 2).A);
        Assert.AreEqual(0, effects.Tint(1f, SkillFx.OtherActor).A);

        TestGame.Set(game, "_otherFxPct", 50);
        var half = effects.Tint(1f, 2);
        Assert.AreEqual((255, 128), ((int)half.R, (int)half.A));
    }

    // A peer's cast comes in as his, whatever it shows: the layers of the cast, his rope. A pooled node taken again for my own cast is mine again.
    [TestMethod]
    public void APeersCastEffects_AreHis()
    {
        using var game = TestGame.Loaded("skill-fx-peer.png", new CharaSlot());
        var effects = TestGame.Get<SkillEffects>(game, "_effects");
        int map = TestGame.Get<MapSession>(game, "_mapSession").Id;

        TestGame.Call(game, "ApplyFx", new SkillFxEvent(2, WzSkillData.RopeLift, map, 100, 300, true, false, 100));
        Assert.IsTrue(effects.Fx.Count > 0);
        Assert.IsTrue(effects.Fx.All(f => f.Actor == 2));
        Assert.AreEqual(2, effects.Ropes.Single().Actor);

        effects.DropAll();
        Assert.AreEqual(SkillFx.LocalActor, effects.TakeFx().Actor);
        Assert.AreEqual(SkillFx.LocalActor, effects.TakeRope(100, 300, 100).Actor);
    }

    // Two players hit one mob in the same frame: each side plants its own spark (one, however many hits), so a slider at 0% does not take the other side's spark with it.
    [TestMethod]
    public void TwoPlayersHittingOneMobInOneFrame_EachHasHisOwnSpark()
    {
        using var game = TestGame.Loaded("skill-fx-spark.png", new CharaSlot());
        game.RunOneFrame();
        var effects = TestGame.Get<SkillEffects>(game, "_effects");
        const int uid = 910001;
        TestGame.Call(game, "ApplySpawnFull", uid, 8800103, 10f, 86f, 10500000000L, 10500000000L, false, "", 0);

        foreach (bool mineFirst in new[] { false, true })
        {
            effects.DropAll();
            TestGame.Call(game, "DropNumbers"); // a new frame
            TestGame.Set(game, "_ownFxPct", mineFirst ? 0 : 100);
            TestGame.Set(game, "_otherFxPct", mineFirst ? 100 : 0);
            foreach (bool mine in new[] { mineFirst, mineFirst, !mineFirst, !mineFirst })
                TestGame.Call(game, "ApplyHit", uid, 100L, 10500000000L, mine, 0L, 2001008, false, false, 0, false); // Energy Bolt has hit art

            CollectionAssert.AreEquivalent(new[] { SkillFx.LocalActor, SkillFx.OtherActor }, effects.Fx.Select(f => f.Actor).ToArray());
            var seen = effects.Fx.Single(f => effects.Tint(1f, f.Actor).A == 255);
            Assert.AreEqual(mineFirst ? SkillFx.OtherActor : SkillFx.LocalActor, seen.Actor);
        }
    }

    // The events of the world carry their caster into the nodes: balls, ground zones, waiting orbs, landing sparks, Poison Chain's crystal.
    [TestMethod]
    public void WorldEvents_GiveTheirNodesTheirCaster()
    {
        using var game = TestGame.Loaded("skill-fx-events.png", new CharaSlot());
        var effects = TestGame.Get<SkillEffects>(game, "_effects");
        int map = TestGame.Get<MapSession>(game, "_mapSession").Id;

        var events = TestGame.Get<EventRouter>(game, "_events"); // 2001008 = Energy Bolt, a skill with a ball
        events.Route(new IWorldEvent[] { new BallEvent(2001008, map, 0, 0, 100, 0, 0, 3) });
        Assert.AreEqual(3, effects.Balls.Single().Actor);
        TreeUpdate.UpdateObject(effects.Balls.Single().Owner, 5f); // the ball gets there
        effects.SpawnImpacts();
        Assert.IsTrue(effects.Fx.Any(f => f.Actor == 3), "the start art and the landing spark");
        Assert.IsTrue(effects.Fx.All(f => f.Actor == 3));

        effects.DropAll();
        events.Route(new IWorldEvent[] { new ZoneEvent(1, WzSkillData.PoisonMist, map, 0, 200, 100, 60000, 0, Attacker: 4) });
        Assert.AreEqual(4, effects.Zones.Single().Actor);

        events.Route(new IWorldEvent[] { new ChainCrystalEvent(1, map, 10, 20, 1, 5) }); // 1: it stands
        Assert.IsTrue(effects.Fx.Count > 0 && effects.Fx.All(f => f.Actor == 5));
    }
}
