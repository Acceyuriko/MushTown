using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The effect pools (SkillEffects): the nodes it takes enter the end of the world node and the list; a dead one is collected back into its pool; DropAll empties every pool and leaves the other nodes of the world alone.
// No graphics: the art is dummy lists, the world is a bare node.
[TestClass]
public class SkillEffectsTests
{
    private const int Ball = 1_234_567; // a skill id the registry does not know: a plain ball with a straight flight
    private const int Wall = WzSkillData.Ignite; // the zone that is made of three flame loops: the art it needs is small

    private static WzArt Art(int frames = 2) => new()
    {
        Frames = Enumerable.Range(0, frames).Select(i => $"f{i}").ToList(),
        Origins = Enumerable.Range(0, frames).Select(_ => new[] { 0, 0 }).ToArray(),
        Delays = Enumerable.Repeat(100, frames).ToArray(),
    };

    private static WzSkillData BallSkill()
    {
        var wz = new WzSkillData { SkillId = Ball, BallFrames = Art().Frames, SpecialFrames = Art().Frames, HitFrames = Art().Frames };
        wz.Art["ball"] = Art();
        wz.Art["special"] = Art();
        wz.Art["hit"] = Art();
        foreach (var key in new[] { "firstImpactMin", "firstImpactMax", "secondImpactMin", "secondImpactMax", "angleMin", "angleMax", "startDelayMin" }) wz.Info[key] = key.StartsWith("second") ? "1" : key.StartsWith("first") ? "10" : "0";
        return wz;
    }

    private static WzSkillData WallSkill()
    {
        var wz = new WzSkillData { SkillId = Wall };
        for (int i = 0; i < WzSkillData.ZoneTiles; i++) wz.Art[WzSkillData.GroundTile(i)] = Art();
        return wz;
    }

    private static WzSkillData IfritSkill()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.Ifrit };
        foreach (var key in new[] { "summoned", "stand", "move", "attack1", "die", "attack2", "attack2Special" }) wz.Art[key] = Art();
        wz.Info["repeat"] = "1";
        return wz;
    }

    private static WzSkillData HazeSkill()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.FlameHaze };
        for (int g = 0; g < WzSkillData.FlameHazeGroups; g++) wz.Art[$"special{g}"] = Art();
        return wz;
    }

    // Mana Wave with its slow-fall child: the three special lists the end effect plays.
    private static WzSkillData ManaWaveSkill()
    {
        var floatSkill = new WzSkillData { SkillId = WzSkillData.ManaWaveFloat };
        for (int i = 0; i < WzSkillData.FloatLists; i++)
            floatSkill.Art[$"special{i}"] = new WzArt { Frames = new List<string> { $"fs{i}" }, Origins = new[] { new[] { i, 10 } }, Delays = new[] { 100 } };
        return new WzSkillData { SkillId = WzSkillData.ManaWave, Children = { floatSkill } };
    }

    // The world has two nodes of its own first (the player, a mob): the effects go after them.
    private static (SkillEffects Fx, GameObject World, GameObject[] Own) Make()
    {
        var world = new GameObject();
        var own = new[] { new GameObject(), new GameObject() };
        foreach (var o in own) world.AddChild(o);
        var skills = new Dictionary<int, WzSkillData> { [Ball] = BallSkill(), [Wall] = WallSkill(), [WzSkillData.Ifrit] = IfritSkill(), [WzSkillData.FlameHaze] = HazeSkill(), [WzSkillData.ManaWave] = ManaWaveSkill() };
        return (new SkillEffects(world, skills, new Dictionary<int, MobArt>(), new TextureCache(null), new Random(1)), world, own);
    }

    private static ZoneEvent Zone(int uid, float left = 0, bool gone = false) => new(uid, Wall, 1, left, left + 200, 100, 60000, 0, gone);

    private static SummonEvent Summon(int uid, bool gone = false) => new(uid, WzSkillData.Ifrit, 1, 100, 200, 600_000, 0, gone, 3);

    // One live node in every pool, and a perched orb and a crystal.
    private static void FillEveryPool(SkillEffects fx)
    {
        fx.TakeFx();
        var ball = fx.TakeBall(Ball);
        fx.SpawnPerches(new OrbSpawnEvent(Ball, 1, new[] { new OrbSpawnEvent.Spawn(5, 10, 20, 0, 60000) }));
        fx.StartZone(Zone(1));
        fx.StartSummon(Summon(1));
        fx.StartHaze(HazeSkill(), 100, 300, 40, 120);
        fx.TakeRope(50, 300, 100);
        fx.StandCrystal(9, ball);
    }

    private static bool AllEmpty(SkillEffects fx) =>
        fx.Fx.Count == 0 && fx.Balls.Count == 0 && fx.Zones.Count == 0 && fx.Summons.Count == 0 && fx.Haze.Count == 0 && fx.Ropes.Count == 0 && fx.Perched.Count == 0;

    // A taken node is a child of the world, after the world's own nodes and in the order of the takes, and it is in the list.
    [TestMethod]
    public void TakeFx_EntersTheEndOfTheWorldAndTheList_InTheOrderOfTheTakes()
    {
        var (fx, world, own) = Make();
        var a = fx.TakeFx();
        var b = fx.TakeFx();
        CollectionAssert.AreEqual(new[] { own[0], own[1], a.Owner, b.Owner }, world.Children.ToArray());
        CollectionAssert.AreEqual(new[] { a, b }, fx.Fx.ToArray());
    }

    // A dead node goes out of the world and the list into its pool; the next take brings the same node back, clean.
    [TestMethod]
    public void CollectDead_TakesOnlyTheDeadOnes_AndTheNextTakeReusesThem()
    {
        var (fx, world, own) = Make();
        var a = fx.TakeFx();
        var b = fx.TakeFx();
        var c = fx.TakeFx();
        b.Owner.Dead = true;
        b.Frame = 3;
        fx.CollectDead();
        CollectionAssert.AreEqual(new[] { a, c }, fx.Fx.ToArray());
        CollectionAssert.AreEqual(new[] { own[0], own[1], a.Owner, c.Owner }, world.Children.ToArray());
        var again = fx.TakeFx();
        Assert.AreSame(b, again);
        Assert.AreEqual(0, again.Frame);
        Assert.IsFalse(again.Owner.Dead);
        Assert.AreSame(again.Owner, world.Children[^1]);
    }

    // Each of the six pools of the sweep: its dead node leaves the world and the list, its live one stays.
    [TestMethod]
    public void CollectDead_SweepsEverySweptPool()
    {
        var (fx, world, _) = Make();
        for (int i = 1; i <= 2; i++) // two nodes in each swept pool: the first of each dies
        {
            fx.TakeFx(); fx.TakeBall(Ball); fx.StartZone(Zone(i, i * 300)); fx.StartSummon(Summon(i)); fx.StartHaze(HazeSkill(), 100, 300, 40, 120); fx.TakeRope(80, 300, 100);
        }
        int before = world.Children.Count;
        fx.Fx[0].Owner.Dead = true;
        fx.Balls[0].Owner.Dead = true;
        fx.Zones[0].Owner.Dead = true;
        fx.Summons[0].Owner.Dead = true;
        fx.Haze[0].Owner.Dead = true;
        fx.Ropes[0].Owner.Dead = true;
        fx.CollectDead();
        Assert.AreEqual(before - 6, world.Children.Count);
        Assert.AreEqual(1, fx.Fx.Count);
        Assert.AreEqual(1, fx.Balls.Count);
        Assert.AreEqual(1, fx.Zones.Count);
        Assert.AreEqual(1, fx.Summons.Count);
        Assert.AreEqual(1, fx.Haze.Count);
        Assert.AreEqual(1, fx.Ropes.Count);
        Assert.AreEqual(2, fx.Zones[0].Uid);
        Assert.AreEqual(2, fx.Summons[0].Uid);
        Assert.AreEqual(12 + 2 - 6, world.Children.Count);
    }

    // The map goes: every pool is empty, the orbs and the crystals too, and the world keeps its own nodes in their order.
    [TestMethod]
    public void DropAll_EmptiesEveryPool_AndLeavesTheOtherNodesInOrder()
    {
        var (fx, world, own) = Make();
        FillEveryPool(fx);
        Assert.IsFalse(AllEmpty(fx));
        Assert.AreEqual(2 + 7, world.Children.Count); // the two own nodes and one node in each of the six pools and the perched orb
        fx.DropAll();
        Assert.IsTrue(AllEmpty(fx));
        Assert.IsFalse(fx.TakeCrystal(9, out _)); // the crystal is forgotten too
        CollectionAssert.AreEqual(own, world.Children.ToArray());
        var again = fx.TakeFx(); // the dropped nodes are in the pool: no new node is made
        Assert.AreSame(world.Children[^1], again.Owner);
        Assert.AreEqual(3, world.Children.Count);
    }

    // The same summon told twice (the broadcast and the entry list) keeps the look that is up; a different one is a second look.
    [TestMethod]
    public void StartSummon_TheSameUid_KeepsTheOldOne()
    {
        var (fx, world, _) = Make();
        fx.StartSummon(Summon(7));
        var first = fx.Summons[0];
        int children = world.Children.Count;
        fx.StartSummon(Summon(7));
        Assert.AreEqual(1, fx.Summons.Count);
        Assert.AreSame(first, fx.Summons[0]);
        Assert.AreEqual(children, world.Children.Count);
        fx.StartSummon(Summon(8));
        Assert.AreEqual(2, fx.Summons.Count);
    }

    [TestMethod]
    public void RemoveSummon_LeavesTheWorldAndTheList_AndComesBackFromThePool()
    {
        var (fx, world, own) = Make();
        fx.StartSummon(Summon(7));
        var s = fx.Summons[0];
        fx.RemoveSummon(s);
        Assert.AreEqual(0, fx.Summons.Count);
        CollectionAssert.AreEqual(own, world.Children.ToArray());
        fx.StartSummon(Summon(9));
        Assert.AreSame(s, fx.Summons[0]);
        Assert.AreEqual(9, s.Uid);
    }

    // A zone event with the id of a zone that runs replaces it (one zone node, the new look); Gone takes it away.
    [TestMethod]
    public void StartZone_TheSameUid_Replaces_AndGoneTakesItAway()
    {
        var (fx, world, own) = Make();
        fx.StartZone(Zone(4, 0));
        float x0 = fx.Zones[0].X[0];
        fx.StartZone(Zone(4, 500));
        Assert.AreEqual(1, fx.Zones.Count);
        Assert.AreEqual(3, world.Children.Count);
        Assert.IsTrue(fx.Zones[0].X[0] > x0 + 400, "the look is the new box's");
        fx.StartZone(Zone(5, 900));
        Assert.AreEqual(2, fx.Zones.Count);
        fx.StartZone(Zone(4, gone: true));
        Assert.AreEqual(1, fx.Zones.Count);
        Assert.AreEqual(5, fx.Zones[0].Uid);
        fx.StartZone(Zone(5, gone: true));
        CollectionAssert.AreEqual(own, world.Children.ToArray());
    }

    // Orbs that come up wait in Perched, each one a ball node; the ones that went or ran out are forgotten at the next orb spawn.
    [TestMethod]
    public void SpawnPerches_ParksOneBallPerOrb_AndForgetsTheDeadOnes()
    {
        var (fx, _, _) = Make();
        fx.SpawnPerches(new OrbSpawnEvent(Ball, 1, new[] { new OrbSpawnEvent.Spawn(5, 10, 20, 0, 60000), new OrbSpawnEvent.Spawn(6, 30, 20, 0, 60000) }));
        CollectionAssert.AreEquivalent(new[] { 5, 6 }, fx.Perched.Keys.ToArray());
        Assert.AreEqual(2, fx.Balls.Count);
        Assert.IsTrue(fx.Perched[5].Flight!.Parked);
        fx.Perched[5].Owner.Dead = true;
        fx.SpawnPerches(new OrbSpawnEvent(Ball, 1, new[] { new OrbSpawnEvent.Spawn(7, 50, 20, 0, 60000) }));
        CollectionAssert.AreEquivalent(new[] { 6, 7 }, fx.Perched.Keys.ToArray());
    }

    // An OrbEvent with the id of a parked orb sets that very ball going (no new ball); an orb with no parked one is a new ball.
    [TestMethod]
    public void SpawnOrbs_SetsTheParkedBallGoing_AndMakesANewOneWhenNoneWaits()
    {
        var (fx, _, _) = Make();
        fx.SpawnPerches(new OrbSpawnEvent(Ball, 1, new[] { new OrbSpawnEvent.Spawn(5, 10, 20, 0, 60000) }));
        var parked = fx.Perched[5];
        fx.SpawnOrbs(new OrbEvent(Ball, 1, new[] { new OrbEvent.Orb(10, 20, 210, 20, 1, 0, Id: 5), new OrbEvent.Orb(0, 0, 100, 0, 1, 0) }));
        Assert.AreEqual(0, fx.Perched.Count);
        Assert.AreEqual(2, fx.Balls.Count);
        Assert.AreSame(parked, fx.Balls[0]);
        Assert.IsFalse(parked.Flight!.Parked);
        Assert.AreEqual(210f, parked.Flight.ToX);
        Assert.AreNotSame(parked, fx.Balls[1]);
    }

    [TestMethod]
    public void TakeRope_EntersTheWorldAndTheList_AndDropAllTakesItAway()
    {
        var (fx, world, own) = Make();
        var r = fx.TakeRope(50, 300, 100);
        Assert.AreSame(r, fx.Ropes[0]);
        Assert.AreSame(r.Owner, world.Children[^1]);
        Assert.AreEqual(300f, r.StartY);
        fx.DropAll();
        CollectionAssert.AreEqual(own, world.Children.ToArray());
    }

    [TestMethod]
    public void StandCrystal_AndTakeCrystal_KeepTheNodeByTheServersNumber()
    {
        var (fx, _, _) = Make();
        var stand = fx.TakeFx();
        fx.StandCrystal(9, stand);
        Assert.IsTrue(fx.TakeCrystal(9, out var got));
        Assert.AreSame(stand, got);
        Assert.IsFalse(fx.TakeCrystal(9, out _));
    }

    // The end of a slow fall: the three special lists of the float child each plant one node where the actor is, facing the same way,
    // with that list's own origin and delay.
    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PlantFloatEnd_PlantsTheThreeListsAtTheActor(bool facingRight)
    {
        var (fx, _, _) = Make();
        fx.PlantFloatEnd(12, 34, facingRight);
        Assert.AreEqual(WzSkillData.FloatLists, fx.Fx.Count);
        for (int i = 0; i < WzSkillData.FloatLists; i++)
        {
            var f = fx.Fx[i];
            CollectionAssert.AreEqual(new[] { $"fs{i}" }, f.Frames);
            Assert.AreEqual((12f, 34f), (f.X, f.Y));
            Assert.AreEqual(facingRight, f.FacingRight);
            CollectionAssert.AreEqual(new[] { i, 10 }, f.Origins![0]); // the WZ origin of this list (ManaWaveSkill)
            CollectionAssert.AreEqual(new[] { 100 }, f.Delays); // the WZ delay of this list (ManaWaveSkill)
        }
    }

    // The art of a ball and a special is the skill's own lists; every other name is the hit list.
    [TestMethod]
    public void ArtFrames_PicksTheListOfTheArt()
    {
        var wz = BallSkill();
        wz.BallFrames = new List<string> { "b" };
        wz.SpecialFrames = new List<string> { "s" };
        wz.HitFrames = new List<string> { "h" };
        wz.Art["pre"] = new WzArt { Frames = new List<string> { "p" } };
        Assert.AreEqual("b", SkillEffects.ArtFrames(wz, "ball")[0]);
        Assert.AreEqual("s", SkillEffects.ArtFrames(wz, "special")[0]);
        Assert.AreEqual("p", SkillEffects.ArtFrames(wz, "pre")[0]);
        Assert.AreEqual("h", SkillEffects.ArtFrames(wz, "hit")[0]);
    }
}
