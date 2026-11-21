using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Fire/Poison 4th job actives (212.img): Mist Eruption (a poison cast that explodes the caster's own Poison Mist zones).
// Shares the helpers of FirePoisonCombatTests and the Poison Mist data of FirePoisonZoneTests.
public partial class FirePoisonCombatTests
{
    private const int Eruption = WzSkillData.MistEruption;

    // Mist Eruption as 212.img writes it at level 30: poison, 10 segments, 12 mobs, the box lt(-500,-350) rb(500,350),
    // MP 40+10*d(x/5), damage 95+x, max 6 simultaneous mists (y), and 40% DEF ignored.
    private static WzSkillData MistEruptionData(int attackDelayMs = 420, int maxMists = 6)
    {
        var data = new WzSkillData { SkillId = Eruption, MaxLevel = 30, Kind = SkillData.KindActive, ElemAttr = "s", AttackDelayMs = attackDelayMs };
        data.Common["mpCon"] = SkillFormula.Levels("40+10*d(x/5)", 30);
        data.Common["damage"] = SkillFormula.Levels("95+x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("10", 30);
        data.Common["mobCount"] = SkillFormula.Levels("12", 30);
        data.Common["q"] = SkillFormula.Levels("2", 30);
        data.Common["y"] = SkillFormula.Levels(maxMists.ToString(), 30);
        data.Common["z"] = SkillFormula.Levels("10", 30);
        data.Common["w"] = SkillFormula.Levels("5", 30);
        data.Common["s"] = SkillFormula.Levels("5", 30);
        data.Common["updatableTime"] = SkillFormula.Levels("900", 30);
        data.Common["cooltime"] = SkillFormula.Levels("10", 30);
        data.Common["ignoreMobpdpR"] = SkillFormula.Levels("10+x", 30);
        data.Vectors["lt"] = new[] { -500, -350 };
        data.Vectors["rb"] = new[] { 500, 350 };
        return data;
    }

    // The WZ numbers at max level: MP 100, 125% a segment, 10 segments, 12 mobs, q 2, max 6 mists, 10 s cooldown, 40% IED.
    [TestMethod]
    public void MistEruption_NumbersFromTheFormulas()
    {
        var data = MistEruptionData();
        Assert.AreEqual((100.0, 125.0, 10.0, 12.0, 2.0, 6.0, 10.0, 40.0),
            (data.Value("mpCon", 30), data.Value("damage", 30), data.Value("attackCount", 30), data.Value("mobCount", 30),
             data.Value("q", 30), data.Value("y", 30), data.Value("cooltime", 30), data.Value("ignoreMobpdpR", 30)));
    }

    // An own mist explodes as soon as it has started: the cast returns nothing, the 10 segments judge at the action's attack frame (420 ms), and the
    // mist itself goes with a Gone event. The mob inside the mist takes the damage.
    [TestMethod]
    public void MistEruption_ExplodesOwnMist_DamagesItsMobs_AndSendsGone()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270);
        var start = world.TakeZones().Single();
        ZoneRun(world, 800); // waits 580 ms, then stands 220 ms: the zone has started
        Assert.AreEqual(1, world.ZonesOn(7).Count);
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125).Count);
        Assert.AreEqual(0, Ticks(world, 420).Count); // the attack frame is 420 ms: not yet judged
        var hits = Ticks(world, 100).Where(h => h.Skill == Eruption && !h.Dot).ToList();
        Assert.AreEqual(10, hits.Count); // one mob, ten segments
        Assert.AreEqual(1, hits.Count(h => h.Settle));
        var gone = world.TakeZones().Single();
        Assert.AreEqual((start.Uid, true), (gone.Uid, gone.Gone));
        Assert.AreEqual(0, world.ZonesOn(7).Count);
    }

    // Another player's mist cannot be detonated (the WZ text says so): no hit, no Gone event, the zone stays.
    [TestMethod]
    public void MistEruption_CannotBlowUpAnotherPlayersMist()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270, attacker: 4);
        world.TakeZones();
        ZoneRun(world, 2600);
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125).Count);
        Assert.AreEqual(0, Ticks(world, 600).Count(h => h.Skill == Eruption));
        Assert.AreEqual(0, world.TakeZones().Count);
        Assert.AreEqual(1, world.ZonesOn(7).Count);
    }

    // No mist at all: the skill still casts (the client pays MP and cooldown), but it judges no hit and takes no zone away.
    [TestMethod]
    public void MistEruption_NoMist_NoHits()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (100, 100));
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Eruption, 125).Count);
        Assert.AreEqual(0, Ticks(world, 1000).Count(h => h.Skill == Eruption));
        Assert.AreEqual(0, world.TakeZones().Count);
    }

    // Over the wire: A plants Poison Mist; once the server has started it, A casts Mist Eruption; both clients see the same 10 segment hits and the Gone event.
    [TestMethod]
    public void Loopback_MistEruption_ServerJudges_BothSeeTheHitsAndTheGone()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData(attackDelayMs: 0));
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 95);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 95);
        b.Connect("127.0.0.1", Net.Port + 95);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        WaitSpawn(b);
        a.SendBuild(Mage);
        a.SendSkillCast(Mist, 270);
        WaitZone(a);
        WaitZone(b);
        for (int i = 0; i < 500; i++) // the poison hit proves the zone has started
        {
            if (b.TryTakeMob(out var e) && !e.Spawn && e.Skill == Mist) break;
            Thread.Sleep(10);
        }
        a.SendSkillCast(Eruption, 125);
        List<MobEvent> EruptionHits(NetClient client)
        {
            var list = new List<MobEvent>();
            while (list.Count < 10)
            {
                var e = WaitHit(client);
                if (!e.Spawn && e.Skill == Eruption) list.Add(e);
            }
            return list;
        }
        var hits = EruptionHits(a);
        Assert.IsTrue(hits.All(h => !h.Dot && h.Damage > 0));
        var seen = EruptionHits(b);
        CollectionAssert.AreEqual(hits.Select(h => h.Damage).ToList(), seen.Select(h => h.Damage).ToList());
        Assert.IsTrue(WaitZone(a).Gone);
        Assert.IsTrue(WaitZone(b).Gone);
    }
}
