using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Ifrit is a summon of the caster with no pools. A fire cast of the same caster (Flame Sweep) looks for the caster's Creeping Toxin pools to blow up (ToxinPools.Detonate); it must pass over
// Ifrit. It once read Ifrit's missing zone, threw inside the tick, and the server's tick loop (a task nobody awaits) died: no mob, no summon moved after that (T-20261129203343).
public partial class FirePoisonCombatTests
{
    // Ifrit up, then one Flame Sweep: the tick that judges the sweep does not throw, and the mobs keep moving and Ifrit keeps acting for the next 30 s.
    [TestMethod]
    public void Ifrit_ThenFlameSweep_TickKeepsRunning_MobsAndIfritKeepMoving()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        var world = IfritWorld(assets, (50, 100), (100, 100), (-200, 100));
        CastIfrit(world);
        IfritRun(world, 2000, 0);
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Sweep, 200, 1);
        int moves = 0, acts = 0;
        for (int i = 0; i < 300; i++)
        {
            moves += world.Tick(100, PlayerAt(i < 150 ? 0 : 600)).Moves.Count;
            acts += world.TakeSummonActs().Count;
        }
        Assert.IsTrue(moves > 0, "the mobs move after the sweep");
        Assert.IsTrue(acts > 0, "Ifrit still follows and attacks after the sweep");
    }

    // Over the wire: after Ifrit and one Flame Sweep the server's tick loop still runs: the mob moves keep coming (they stopped for good when the tick threw).
    [TestMethod]
    public void Loopback_IfritThenFlameSweep_ServerKeepsTicking()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddWzSkill(FlameSweepData());
        assets.AddMap(9, """[{"MobId":100000,"X":100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 96);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 96);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        WaitSpawn(a);
        a.SendSkillCast(Ifrit, 150);
        WaitSummon(a);
        a.SendSkillCast(Sweep, 200);
        Thread.Sleep(1500); // the sweep judges at its attack frame, in a tick
        while (a.TryTakeMove(out _)) { }
        bool moved = false;
        for (int i = 0; i < 300 && !moved; i++)
        {
            moved = a.TryTakeMove(out _);
            if (!moved) Thread.Sleep(10);
        }
        Assert.IsTrue(moved, "mobs still move after the sweep");
    }

    // The player dies (the client tells the server, which cancels the summons of that player): Ifrit and the Creeping Toxin totem both go with a gone event each, another player's summon stays,
    // and nothing brings them back when the player lives again (a new cast is the only way).
    [TestMethod]
    public void Death_TakesTheSummonsOfThatPlayer_NothingBringsThemBack()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ToxinData());
        var world = IfritWorld(assets);
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Toxin, 100, 1);
        CastIfrit(world);
        CastIfrit(world, attacker: 2);
        world.TakeSummons();
        world.CancelSummons(1); // what the server does on Died
        Assert.AreEqual(2, world.TakeSummons().Count(e => e.Gone));
        Assert.AreEqual(2, world.SummonsOn(7).Single().Attacker);
        IfritRun(world, 3000, 0); // the player lives again and stands there: nothing comes back
        Assert.AreEqual(0, world.SummonsOn(7).Count(s => s.Attacker == 1));
    }

    // Over the wire: when a player dies, the others see its Ifrit go (the gone event of the same summon).
    [TestMethod]
    public void Loopback_Death_OthersSeeTheSummonGo()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddMap(9, "[]", Floor);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 97);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 97);
        b.Connect("127.0.0.1", Net.Port + 97);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        a.SendSkillCast(Ifrit, 150);
        var up = WaitSummon(b);
        a.SendDied();
        var gone = WaitSummon(b);
        Assert.AreEqual((up.Uid, true), (gone.Uid, gone.Gone));
        SummonEvent atA;
        do atA = WaitSummon(a); while (!atA.Gone); // the owner's own client is told too
        Assert.AreEqual(up.Uid, atA.Uid);
    }

    // The same with Creeping Toxin's totem up as well: the sweep still blows its ripe pools up (only the totem has pools), and Ifrit is not touched.
    [TestMethod]
    public void Ifrit_AndToxinTotem_FlameSweepStillBlowsThePoolsUp()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        assets.AddWzSkill(ToxinData());
        var world = IfritWorld(assets);
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Toxin, 100, 1);
        CastIfrit(world);
        IfritRun(world, 6000, 0); // the pools are ripe
        world.TakePoolBlasts();
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Sweep, 200, 1);
        IfritRun(world, 1000, 0);
        Assert.IsTrue(world.TakePoolBlasts().Count > 0, "the sweep blew a pool up");
        Assert.AreEqual(2, world.SummonsOn(7).Count);
    }
}
