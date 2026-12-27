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
        var data = new WzSkillData { SkillId = Eruption, MaxLevel = 30, Kind = WzSkillData.KindActive, ElemAttr = "s", AttackDelayMs = attackDelayMs };
        data.Common["mpCon"] = SkillFormula.Levels("40+10*d(x/5)", 30);
        data.Common["damage"] = SkillFormula.Levels("95+x", 30);
        data.Common["attackCount"] = SkillFormula.Levels("10", 30);
        data.Common["mobCount"] = SkillFormula.Levels("12", 30);
        data.Common["q"] = SkillFormula.Levels("2", 30);
        data.Common["x"] = SkillFormula.Levels("270+x", 30); // the passive: Poison Mist's DoT percent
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
        Assert.AreEqual(300.0, data.Value("x", 30)); // the Mist Eruption passive raises Poison Mist's DoT to 300%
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
        var blast = world.TakeZoneBlasts().Single(); // picked and told at the cast, so the blast art winds up now
        Assert.AreEqual((Eruption, 7, 0f, 100f), (blast.Skill, blast.Map, blast.X, blast.Y)); // at the mist's middle, not the caster
        Assert.AreEqual((start.Uid, 0), (blast.Zone, blast.Index)); // the mist's uid and its one burst, 0
        Assert.AreEqual(0, Ticks(world, 420).Count); // the attack frame is 420 ms: not yet judged
        var hits = Ticks(world, 100).Where(h => h.Skill == Eruption && !h.Dot).ToList();
        Assert.AreEqual(20, hits.Count); // one mob, WZ q=2 x attackCount=10 = 20 segments
        Assert.AreEqual(1, hits.Count(h => h.Settle));
        var gone = world.TakeZones().Single();
        Assert.AreEqual((start.Uid, true), (gone.Uid, gone.Gone)); // a plain Gone now: the blast already played from the cast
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

    // Every own mist in the cast box blows up: two mists are both told at the cast (a client plays one explosion at each mist), then both go with a Gone event.
    [TestMethod]
    public void MistEruption_BlowsUpEveryOwnMist_OneBlastEach()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets);
        world.SkillStrike(7, -200, 100, true, new Random(1), Mage, Mist, 270);
        world.SkillStrike(7, 200, 100, true, new Random(2), Mage, Mist, 270);
        world.TakeZones();
        ZoneRun(world, 800); // both mists stand
        Assert.AreEqual(2, world.ZonesOn(7).Count);
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Eruption, 125).Count);
        Assert.AreEqual(2, world.TakeZoneBlasts().Count); // both mists picked and told at the cast
        Ticks(world, 520); // the attack frame and one tick: the mists go here
        var gones = world.TakeZones();
        Assert.AreEqual(2, gones.Count(z => z.Gone));
        Assert.AreEqual(0, world.ZonesOn(7).Count);
    }

    // WZ String of Mist Eruption: "If the mist explodes successfully, the cooldown of Flame Haze will reset." The leader's reading of "successfully" (2026-11-29, T-20261129152021, 未核实: the wiki does
    // not say): at least one own mist blown up AND at least one mob hit. The reset is judged on the judge tick (not at the cast) and belongs to the caster only.
    [TestMethod]
    public void MistEruption_BlastThatHitsAMob_ResetsFlameHazeCooldown_OfItsCaster()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270, attacker: 5);
        ZoneRun(world, 800); // the mist stands, with the mob in it
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125, attacker: 5);
        Assert.AreEqual(0, world.TakeCooldownResets().Count); // not at the cast: the blast has not judged yet
        Ticks(world, 520); // the attack frame and one tick: the 10 segments land
        CollectionAssert.AreEqual(new[] { (5, WzSkillData.FlameHaze) }, world.TakeCooldownResets());
        Assert.AreEqual(0, world.TakeCooldownResets().Count); // told once
    }

    // A blast of a mist with no mob in its box hits nobody: the mist is gone, but nothing resets.
    [TestMethod]
    public void MistEruption_BlastOfAnEmptyMist_ResetsNothing()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (400, 100)); // inside the cast box (500), outside the mist box (250)
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270);
        ZoneRun(world, 800);
        world.TakeZones();
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125);
        var hits = Ticks(world, 520);
        Assert.AreEqual(0, hits.Count(h => h.Skill == Eruption));
        Assert.IsTrue(world.TakeZones().Any(z => z.Gone)); // the mist did blow up
        Assert.AreEqual(0, world.TakeCooldownResets().Count);
    }

    // R2: a mist the cast picked but that is taken away before the judge tick (its caster's zones are cancelled) is skipped by the blast: no hit on the mob inside it, no second Gone
    // event for it, no cooldown reset. The client already played the blast from the cast (ZoneBlast), as for a mist that ran out.
    [TestMethod]
    public void MistEruption_MistTakenAwayBeforeTheJudgeTick_IsSkipped()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270, attacker: 5);
        ZoneRun(world, 800); // the mist stands, with the mob in it
        world.TakeZones();
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Eruption, 125, attacker: 5);
        Assert.AreEqual(1, world.TakeZoneBlasts().Count); // the mist is picked
        world.CancelZones(5); // the caster leaves the map before the judge tick
        Assert.AreEqual(1, world.TakeZones().Count(z => z.Gone)); // told once, by the cancel
        var hits = Ticks(world, 520);
        Assert.AreEqual(0, hits.Count(h => h.Skill == Eruption));
        Assert.AreEqual(0, world.TakeZones().Count); // the blast takes nothing away again
        Assert.AreEqual(0, world.TakeCooldownResets().Count);
    }

    // No mist of the caster's own (none at all, or another player's): nothing blows up, nothing resets.
    [TestMethod]
    public void MistEruption_WithNoOwnMist_ResetsNothing()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Eruption, 125, attacker: 5); // no mist at all
        Ticks(world, 520);
        world.SkillStrike(7, 0, 100, true, new Random(2), Mage, Mist, 270, attacker: 4); // another player's mist
        ZoneRun(world, 800);
        world.SkillStrike(7, 0, 100, true, new Random(3), Mage, Eruption, 125, attacker: 5);
        Ticks(world, 520);
        Assert.AreEqual(0, world.TakeCooldownResets().Count);
    }

    // The final-damage bonus by the target's DoT layers (WZ 2121003 String h: +20/45/80/125% for 2/3/4/5, capped at 5, = the DoT-layer table though the
    // text says "explosions"). Same mob and same Eruption seed, only the layer count changes: Poison Mist's own DoT is layer 1, each extra Poison Breath
    // skill id adds one. So the total damage must scale by 1.2 / 1.45 / 1.8 / 2.25 (n>=5 capped at 2.25).
    [TestMethod]
    public void MistEruption_FinalDamageRisesWithTheTargetsDotLayers()
    {
        long Damage(int extraLayers)
        {
            using var assets = new TempAssets();
            assets.AddWzSkill(MistData());
            assets.AddWzSkill(MistEruptionData());
            for (int i = 0; i < extraLayers; i++) assets.AddWzSkill(DotSkillData(2100001 + i));
            var world = World(assets, (100, 100));
            world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Mist, 270);
            world.TakeZones();
            ZoneRun(world, 800); // the mist stands: its Poison Mist DoT is one layer on the mob
            for (int i = 0; i < extraLayers; i++)
                world.SkillStrike(7, 0, 100, true, new Random(100 + i), Mage, 2100001 + i, 130); // another skill: another layer
            Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(9), Mage, Eruption, 125).Count);
            Ticks(world, 420); // the attack frame: not judged yet
            return Ticks(world, 100).Where(h => h.Skill == Eruption && !h.Dot).Sum(h => h.Damage);
        }
        long oneLayer = Damage(0);
        Assert.AreEqual(1.2, (double)Damage(1) / oneLayer, 0.02, "2 DoT layers: +20% final damage");
        Assert.AreEqual(1.45, (double)Damage(2) / oneLayer, 0.02, "3 DoT layers: +45% final damage");
        Assert.AreEqual(1.8, (double)Damage(3) / oneLayer, 0.02, "4 DoT layers: +80% final damage");
        Assert.AreEqual(2.25, (double)Damage(4) / oneLayer, 0.02, "5 DoT layers: +125% final damage");
        Assert.AreEqual(2.25, (double)Damage(5) / oneLayer, 0.02, "6 DoT layers: capped at +125%");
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
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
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
            while (list.Count < 20)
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
        var blastB = WaitZoneBlast(b);
        Assert.AreEqual(WaitZoneBlast(a), blastB); // both see the mist blow up at the same middle, told at the cast
        Assert.AreEqual(a.PlayerId, blastB.Attacker);
        Assert.IsTrue(WaitZone(a) is { Gone: true });
        Assert.IsTrue(WaitZone(b) is { Gone: true });
        Assert.AreEqual(WzSkillData.FlameHaze, WaitCooldownReset(a).Skill); // the blast hit a mob: the caster's Flame Haze is ready again (T-20261129152021)
        Assert.IsFalse(b.TryTake<CooldownResetEvent>(out _)); // only the owner is told
    }

    private static CooldownResetEvent WaitCooldownReset(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake<CooldownResetEvent>(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for the cooldown reset");
        throw new InvalidOperationException("unreachable");
    }
}
