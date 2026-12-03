using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The death rule (T-20261201203156): what follows the player (Ifrit: WzSkillData.Follows) is hidden while he is dead, its time runs on, and it is back with him; what stands on the map (Creeping Toxin's
// totem) is taken away for good. The timed buffs and the toggles are the client's own state: Fighter holds them (FighterDeathTests below), and MobWorld.SetDead is the server's side of the Died and Revived messages.
public partial class FirePoisonCombatTests
{
    // Ifrit (10 s here) is hidden at death: one gone event, no act and no hit after it, and it is not listed for a client that enters the map. Its time runs on: the revive tells everyone the summon again
    // with the time that is left and the time it has been up (the two make the 10 s), it is on the map again and attacks again.
    [TestMethod]
    public void Death_HidesIfrit_TimeRunsOn_ReviveBringsItBackWithTheTimeLeft()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData("10"));
        var world = World(assets, (-50, 100));
        CastIfrit(world);
        var up = world.TakeSummons().Single();
        IfritRun(world, 1000, 0); // up since 580 ms, its first attack has not started
        world.TakeSummons();
        world.SetDead(1, true);
        IfritRun(world, 100, 0); // 680 ms up
        var gone = world.TakeSummons().Single();
        Assert.AreEqual((up.Uid, true), (gone.Uid, gone.Gone));
        Assert.AreEqual(0, world.SummonsOn(7).Count, "a hidden Ifrit is not listed for a client that enters");
        var (hits, acts) = IfritRun(world, 3000, 0); // 3680 ms up, with a mob in its box and the owner standing there
        Assert.AreEqual(0, hits.Count + acts.Count, "no attack and no move while the owner is dead");
        Assert.AreEqual(0, world.TakeSummons().Count);
        world.SetDead(1, false);
        IfritRun(world, 100, 0);
        var back = world.TakeSummons().Single();
        Assert.AreEqual((up.Uid, false, 3780, 10_000 - 3780, 1), (back.Uid, back.Gone, back.AgeMs, back.LifeMs, back.Attacker));
        Assert.AreEqual(back, world.SummonsOn(7).Single());
        Assert.IsTrue(IfritRun(world, 3000, 0).hits.Any(h => h.Skill == Ifrit), "it attacks again");
    }

    // Ifrit's time runs out while its owner is dead: it is gone for good, the revive brings nothing.
    [TestMethod]
    public void Death_IfritThatRunsOutWhileDead_IsNotBackAtRevive()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData("2"));
        var world = World(assets);
        CastIfrit(world);
        IfritRun(world, 500, 0);
        world.SetDead(1, true);
        IfritRun(world, 3000, 0); // 2 s of life are over
        world.TakeSummons();
        world.SetDead(1, false);
        IfritRun(world, 1000, 0);
        Assert.AreEqual(0, world.TakeSummons().Count(e => !e.Gone), "nothing comes back");
        Assert.AreEqual(0, world.SummonsOn(7).Count);
    }

    // The totem is taken away for good at once (a gone event, its pools with it), Ifrit of the same player is hidden, another player's Ifrit is not touched. The revive brings back Ifrit and nothing else.
    // (This was Death_TakesTheSummonsOfThatPlayer_NothingBringsThemBack: then Ifrit went for good with the totem.)
    [TestMethod]
    public void Death_TakesTheTotemForGood_HidesIfrit_OthersStay_ReviveBringsOnlyIfritBack()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ToxinData());
        var world = IfritWorld(assets);
        world.SkillStrike(7, 0, 100, true, new Random(1), Mage, Toxin, 100, 1);
        CastIfrit(world);
        CastIfrit(world, attacker: 2);
        world.TakeSummons();
        world.SetDead(1, true);
        var totem = world.TakeSummons().Single();
        Assert.AreEqual((Toxin, true), (totem.Skill, totem.Gone), "the totem goes with the death itself");
        IfritRun(world, 100, 0);
        var hidden = world.TakeSummons().Single();
        Assert.AreEqual((Ifrit, true), (hidden.Skill, hidden.Gone));
        Assert.AreEqual(2, world.SummonsOn(7).Single().Attacker);
        world.SetDead(1, false);
        IfritRun(world, 3000, 0);
        var back = world.TakeSummons();
        Assert.AreEqual((Ifrit, false, 1), (back.Single().Skill, back.Single().Gone, back.Single().Attacker));
        Assert.AreEqual(0, world.SummonsOn(7).Count(s => s.Skill == Toxin), "the totem never comes back");
        Assert.AreEqual(2, world.SummonsOn(7).Count);
    }

    // The same two kinds seen from the traits of the WZ data: the one that has a move list follows its owner, the totem does not (the death rule reads this, never the skill id).
    [TestMethod]
    public void Death_TheKindsAreWzFollowsAndNot()
    {
        Assert.IsTrue(IfritData().Follows);
        Assert.IsFalse(ToxinData().Follows);
    }

    // Over the wire: when a player dies, the others see its Ifrit go and its totem go; when it lives again they see Ifrit up again with the time it has left (the same summon), and the totem never.
    [TestMethod]
    public void Loopback_Death_OthersSeeIfritGo_ReviveBringsItBack_TotemNever()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddWzSkill(ToxinData());
        assets.AddMap(9, "[]", Floor);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 88);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 88);
        b.Connect("127.0.0.1", Net.Port + 88);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        a.SendSkillCast(Ifrit, 150);
        var ifrit = WaitSummon(b);
        a.SendSkillCast(Toxin, 100);
        SummonEvent totem;
        do totem = WaitSummon(b); while (totem.Skill != Toxin); // b may have entered the map after the cast: then it was told about Ifrit twice (the broadcast and the list of the map)
        Assert.AreEqual((Toxin, false), (totem.Skill, totem.Gone));
        Thread.Sleep(600); // it is up and has been up a moment
        a.SendDied();
        var seen = new List<SummonEvent>();
        while (!(seen.Any(e => e.Skill == Toxin && e.Gone) && seen.Any(e => e.Skill == Ifrit && e.Gone))) seen.Add(WaitSummon(b));
        Assert.IsTrue(seen.Any(e => e.Skill == Toxin && e.Gone), "the totem is gone");
        Assert.IsTrue(seen.Any(e => e.Skill == Ifrit && e.Gone && e.Uid == ifrit.Uid), "Ifrit is gone (hidden)");
        Thread.Sleep(300); // the time runs on while dead
        a.SendRevived();
        SummonEvent back;
        do back = WaitSummon(b); while (back.Gone);
        Assert.AreEqual((Ifrit, ifrit.Uid, a.PlayerId), (back.Skill, back.Uid, back.Attacker));
        Assert.IsTrue(back.AgeMs > 300 && back.LifeMs + back.AgeMs == 600_000, $"the time left and the time up make the whole time ({back.LifeMs} + {back.AgeMs})");
        Thread.Sleep(500);
        while (b.TryTake<SummonEvent>(out var e)) Assert.IsTrue(e.Gone || e.Skill != Toxin, "the totem did not come back");
    }

    // The cash shop is unchanged: it takes Ifrit away for good (and the totem), and the player's next State brings nothing back.
    [TestMethod]
    public void Loopback_CashShop_StillTakesIfritAway_ForGood()
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IfritData());
        assets.AddMap(9, "[]", Floor);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 87);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 87);
        b.Connect("127.0.0.1", Net.Port + 87);
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        b.SendState(9, 600, 100, Net.ActStand, 0, true);
        a.SendSkillCast(Ifrit, 150);
        var up = WaitSummon(b);
        a.SendCashShop();
        SummonEvent gone;
        do gone = WaitSummon(b); while (!gone.Gone); // b may have entered the map after the cast: then it was told about Ifrit twice (the broadcast and the list of the map)
        Assert.AreEqual((up.Uid, true), (gone.Uid, gone.Gone));
        a.SendState(9, 0, 100, Net.ActStand, 0, true);
        Thread.Sleep(700);
        while (b.TryTake<SummonEvent>(out var e)) Assert.IsTrue(e.Gone, "Ifrit did not come back");
    }
}

// The timed buffs and the toggles of the character run on the Fighter clock, which the Client ticks every frame, dead or not (the toggles only while he lives: UpdateWorld): a timed buff keeps counting
// down while he is dead and has the time that is left when he lives again; one whose time ran out while he was dead is gone; a toggle that is on is still on after the dead time and has paid nothing.
[TestClass]
public class FighterDeathTests
{
    [TestMethod]
    public void TimedBuffs_CountDownWhileDead_TheShortOneIsGone_TheLongOneHasItsTimeLeft()
    {
        var f = new Fighter();
        f.TimedBuffs[1] = (60_000f, 60_000f);
        f.TimedBuffs[2] = (5_000f, 5_000f);
        for (int i = 0; i < 100; i++) f.Tick(100f); // 10 s dead: the client ticks the fighter every frame
        Assert.IsFalse(f.TimedBuffs.ContainsKey(2), "ran out while dead");
        Assert.AreEqual((50_000f, 60_000f), f.TimedBuffs[1]);
    }

    [TestMethod]
    public void Toggle_StaysOnAcrossTheDeadTime_WhenTheClientDoesNotTickIt()
    {
        var f = new Fighter();
        f.Toggles[1] = new ToggleClock { PayMs = 700, PulseMs = 400, AgeMs = 3000 };
        for (int i = 0; i < 100; i++) f.Tick(100f); // dead: UpdateWorld calls Tick, not TickToggles
        var clock = f.Toggles[1];
        Assert.AreEqual((700f, 400f, 3000f), (clock.PayMs, clock.PulseMs, clock.AgeMs), "no payment, no pulse, no aging while dead");
        Assert.AreEqual(0, f.PulsesDue.Count);
    }
}
