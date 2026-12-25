using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Fire/Poison 4th job active Ifrit (212.img 2121005, ticket T-20261119195820): a summon that follows its caster, attacks the mobs near it by itself (3 hits on at most 3 mobs, a DoT on each
// that lives) and goes when its time is over; a recast takes the old one away; its mastery replaces Spell Mastery's (the highest of the line counts). Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    private const int Ifrit = WzSkillData.Ifrit;

    // Ifrit as 212.img writes it at level 30 (the max): 600 s (100+50*d(x/3)), 150% a hit (90+2*x), a DoT of 140% (50+3*x) every 1 s for 2 s, 3 hits on 3 mobs, mastery 70 (55+u(x/2)),
    // the box lt(-300,-150) rb(0,30), the attack lands 1080 ms into attack1 (18 frames of 100 ms), it comes up 420 ms after the cast and plays summoned (8 frames of 100 ms) first.
    private static WzSkillData IfritData(string time = "100+50*d(x/3)")
    {
        var data = new WzSkillData { SkillId = Ifrit, MaxLevel = 30, Kind = WzSkillData.KindActive, ElemAttr = "f", Name = "Ifrit" };
        data.Common["mpCon"] = SkillFormula.Levels("30+3*x", 30);
        data.Common["time"] = SkillFormula.Levels(time, 30);
        data.Common["damage"] = SkillFormula.Levels("90+2*x", 30);
        data.Common["mastery"] = SkillFormula.Levels("55+u(x/2)", 30);
        data.Common["dot"] = SkillFormula.Levels("50+3*x", 30);
        data.Common["dotInterval"] = SkillFormula.Levels("1", 30);
        data.Common["dotTime"] = SkillFormula.Levels("2", 30);
        data.Common["attackCount"] = SkillFormula.Levels("3", 30);
        data.Common["mobCount"] = SkillFormula.Levels("3", 30);
        data.Vectors["lt"] = new[] { -300, -150 };
        data.Vectors["rb"] = new[] { 0, 30 };
        data.Info["attackAfter"] = "1080";
        data.Info["createDelay"] = "420";
        data.Info["showFromTheOrigin"] = "1";
        data.Art["summoned"] = new WzArt { Delays = Enumerable.Repeat(100, 8).ToArray() };
        data.Art["attack1"] = new WzArt { Delays = Enumerable.Repeat(100, 18).ToArray() };
        data.Art["move"] = new WzArt { Delays = Enumerable.Repeat(100, 8).ToArray() }; // a WZ move list: this summon follows its owner (WzSkillData.Follows)
        return data;
    }

    // Runs the world ms in ticks of 100 with player 1 at (playerX, 100). Returns every hit that landed and every act that was told.
    private static (List<MobWorld.Hit> hits, List<SummonActEvent> acts) IfritRun(MobWorld world, int ms, float playerX)
    {
        var hits = new List<MobWorld.Hit>();
        var acts = new List<SummonActEvent>();
        for (int t = 0; t < ms; t += 100)
        {
            hits.AddRange(world.Tick(100, PlayerAt(playerX)).Strikes.Select(s => s.hit));
            acts.AddRange(world.TakeSummonActs());
        }
        return (hits, acts);
    }

    private static MobWorld IfritWorld(TempAssets assets, params (int x, int y)[] mobs)
    {
        assets.AddWzSkill(IfritData());
        assets.AddWzSkill(IgniteData());
        assets.AddWzSkill(MeteorPassiveData());
        return World(assets, mobs);
    }

    private static void CastIfrit(MobWorld world, Build? build = null, int attacker = 1) =>
        world.SkillStrike(7, 0, 100, true, new Random(1), build ?? Mage, Ifrit, 150, attacker);

    // The WZ numbers at level 30: 600 s, 150%, a DoT of 140% every 1 s for 2 s, mastery 70, 3 hits on 3 mobs.
    [TestMethod]
    public void Ifrit_NumbersFromTheFormulas()
    {
        var data = IfritData();
        Assert.AreEqual((600.0, 150.0, 140.0, 70.0), (data.Value("time", 30), data.Value("damage", 30), data.Value("dot", 30), data.Value("mastery", 30)));
        Assert.AreEqual((1.0, 2.0, 3.0, 3.0), (data.Value("dotInterval", 30), data.Value("dotTime", 30), data.Value("attackCount", 30), data.Value("mobCount", 30)));
        Assert.IsTrue(SkillRegistry.Default.Find(Ifrit)!.Traits.HasFlag(SkillTraits.AttackSummon));
    }

    // WZ info/showFromTheOrigin = 1 puts the cast art where the summon comes up: a summon that follows comes up 60 px behind the caster (the way he faces), the totem in front of him
    // (ToxinPoolLayout.TotemX); a skill without the field draws its art at the caster (the client reads ShowsAtSummon, nothing else).
    [TestMethod]
    public void ShowFromTheOrigin_Field_DecidesWhereTheCastArtComesUp()
    {
        var ifrit = IfritData();
        Assert.IsTrue(ifrit.ShowsAtSummon && ifrit.Follows);
        Assert.AreEqual(40f, ifrit.SummonX(100, true));
        Assert.AreEqual(160f, ifrit.SummonX(100, false));
        var toxin = ToxinData();
        Assert.IsFalse(toxin.ShowsAtSummon);
        Assert.AreEqual(ToxinPoolLayout.TotemX(100, true), toxin.SummonX(100, true));
        ifrit.Info.Remove("showFromTheOrigin");
        Assert.IsFalse(ifrit.ShowsAtSummon);
    }

    // The cast makes no hit. The summon comes up 420 ms later (WZ createDelay) 60 px behind the caster for the whole time (600 s), and every client is told which way it faces.
    [TestMethod]
    public void Ifrit_Cast_ComesUpBehindTheCaster_ForWzTime()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets);
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Ifrit, 150, 1).Count);
        var e = world.TakeSummons().Single();
        Assert.AreEqual((Ifrit, 7, -60f, 100f, 600_000, 420, false), (e.Skill, e.Map, e.X, e.Y, e.LifeMs, e.DelayMs, e.Gone));
        var act = world.TakeSummonActs().Single();
        Assert.AreEqual((e.Uid, true, (byte)SummonMode.Stand), (act.Uid, act.FacingRight, act.Mode));
        Assert.AreEqual(e, world.SummonsOn(7).Single()); // a client that enters later gets it with the time left
    }

    // It follows the caster: with the caster 600 px away it flies after it (Move acts, 300 px/s) and stands once it is within 70 px (Stand act at the end).
    [TestMethod]
    public void Ifrit_FollowsTheCaster_AndStandsWhenClose()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets);
        CastIfrit(world);
        world.TakeSummonActs();
        var (_, acts) = IfritRun(world, 4000, 600);
        Assert.IsTrue(acts.Any(a => a.Mode == (byte)SummonMode.Move && a.FacingRight));
        var last = acts[^1];
        Assert.AreEqual((byte)SummonMode.Stand, last.Mode);
        Assert.AreEqual(600 - SummonUnit.FollowGap, last.X, 1f);
        Assert.AreEqual(100f, last.Y, 1f);
    }

    // It stands on the line of the caster's feet (the user's call, 2026-12-03: it hung above the ground): the caster goes up 160 px and Ifrit comes up with him (straight up: it is only 60 px behind him across), then he drops
    // back to the ground and Ifrit drops with him. It ends 60 px behind him at y 100, not 70 px away on the line (which left it up to 70 px above his feet).
    [TestMethod]
    public void Ifrit_StandsOnTheLineOfTheCastersFeet_AfterHeMovedUpAndDown()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets);
        CastIfrit(world);
        world.TakeSummonActs();
        var acts = new List<SummonActEvent>();
        foreach (float y in new[] { -60f, 100f })
            for (int t = 0; t < 2000; t += 100)
            {
                world.Tick(100, new() { (1, 7, 0f, y) });
                acts.AddRange(world.TakeSummonActs());
            }
        var last = acts[^1];
        Assert.AreEqual((byte)SummonMode.Stand, last.Mode);
        Assert.AreEqual((-60f, 100f), (last.X, last.Y), "60 px behind, on his line");
        Assert.IsTrue(acts.Any(a => a.Y < 0 && a.Mode == (byte)SummonMode.Move), "it went up with him");
        Assert.IsTrue(acts.Where(a => a.Mode == (byte)SummonMode.Move).All(a => a.X == -60f), "straight up and down: it was close across all the time");
    }

    // It attacks by itself: once it is up and free it hits the 3 nearest mobs of its box 3 times each (9 hits of Ifrit's), never the fourth, and each mob it hit has Ifrit's DoT, which ticks
    // every second after that. The hit has the skill's own id (the client draws its spark).
    [TestMethod]
    public void Ifrit_AttacksOnItsOwn_ThreeHitsOnThreeMobs_EachGetsTheDot()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets, (50, 100), (100, 100), (150, 100), (200, 100));
        CastIfrit(world);
        var (hits, acts) = IfritRun(world, 3600, 0);
        var attack = acts.First(a => a.Mode == (byte)SummonMode.Attack); // a second attack starts at 1800 ms after the first
        Assert.IsTrue(attack.FacingRight);
        var direct = hits.Where(h => h.Skill == Ifrit && !h.Dot).ToList();
        Assert.AreEqual(9, direct.Count);
        CollectionAssert.AreEqual(new[] { 50, 100, 150 }, UidsHit(world, direct));
        Assert.IsTrue(direct.All(h => h.Damage > 0));
        var dots = world.DotsOn(7);
        Assert.AreEqual(3, dots.Count(d => d.skill == Ifrit)); // the fourth mob has none
        Assert.IsTrue(hits.Any(h => h.Skill == Ifrit && h.Dot), "the DoT ticks");
        Assert.IsTrue(hits.Where(h => h.Skill == Ifrit && h.Dot).All(h => h.Damage > 0));
    }

    // The attack comes 1080 ms after it starts (WZ attackAfter), not before: the attack act is told first, the damage a second later.
    [TestMethod]
    public void Ifrit_DamageLandsAttackAfterMs_AfterTheAttackStarts()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets, (50, 100));
        CastIfrit(world);
        int t = 0;
        int startedAt = -1, landedAt = -1;
        for (; t < 4000 && landedAt < 0; t += 100)
        {
            var hits = world.Tick(100, PlayerAt(0)).Strikes.Select(s => s.hit).Where(h => h.Skill == Ifrit && !h.Dot).ToList();
            if (startedAt < 0 && world.TakeSummonActs().Any(a => a.Mode == (byte)SummonMode.Attack)) startedAt = t;
            if (hits.Count > 0) landedAt = t;
        }
        Assert.IsTrue(startedAt >= 0 && landedAt >= 0);
        Assert.AreEqual(1080, landedAt - startedAt, 100); // the first tick at or after attackAfter
        Assert.IsTrue(landedAt - startedAt >= 1000);
    }

    // With no mob ahead it turns and hits the one behind it; with none in the box on either side it does not attack at all.
    [TestMethod]
    public void Ifrit_TurnsToAMobBehindIt_NoMobInRange_NoAttack()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets, (-250, 100)); // 190 px behind it (it stands at -60, facing right)
        CastIfrit(world);
        var (hits, acts) = IfritRun(world, 2800, 0);
        var attack = acts.First(a => a.Mode == (byte)SummonMode.Attack);
        Assert.IsFalse(attack.FacingRight);
        Assert.IsTrue(hits.Any(h => h.Skill == Ifrit && !h.Dot));

        using var assets2 = new TempAssets();
        var far = IfritWorld(assets2, (900, 100));
        CastIfrit(far);
        var (hits2, acts2) = IfritRun(far, 3000, 0);
        Assert.IsFalse(acts2.Any(a => a.Mode == (byte)SummonMode.Attack));
        Assert.AreEqual(0, hits2.Count);
    }

    // Once it stands by a caster that does not move it tells nothing more (no Move/Stand flicker round the 70 px stop). While it flies it tells its place every tick, and the last act is Stand.
    [TestMethod]
    public void Ifrit_AtRest_TellsNoMoreActs()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets);
        CastIfrit(world);
        world.TakeSummonActs();
        var (_, flight) = IfritRun(world, 4500, 600);
        Assert.AreEqual((byte)SummonMode.Stand, flight[^1].Mode);
        Assert.AreEqual(0, IfritRun(world, 3000, 600).acts.Count);
    }

    // The time ends it: the summon is taken away (a Gone event) when its time is over and it attacks no more. A recast takes the old one away at once, so a caster has one; another
    // caster's Ifrit stays; the caster leaving takes its Ifrit away.
    [TestMethod]
    public void Ifrit_EndsWithItsTime_RecastKeepsOne_OtherCastersStay()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData("2")); // 2 s
        var world = World(assets, (50, 100));
        CastIfrit(world);
        var first = world.TakeSummons().Single();
        IfritRun(world, 2500, 0);
        var gone = world.TakeSummons().Single();
        Assert.AreEqual((first.Uid, true), (gone.Uid, gone.Gone));
        Assert.AreEqual(0, world.SummonsOn(7).Count);

        CastIfrit(world);
        var one = world.TakeSummons().Single();
        CastIfrit(world); // the same caster again
        var events = world.TakeSummons();
        Assert.AreEqual(2, events.Count);
        Assert.AreEqual((one.Uid, true), (events[0].Uid, events[0].Gone)); // the old one first
        Assert.IsFalse(events[1].Gone);
        Assert.AreEqual(1, world.SummonsOn(7).Count);

        CastIfrit(world, attacker: 2); // another player's Ifrit is another summon
        Assert.AreEqual(2, world.SummonsOn(7).Count);
        world.CancelSummons(1);
        Assert.AreEqual(1, world.SummonsOn(7).Count);
    }

    // The owner changes map: Ifrit stays (CancelSummons keeps a summon that follows when asked to, the totem is not one of those) and the tick carries it after him. The old map is told to take
    // it away, the new one gets the same summon (same uid) with the time it has left and the time it has been up (their sum is the whole 600 s), standing 60 px behind the owner, and the clients are
    // told it stands. It is the same unit: the time goes on, no new summoned wait (WaitMs 0), and the owner coming back brings it back again.
    [TestMethod]
    public void Ifrit_OwnerChangesMap_ItComesAlong_SameSummon_TimeGoesOn()
    {
        using var assets = new TempAssets();
        var world = IfritWorld(assets);
        assets.AddMap(8, "[]", Floor);
        CastIfrit(world);
        IfritRun(world, 3000, 0);
        var up = world.SummonsOn(7).Single();
        world.TakeSummons();
        world.TakeSummonActs();

        world.CancelSummons(1, keepFollowers: true); // what the server does when the State of the owner says another map
        Assert.AreEqual(0, world.TakeSummons().Count);
        var elsewhere = new List<(int id, int map, float x, float y)> { (1, 8, 500, 100) };
        world.Tick(100, elsewhere);
        var events = world.TakeSummons();
        Assert.AreEqual(2, events.Count);
        Assert.AreEqual((up.Uid, 7, true), (events[0].Uid, events[0].Map, events[0].Gone));
        var carried = events[1];
        Assert.AreEqual((up.Uid, Ifrit, 8, false, 1, 440f, 100f, 0), (carried.Uid, carried.Skill, carried.Map, carried.Gone, carried.Attacker, carried.X, carried.Y, carried.DelayMs)); // 60 px behind the owner (it faced right)
        Assert.IsTrue(carried.AgeMs > 2000, $"it has been up since 420 ms of the cast ({carried.AgeMs})");
        Assert.AreEqual(600_000, carried.LifeMs + carried.AgeMs);
        Assert.AreEqual(carried, world.SummonsOn(8).Single());
        Assert.AreEqual(0, world.SummonsOn(7).Count);
        var act = world.TakeSummonActs().Last();
        Assert.AreEqual((up.Uid, 440f, (byte)SummonMode.Stand), (act.Uid, act.X, act.Mode));

        world.Tick(1000, elsewhere);
        Assert.AreEqual(carried.LifeMs - 1000, world.SummonsOn(8).Single().LifeMs); // the time goes on, nothing starts again
    }

    // A summon that does not follow (the totem of Creeping Toxin) is still taken away when its owner changes map.
    [TestMethod]
    public void CancelSummons_KeepFollowers_TakesTheTotemAway_NotIfrit()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ToxinData());
        assets.AddWzSkill(IgniteData());
        assets.AddWzSkill(MeteorPassiveData());
        var world = IfritWorld(assets);
        CastIfrit(world);
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Toxin, 100, 1);
        Assert.AreEqual(2, world.SummonsOn(7).Count);
        world.CancelSummons(1, keepFollowers: true);
        Assert.AreEqual(Ifrit, world.SummonsOn(7).Single().Skill);
        world.CancelSummons(1); // leaving the game: everything goes
        Assert.AreEqual(0, world.SummonsOn(7).Count);
    }

    // The attack goes through ResolveWz like every WZ skill, and Ifrit does not start Ignite's wall by default (the user's view: a summon does not trigger it, 未核实). With the one switch
    // (IfritTriggersIgnite) on and a chance of 100% its hit starts the wall at the nearest mob it hit. Ifrit never rolls Meteor Shower's passive.
    [TestMethod]
    public void Ifrit_Hit_IgniteSwitch_DefaultOff_OnStartsTheWall_NeverRollsMeteor()
    {
        var fire = Mage.WithPassive(MushTown.Skills.Ignite.Prop, 100).WithPassive(MeteorPassive.Prop, 100);
        using var assets = new TempAssets();
        var world = IfritWorld(assets, (50, 100));
        CastIfrit(world, fire);
        world.TakeZones();
        IfritRun(world, 2800, 0);
        Assert.AreEqual(0, world.TakeZones().Count); // default: no wall
        Assert.AreEqual(0, world.TakeMeteorDrops().Count);

        using var assets2 = new TempAssets();
        var on = IfritWorld(assets2, (50, 100));
        on.IfritTriggersIgnite = true;
        CastIfrit(on, fire);
        on.TakeZones();
        IfritRun(on, 2800, 0);
        Assert.AreEqual(Ignite, on.TakeZones().Single().Skill);
        Assert.AreEqual(0, on.TakeMeteorDrops().Count);
    }

    // The mastery skills of the line do not add up, the highest counts (wiki Mastery, Arch Mage: Basic 25 + Spell Mastery 50, Ifrit +20~21 over it): with Ifrit's 70 the one MASTERY record is 70 (not 120),
    // without Ifrit it is Spell Mastery's 50. With the staff's 25 the total is 95% with Ifrit and 75% without.
    [TestMethod]
    public void Ifrit_Mastery_TakesTheHighestOfTheLine_NotTheSum()
    {
        var spellOnly = WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 200, 0).ToList();
        Assert.AreEqual(1, spellOnly.Count(m => m.Key == StatKey.MASTERY));
        Assert.AreEqual(50, StatAggregator.Aggregate(spellOnly).IntValue(StatKey.MASTERY));
        var table = new Dictionary<int, WzSkillData>(WzSkillTests.FirePoisonPassives()) { [Ifrit] = IfritData() };
        var mods = WzSkillStats.Modifiers(table, 200, 0).ToList();
        Assert.AreEqual(1, mods.Count(m => m.Key == StatKey.MASTERY));
        Assert.IsTrue(mods.Contains(new(StatKey.MASTERY, StatValueType.FLAT, 70, StatSource.Skill, "Ifrit")));
        Assert.AreEqual(70, StatAggregator.Aggregate(mods).IntValue(StatKey.MASTERY));
        var trained = DamageChain.Calculate(Mage with { SkillMasteryPct = 70 }, 0, 1, 0, 200); // the Build gets the key's value (GameStats)
        Assert.AreEqual(9348, trained.MinActual); // the staff's 25% + 70 = 95% of the top 9840
    }

    // Over the wire: the server owns Ifrit. Two players on one map both get the summon and the acts, and both see the hits of its attack (damage from the server's roll).
    [TestMethod]
    public void Loopback_Ifrit_BothSeeItAndItsHits_ServerDoesTheDamage()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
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
        a.SendSkillCast(Ifrit, 150);
        var seenByA = WaitSummon(a);
        var seenByB = WaitSummon(b);
        Assert.AreEqual(seenByA, seenByB);
        Assert.AreEqual(Ifrit, seenByA.Skill);
        Assert.AreEqual((byte)SummonMode.Stand, WaitSummonAct(b).Mode);
        Assert.IsTrue(WaitSkillHit(a, Ifrit).Damage > 0);
        Assert.IsTrue(WaitSkillHit(b, Ifrit).Damage > 0);
    }

    // Over the wire: a player on the other map sees Ifrit follow its owner to the new map: a gone event for the old map, then the same summon on its map with the time that is left and the time
    // it has been up. The owner's own client gets it too (a broadcast and the list of the map it entered).
    [TestMethod]
    public void Loopback_Ifrit_FollowsItsOwnerToAnotherMap_OthersSeeIt()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddMap(9, "[]", Floor);
        assets.AddMap(10, "[]", Floor);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(10, 600, 100, Net.ActStand, 0, true);
        a.SendSkillCast(Ifrit, 150);
        var first = WaitSummon(b);
        Assert.AreEqual((9, a.PlayerId), (first.Map, first.Attacker));
        Thread.Sleep(700); // it is up (420 ms) and has been up a moment
        a.SendState(10, 300, 100, Net.ActStand, 0, true);
        var gone = WaitSummon(b);
        Assert.AreEqual((first.Uid, 9, true), (gone.Uid, gone.Map, gone.Gone));
        var carried = WaitSummon(b);
        Assert.AreEqual((first.Uid, 10, false, a.PlayerId), (carried.Uid, carried.Map, carried.Gone, carried.Attacker));
        Assert.AreEqual(0, carried.DelayMs);
        Assert.IsTrue(carried.AgeMs > 0 && carried.LifeMs + carried.AgeMs == 600_000, $"the time left and the time up make the whole time ({carried.LifeMs} + {carried.AgeMs})");
        Assert.AreEqual((byte)SummonMode.Stand, WaitSummonAct(b).Mode);
        SummonEvent atA;
        do atA = WaitSummon(a); while (atA.Gone || atA.Map != 10); // the owner gets it on the new map too (skipping the cast on map 9 and the gone)
        Assert.AreEqual((first.Uid, a.PlayerId), (atA.Uid, atA.Attacker));
    }

    // A boss battle map is a world of its own in a net game (T-20261220213452): Ifrit goes into the room with its owner and out again, with the time it has left.
    [TestMethod]
    public void Loopback_Ifrit_FollowsItsOwnerIntoABossRoomAndOut()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddMap(9, "[]", Floor);
        assets.AddMap(10, "[]", Floor, bossMobId: 100000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        a.SendSkillCast(Ifrit, 150);
        var first = WaitSummon(a);
        var main = (MobWorld)typeof(GameServer).GetField("_mobs", priv)!.GetValue(server)!;
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;

        foreach (int map in new[] { 10, 9 })
        {
            Thread.Sleep(300);
            a.SendState(map, 300, 100, Net.ActStand, 0, true);
            SummonEvent carried;
            do carried = WaitSummon(a); while (carried.Gone || carried.Map != map);
            Assert.AreEqual(first.Uid, carried.Uid);
            Assert.AreEqual(600_000, carried.LifeMs + carried.AgeMs, "the time left and the time up make the whole time");
            lock (mobLock)
            {
                var world = (MobWorld)typeof(GameServer).GetMethod("WorldOf", priv)!.Invoke(server, new object[] { a.PlayerId })!;
                Assert.AreEqual(map == 10, world != main);
                Assert.AreEqual(first.Uid, world.SummonsOn(map).Single().Uid);
                if (world != main) Assert.AreEqual(0, main.SummonsOn(9).Count, "it left the world it came from");
            }
        }
    }

    private static SummonActEvent WaitSummonAct(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake<SummonActEvent>(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a summon act");
        throw new InvalidOperationException("unreachable");
    }
}
