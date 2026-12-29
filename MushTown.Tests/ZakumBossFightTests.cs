using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261220213446: the Chaos Zakum body fight. The altar's sacrifice brings one
// 8800102 body (56.7B, one pool) into the map; the fight's stages are: 1 opening,
// 2 = all eight arms down while the body is above 20%, 3 = the body at or below
// 20%. A stage change never resets the HP. The body's death ends the fight: no
// grave, its drop table rolls once (T-20261220213451), and the altar stays used until the room closes (one boss per room).
[TestClass]
public sealed class ZakumBossFightTests
{
    private const int Battle = 280030000;
    private const int Body = 8800102;
    private const long StatueExp = 1000; // any non-zero number
    private const long Pool = 56700000000L; // 56.7B, the exported 8800102 max HP (ZakumChaosDataTests pins it)
    private const string Flat = """[{"X1":-1000,"Y1":86,"X2":1000,"Y2":86,"Layer":0}]""";
    private const int TwentyMinutes = 20 * 60 * 1000;
    private const string Altar = """[{"Id":2111101,"Name":"boss","X":10,"Y":60,"Flip":false,"ItemId":4001017,"Count":1,"LtX":-183,"LtY":-30,"RbX":201,"RbY":88,"Frames":[{"Image":"reactor/2111101/x.png","Dx":-226,"Dy":-29,"Delay":100}]}]""";

    // The pure stage machine: thresholds, the arms rule, and that no click ever
    // touches the HP pool.
    [TestMethod]
    public void Fight_StagesFollowThe20261220Rules()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(Pool, fight.BodyHp);
        Assert.AreEqual(Pool, fight.BodyMaxHp);

        // Just above 20% nothing clicks; exactly 20% would (checked on a twin below).
        Assert.IsFalse(fight.ObserveBodyHp(Pool / 5 + 1));
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(Pool / 5 + 1, fight.BodyHp, "the fight only watches the HP, it never writes it");
    }

    // SettleArmDeaths returns true exactly on the click into stage 2 (the helper
    // above only counted; this is the real sequence: ArmDown queues the death,
    // the settle applies it after the HP sighting).
    [TestMethod]
    public void Fight_AllArmsDownAbove20_ClicksStage2()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        Assert.IsFalse(fight.ObserveBodyHp(Pool / 2)); // 50%
        for (int i = 0; i < 7; i++)
        {
            fight.ArmDown(i);
            Assert.IsFalse(fight.SettleArmDeaths(), $"arm {i + 1} of 8");
        }
        Assert.AreEqual(1, fight.Stage);
        fight.ArmDown(7);
        Assert.IsTrue(fight.SettleArmDeaths(), "the eighth down settles into stage 2");
        Assert.AreEqual(2, fight.Stage);
        Assert.AreEqual(0, fight.ArmsAlive);
        Assert.IsFalse(fight.SettleArmDeaths(), "a settle with nothing queued reports nothing");
        fight.ArmDown(7); // already down: harmless
        Assert.IsFalse(fight.SettleArmDeaths());
        Assert.AreEqual(2, fight.Stage);
        Assert.AreEqual(Pool / 2, fight.BodyHp, "the click never resets the HP");
        Assert.AreEqual(Pool, fight.BodyMaxHp);
    }

    // At or below 20% the fight is stage 3's, from stage 1 direct (no stage 2)
    // and from stage 2 alike; arms going down afterwards never rewind it.
    [TestMethod]
    public void Fight_Below20_IsStage3_FromEitherStage()
    {
        var direct = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        Assert.IsTrue(direct.ObserveBodyHp(Pool / 5), "exactly 20% is stage 3 (56.7B x 20% = 11.34B)");
        Assert.AreEqual(3, direct.Stage);
        Assert.IsFalse(direct.ObserveBodyHp(1), "stage 3 never clicks again");

        var viaArms = new BossFight(Battle, Body, 42, armsAlive: 1, Pool);
        viaArms.ArmDown(0);
        Assert.IsTrue(viaArms.SettleArmDeaths());
        Assert.AreEqual(2, viaArms.Stage);
        Assert.IsTrue(viaArms.ObserveBodyHp(Pool / 5 - 1));
        Assert.AreEqual(3, viaArms.Stage);
        Assert.AreEqual(Pool, viaArms.BodyMaxHp, "one pool for the whole fight");

        var late = new BossFight(Battle, Body, 42, armsAlive: 1, Pool);
        Assert.IsTrue(late.ObserveBodyHp(Pool / 10)); // 10%: stage 3 first
        late.ArmDown(0);
        Assert.IsFalse(late.SettleArmDeaths(), "arms down below 20% never make a stage 2");
        Assert.AreEqual(3, late.Stage);
    }

    // Stage 2's charge (pure; T-20261222220536): the first one starts at the click into stage 2, its platforms go 18 s in, it explodes 19.98 s in, and the next one
    // starts 35 s after this one did. Stage 1 has none.
    [TestMethod]
    public void Fight_Charge_TimeOrder()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 1, Pool);
        fight.TickClock(60000);
        Assert.IsFalse(fight.ChargeDue(), "stage 1 never charges");
        fight.ArmDown(0);
        Assert.IsTrue(fight.SettleArmDeaths());
        Assert.IsTrue(fight.ChargeDue(), "at once");
        Assert.IsTrue(fight.Charging && fight.PlatformsUp);
        Assert.IsFalse(fight.ChargeDue(), "once");

        fight.TickClock(BossFight.ChargePlatformsMs - 1);
        Assert.IsFalse(fight.ChargePlatformsOver());
        fight.TickClock(1);
        Assert.IsTrue(fight.ChargePlatformsOver(), "18 s: the platforms go before the explosion");
        Assert.IsFalse(fight.PlatformsUp);
        Assert.IsFalse(fight.ChargePlatformsOver(), "once");
        fight.TickClock(BossFight.ChargeMs - BossFight.ChargePlatformsMs - 1);
        Assert.IsFalse(fight.ExplosionDue());
        fight.TickClock(1);
        Assert.IsTrue(fight.ExplosionDue(), "19.98 s");
        Assert.IsFalse(fight.Charging);
        Assert.IsFalse(fight.ExplosionDue(), "once");

        fight.TickClock(BossFight.ChargeEveryMs - BossFight.ChargeMs - 1);
        Assert.IsFalse(fight.ChargeDue());
        fight.TickClock(1);
        Assert.IsTrue(fight.ChargeDue(), "35 s after the first one's start");
    }

    // Stage 3 cuts the running charge off and starts no other.
    [TestMethod]
    public void Fight_Charge_CutOffByStage3()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 1, Pool);
        fight.ArmDown(0);
        fight.SettleArmDeaths();
        Assert.IsTrue(fight.ChargeDue());
        Assert.IsTrue(fight.ObserveBodyHp(Pool / 5));
        fight.CancelCharge();
        Assert.IsFalse(fight.Charging || fight.PlatformsUp);
        fight.TickClock(60000);
        Assert.IsFalse(fight.ExplosionDue(), "no explosion");
        Assert.IsFalse(fight.ChargeDue(), "and no next charge");
    }

    // A charge brings random down arms back until two stand: they never pile up past two.
    [TestMethod]
    public void Fight_ChargeArms_NeverMoreThanTwoStand()
    {
        var fight = SlamFight();
        for (int i = 0; i < 8; i++) fight.ArmDown(i);
        fight.SettleArmDeaths();
        var rng = new Random(7);
        var first = fight.ChargeArmSlots(rng);
        Assert.AreEqual(2, first.Distinct().Count());
        foreach (int slot in first) fight.ArmRegenerated(slot, 200 + slot);
        Assert.AreEqual(0, fight.ChargeArmSlots(rng).Count, "both stand: none comes");
        fight.ArmDown(first[0]);
        var one = fight.ChargeArmSlots(rng);
        Assert.AreEqual(1, one.Count, "one was destroyed: one comes");
        Assert.AreNotEqual(first[1], one[0], "not the one that stands");

        var seen = new HashSet<int>();
        var down = SlamFight();
        for (int i = 0; i < 8; i++) down.ArmDown(i);
        for (int i = 0; i < 100; i++) seen.UnionWith(down.ChargeArmSlots(rng));
        Assert.AreEqual(8, seen.Count, "random among all eight");
    }

    // The arms a charge brought back slam by the arm part's rules (every 3.3 s from the click into stage 2; not while they shape), with no end of a part to stop at,
    // and they never clap.
    [TestMethod]
    public void Fight_ChargeArms_SlamInStage2_AndDoNotClap()
    {
        var fight = SlamFight();
        for (int i = 0; i < 8; i++) fight.ArmDown(i);
        fight.TickClock(100000); // far past the arm part's time
        fight.SettleArmDeaths();
        fight.ArmRegenerated(4, 204);
        fight.ArmRegenerated(5, 205);
        long back = fight.NowMs;
        var waves = Waves(fight, 10000);
        CollectionAssert.AreEqual(new[] { back + 3300, back + 6600, back + 9900 }, waves.Select(w => w.At).ToArray());
        Assert.IsTrue(waves.All(w => w.Uids.OrderBy(u => u).SequenceEqual(new[] { 204, 205 })), "both, whatever count is drawn");
        Assert.AreEqual(0, Claps(fight, 60000).Count);
    }

    // A settled arm death comes back RegenMs later on the fight clock. Once one
    // arm has regenerated, all eight down later never clicks stage 2 (the
    // T-20261220213447 review tightened the rule; no regen in stage 2 is pinned
    // by AllArmsDown_ClicksStage2_BodyPoolUntouched).
    [TestMethod]
    public void Fight_RegenComesDueAfter20Seconds()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        fight.ArmDown(3);
        Assert.IsFalse(fight.SettleArmDeaths());
        Assert.AreEqual(7, fight.ArmsAlive);
        Assert.IsFalse(fight.AnyRegenerated);
        fight.TickClock(19999);
        Assert.AreEqual(0, fight.DueRegens().Count, "not yet");
        fight.TickClock(1);
        CollectionAssert.AreEqual(new[] { 3 }, fight.DueRegens());
        fight.ArmRegenerated(3, 777);
        Assert.IsTrue(fight.AnyRegenerated, "the first return bars stage 2 for good");
        Assert.AreEqual(8, fight.ArmsAlive);
        Assert.AreEqual(0, fight.DueRegens().Count);

        for (int i = 0; i < 8; i++) fight.ArmDown(i);
        Assert.IsFalse(fight.SettleArmDeaths(), "a regenerated arm already came back: all down clicks no stage 2");
        Assert.AreEqual(1, fight.Stage, "the fight stays in stage 1 until the body's 20%");
        fight.TickClock(20000);
        Assert.AreEqual(8, fight.DueRegens().Count, "the arms still come back on their clocks");
        fight.ArmRegenerated(0, 778);
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(1, fight.ArmsAlive);
    }

    // Regression (T-20261220213447 review): one arm regenerates, then all eight
    // go down (twice over) — never stage 2. The no-regen-before-it counterpart
    // stays in Fight_AllArmsDownAbove20_ClicksStage2 above.
    [TestMethod]
    public void Fight_RegeneratedOnce_ThenAllDown_NeverClicksStage2()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        Assert.IsFalse(fight.ObserveBodyHp(Pool / 2)); // 50%, well above 20%
        fight.ArmDown(2);
        Assert.IsFalse(fight.SettleArmDeaths());
        fight.TickClock(20000);
        fight.ArmRegenerated(2, 777);

        for (int i = 0; i < 8; i++) fight.ArmDown(i);
        Assert.IsFalse(fight.SettleArmDeaths(), "all down after a regen: no stage 2");
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(0, fight.ArmsAlive);

        fight.TickClock(20000);
        for (int i = 0; i < 8; i++) fight.ArmRegenerated(i, 800 + i);
        for (int i = 0; i < 8; i++) fight.ArmDown(i);
        Assert.IsFalse(fight.SettleArmDeaths(), "and again after they all came back");
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(Pool / 2, fight.BodyHp, "nothing ever touched the pool");
    }

    // The wire shape: map, mob, stage byte, the time left and the receiver's deaths.
    [TestMethod]
    public void BossStateEvent_Wire_RoundTrips()
    {
        var e = new BossStateEvent(Battle, Body, 3, 754321, 4);
        var frame = Net.Frame(e);
        Assert.AreEqual(Net.BossState, frame[4]); // after the 4-byte length header
        using var r = new BinaryReader(new MemoryStream(frame, 5, frame.Length - 5));
        Assert.AreEqual(e, BossStateEvent.Decode(r));
    }

    // The wait before the body is planted (T-20261221213322; 1 s since T-20261221230603):
    // TickPending reports the arrival tick exactly once when the 1 s run out, and
    // BodyArrives opens the pool.
    [TestMethod]
    public void Fight_Pending_ArrivesOnceAtTheFullWait()
    {
        var fight = new BossFight(Battle, Body, bodyUid: 0, armsAlive: 8, bodyMaxHp: 0, pendingMs: 1000);
        Assert.AreEqual(1000, fight.PendingMs);
        Assert.IsFalse(fight.TickPending(500));
        Assert.IsFalse(fight.TickPending(499));
        Assert.IsTrue(fight.TickPending(1), "the tick that runs the wait out");
        fight.BodyArrives(42, Pool);
        Assert.AreEqual(0, fight.PendingMs);
        Assert.AreEqual(42, fight.BodyUid);
        Assert.AreEqual(Pool, fight.BodyMaxHp);
        Assert.AreEqual(Pool, fight.BodyHp, "the pool opens full at the arrival");
        Assert.IsFalse(fight.TickPending(1000), "the arrival happens once");
    }

    // The altar starts the wait, and only the arrival tick plants the body: at full HP
    // on the altar's ground, and it stands there: ticks with nobody near never move it
    // (no wander) and never hurt it.
    [TestMethod]
    public void Summon_BodyStandsFullAndStill()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));

        Assert.IsNull(world.SummonBossBody(Battle), "the summon only starts the wait; the spawn rides the arrival tick");
        var fight = world.FightOf(Battle);
        Assert.IsNotNull(fight);
        Assert.AreEqual(1000, fight!.PendingMs);
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "no body while the offering fades");
        Assert.IsNull(world.SummonBossBody(Battle), "a second summon during the wait does nothing");

        for (int i = 0; i < 9; i++) world.Tick(100, new());
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "900 ms in: still no body");
        var arrived = world.Tick(100, new()); // 1000 ms: the arrival tick
        var spawn = arrived.Spawns.Single(s => s.Mob == Body);
        Assert.AreEqual(Pool, spawn.MaxHp);
        Assert.AreEqual(Pool, spawn.Hp);
        Assert.AreEqual(-10f, spawn.X); // the arms' WZ fixedPos
        Assert.AreEqual(86f, spawn.Y); // the ground under it
        Assert.AreEqual(0, fight.PendingMs);
        Assert.AreEqual(spawn.Uid, fight.BodyUid);
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(8, fight.ArmsAlive);
        Assert.AreEqual(8, arrived.Spawns.Count(s => s.Mob is >= 8800103 and <= 8800110), "the eight arms arrive with the body, same tick");
        Assert.AreEqual(10500000000L, arrived.Spawns.First(s => s.Mob == 8800103).MaxHp, "each arm at its real 10.5B");
        Assert.AreEqual(10, world.MobsOn(Battle).Count, "the body, its eight arms and the wall; no flame yet (T-20261222193254)");
        CollectionAssert.Contains(world.Events.Take<BossStateEvent>(), new BossStateEvent(Battle, Body, 1));

        Assert.IsNull(world.SummonBossBody(Battle), "one fight per map: a second summon does nothing");

        var body = world.Lives.Single(m => m.Uid == spawn.Uid);
        for (int i = 0; i < 50; i++) world.Tick(100, new());
        Assert.AreEqual(-10f, body.X, "the body never wanders");
        Assert.AreEqual(86f, body.Y);
        Assert.AreEqual(Pool, body.Hp);
        Assert.IsTrue(world.Lives.Where(m => m.MobId is >= 8800103 and <= 8800110).All(m => m.X == m.HomeX && m.Y == m.HomeY), "and the arms never wander either");
    }

    // r1 P-1: an altar on a map with no BossMobId must not eat the Eye or lock.
    // With no body to summon, the mark's only reset (the body's death) could
    // never happen, so the judge refuses up front and the drop lands ordinary.
    [TestMethod]
    public void AltarOnBossLessMap_EyeStaysAnOrdinaryDrop()
    {
        using var assets = new TempAssets();
        assets.AddMap(Battle, "[]", Flat, reactorsJson: Altar); // bossMobId defaults to 0
        assets.AddItem(ItemData.EyeOfFire);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);

        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1),
            "no BossMobId: the altar cannot fire, the Eye is not eaten");
        Assert.IsFalse(world.AltarSummoned(Battle), "the mark never sets, so the altar never locks");
        Assert.IsNull(world.SummonBossBody(Battle), "and no body is planted");
        Assert.AreEqual(0, world.MobsOn(Battle).Count);
    }

    // r2 R9: an altar with a BossMobId but no ground under the body's fixedPos must not eat
    // the Eye or lock either: the arrival would throw there and plant nothing,
    // so the judge refuses up front (the throw stays for direct summon callers).
    [TestMethod]
    public void AltarWithNoGroundUnderAnchor_EyeStaysAnOrdinaryDrop()
    {
        using var assets = new TempAssets();
        // The only foothold sits far from the body's fixedPos (-10,60): no ground below it.
        assets.AddMap(Battle, "[]", """[{"X1":500,"Y1":86,"X2":1000,"Y2":86,"Layer":0}]""", reactorsJson: Altar, bossMobId: Body);
        assets.AddItem(ItemData.EyeOfFire);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);

        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1),
            "no ground under the fixedPos: the altar cannot fire, the Eye is not eaten");
        Assert.IsFalse(world.AltarSummoned(Battle), "the mark never sets, so the altar never locks");
        Assert.IsNull(world.FightOf(Battle), "and no fight starts");
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "and no body is planted");
    }

    // r3 P2-1: an altar whose boss mob data cannot be read (no mob file) must not
    // eat the Eye or lock either: SummonBossBody would throw at Mob() and plant
    // nothing, so the judge trial-reads it up front (the throw stays for direct
    // summon callers).
    [TestMethod]
    public void AltarWithUnreadableBodyData_EyeStaysAnOrdinaryDrop()
    {
        using var assets = new TempAssets();
        assets.AddMap(Battle, "[]", Flat, reactorsJson: Altar, bossMobId: Body);
        assets.AddItem(ItemData.EyeOfFire);
        // No AddMob(Body, ...): the mob file is missing on purpose.
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);

        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1),
            "the body data does not read: the altar cannot fire, the Eye is not eaten");
        Assert.IsFalse(world.AltarSummoned(Battle), "the mark never sets, so the altar never locks");
        Assert.IsNull(world.FightOf(Battle), "and no fight starts");
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "and no body is planted");
    }

    // T-20261220213447 review P2: the judge trial-reads the whole fight set now
    // (body, arms, their petrified revive targets, statues), so a missing statue
    // file refuses the hit up front instead of throwing at the statue summon.
    [TestMethod]
    public void AltarWithUnreadableStatueData_EyeStaysAnOrdinaryDrop()
    {
        using var assets = new TempAssets();
        assets.AddMap(Battle, "[]", Flat, reactorsJson: Altar, bossMobId: Body);
        assets.AddMob(Body, Pool, boss: true);
        for (int i = 0; i < 8; i++)
            assets.AddMob(8800103 + i, 10500000000L, boss: true, revive: 8800130 + i);
        for (int i = 0; i < 8; i++)
            assets.AddMob(8800130 + i, 5000000, boss: true);
        for (int i = 0; i < 4; i++)
            assets.AddMob(8800111 + i, 1000000000L, boss: true); // 8800115 missing on purpose
        assets.AddItem(ItemData.EyeOfFire);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);

        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1),
            "a statue's data does not read: the altar cannot fire, the Eye is not eaten");
        Assert.IsFalse(world.AltarSummoned(Battle), "the mark never sets, so the altar never locks");
        Assert.IsNull(world.FightOf(Battle), "and no fight starts");
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "and no body is planted");
    }

    // The world turns the body's HP into the stage (at 20% the clients hear
    // stage 3, HP untouched), and the body's death ends everything: no grave
    // replant, one roll of its drops, altar still used, stage 0 told.
    [TestMethod]
    public void Fight_Stage3At20_ThenDeathEndsIt()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(Battle);
        var spawn = world.Tick(1000, new()).Spawns.Single(s => s.Mob == Body); // the arrival tick plants it
        world.Events.Take<BossStateEvent>(); // the stage-1 tell is spent

        var body = world.Lives.Single(m => m.Uid == spawn.Uid);
        body.Hp = Pool / 5; // exactly 20%
        world.Tick(100, new());
        Assert.AreEqual(3, world.FightOf(Battle)!.Stage);
        Assert.AreEqual(Pool / 5, body.Hp, "the stage click does not reset the HP");
        CollectionAssert.Contains(world.Events.Take<BossStateEvent>(), new BossStateEvent(Battle, Body, 3));
        Assert.AreEqual(0, world.Lives.Count(m => m.MobId is >= 8800103 and <= 8800110), "stage 3 took the arms with it");
        Assert.AreEqual(2, world.MobsOn(Battle).Count, "only the body and the wall stand (stage 3 takes the arms)");

        body.Hp = 1;
        var hits = world.Strike(Battle, 10, 86, true, new Random(3), Progression.Beginner, attacker: 0);
        Assert.IsTrue(hits.Any(h => h.Uid == spawn.Uid && h.HpLeft == 0), "the blow kills the body");
        Assert.IsNull(world.FightOf(Battle), "the fight is over");
        Assert.IsTrue(world.AltarSummoned(Battle), "the body's death does not free the altar");
        Assert.AreEqual(1, world.DropsOn(Battle).Count(d => d.Kind == DropKind.Mesos), "the body's table rolls once");
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "the body is gone, not resting");
        CollectionAssert.Contains(world.Events.Take<BossStateEvent>(), new BossStateEvent(Battle, Body, 0));

        for (int i = 0; i < 30; i++) world.Tick(100, new()); // past any short grave: nothing re-plants
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "no grave, no replant: the altar alone brings it back");

    }

    // T-20261220213451: the body's table drops by the room. A warrior (job 100) and a mage stand in the map, a third player is elsewhere: the mage weapon row and the
    // dummy row both pay, and each of the two in the room gets his own crystals, sold at 81,000,000 / 2 each. Summons die first and drop nothing.
    [TestMethod]
    public void BodyDeath_RollsItsTableOnce_ByTheRoomsPlayers()
    {
        using var assets = ZakumAssets();
        foreach (int id in new[] { 1372204, ItemData.UnimplementedWeapon, ItemData.WeeklyPowerCrystal }) assets.AddItem(id);
        assets.AddDrops(Body, $$"""
            [{"Item":1372204,"Chance":1,"Count":1,"Job":210},{"Item":1302312,"Chance":1,"Count":1,"OtherJobs":true},
             {"Item":{{ItemData.WeeklyPowerCrystal}},"Chance":1,"Count":1,"SplitPrice":81000000}]
            """, 3600, 7200);
        var (world, body) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Players.SetBuild(2, Progression.Beginner with { Job = 100 });
        world.Tick(100, new() { (0, Battle, -900, 86), (2, Battle, -900, 86), (3, 1, 0, 0) });
        Assert.AreEqual(0, world.DropsOn(Battle).Count, "arms and summons drop nothing");

        body.Hp = 1;
        world.Strike(Battle, body.X, body.Y, body.X >= 10, new Random(3), Progression.Beginner with { Job = StatTables.FirePoisonMage }, attacker: 0);
        var drops = world.DropsOn(Battle);
        Assert.AreEqual(1, drops.Count(d => d.Kind == DropKind.Mesos));
        Assert.AreEqual(10, drops.Count(d => d.Id == 1372204), "one row, 100% at the 10x drop rate");
        Assert.AreEqual(10, drops.Count(d => d.Id == 1302312), "the warrior's weapon is not made: the dummy row pays");
        var crystals = drops.Where(d => d.Id == ItemData.WeeklyPowerCrystal).ToList();
        Assert.AreEqual(20, crystals.Count, "10x drop rate scales SplitPrice > 0 crystal to 10 for each of the two players");
        Assert.IsTrue(crystals.All(d => d.Count == 1 && d.Amount == 40500000));
    }

    // One arm dies: its petrified regen stands in its place (no grave, no drops),
    // no attack can pick it (T-20261222193254), and RegenMs later the arm is back
    // at full HP where it fell.
    [TestMethod]
    public void ArmDeath_PetrifiesThenTheArmComesBack()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var arm = world.Lives.Single(m => m.MobId == 8800103);
        float ax = arm.X, ay = arm.Y;
        KillAt(world, arm);
        var petrified = All(world).Single(m => m.MobId == 8800130);
        Assert.IsFalse(world.Lives.Any(m => m.MobId == 8800130), "no skill sees it");
        AssertStrikeMisses(world, petrified);
        Assert.AreEqual(ax, petrified.X, "the regen stands where the arm fell");
        Assert.AreEqual(ay, petrified.Y);
        Assert.AreEqual(5000000, petrified.MaxHp);
        var tick = world.Tick(100, new()); // the petrified spawn rides this tick, the death settles
        Assert.IsTrue(tick.Spawns.Any(s => s.Uid == petrified.Uid && s.Mob == 8800130));
        Assert.AreEqual(7, world.FightOf(Battle)!.ArmsAlive);
        for (int i = 0; i < 100; i++) world.Tick(100, new()); // 10 s: still petrified, no grave replant of the arm
        Assert.IsFalse(world.Lives.Any(m => m.MobId == 8800103), "the arm waits out its regen");
        for (int i = 0; i < 100; i++) world.Tick(100, new()); // the 20 s come due
        var back = world.Lives.Single(m => m.MobId == 8800103);
        Assert.AreEqual(10500000000L, back.Hp, "the arm returns at full HP");
        Assert.AreEqual(ax, back.X);
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800130), "the petrified went when the arm returned");
        Assert.AreEqual(8, world.FightOf(Battle)!.ArmsAlive);
        Assert.AreEqual(0, world.DropsOn(Battle).Count, "an arm's death drops nothing ordinary");
    }

    // The petrified placeholder is invisible, so its touch hurts nobody
    // (T-20261222193254); the standing arms beside it still do.
    [TestMethod]
    public void PetrifiedPlaceholder_TouchHurtsNobody()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        KillAt(world, world.Lives.Single(m => m.MobId == 8800103));
        var petrified = All(world).Single(m => m.MobId == 8800130);
        var hurt = HurtBy(world, new() { (1, Battle, petrified.X, petrified.Y) });
        Assert.IsTrue(hurt.Contains(8800104), "the player stands where mobs can touch him");
        Assert.IsFalse(hurt.Contains(8800130));
    }

    // The arms' places (T-20261222174839): WZ MobSkill 201/164..171's fixedPos is
    // one map-absolute point, so all eight arms plant at the body's own origin
    // (the flat test ground is y=86, the fixedPos x=-10) — the rigs carry each arm's
    // visible place. The left group faces left and the right group right, the
    // opening spawn carries no first action, the regeneration spawn opens with
    // "regen" at the same origin and facing, and over many ticks place and
    // facing never drift (Rooted: Move's wander would flip the facing even at
    // Speed 0 — the reason Rooted stays, T-20261222174839).
    [TestMethod]
    public void Arms_AtBodyOrigin_FacingOutward_RegenOpensWithRegen()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        bool[] facing = { false, false, false, false, true, true, true, true };
        for (int i = 0; i < 8; i++)
        {
            var arm = world.Lives.Single(m => m.MobId == 8800103 + i);
            Assert.AreEqual(-10f, arm.X, $"arm {8800103 + i} shares the body's origin x");
            Assert.AreEqual(86f, arm.Y, $"arm {8800103 + i} shares the body's origin y (the ground)");
            Assert.AreEqual(facing[i], arm.FacingRight, $"arm {8800103 + i} faces outward");
            var snap = world.MobsOn(Battle).Single(s => s.Mob == 8800103 + i);
            Assert.AreEqual(facing[i], snap.FacingRight, "the entry snapshot carries the facing");
            Assert.AreEqual("", snap.FirstAction, "the opening spawn plays no create (U5: unverified, kept)");
            Assert.AreEqual(0, snap.RegenElapsedMs, "no shaping in progress at the opening");
        }
        for (int i = 0; i < 200; i++) world.Tick(100, new()); // 20 s of ticks: rooted arms never wander, turn or fall
        for (int i = 0; i < 8; i++)
        {
            var arm = world.Lives.Single(m => m.MobId == 8800103 + i);
            Assert.AreEqual(-10f, arm.X, $"arm {8800103 + i} still at the origin");
            Assert.AreEqual(86f, arm.Y);
            Assert.AreEqual(facing[i], arm.FacingRight, $"arm {8800103 + i} facing unflipped by wander");
        }

        var right = world.Lives.Single(m => m.MobId == 8800107);
        KillAt(world, right);
        world.Tick(100, new()); // the petrified settles in
        MobWorld.Spawn? regen = null;
        for (int i = 0; i < 300 && regen == null; i++)
            regen = world.Tick(100, new()).Spawns.FirstOrDefault(s => s.Mob == 8800107);
        Assert.IsNotNull(regen, "the arm regenerates");
        Assert.AreEqual("regen", regen!.FirstAction, "the regeneration opens with arm_create");
        Assert.IsTrue(regen.FacingRight, "and keeps its outward facing");
        Assert.AreEqual(-10f, regen.X, "back at the shared origin, not offset by the regen");
        Assert.AreEqual(86f, regen.Y);
        Assert.AreEqual(10500000000L, regen.Hp, "at full HP");
    }

    // Entry snapshots mid-regen (T-20261222174839): inside the 2 s shaping window
    // the snapshot carries "regen" + the ms already played on the fight clock;
    // past the window it carries neither. The live regen spawn carries "regen"
    // at 0 ms.
    [TestMethod]
    public void SnapshotInsideRegenWindow_CarriesProgress_OutsideCarriesNothing()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        KillAt(world, world.Lives.Single(m => m.MobId == 8800103));
        world.Tick(100, new()); // the petrified settles in
        MobWorld.Spawn? regen = null;
        for (int i = 0; i < 300 && regen == null; i++)
            regen = world.Tick(100, new()).Spawns.FirstOrDefault(s => s.Mob == 8800103);
        Assert.IsNotNull(regen, "the arm regenerates");
        Assert.AreEqual("regen", regen!.FirstAction);
        Assert.AreEqual(0, regen.RegenElapsedMs, "the live spawn starts the shaping at zero");

        for (int i = 0; i < 5; i++) world.Tick(100, new()); // 500 ms into the shaping
        var snap = world.MobsOn(Battle).Single(s => s.Mob == 8800103);
        Assert.AreEqual("regen", snap.FirstAction, "inside the window the snapshot carries the shaping");
        Assert.AreEqual(500, snap.RegenElapsedMs, "5 ticks of 100 ms on the fight clock");
        Assert.AreEqual("", world.MobsOn(Battle).Single(s => s.Mob == 8800104).FirstAction, "the other arms carry nothing");

        for (int i = 0; i < 20; i++) world.Tick(100, new()); // past the 2 s window
        var late = world.MobsOn(Battle).Single(s => s.Mob == 8800103);
        Assert.AreEqual("", late.FirstAction, "outside the window the snapshot carries no shaping");
        Assert.AreEqual(0, late.RegenElapsedMs);
    }

    // The ground flame's cycle (T-20261222193254): ArmPhaseMs (70 s) with no flame and
    // no platforms, then 8800117 at its WZ fixedPos ground with the platforms for
    // FlameMs (50 s); where it went, 8800120 stands until the next flame, 70 s after.
    // FlameAlive is what the entry snapshot sends the platforms' state from.
    [TestMethod]
    public void Flame_After70s_Stands50s_ThenAgain70sLater_PlatformsFollow()
    {
        Assert.AreEqual(70000, BossFight.ArmPhaseMs);
        Assert.AreEqual(50000, BossFight.FlameMs);
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var fight = world.FightOf(Battle)!;

        Run(world, 699); // 69.9 s after the arrival
        Assert.IsFalse(All(world).Any(m => m.MobId is 8800117 or 8800120), "no flame in the first 70 s");
        Assert.IsFalse(fight.FlameAlive);
        Assert.AreEqual(0, world.Events.Take<BossPlatformsEvent>().Count(), "and no platforms");

        var up = world.Tick(100, new()); // 70 s
        var flame = All(world).Single(m => m.MobId == 8800117);
        Assert.IsTrue(up.Spawns.Any(s => s.Uid == flame.Uid));
        Assert.AreEqual(-60f, flame.X, "201/162's fixedPos is map-absolute");
        Assert.AreEqual(86f, flame.Y, "on the ground under the fixedPos");
        Assert.IsTrue(fight.FlameAlive);
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, true) }, world.Events.Take<BossPlatformsEvent>().ToList());

        Run(world, 499); // 119.9 s
        Assert.IsTrue(All(world).Any(m => m.Uid == flame.Uid), "it stands for 50 s");
        Assert.AreEqual(0, world.Events.Take<BossPlatformsEvent>().Count());

        var down = world.Tick(100, new()); // 120 s
        Assert.IsTrue(down.MobTakes.Any(t => t.uid == flame.Uid), "the flame goes by itself");
        var remnant = All(world).Single(m => m.MobId == 8800120);
        Assert.IsTrue(down.Spawns.Any(s => s.Uid == remnant.Uid));
        Assert.AreEqual(-60f, remnant.X);
        Assert.AreEqual(86f, remnant.Y);
        Assert.IsFalse(fight.FlameAlive);
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, false) }, world.Events.Take<BossPlatformsEvent>().ToList());

        Run(world, 699); // 189.9 s
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800117), "the 70 s count from the moment the flame went");
        var again = world.Tick(100, new()); // 190 s
        Assert.AreEqual(1, All(world).Count(m => m.MobId == 8800117));
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800120), "the old remnant makes way");
        Assert.IsTrue(again.MobTakes.Any(t => t.uid == remnant.Uid));
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, true) }, world.Events.Take<BossPlatformsEvent>().ToList());

        Run(world, 500); // 240 s
        Assert.AreEqual(1, All(world).Count(m => m.MobId == 8800120), "one remnant at a time");
        Assert.IsFalse(fight.FlameAlive);
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800119 || m.MobId is >= 8800141 and <= 8800148 || m.MobId == 8800035),
            "the skipped ids never appear (8800119 Magical Wall, 8800141..8800148, 8800035)");
    }

    // The flame, the stone wall and the remnant (T-20261222193254): no attack can pick
    // them, the invisible two hurt nobody. The flame burns who stands in it (BossFight's judge).
    [TestMethod]
    public void FlameWallAndRemnant_CannotBeHit_InvisibleOnesHurtNobody()
    {
        using var assets = ZakumAssets();
        assets.AddStrikeSkill(1000, 15);
        var (world, _) = ArrivedFight(assets);
        var atFlame = new List<(int id, int map, float x, float y)> { (1, Battle, -60, 86) };
        var atWall = new List<(int id, int map, float x, float y)> { (2, Battle, -10, 86) };
        var wall = All(world).Single(m => m.MobId == 8800118);
        Assert.AreEqual(-10f, wall.X, "no fixedPos in WZ: the wall plants at the summoning body's spot");
        Assert.AreEqual(86f, wall.Y);
        Assert.AreEqual(0, wall.Speed, "planted standing still, like the statues");
        Assert.IsFalse(HurtBy(world, atWall).Contains(8800118), "the wall hurts nobody");

        Run(world, 700, atWall);
        var flame = All(world).Single(m => m.MobId == 8800117);
        AssertStrikeMisses(world, flame);
        AssertStrikeMisses(world, wall);
        var skill = world.SkillStrike(Battle, -60, 86, true, new Random(7), Progression.Beginner, 1000, 100);
        Assert.IsTrue(skill.Count > 0, "the skill's box reaches the body and arms beside them");
        Assert.IsFalse(skill.Any(h => h.Uid == flame.Uid || h.Uid == wall.Uid), "but neither the flame nor the wall");
        Assert.IsFalse(world.Lives.Any(m => m.Uid == flame.Uid || m.Uid == wall.Uid), "no skill sees them");
        Assert.IsTrue(HurtBy(world, atFlame).Contains(8800117), "the flame burns");

        Run(world, 500, atWall);
        var remnant = All(world).Single(m => m.MobId == 8800120);
        AssertStrikeMisses(world, remnant);
        Assert.IsFalse(world.Lives.Any(m => m.Uid == remnant.Uid));
        Assert.IsFalse(HurtBy(world, atFlame).Contains(8800120), "the remnant hurts nobody");
        Assert.IsFalse(HurtBy(world, atWall).Contains(8800118));
        Assert.AreEqual(1, All(world).Count(m => m.MobId == 8800118), "exactly one wall");
    }

    // A single-target skill (no lt/rb box, a ball at the nearest mob ahead) never locks
    // the flame: with only the flame in reach the ball flies its whole range and hits
    // nothing; with an arm farther off than the flame, the arm is the one hit.
    [TestMethod]
    public void SingleTargetSkill_NeverLocksTheFlame()
    {
        const int Single = 1001;
        using var assets = ZakumAssets();
        var data = new WzSkillData { SkillId = Single, MaxLevel = 10, Kind = WzSkillData.KindActive };
        data.BallFrames.Add("skill/wz/1001/ball/0.png");
        data.Common["damage"] = SkillFormula.Levels("100", 10);
        data.Common["attackCount"] = SkillFormula.Levels("1", 10);
        data.Common["range"] = SkillFormula.Levels("450", 10);
        assets.AddWzSkill(data);
        var (world, _) = ArrivedFight(assets);
        Run(world, 700);
        Assert.IsTrue(All(world).Any(m => m.MobId == 8800117), "the flame stands");
        var arm = world.Lives.Single(m => m.MobId == 8800103);

        List<MobWorld.Hit> Cast(Mob? kept = null) // every other mob but the flame is parked away at each cast (a tick puts the body back)
        {
            foreach (var m in All(world).ToList())
                if (m != kept && m.MobId != 8800117) m.X = 100000;
            world.SkillStrike(Battle, -100, 86, true, new Random(1), Progression.Beginner, Single, 100);
            var hits = new List<MobWorld.Hit>();
            for (int i = 0; i < 20; i++) hits.AddRange(world.Tick(100, new()).Strikes.Select(s => s.hit));
            return hits;
        }

        Assert.AreEqual(0, Cast().Count, "nothing to lock: the flame is no target");
        Assert.AreEqual(350f, world.TakeLaunches().Single().ToX, "the ball flew the whole range");

        arm.X = 100; // 200 ahead of the caster; the flame is 40 ahead
        var onArm = Cast(arm);
        Assert.AreEqual(100f, world.TakeLaunches().Single().ToX, "the ball went to the arm");
        Assert.AreEqual(arm.Uid, onArm.Single().Uid);
    }

    // Leaving stage 1 (all arms down, or the body at 20%) takes the standing flame and
    // the platforms at once, and no flame ever comes again.
    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    public void LeavingStage1_TakesFlameAndPlatforms_ForGood(int stage)
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        Run(world, 700);
        var flame = All(world).Single(m => m.MobId == 8800117);
        world.Events.Take<BossPlatformsEvent>();

        if (stage == 3) body.Hp = Pool / 5;
        else
            for (int id = 8800103; id <= 8800110; id++)
                KillAt(world, world.Lives.Single(m => m.MobId == id));
        var tick = world.Tick(100, new());
        var fight = world.FightOf(Battle)!;
        Assert.AreEqual(stage, fight.Stage);
        Assert.IsTrue(tick.MobTakes.Any(t => t.uid == flame.Uid), "the flame goes on the stage's own tick");
        Assert.IsFalse(fight.FlameAlive);
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, stage == 2) }, world.Events.Take<BossPlatformsEvent>().ToList(), "into stage 2 its charge keeps them up");

        Run(world, 2500); // 250 s: two whole cycles
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800117));
        if (stage == 3) Assert.AreEqual(0, world.Events.Take<BossPlatformsEvent>().Count());
    }

    // The body's death ends the fight whole: the wall and the flame (700 ticks: it
    // stands) or its remnant (1200 ticks) leave by mob take, never by drop take,
    // never grave, and nothing of the fight stays.
    [TestMethod]
    [DataRow(700, 8800117)]
    [DataRow(1200, 8800120)]
    public void BodyDeath_TakesFlameOrRemnantAndWall(int ticks, int flameMob)
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        Run(world, ticks);
        int flameUid = All(world).Single(m => m.MobId == flameMob).Uid;
        int wallUid = All(world).Single(m => m.MobId == 8800118).Uid;
        world.Events.Take<BossPlatformsEvent>();
        KillAt(world, body);
        var tick = world.Tick(100, new());
        Assert.IsFalse(All(world).Any(), "nothing of the fight stays");
        var taken = tick.MobTakes.Select(t => t.uid).ToList();
        Assert.IsTrue(taken.Contains(flameUid), "the flame rides the mob-take channel");
        Assert.IsTrue(taken.Contains(wallUid), "and the wall");
        Assert.IsFalse(tick.Takes.Any(t => t.uid == body.Uid), "the body's own leaving is no drop take either");
        CollectionAssert.Contains(world.Events.Take<BossPlatformsEvent>(), new BossPlatformsEvent(Battle, false));
        Run(world, 50);
        Assert.IsFalse(All(world).Any(), "nothing graves back");
    }

    // A Chaos arm gives no EXP, first life and regenerated alike; a statue still does
    // (T-20261222193254).
    [TestMethod]
    public void ArmKill_GivesNoExp_StatueStillDoes()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        Assert.AreEqual(0, KillAt(world, world.Lives.Single(m => m.MobId == 8800103)).Exp);
        world.Tick(100, new());
        Run(world, 200); // the arm is back
        Assert.AreEqual(0, KillAt(world, world.Lives.Single(m => m.MobId == 8800103)).Exp, "the regenerated arm too");

        using var second = ZakumAssets();
        (world, body) = ArrivedFight(second);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new()); // stage 2: the first charge, and its statues
        Assert.AreEqual(StatueExp, KillAt(world, world.Lives.First(m => m.MobId == 8800111)).Exp);
    }

    // All eight arms down before any comes back: stage 2, the body's pool untouched,
    // and no arm regenerates any more (T-20261222193254).
    [TestMethod]
    public void AllArmsDown_ClicksStage2_BodyPoolUntouched()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        world.Events.Take<BossStateEvent>(); // spend the stage-1 tell
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new());
        var fight = world.FightOf(Battle)!;
        Assert.AreEqual(2, fight.Stage);
        Assert.AreEqual(2, fight.ArmsAlive, "the first charge brings two back at once");
        Assert.AreEqual(Pool, body.Hp, "arm deaths never touch the body's pool");
        Assert.AreEqual(6, All(world).Count(m => m.MobId is >= 8800130 and <= 8800137), "six petrified regens stand in their places");
        CollectionAssert.Contains(world.Events.Take<BossStateEvent>(), new BossStateEvent(Battle, Body, 2));
        for (int i = 0; i < 700; i++) world.Tick(100, new()); // two more charges
        Assert.AreEqual(2, fight.ArmsAlive, "the 20 s returns were cancelled, and the charges never go past two");
        Assert.AreEqual(2, world.Lives.Count(m => m.MobId is >= 8800103 and <= 8800110));
        Assert.AreEqual(2, fight.Stage, "stage 2 runs until the body reaches 20%");
    }

    // P-4 (T-20261220213446 review): the last arm falls in the same tick the body
    // crosses 20% — the HP sighting settles first, so the fight goes to stage 3
    // direct and no stage-2 flash reaches the clients.
    [TestMethod]
    public void LastArmAnd20Percent_SameTick_Stage3Only()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800109; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new()); // seven down, settled
        world.Events.Take<BossStateEvent>();
        body.Hp = Pool / 5; // exactly 20%
        KillAt(world, world.Lives.Single(m => m.MobId == 8800110));
        world.Tick(100, new());
        var fight = world.FightOf(Battle)!;
        Assert.AreEqual(3, fight.Stage);
        var told = world.Events.Take<BossStateEvent>();
        CollectionAssert.Contains(told, new BossStateEvent(Battle, Body, 3));
        Assert.IsFalse(told.Contains(new BossStateEvent(Battle, Body, 2)), "no stage-2 flash");
        Assert.AreEqual(0, world.Lives.Count(m => m.MobId is >= 8800103 and <= 8800110), "the arms let go at stage 3");
        Assert.AreEqual(0, All(world).Count(m => m.MobId is >= 8800130 and <= 8800137), "and so do their regens");
        Assert.IsTrue(world.Lives.Any(m => m.Uid == body.Uid), "the body fights on");
    }

    // The body's MobSkill 201/172 (T-20261222100913): stage 1 never summons, whatever the HP; in stage 2 the ten step out as the first charge starts, the body at
    // full HP too, in a cluster in front of the body, and stay dead when slain.
    [TestMethod]
    public void Statues_AppearAsTheChargeStarts_AndStayDead()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        body.Hp = Pool * 98 / 100;
        for (int i = 0; i < 300; i++) world.Tick(100, new()); // 30 s in stage 1
        Assert.AreEqual(0, world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800115), "stage 1: no statues (no HP poll)");
        body.Hp = Pool; // full HP: the charge summons all the same

        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        var statues = world.Tick(100, new()).Spawns.Where(s => s.Mob is >= 8800111 and <= 8800115).ToList(); // the settle clicks stage 2 and the charge starts
        Assert.AreEqual(2, world.FightOf(Battle)!.Stage);
        Assert.AreEqual(10, statues.Count);
        for (int id = 8800111; id <= 8800115; id++)
            Assert.AreEqual(2, statues.Count(s => s.Mob == id), $"statue {id} twice");

        // A cluster in front of the body: the walking Boogie on the ground (y 86), the flyers in mid-air over it.
        float bodyX = world.Lives.Single(m => m.Uid == world.FightOf(Battle)!.BodyUid).X;
        Assert.IsTrue(statues.All(s => Math.Abs(s.X - bodyX) <= 175));
        Assert.IsTrue(statues.Where(s => s.Mob == 8800111).All(s => s.Y == 86));
        Assert.IsTrue(statues.Where(s => s.Mob != 8800111).All(s => s.Y == -14));

        var statue = world.Lives.First(m => m.MobId == 8800111);
        KillAt(world, statue);
        for (int i = 0; i < 60; i++) world.Tick(100, new()); // 6 s: past a normal grave, nothing re-plants
        Assert.AreEqual(9, world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800115), "the slain statue stays slain");
    }

    // The summons hunt the living: the flyers go up to the player on the side ledge (y -19), the Boogie walks the floor under him, and a dead
    // player standing nearer draws none of them. A stun or a bind holds a flyer in the air; a slow cuts its flight; a player past its chase range draws it not.
    [TestMethod]
    public void Summons_FlyToTheLivingPlayerUpOnTheLedge_TheBoogieWalks()
    {
        using var assets = LedgeAssets();
        var (world, _) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, 400, -19), (2, Battle, -400, 86) };
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.SetDead(2, true);
        world.Tick(100, players); // the charge starts: ten summons
        Mob Of(int mob, int nth = 0) => world.Lives.Where(m => m.MobId == mob).ElementAt(nth);
        var stunned = Of(8800113);
        var bound = Of(8800113, 1);
        var slowed = Of(8800114);
        var free = Of(8800114, 1);
        var shortSighted = Of(8800112);
        shortSighted.Aggro = 100;
        var seenFrom = (shortSighted.X, shortSighted.Y);
        stunned.Statuses.Add(MobStatusKind.Stun, WzSkillData.FlameHaze, 60000);
        bound.Statuses.Add(MobStatusKind.Bind, WzSkillData.ErdaNova, 60000);
        slowed.Statuses.Add(MobStatusKind.Slow, 50, 60000); // 50% slower
        foreach (var m in new[] { slowed, free }) (m.X, m.SpeedPct) = (0, 1f);
        var held = new[] { (stunned.X, stunned.Y), (bound.X, bound.Y) };
        float fromY = free.Y;

        var moved = world.Tick(100, players).Moves;
        Assert.IsTrue(moved.Any(mv => mv.Uid == free.Uid && mv.FacingRight), "the views hear the flight, facing him");
        float step = MathF.Sqrt(free.X * free.X + (free.Y - fromY) * (free.Y - fromY));
        Assert.AreEqual(4f, step, 0.01f, "40 px/s for 100 ms");
        Assert.AreEqual(2f, MathF.Sqrt(slowed.X * slowed.X + (slowed.Y - fromY) * (slowed.Y - fromY)), 0.01f, "slowed by half");

        Run(world, 300, players); // long enough for the slowed one to arrive and take its next point
        Assert.AreEqual(held[0], (stunned.X, stunned.Y), "stunned: it hangs where it was");
        Assert.AreEqual(held[1], (bound.X, bound.Y), "bound: the same");
        Assert.AreEqual(seenFrom, (shortSighted.X, shortSighted.Y), "400 px off, chase range 100");
        for (int id = 8800112; id <= 8800115; id++)
            Assert.IsTrue(world.Lives.Where(m => m.MobId == id && m != stunned && m != bound && m != shortSighted)
                .All(m => Math.Abs(m.X - 400) <= 115 && m.Y >= -59 && m.Y <= -19), $"{id} is about him up on the ledge");
        foreach (var boogie in world.Lives.Where(m => m.MobId == 8800111))
        {
            Assert.AreEqual(86f, boogie.Y, "the Boogie stays on the floor");
            Assert.AreEqual(400f, boogie.X, 115f, "about the living player, not the dead one"); // these stand-ins have no WZ box: a boss's 60 px, half his box and up to 40 more
        }
    }

    // Every summon that caught a player goes past him and back, the flyers and the walking Boogie alike, with no stop; the swarm does not sit on one spot.
    // Its touch still hurts.
    [TestMethod]
    public void Summons_GoPastTheCaughtPlayerAndBack_AndStillHurtHim()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        float px = body.X + 400, py = body.Y;
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, px, py) };
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        Run(world, 200, players); // every summon has caught up
        var flyers = world.Lives.Where(m => m.MobId is >= 8800111 and <= 8800115).ToList();
        Assert.AreEqual(10, flyers.Count);

        var places = flyers.ToDictionary(m => m.Uid, m => new List<(float X, float Y)>());
        var hurts = new List<MobWorld.Hurt>();
        for (int i = 0; i < 100; i++)
        {
            hurts.AddRange(world.Tick(100, players).Hurts);
            foreach (var m in flyers) places[m.Uid].Add((m.X, m.Y));
            Assert.IsTrue(flyers.Select(m => (m.X, m.Y)).Distinct().Count() > 4, "not all on one spot");
        }
        foreach (var m in flyers)
        {
            var seen = places[m.Uid]; // the Boogie's stay at y == py: it only goes left and right
            Assert.IsTrue(seen.All(p => Math.Abs(p.X - px) <= 115 && p.Y <= py && p.Y >= py - 40), $"{m.MobId} stays near him");
            Assert.IsTrue(seen.Any(p => p.X - px <= -40) && seen.Any(p => p.X - px >= 40), $"{m.MobId} goes to and fro past him");
            Assert.IsTrue(seen.Distinct().Count() > 10, $"{m.MobId} moves about");
            Assert.IsTrue(seen.Zip(seen.Skip(1)).All(p => p.First != p.Second), $"{m.MobId} never stands still");
            Assert.IsTrue(hurts.Any(h => h.Uid == m.Uid && h.Damage == m.Touch), $"{m.MobId} hurts by its touch");
        }
    }

    // WZ info/revive: a slain Opachu (8800115) leaves two Pachu (8800116) where it died. They are summons of the fight: the boss's death takes them.
    [TestMethod]
    public void Summons_OpachuSplitsInTwo_AndTheBodysDeathTakesThemAll()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new());
        var opachu = world.Lives.First(m => m.MobId == 8800115);
        (opachu.X, opachu.Y) = (400, -60);
        KillAt(world, opachu);
        var born = world.Tick(100, new()).Spawns.Where(s => s.Mob == 8800116).ToList();
        Assert.AreEqual(2, born.Count);
        Assert.IsTrue(born.All(s => s.X == 400 && s.Y == -60), "where it died");
        Assert.IsTrue(born.All(s => world.FightOf(Battle)!.IsStatue(s.Uid)));
        Assert.AreEqual(11, world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800116));

        world.SlayBossBody(Battle);
        Assert.AreEqual(0, All(world).Count(m => m.MobId is >= 8800111 and <= 8800116), "the fight's end takes every summon");
    }

    // One charge in the world: the body plays its charge, the platforms come up, two arms come back with half HP; 18 s in the platforms go; 19.98 s in the explosion takes
    // 99% and stuns everyone in WZ's box around the body, and nobody outside it, though the body is bound (WZ: no stopByBind); 35 s in the next charge starts. Each
    // charge's start brings ten statues, the body at full HP.
    [TestMethod]
    public void World_Charge_PlatformsArmsExplosionAndTheNextOne()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        float x = body.X, y = body.Y;
        var players = new List<(int id, int map, float x, float y)>
        {
            (1, Battle, x + 714, y), (2, Battle, x - 715, y), (3, Battle, x, y - 801), (4, Battle, x - 700, y - 800), (5, 1, x, y),
        };
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        body.Statuses.Add(MobStatusKind.Bind, WzSkillData.ErdaNova, 60000);
        world.Events.Take<BossPlatformsEvent>();
        int Statues() => world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800115);
        var opening = world.Tick(100, players);
        CollectionAssert.Contains(world.Events.Take<MobActionEvent>(), new MobActionEvent(body.Uid, "attack4"));
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, true) }, world.Events.Take<BossPlatformsEvent>().ToList());
        var arms = opening.Spawns.Where(s => s.Mob is >= 8800103 and <= 8800110).ToList();
        Assert.AreEqual(2, arms.Count);
        Assert.IsTrue(arms.All(s => s.Hp == 5250000000L && s.MaxHp == 5250000000L && s.FirstAction == "regen"), "half of 10.5B, shaping anew");

        var stuns = new List<FixedHurtEvent>();
        void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Tick(100, players);
                stuns.AddRange(world.Events.Take<FixedHurtEvent>().Cast<FixedHurtEvent>().Where(h => h.Stun)); // the arms' slams hurt without stun
            }
        }
        Assert.AreEqual(10, Statues(), "the ten step out as the charge starts");
        Step(179);
        Assert.AreEqual(0, world.Events.Take<BossPlatformsEvent>().Count(), "17.9 s: still up");
        Step(1);
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, false) }, world.Events.Take<BossPlatformsEvent>().ToList());
        Step(19);
        Assert.AreEqual(0, stuns.Count, "19.9 s: not yet");
        Step(1);
        CollectionAssert.AreEqual(new[] { new FixedHurtEvent(Battle, 99, 1, Stun: true), new FixedHurtEvent(Battle, 99, 4, Stun: true) }, stuns);
        Assert.IsTrue(body.Statuses.Has(MobStatusKind.Bind), "it was bound all along");

        world.Events.Take<MobActionEvent>();
        var destroyed = world.Lives.First(m => m.MobId is >= 8800103 and <= 8800110);
        KillAt(world, destroyed);
        Step(149);
        Assert.IsFalse(world.Events.Take<MobActionEvent>().Any(e => ((MobActionEvent)e).Uid == body.Uid), "34.9 s: no new charge");
        Assert.AreEqual(1, world.FightOf(Battle)!.ArmsAlive, "the destroyed arm does not come back by itself");
        Assert.AreEqual(10, Statues());
        var second = world.Tick(100, players);
        CollectionAssert.Contains(world.Events.Take<MobActionEvent>(), new MobActionEvent(body.Uid, "attack4"));
        Assert.AreEqual(1, second.Spawns.Count(s => s.Mob is >= 8800103 and <= 8800110), "one comes: two stand again");
        Assert.AreEqual(2, world.FightOf(Battle)!.ArmsAlive);
        Assert.AreEqual(20, Statues(), "and ten more statues");
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, true) }, world.Events.Take<BossPlatformsEvent>().ToList());

        stuns.Clear();
        Step(200);
        Assert.AreEqual(2, stuns.Count, "it explodes like the first");
    }

    // The charge's platforms go 18 s in: a drop on one falls to the floor.
    [TestMethod]
    public void World_Charge_DropsOnThePlatformsFallWhenTheyGo()
    {
        using var assets = LedgeAssets();
        var (world, _) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new()); // the charge starts
        var drop = Mesos(world, 400, -50);
        Run(world, 179);
        Assert.AreEqual(-19f, DropY(world, drop.Uid), "17.9 s: the platform holds it");
        Run(world, 1);
        Assert.AreEqual(86f, DropY(world, drop.Uid), "18 s: it falls");
    }

    // Stage 2 comes while the ground flame stands: the platforms stay for the first charge, and so does what lies on them.
    [TestMethod]
    public void World_Charge_UnderTheFlame_DropsStayOnThePlatforms()
    {
        using var assets = LedgeAssets();
        var (world, _) = ArrivedFight(assets);
        Run(world, 700); // the flame stands
        var drop = Mesos(world, 400, -19);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Events.Take<BossPlatformsEvent>();
        world.Tick(100, new()); // stage 2: the flame goes, the charge starts
        Assert.AreEqual(2, world.FightOf(Battle)!.Stage);
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800117), "the flame is gone");
        Assert.IsTrue(world.Events.Take<BossPlatformsEvent>().All(e => ((BossPlatformsEvent)e).Shown), "the platforms never go down");
        Assert.AreEqual(-19f, DropY(world, drop.Uid));
    }

    // The body reaches 20% during a charge: no explosion, the platforms go, the body stands again.
    [TestMethod]
    public void World_Charge_Stage3CutsItOff()
    {
        using var assets = LedgeAssets();
        var (world, body) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, body.X, body.Y) };
        Run(world, 50, players);
        var drop = Mesos(world, 400, -50);
        Assert.AreEqual(-19f, drop.Y, "a charge's platform holds a drop");
        world.Events.Take<MobActionEvent>();
        world.Events.Take<BossPlatformsEvent>();
        world.Events.Take<FixedHurtEvent>();

        body.Hp = Pool / 5;
        world.Tick(100, players);
        CollectionAssert.AreEqual(new[] { new BossPlatformsEvent(Battle, false) }, world.Events.Take<BossPlatformsEvent>().ToList());
        CollectionAssert.AreEqual(new IWorldEvent[] { new MobActionEvent(body.Uid, "stand") }, world.Events.Take<MobActionEvent>().ToArray());
        Assert.AreEqual(86f, DropY(world, drop.Uid), "and the drop falls");
        Run(world, 600, players);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(h => h.Stun), "no explosion"); // stage 3's own moves hit
    }

    // Stage 3 takes the arms only (the statues stay, the arms never regenerate), casts
    // no new statue, and the body's death takes everything.
    [TestMethod]
    public void Stage3StatuesStay_NoNewCast_BodyDeathTakesAll()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new()); // stage 2: the first charge, and its statues
        Assert.AreEqual(10, world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800115), "first wave in stage 2");
        body.Hp = Pool / 5;
        world.Tick(100, new()); // stage 3
        Assert.AreEqual(3, world.FightOf(Battle)!.Stage);
        Assert.AreEqual(0, world.Lives.Count(m => m.MobId is >= 8800103 and <= 8800110), "the arms let go");
        Assert.AreEqual(10, world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800115), "the statues fight on");
        for (int i = 0; i < 360; i++) world.Tick(100, new()); // past the next charge's time
        Assert.AreEqual(10, world.Lives.Count(m => m.MobId is >= 8800111 and <= 8800115), "stage 3 casts no new statue");
        for (int i = 0; i < 250; i++) world.Tick(100, new()); // past any regen: the arms never return
        Assert.AreEqual(0, world.Lives.Count(m => m.MobId is >= 8800103 and <= 8800110));

        while (body.Untouchable) world.Tick(100, new()); // stage 3's jumps and dives come at random times
        body.Hp = 1;
        KillAt(world, body);
        Assert.IsNull(world.FightOf(Battle));
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "body and statues: everything went with the fight");
    }

    // Stage 3's clear rides MobTakes, never the drop-take list (T-20261222110325): a petrified
    // regen waiting across the 20% line goes with the seven standing arms, in the mob list only.
    [TestMethod]
    public void Stage3_ArmsAndPetrifiedLeaveByMobTake_NotDropTake()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        var armUids = world.Lives.Where(m => m.MobId is >= 8800103 and <= 8800110).Select(m => m.Uid).ToHashSet();
        int slainArmUid = world.Lives.Single(m => m.MobId == 8800103).Uid;
        KillAt(world, world.Lives.Single(m => m.MobId == 8800103));
        world.Tick(100, new()); // the petrified spawn rides out
        var petrified = All(world).Single(m => m.MobId == 8800130);
        var expected = new HashSet<int>(armUids) { petrified.Uid };
        expected.Remove(slainArmUid); // the slain arm itself already left by death: 7 standing arms + the petrified

        body.Hp = Pool / 5;
        var tick = world.Tick(100, new()); // stage 3
        Assert.AreEqual(3, world.FightOf(Battle)!.Stage);
        CollectionAssert.AreEquivalent(expected.ToList(), tick.MobTakes.Select(t => t.uid).ToList(),
            "every arm and the waiting petrified leave by mob take");
        Assert.IsFalse(tick.Takes.Any(t => expected.Contains(t.uid)), "no mob uid rides the drop-take list");
        Assert.AreEqual(0, tick.Takes.Count, "nothing expired: the drop list stays empty");
        Assert.IsFalse(All(world).Any(m => m.MobId == 8800130), "the petrified does not wait out its regen");
        for (int i = 0; i < 250; i++) world.Tick(100, new()); // past the regen clock: it never comes back as an arm
        Assert.AreEqual(0, All(world).Count(m => m.MobId is >= 8800103 and <= 8800110 or >= 8800130 and <= 8800137));
    }

    // A regen completing takes its petrified mob away by mob take (the same tick the arm's
    // spawn rides out), never by drop take (T-20261222110325).
    [TestMethod]
    public void RegenCompletion_PetrifiedLeavesByMobTake()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        KillAt(world, world.Lives.Single(m => m.MobId == 8800103));
        world.Tick(100, new()); // the petrified spawn rides out
        int petrifiedUid = All(world).Single(m => m.MobId == 8800130).Uid;
        for (int i = 0; i < 250; i++)
        {
            var tick = world.Tick(100, new());
            if (!tick.Spawns.Any(s => s.Mob == 8800103)) continue; // the regenerated arm rides out this tick
            Assert.IsTrue(tick.MobTakes.Any(t => t.uid == petrifiedUid), "the petrified leaves by mob take as the arm returns");
            Assert.IsFalse(tick.Takes.Any(t => t.uid == petrifiedUid), "and never by drop take");
            return;
        }
        Assert.Fail("the arm never regenerated within 25 s");
    }

    // The body's death takes the statues by mob take too (between ticks, so they ride the
    // pending list into the next tick) (T-20261222110325).
    [TestMethod]
    public void BodyDeath_StatuesLeaveByMobTake()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new()); // stage 2
        body.Hp = Pool * 98 / 100;
        for (int i = 0; i < 6; i++) world.Tick(100, new()); // the first statue cast lands
        var statueUids = world.Lives.Where(m => m.MobId is >= 8800111 and <= 8800115).Select(m => m.Uid).ToHashSet();
        Assert.AreEqual(10, statueUids.Count);

        body.Hp = 1;
        KillAt(world, body); // the death lands between ticks: the takes pend
        var tick = world.Tick(100, new());
        Assert.IsTrue(statueUids.IsSubsetOf(tick.MobTakes.Select(t => t.uid).ToHashSet()), "every statue leaves by mob take");
        Assert.IsFalse(tick.Takes.Any(t => statueUids.Contains(t.uid)), "no statue uid rides the drop-take list");
    }

    // End to end over the wire: the sacrifice eats nothing on the ground, and
    // everybody gets the body's spawn plus the stage-1 BossState.
    [TestMethod]
    public void Loopback_SacrificeBringsTheBody()
    {
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        EnterTogether(a, 10, b, 12);

        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        var spawn = WaitSpawn(b);
        Assert.AreEqual(Body, spawn.Mob);
        Assert.AreEqual(Pool, spawn.MaxHp);
        Assert.AreEqual(Pool, spawn.HpLeft); // the spawn frame's live HP (full)
        var state = WaitState(b, e => e.Stage == 1 && e.Deaths > 0); // after the entry state of stage 0
        Assert.AreEqual((Battle, Body, 5), (state.Map, state.MobId, state.Deaths));
        Assert.IsTrue(state.LeftMs is > 0 and < TwentyMinutes, $"{state.LeftMs} ms left");

        var ownSpawn = WaitSpawn(a); // the sacrificer sees his own summon too
        Assert.AreEqual(Body, ownSpawn.Mob);
    }

    // Entering the battle map tells the time and the deaths before any summon, and each client is told his own count.
    [TestMethod]
    public void Loopback_EachClientIsToldHisOwnDeaths()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        EnterTogether(a, 10, b, 12);
        var entry = WaitState(a, e => e.Deaths > 0);
        Assert.AreEqual((Battle, 0, 0, 5), (entry.Map, entry.MobId, entry.Stage, entry.Deaths));
        Assert.IsTrue(entry.LeftMs is > TwentyMinutes - 5000 and <= TwentyMinutes, $"{entry.LeftMs} ms left");
        WaitState(b, e => e.Deaths == 5);

        var mobs = RoomOf(server, a);
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock) mobs.JoinRoom(Battle, b.PlayerId)!.Deaths[b.PlayerId] = 3;

        var told = WaitState(b, e => e.Deaths == 3);
        Assert.AreEqual(5, WaitState(a, e => e.LeftMs <= told.LeftMs).Deaths, "a keeps his own count");
    }

    // The room of a battle map (T-20261221183116): 20 minutes from the first player on it, before any summon; each whole second is told.
    [TestMethod]
    public void World_Room_TimeRunsAndIsToldEachSecond()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        var two = new List<(int id, int map, float x, float y)> { (1, Battle, 10, 86), (2, Battle, 12, 86) };
        world.Tick(100, two);
        var room = world.JoinRoom(Battle, 1)!;
        Assert.AreEqual(TwentyMinutes - 100, room.LeftMs);
        Assert.AreEqual(1, world.Events.Take<BossStateEvent>().Count(), "19:59 is told");
        for (int i = 0; i < 9; i++) world.Tick(100, two);
        Assert.AreEqual(0, world.Events.Take<BossStateEvent>().Count(), "still 19:59");
        world.Tick(100, two);
        Assert.AreEqual(1, world.Events.Take<BossStateEvent>().Count(), "19:58 is told");

        room.Deaths[2] = 3;
        var e = new BossStateEvent(Battle, 0, 0);
        Assert.AreEqual(new BossStateEvent(Battle, 0, 0, TwentyMinutes - 1100, 5), world.StateFor(e, 1));
        Assert.AreEqual(new BossStateEvent(Battle, 0, 0, TwentyMinutes - 1100, 3), world.StateFor(e, 2));

        // The body's death does not end the room: the clock turns to the 5 minutes to get out and runs on, down to 0.
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(Battle);
        world.Tick(1000, two);
        KillAt(world, world.Lives.Single(m => m.MobId == Body));
        world.Tick(100, two);
        Assert.IsNull(world.FightOf(Battle));
        Assert.AreEqual(5 * 60 * 1000 - 100, room.LeftMs);
        world.Tick(TwentyMinutes, two);
        Assert.AreEqual(0, room.LeftMs, "the time stops at 0");
        Assert.AreSame(room, world.JoinRoom(Battle, 1));
    }

    // With nobody on the map the room goes, and its fight with it (user 2026-12-23): the next one in finds 20 minutes, 5 deaths and no boss.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void World_Room_ClosesWithNobodyOnTheMap(bool arrived)
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        var one = new List<(int id, int map, float x, float y)> { (1, Battle, 900, 86) };
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(Battle);
        world.Tick(arrived ? 1000 : 100, one);
        int standing = arrived ? 10 : 0; // the body, the eight arms and the wall
        Assert.AreEqual(standing, world.MobsOn(Battle).Count);
        world.JoinRoom(Battle, 1)!.Deaths[1] = 2;
        world.Events.Take<BossStateEvent>();

        var tick = world.Tick(100, new() { (1, 1, 0, 0) }); // he went to another map
        Assert.IsNull(world.FightOf(Battle));
        Assert.AreEqual(0, world.MobsOn(Battle).Count);
        Assert.AreEqual(standing, tick.MobTakes.Count, "all of the fight's mobs are taken");
        Assert.AreEqual(new BossStateEvent(Battle, Body, 0), world.Events.Take<BossStateEvent>().Single());
        Assert.AreEqual(0, world.Tick(1000, new()).Spawns.Count, "an awaited body never comes");

        var room = world.JoinRoom(Battle, 1)!;
        Assert.AreEqual((TwentyMinutes, 5), (room.LeftMs, room.Deaths[1]));
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1), "a fresh fight can be summoned");
    }

    // T-20261220213450: each death takes one count. A player with none left is sent back, but not while he lies dead (he closes his popup himself).
    [TestMethod]
    public void World_Room_EachDeathTakesOneCount_AndNoneLeftSendsHimBack()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        var two = new List<(int id, int map, float x, float y)> { (1, Battle, 10, 86), (2, Battle, 12, 86) };
        world.Tick(100, two);
        var room = world.JoinRoom(Battle, 1)!;
        world.Events.Take<BossStateEvent>();

        for (int left = 4; left >= 0; left--)
        {
            world.SetDead(1, true);
            world.CountDeath(Battle, 1);
            Assert.AreEqual((left, 5), (room.Deaths[1], room.Deaths[2]));
            Assert.AreEqual(1, world.Events.Take<BossStateEvent>().Count(), "the count is told at once");
            world.Tick(100, two);
            Assert.AreEqual(0, world.Events.Take<BossLeaveEvent>().Count(), "he lies dead: nobody is sent");
            if (left > 0) world.SetDead(1, false);
            world.Events.Take<BossStateEvent>();
        }

        world.SetDead(1, false); // OK on the popup
        world.Tick(100, two);
        Assert.AreEqual(new BossLeaveEvent(Battle, 1), world.Events.Take<BossLeaveEvent>().Single());

        world.CountDeath(1, 2); // a map with no room takes no count
        Assert.AreEqual(5, room.Deaths[2]);
    }

    [TestMethod]
    public void World_Room_NobodyHasACountLeft_FightContinuesUntilLastPlayerLeaves()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        var two = new List<(int id, int map, float x, float y)> { (1, Battle, 900, 86), (2, Battle, 900, 86) };
        world.Tick(100, two);
        var room = world.JoinRoom(Battle, 1)!;

        room.Deaths[1] = 0;
        world.SetDead(1, true);
        world.Tick(100, two);
        Assert.IsNotNull(world.FightOf(Battle), "the other one still has counts");

        room.Deaths[2] = 0;
        world.SetDead(2, true);
        world.Tick(100, two);
        Assert.AreEqual(body.Uid, world.FightOf(Battle)!.BodyUid);
        Assert.AreSame(room, world.JoinRoom(Battle, 1));
        Assert.AreEqual(0, world.Events.Take<BossLeaveEvent>().Count);
        world.Tick(100, [(2, Battle, 900, 86)]);
        Assert.AreEqual(body.Uid, world.FightOf(Battle)!.BodyUid);
        world.Tick(100, []);
        Assert.IsNull(world.FightOf(Battle));
        Assert.IsFalse(world.HasRoomMap(Battle));
        Assert.AreEqual(0, world.MobsOn(Battle).Count);
    }

    // The 20 minutes are up: everybody on the map is sent back, dead or alive, again each step until he has left.
    [TestMethod]
    public void World_Room_TimeUp_SendsEverybodyBack()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        var two = new List<(int id, int map, float x, float y)> { (1, Battle, 10, 86), (2, Battle, 12, 86) };
        world.Tick(100, two);
        world.SetDead(2, true);
        var both = new[] { new BossLeaveEvent(Battle, 1), new BossLeaveEvent(Battle, 2) };

        world.Tick(TwentyMinutes - 200, two);
        Assert.AreEqual(0, world.Events.Take<BossLeaveEvent>().Count, "100 ms left");
        world.Tick(100, two);
        CollectionAssert.AreEquivalent(both, world.Events.Take<BossLeaveEvent>());
        world.Tick(100, two);
        CollectionAssert.AreEquivalent(both, world.Events.Take<BossLeaveEvent>());
    }

    // After the body dies the clock shows the 5 minutes to get out; at their end everybody is sent back.
    [TestMethod]
    public void World_Room_AfterTheKill_FiveMinutesThenOut()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        var one = new List<(int id, int map, float x, float y)> { (1, Battle, 900, 86) };
        world.Tick(100, one);

        KillAt(world, body);
        Assert.AreEqual(5 * 60 * 1000, world.JoinRoom(Battle, 1)!.LeftMs);
        world.Tick(5 * 60 * 1000 - 100, one);
        Assert.AreEqual(0, world.Events.Take<BossLeaveEvent>().Count);
        world.Tick(100, one);
        Assert.AreEqual(new BossLeaveEvent(Battle, 1), world.Events.Take<BossLeaveEvent>().Single());
    }

    // The room's clock runs by the real time the step was given (roomMs); the mobs keep their fixed step.
    [TestMethod]
    public void World_Room_ClockRunsByTheRealTime()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        var one = new List<(int id, int map, float x, float y)> { (1, Battle, 10, 86) };
        world.Tick(100, one, 137);
        Assert.AreEqual(TwentyMinutes - 137, world.JoinRoom(Battle, 1)!.LeftMs);
    }

    // Over the wire: the Died message takes the count of the one that sent it, only he is sent back once he has none and is up again.
    [TestMethod]
    public void Loopback_DiedTakesACount_AndNoneLeftSendsHimBack()
    {
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        EnterTogether(a, 10, b, 12);
        WaitState(a, e => e.Deaths == 5);
        WaitState(b, e => e.Deaths == 5);

        a.SendDied();
        WaitState(a, e => e.Deaths == 4);
        a.SendRevived();
        for (int left = 3; left >= 0; left--)
        {
            a.SendDied();
            WaitState(a, e => e.Deaths == left);
            a.SendRevived();
        }
        BossLeaveEvent leave = default;
        for (int i = 0; i < 500 && !a.TryTake(out leave); i++) Thread.Sleep(10);
        Assert.AreEqual(Battle, leave.Map);
        Assert.IsFalse(b.TryTake<BossLeaveEvent>(out _), "b keeps his counts and stays");
    }

    // T-20261220213452: two entries to one battle map are two rooms: each has its own boss, and neither hears of the other's players, drops or fight.
    [TestMethod]
    public void Loopback_TwoRooms_DoNotSeeEachOther()
    {
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        using var c = new NetClient(_ => { });
        foreach (var client in new[] { a, b, c }) client.Connect("127.0.0.1", server.Port);
        c.SendState(Battle, 20, 86, Net.ActStand, 0, false);
        WaitState(c, e => e.Deaths == 5);
        EnterTogether(a, 10, b, 12);
        Assert.AreSame(RoomOf(server, a), RoomOf(server, b));
        Assert.AreNotSame(RoomOf(server, a), RoomOf(server, c));

        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        Assert.AreEqual(Body, WaitSpawn(b).Mob);
        a.SendState(Battle, 30, 86, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id, "his room mate sees him");
        Thread.Sleep(300);
        Assert.IsFalse(c.TryTakeMob(out _), "no boss in the other room");
        Assert.IsFalse(c.TryTake(out _), "and nobody of the first one");

        c.SendBossReady(Battle);
        Assert.IsTrue(c.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true), "the other room takes its own Eye");
        Assert.AreEqual(Body, WaitSpawn(c).Mob);
        while (a.TryTakeDrop(out _)) { }
        Assert.IsTrue(c.SendDropMesos(5));
        Assert.AreEqual(5, WaitDrop(c).Amount);
        Thread.Sleep(300);
        Assert.IsFalse(a.TryTakeDrop(out _), "a drop stays in its room");
    }

    // The leader's entry calls only the members who stand where he came from. A member who goes in by himself, or whose leader has left again before he is in, gets
    // a room of his own.
    [TestMethod]
    public void Loopback_LeaderEntry_CallsOnlyTheMembersInTheLobby()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        assets.AddMap(101, "[]", Flat);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        using var c = new NetClient(_ => { });
        foreach (var client in new[] { a, b, c }) client.Connect("127.0.0.1", server.Port);
        Gather(a, b, c);
        var main = (MobWorld)typeof(GameServer).GetField("_mobs", priv)!.GetValue(server)!;
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        bool On(NetClient client, int map)
        {
            lock (mobLock) return main.Players.TryGetPos(client.PlayerId, out var p) && p.map == map;
        }
        c.SendState(101, 0, 86, Net.ActStand, 0, false); // he walked off
        Assert.IsTrue(SpinWait.SpinUntil(() => On(c, 101), 5000));

        a.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        var call = WaitCall(b);
        Assert.AreEqual(Battle, call.Map);
        Thread.Sleep(300);
        Assert.IsFalse(c.TryTakeBossCall(out _), "not in the lobby: not called");

        a.SendState(Town, 0, 86, Net.ActStand, 0, false); // the leader is out again, his room is gone
        Assert.IsTrue(SpinWait.SpinUntil(() => On(a, Town), 5000));
        Follow(b, call, 12);
        WaitState(b, e => e.Deaths == 5);
        Assert.AreNotSame(main, RoomOf(server, b), "a new room for him");

        c.SendState(Battle, 14, 86, Net.ActStand, 0, false); // a member who is not the leader goes in by himself
        WaitState(c, e => e.Deaths == 5);
        Assert.AreNotSame(RoomOf(server, b), RoomOf(server, c));
        Thread.Sleep(300);
        Assert.IsFalse(a.TryTakeBossCall(out _), "and calls nobody");
    }

    // The room emptied while the called members were still loading it: it is gone (user 2026-12-23), they get a new one, the same one for both.
    [TestMethod]
    public void Loopback_CalledIntoARoomThatEmptied_GetsANewOne()
    {
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        using var c = new NetClient(_ => { });
        foreach (var client in new[] { a, b, c }) client.Connect("127.0.0.1", server.Port);
        Gather(a, b, c);
        a.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        BossCallEvent first = WaitCall(b), second = WaitCall(c);
        WaitState(a, e => e.Deaths == 5);
        var old = RoomOf(server, a);
        b.SendBossJoin(first.Room);
        c.SendBossJoin(second.Room);
        Thread.Sleep(300); // the server has both words while the leader is still in there
        a.SendState(Town, 0, 86, Net.ActStand, 0, false);
        Assert.IsTrue(SpinWait.SpinUntil(() => RoomOf(server, a) != old, 5000));

        b.SendState(Battle, 12, 86, Net.ActStand, 0, false);
        WaitState(b, e => e.Deaths == 5);
        c.SendState(Battle, 14, 86, Net.ActStand, 0, false);
        WaitState(c, e => e.Deaths == 5);
        Assert.AreNotSame(old, RoomOf(server, b));
        Assert.AreSame(RoomOf(server, b), RoomOf(server, c));
    }

    // A disconnect, or a walk back out, ends a player's part in a room: the next entry is a new one (user 2026-12-25), while the others fight on in the old one.
    [TestMethod]
    public void Loopback_BackAfterADisconnectOrAWalkOut_IsANewRoom()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        EnterTogether(a, 10, b, 12);
        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        Assert.AreEqual(Body, WaitSpawn(b).Mob);
        a.SendDied();
        WaitState(a, e => e.Deaths == 4);
        a.Dispose();

        using var again = new NetClient(_ => { });
        again.Connect("127.0.0.1", server.Port);
        again.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        var fresh = WaitState(again, e => e.Deaths > 0);
        Assert.AreEqual((0, 5), (fresh.MobId, fresh.Deaths));
        var old = RoomOf(server, b);
        Assert.AreNotSame(old, RoomOf(server, again));
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock) Assert.IsNotNull(old.FightOf(Battle), "the fight goes on for the one who stayed");

        b.SendDied();
        WaitState(b, e => e.Deaths == 4);
        b.SendRevived();
        b.SendState(Town, 0, 86, Net.ActStand, 0, false);
        b.SendState(Battle, 12, 86, Net.ActStand, 0, false);
        fresh = WaitState(b, e => e.Deaths == 5);
        Assert.AreEqual(0, fresh.MobId);
        Assert.AreNotSame(old, RoomOf(server, b));
    }

    // A room that closes takes what lies on its ground with it (in a game without a net there is only the one world); other maps keep theirs.
    [TestMethod]
    public void World_Room_ClosingTakesItsGroundDrops()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        world.EnterMap(Town);
        world.Tick(100, new() { (1, Battle, 10, 86) });
        Mesos(world, 0, 86);
        world.DropItem(Town, 0, 86, "", DropKind.Mesos, 0, 0, 5);

        world.Tick(100, new() { (1, Town, 0, 86) });
        Assert.AreEqual(0, world.DropsOn(Battle).Count);
        Assert.AreEqual(1, world.DropsOn(Town).Count);
    }

    // One boss per room (user 2026-12-23): the altar takes no second Eye while the fight runs or after it ended, until the room closes. The next room summons as usual.
    [TestMethod]
    [DataRow(false)] // the body was killed: the 5 minutes to get out
    [DataRow(true)] // nobody has a count left
    public void World_Room_OneBoss_UntilTheRoomCloses(bool countsOut)
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        var one = new List<(int id, int map, float x, float y)> { (1, Battle, 900, 86) };
        world.Tick(100, one);
        bool Sacrifice() => world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1);
        Assert.IsFalse(Sacrifice(), "the fight runs");

        if (countsOut)
        {
            world.JoinRoom(Battle, 1)!.Deaths[1] = 0;
            world.SetDead(1, true);
        }
        else KillAt(world, body);
        world.Tick(100, one);
        if (countsOut) Assert.AreEqual(body.Uid, world.FightOf(Battle)!.BodyUid);
        else Assert.IsNull(world.FightOf(Battle));
        world.SetDead(1, false);
        Assert.IsFalse(Sacrifice(), "the same room");

        world.Tick(100, new() { (1, 1, 0, 0) }); // he leaves: the room closes
        Assert.IsTrue(Sacrifice(), "a new room");
        Assert.IsNull(world.SummonBossBody(Battle));
        var again = world.Tick(1000, one).Spawns.Single(s => s.Mob == Body);
        Assert.AreEqual(Pool, again.Hp);
    }

    // The refused Eye is not eaten: it lies on the ground as an ordinary drop, to be picked up again.
    [TestMethod]
    public void Loopback_EyeAfterTheKill_StaysAGroundDrop()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        a.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        WaitState(a, e => e.Deaths == 5);
        a.SendBossReady(Battle);
        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        Assert.AreEqual(Body, WaitSpawn(a).Mob);

        var mobs = RoomOf(server, a);
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock) mobs.SlayBossBody(Battle);
        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));

        var drop = WaitDrop(a);
        while (drop.Id != ItemData.EyeOfFire) drop = WaitDrop(a); // the body's own drops come first
        Assert.IsTrue(drop.Spawn);
        Assert.AreEqual(ItemData.EyeOfFire, drop.Id);
        lock (mobLock) Assert.IsNull(mobs.FightOf(Battle), "no second boss");
    }

    // A map without a boss has no room: nothing is told, so nothing is drawn there.
    [TestMethod]
    public void World_NormalMap_HasNoRoom()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Town);
        Assert.IsNull(world.JoinRoom(Town, 1));
        world.Tick(2000, new() { (1, 100, 0, 86) });
        Assert.AreEqual(0, world.Events.Take<BossStateEvent>().Count());
    }

    // A member who goes in late sees the platforms as they stand: hidden before
    // the flame, shown while it burns. The 70 s are run on the server's room by hand,
    // and their platforms event is taken there, so only the entry snapshot can tell
    // the late client.
    [TestMethod]
    public void Loopback_LateEntrant_SeesThePlatformsAsTheyStand()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var host = new NetClient(_ => { });
        using var before = new NetClient(_ => { });
        using var during = new NetClient(_ => { });
        foreach (var client in new[] { host, before, during }) client.Connect("127.0.0.1", server.Port);
        Gather(host, before, during);
        host.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        BossCallEvent first = WaitCall(before), second = WaitCall(during);
        host.SendBossReady(Battle);
        Assert.IsTrue(host.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        Assert.AreEqual(Body, WaitSpawn(host).Mob);

        Follow(before, first, 12);
        Assert.IsFalse(WaitPlatforms(before).Shown, "no flame yet");

        var mobs = RoomOf(server, host);
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock)
        {
            Run(mobs, 700, mobs.Players.Snapshot());
            Assert.IsTrue(mobs.Events.Take<BossPlatformsEvent>().Single().Shown, "the flame came up");
        }

        Follow(during, second, 14);
        Assert.IsTrue(WaitPlatforms(during).Shown, "the flame burns");
    }

    // An arm's action reaches every screen (T-20261222220524): the server's world raises it and the tick sends it to both ends.
    [TestMethod]
    public void Loopback_MobActionReachesBothEnds()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        EnterTogether(a, 10, b, 12);

        var mobs = RoomOf(server, a);
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock) mobs.PlayMobAction(7, "skill1");

        foreach (var client in new[] { a, b })
        {
            MobActionEvent got = default;
            Assert.IsTrue(SpinWait.SpinUntil(() => client.TryTake(out got), 5000), "timed out waiting for the mob action");
            Assert.AreEqual(new MobActionEvent(7, "skill1"), got);
        }
    }

    // The same for a ground picture (T-20261222220533): action and place arrive as sent.
    [TestMethod]
    public void Loopback_AreaWarningReachesBothEnds()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = ZakumAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        EnterTogether(a, 10, b, 12);

        var mobs = RoomOf(server, a);
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock) mobs.PlayAreaWarning(7, "attack8", -240, 86);

        foreach (var client in new[] { a, b })
        {
            AreaWarningEvent got = default;
            Assert.IsTrue(SpinWait.SpinUntil(() => client.TryTake(out got), 5000), "timed out waiting for the ground picture");
            Assert.AreEqual(new AreaWarningEvent(7, "attack8", -240, 86), got);
        }
    }

    // The arm slam's clock (pure; T-20261223194333): one slam every 3.3 s from 2.5 s on, none that would land after the flame (70 s); each takes 2, 3, 4 or 6 arms, drawn at random, the same number twice in a row too.
    [TestMethod]
    public void Slam_Every3300_WithARandomCountOf2346()
    {
        var waves = Waves(SlamFight(), 70000);
        CollectionAssert.AreEqual(Enumerable.Range(0, 20).Select(i => 2500 + i * 3300L).ToArray(), waves.Select(w => w.At).ToArray()); // the last one lands at 66.83 s
        var counts = waves.Select(w => w.Arms).ToArray();
        CollectionAssert.AreEquivalent(new[] { 2, 3, 4, 6 }, counts.Distinct().ToArray());
        Assert.IsTrue(counts.Zip(counts.Skip(1)).Any(p => p.First == p.Second), "the same number twice in a row");
    }

    // Never more arms than can slam: a down arm and a bound one do not; with none left, or in stage 3, nothing slams.
    [TestMethod]
    public void Slam_NeverMoreArmsThanCan_AndNotInStage3()
    {
        var fight = SlamFight();
        for (int i = 0; i < 5; i++) fight.ArmDown(i); // slots 5, 6 and 7 stand: arms 105, 106, 107
        var waves = Waves(fight, 70000, bound: uid => uid == 105);
        CollectionAssert.AreEqual(Enumerable.Repeat(2, 20).ToArray(), waves.Select(w => w.Arms).ToArray(), "3 stand, 1 is bound");
        Assert.IsTrue(waves.All(w => w.Uids.OrderBy(u => u).SequenceEqual(new[] { 106, 107 })));

        var three = SlamFight();
        for (int i = 0; i < 5; i++) three.ArmDown(i);
        CollectionAssert.AreEquivalent(new[] { 2, 3 }, Waves(three, 70000).Select(w => w.Arms).Distinct().ToArray(), "3 stand: 4 and 6 take the 3");

        var none = SlamFight();
        Assert.AreEqual(0, Waves(none, 70000, bound: _ => true).Count, "every arm bound");
        var dead = SlamFight();
        for (int i = 0; i < 8; i++) dead.ArmDown(i);
        dead.SettleArmDeaths();
        Assert.AreEqual(2, dead.Stage);
        Assert.AreEqual(0, Waves(dead, 70000).Count, "every arm down");
        var low = SlamFight();
        low.ObserveBodyHp(Pool / 5);
        Assert.AreEqual(0, Waves(low, 70000).Count, "at 20% it stops");
    }

    // A regenerated arm does not slam while it shapes (2 s), and does not count (user 2026-12-23): one that comes back the moment a wave is due is left out; grown, it takes part.
    [TestMethod]
    public void Slam_RegeneratingArm_IsNotPicked_UntilItHasGrown()
    {
        var fight = SlamFight();
        for (int i = 0; i < 7; i++) fight.ArmDown(i); // only arm 107 stands
        fight.TickClock(2500); // the first wave is due
        fight.ArmRegenerated(0, 200); // and slot 0 comes back on the same tick
        CollectionAssert.AreEqual(new[] { 107 }, fight.SlamWaveDue(_ => false, new Random(7)));

        fight.TickClock(1301);
        fight.ArmRegenerated(1, 201); // 1999 ms before the second wave (5800)
        fight.TickClock(1999);
        CollectionAssert.AreEquivalent(new[] { 107, 200 }, fight.SlamWaveDue(_ => false, new Random(7)));

        fight.TickClock(3300); // the third wave: slot 1 has grown
        CollectionAssert.AreEquivalent(new[] { 200, 201 }, fight.SlamWaveDue(uid => uid == 107, new Random(7)));
    }

    // The arms of a wave are picked at random: all eight take part over a part.
    [TestMethod]
    public void Slam_ArmsAreRandom()
    {
        var waves = Waves(SlamFight(), 70000);
        Assert.IsTrue(waves.All(w => w.Uids.Distinct().Count() == w.Arms), "no arm twice in one wave");
        Assert.AreEqual(8, waves.SelectMany(w => w.Uids).Distinct().Count());
        Assert.IsTrue(waves.Where(w => w.Arms == 2).Select(w => string.Join(",", w.Uids.OrderBy(u => u))).Distinct().Count() > 1);
    }

    // No slam while the flame stands; the next arm part's first one comes 2 s after the flame goes.
    [TestMethod]
    public void Slam_NotDuringTheFlame_AndStartsAgainAfterIt()
    {
        var fight = SlamFight();
        Waves(fight, 70000);
        fight.FlamePlanted(900);
        Assert.AreEqual(0, Waves(fight, 50000).Count, "the flame stands");
        fight.FlameEnded(901);
        var next = Waves(fight, 9000);
        CollectionAssert.AreEqual(new long[] { 122000, 125300, 128600 }, next.Select(w => w.At).ToArray());
    }

    // It lands 1.63 s after its start, at the ground circle of each arm that started one (rig: from the arm origin); an arm that went down or was bound on the way lands nothing.
    [TestMethod]
    public void Slam_LandsAt1630_AndIsDroppedWithItsArm()
    {
        var fight = SlamFight();
        fight.TickClock(2500);
        var picked = fight.SlamWaveDue(_ => false, new Random(7));
        fight.TickClock(1629);
        Assert.AreEqual(0, fight.SlamHitsDue(_ => false).Count);
        fight.TickClock(1);
        var hits = fight.SlamHitsDue(_ => false);
        float[] circleX = { -90, -214, -339, -465, 58, 201, 347, 494 }; // the arm origin x 10 plus the circle's offset, arms 1..8
        CollectionAssert.AreEquivalent(picked.Select(uid => (circleX[uid - 100], 86f)).ToList(), hits);
        Assert.AreEqual(0, fight.SlamHitsDue(_ => false).Count, "once");

        foreach (bool down in new[] { true, false })
        {
            var cut = SlamFight();
            cut.TickClock(2500);
            var wave = cut.SlamWaveDue(_ => false, new Random(7));
            cut.TickClock(800);
            if (down) cut.ArmDown(wave[0] - 100);
            Func<int, bool> bound = uid => !down && uid == wave[0];
            Assert.AreEqual(0, cut.SlamHitsDue(bound).Count);
            cut.TickClock(830);
            CollectionAssert.AreEquivalent(wave.Skip(1).Select(uid => (circleX[uid - 100], 86f)).ToList(), cut.SlamHitsDue(_ => false), down ? "the down arm lands nothing" : "nor the bound one, though the bind is gone");
        }
    }

    // The box is WZ MobSkill 176/25 lt(-83,-180) rb(80,26) around the circle on the ground, met by the character's box (29 x 50 over his feet): a plain jump (75 px)
    // stays inside, only feet higher than 180 px are out.
    [TestMethod]
    [DataRow(-97, 0, true)]
    [DataRow(-98, 0, false)]
    [DataRow(94, 0, true)]
    [DataRow(95, 0, false)]
    [DataRow(0, -75, true)]
    [DataRow(0, -180, true)]
    [DataRow(0, -181, false)]
    [DataRow(0, 76, true)]
    [DataRow(0, 77, false)]
    public void Slam_Box(int dx, int dy, bool inside) => Assert.AreEqual(inside, BossFight.InSlamBox(-465, 86, CharaBox.At(-465 + dx, 86 + dy)));

    // The world: it starts the waves itself (the arms' skill1), and at the landing only the players in a circle are told; one jumped high above it and one apart are not.
    [TestMethod]
    public void World_SlamHitsOnlyThePlayersInTheCircle()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var (slams, x) = FirstWave(world);
        CollectionAssert.Contains(new[] { 2, 3, 4, 6 }, slams.Count);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, x, 86), (2, Battle, x, 86 - 200), (3, Battle, 900, 86), (4, 1, x, 86) };
        for (int i = 0; i < 16; i++) world.Tick(100, players);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(), "1.6 s: not yet");
        world.Tick(100, players);
        var hurts = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsTrue(hurts.Count > 0);
        Assert.IsTrue(hurts.All(h => (FixedHurtEvent)h == new FixedHurtEvent(Battle, 100, 1)), string.Join(" ", hurts));
    }

    // An arm destroyed or bound in the middle of its slam hits nobody, and a bound arm starts no new one.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void World_ArmDownOrBoundMidSlam_HitsNobody(bool kill)
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var (slams, x) = FirstWave(world);
        var arms = slams.Select(uid => world.Lives.Single(m => m.Uid == uid)).ToList();
        foreach (var arm in arms)
            if (kill) KillAt(world, arm);
            else arm.Statuses.Add(MobStatusKind.Bind, WzSkillData.ErdaNova, 10000);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, x, 86) };
        for (int i = 0; i < 17; i++) world.Tick(100, players);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count());

        for (int i = 0; i < 50; i++) world.Tick(100, players); // the next two waves (with nobody on the map the room would close)
        var later = world.Events.Take<MobActionEvent>().Select(e => ((MobActionEvent)e).Uid).ToList();
        Assert.IsTrue(later.Count >= 4, $"two slams of at least 2 arms: {later.Count}");
        Assert.IsFalse(later.Any(slams.Contains), "the arms that cannot slam are not picked");
    }

    // A stunned arm is not a bound one (user 2026-12-23): it is picked as before and its slam hits.
    [TestMethod]
    public void World_StunnedArm_StillSlamsAndHits()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        foreach (var arm in world.Lives.Where(m => m.MobId != 8800102))
            arm.Statuses.Add(MobStatusKind.Stun, WzSkillData.FlameHaze, 10000);
        var (slams, x) = FirstWave(world);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, x, 86) };
        for (int i = 0; i < 17; i++) world.Tick(100, players);
        Assert.IsTrue(world.Lives.Single(m => m.Uid == slams[0]).Statuses.Has(MobStatusKind.Stun), "still stunned at the landing");
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any());
    }

    // The server's rounds (T-20261222220531): a round is due 100 ms after the one before was due, so what slow rounds took is made up by the
    // rounds after them, and the fight's clocks (100 ms a round: arm slam, ground flame, arm clap) stay on the real time.
    [TestMethod]
    public void Server_SlowRounds_AreMadeUp_AndSlamFlameAndClapKeepRealTime()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var fight = world.FightOf(Battle)!;
        long opened = fight.NowMs;
        var pacer = new RoundPacer();
        long real = 0, latest = 0;
        var seen = new HashSet<string>();
        for (int round = 1; round <= 800; round++) // 80 s: slams, then the flame at 70 s and its first claps
        {
            real += pacer.NextWaitMs(real);
            world.Tick(100, new());
            foreach (var action in world.Events.Take<MobActionEvent>()) seen.Add(((MobActionEvent)action).Action);
            if (All(world).Any(m => m.MobId == 8800117)) seen.Add("flame");
            latest = Math.Max(latest, real - (fight.NowMs - opened)); // how long after its game time this round's events go out
            real += round % 10 == 0 ? 350 : 5; // every tenth round's work takes 3.5 rounds
        }
        CollectionAssert.IsSubsetOf(new[] { "skill1", "skill3", "flame" }, seen.ToList());
        Assert.IsTrue(latest is >= 0 and <= 300, $"never later than one slow round: {latest} ms");
        Assert.IsTrue(Math.Abs(real - 800 * 100) <= 350, $"80 s of rounds took {real} ms"); // waiting 100 ms after each round would take 112 s
    }

    // Ticks the world to its first wave: the arms that started and the x of one of their circles.
    private static (List<int> Uids, float X) FirstWave(MobWorld world)
    {
        for (int i = 0; i < 24; i++) world.Tick(100, new());
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count(), "the first wave comes 2.5 s after the fight opens");
        world.Tick(100, new());
        var events = world.Events.Take<MobActionEvent>().Select(e => (MobActionEvent)e).ToList();
        Assert.IsTrue(events.All(e => e.Action == "skill1"));
        var arm = world.Lives.Single(m => m.Uid == events[0].Uid);
        return (events.Select(e => e.Uid).ToList(), arm.X + BossFight.SlamCircleX(arm.MobId - 8800103));
    }

    // The clap (T-20261222220528): none before the flame; then one row every 4.5 s from 4.4 s on, only the three row arms (Arm 5..7), and none that would land after the flame's 50 s.
    [TestMethod]
    public void Fight_Claps_EveryFourAndAHalfSeconds_WhileTheFlameStands()
    {
        var fight = SlamFight();
        Assert.AreEqual(0, Claps(fight, 10000).Count, "no flame, no clap");
        fight.FlamePlanted(900);
        long flameAt = fight.NowMs;
        var claps = Claps(fight, 80000);
        CollectionAssert.AreEqual(Enumerable.Range(0, 10).Select(i => flameAt + 4400 + i * 4500L).ToArray(), claps.Select(c => c.At).ToArray());
        CollectionAssert.AreEquivalent(new[] { 104, 105, 106 }, claps.Select(c => c.Uid).Distinct().ToArray(), "at random among the rows");
    }

    // The slam's rules for the clap: a destroyed row is not picked, nor a bound arm, nor one still shaping; with no row left the turn passes, and the clock runs on.
    [TestMethod]
    public void Fight_Claps_OnlyTheRowsThatCan()
    {
        var fight = SlamFight();
        fight.FlamePlanted(900);
        fight.ArmDown(4);
        fight.SettleArmDeaths();
        fight.TickClock(3000);
        fight.ArmRegenerated(4, 200); // shaping until 5 s: not at 4.4 s
        var claps = Claps(fight, 8000, bound: uid => uid is 105 or 106 && fight.NowMs < 5000);
        CollectionAssert.AreEqual(new[] { (8900L, claps.Single().Uid) }, claps.ToArray(), "4.4 s had no row; the next turn is 8.9 s");

        fight.ArmDown(5);
        Assert.IsTrue(Claps(fight, 20000).All(c => c.Uid is 200 or 106), "the middle row is gone");
    }

    // A clap lands 2.1 s after it starts, at its arm's x on its row's floor; one whose arm is bound or destroyed before that is dropped.
    [TestMethod]
    public void Fight_ClapLands_UnlessItsArmIsBoundOrDestroyed()
    {
        foreach (string how in new[] { "lands", "bound", "destroyed" })
        {
            var fight = SlamFight();
            fight.FlamePlanted(900);
            var rng = new Random(7);
            fight.TickClock(4400);
            int uid = fight.ClapDue(_ => false, rng);
            int slot = uid - 100;
            if (how == "destroyed") fight.ArmDown(slot);
            fight.TickClock(2000);
            Assert.AreEqual(0, fight.ClapHitsDue(_ => how == "bound").Count, "2.0 s: not yet");
            fight.TickClock(100);
            var hits = fight.ClapHitsDue(_ => false);
            if (how == "destroyed") Assert.AreEqual(0, hits.Count, how);
            else if (how == "lands") CollectionAssert.AreEqual(new[] { (10f, BossFight.ClapRowY(slot)) }, hits.ToArray()); // 10: SlamFight plants its arms there
            else Assert.AreEqual(0, hits.Count, how); // bound at 2.0 s: dropped then
        }
    }

    // The boxes: the clap's row (600 each way: the whole side platforms with the arm at x -10; 60 up from the floor) and the flame's WZ frame (the whole floor, 73 up).
    [TestMethod]
    public void ClapAndFlameBoxes()
    {
        CollectionAssert.AreEqual(new[] { -198f, -113f, -19f }, new[] { BossFight.ClapRowY(4), BossFight.ClapRowY(5), BossFight.ClapRowY(6) });
        Assert.IsTrue(BossFight.InClapBox(-10, -198, CharaBox.At(-550, -198)) && BossFight.InClapBox(-10, -198, CharaBox.At(554, -201)), "both sides, the upper right platform too");
        Assert.IsTrue(BossFight.InClapBox(-10, -113, CharaBox.At(589, -113)), "the far end of the right middle platform");
        Assert.IsTrue(BossFight.InClapBox(-10, -113, CharaBox.At(-400, -173)));
        Assert.IsFalse(BossFight.InClapBox(-10, -113, CharaBox.At(-400, -174)), "above the box");
        Assert.IsTrue(BossFight.InClapBox(-10, -113, CharaBox.At(-400, -63)), "his head still in the row");
        Assert.IsFalse(BossFight.InClapBox(-10, -113, CharaBox.At(-400, -62)), "wholly under the row");
        Assert.IsTrue(BossFight.InClapBox(-10, -113, CharaBox.At(-624, -113)), "the edge of his box");
        Assert.IsFalse(BossFight.InClapBox(-10, -113, CharaBox.At(-625, -113)));
        Assert.IsTrue(BossFight.InFlameBox(-60, 86, CharaBox.At(-550, 86)) && BossFight.InFlameBox(-60, 86, CharaBox.At(590, 86)), "the whole floor");
        Assert.IsTrue(BossFight.InFlameBox(-60, 86, CharaBox.At(0, 13)));
        Assert.IsFalse(BossFight.InFlameBox(-60, 86, CharaBox.At(0, 12)), "jumped over it");
        Assert.IsFalse(BossFight.InFlameBox(-60, 86, CharaBox.At(400, -19)), "the lowest platform is clear of it");
    }

    // The flame burns everyone standing in it, every 0.1 s, and nobody on a platform; nothing once stage 1 is over.
    [TestMethod]
    public void World_FlameBurnsEveryoneOnTheFloor_EveryTick()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -500, 86), (2, Battle, 400, 86), (3, Battle, 400, -19) };
        List<int> Burnt() => world.Tick(100, players).Hurts.Where(h => h.Mob == 8800117).Select(h => h.Victim).ToList();
        for (int i = 0; i < 700; i++) Assert.AreEqual(0, Burnt().Count, "no flame for 70 s, and none on the tick it appears");
        Assert.IsTrue(All(world).Any(m => m.MobId == 8800117));
        for (int i = 0; i < 10; i++) CollectionAssert.AreEqual(new[] { 1, 2 }, Burnt(), $"tick {i} of the flame");

        body.Hp = body.MaxHp / 10; // stage 3: the flame goes with stage 1
        Assert.AreEqual(0, Burnt().Count);
        world.Events.Take<MobActionEvent>();
        Run(world, 100, players);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count(a => a.Uid != body.Uid), "and no clap (nor slam) past stage 1"); // the body has its stage 3 moves
    }

    // The world: in the flame part it starts the claps itself (the row arm's skill3), only who stands in the row is told at the landing, and no clap comes once the flame is gone.
    [TestMethod]
    public void World_ClapHitsOnlyTheRow_AndStopsWithTheFlame()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -430, -113), (2, Battle, -400, -198), (3, Battle, -430, -19), (4, Battle, 10, 86) };
        while (!All(world).Any(m => m.MobId == 8800117)) world.Tick(100, players);
        foreach (var arm in world.Lives.Where(m => m.MobId is 8800107 or 8800109))
            arm.Statuses.Add(MobStatusKind.Bind, WzSkillData.ErdaNova, 60000); // only the middle row can
        world.Events.Take<MobActionEvent>();
        world.Events.Take<FixedHurtEvent>();

        Run(world, 43, players);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count());
        Run(world, 1, players);
        var middle = world.Lives.Single(m => m.MobId == 8800108);
        CollectionAssert.AreEqual(new IWorldEvent[] { new MobActionEvent(middle.Uid, "skill3") }, world.Events.Take<MobActionEvent>().ToArray());
        Run(world, 20, players);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count(), "2.0 s: not yet");
        Run(world, 1, players);
        CollectionAssert.AreEqual(new IWorldEvent[] { new FixedHurtEvent(Battle, 100, 1) }, world.Events.Take<FixedHurtEvent>().ToArray());

        while (All(world).Any(m => m.MobId == 8800117)) world.Tick(100, players);
        world.Events.Take<MobActionEvent>();
        Run(world, 300, players);
        Assert.IsFalse(world.Events.Take<MobActionEvent>().Any(e => ((MobActionEvent)e).Action == "skill3"), "the arm part: no clap");
    }

    // Runs the fight's clock in 100 ms steps and lists the claps that start.
    private static List<(long At, int Uid)> Claps(BossFight fight, int ms, Func<int, bool>? bound = null)
    {
        var rng = new Random(7);
        var claps = new List<(long At, int Uid)>();
        for (int t = 0; t < ms; t += 100)
        {
            fight.TickClock(100);
            int uid = fight.ClapDue(bound ?? (_ => false), rng);
            if (uid != 0) claps.Add((fight.NowMs, uid));
        }
        return claps;
    }

    // A fight with all eight arms standing on the battle ground: arm N's uid is 99 + N.
    private static BossFight SlamFight()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        for (int i = 0; i < 8; i++) fight.ArmPlanted(i, 100 + i, 10, 86);
        return fight;
    }

    // Runs the fight's clock in 100 ms steps and lists the waves that start.
    private static List<(long At, int Arms, List<int> Uids)> Waves(BossFight fight, int ms, Func<int, bool>? bound = null)
    {
        var rng = new Random(7);
        var waves = new List<(long At, int Arms, List<int> Uids)>();
        for (int t = 0; t < ms; t += 100)
        {
            fight.TickClock(100);
            var uids = fight.SlamWaveDue(bound ?? (_ => false), rng);
            if (uids.Count > 0) waves.Add((fight.NowMs, uids.Count, uids));
        }
        return waves;
    }

    // The arm grab (T-20261222220539). A stage-2 fight with arm 1 back and shaped (uid 200, at 10/86: its box is x -334..-124, y 46..86).
    private static BossFight GrabFight()
    {
        var fight = SlamFight();
        for (int i = 0; i < 8; i++) fight.ArmDown(i);
        Assert.IsTrue(fight.SettleArmDeaths());
        fight.ArmRegenerated(0, 200);
        fight.TickClock(BossFight.RegenPlayMs);
        return fight;
    }

    // Runs the grabs alone in 100 ms steps; At is the time since this call started.
    private static List<(int At, BossFight.GrabStep Step)> Grabs(BossFight fight, int ms, List<(int Id, float X, float Y)> living, Func<int, bool>? invincible = null, Func<int, bool>? bound = null)
    {
        var rng = new Random(7);
        var steps = new List<(int At, BossFight.GrabStep Step)>();
        for (int at = 0; at < ms; at += 100)
        {
            foreach (var step in fight.TickGrabs(living.Select(p => (p.Id, CharaBox.At(p.X, p.Y))).ToList(), invincible ?? (_ => false), bound ?? (_ => false), rng)) steps.Add((at, step));
            fight.TickClock(100);
        }
        return steps;
    }

    private static readonly List<(int Id, float X, float Y)> OneInTheBox = new() { (1, -230, 86), (2, -600, 86) };

    [TestMethod]
    [DataRow(0, -348, 86, true)]
    [DataRow(0, -349, 86, false)]
    [DataRow(0, -110, 46, true)]
    [DataRow(0, -109, 86, false)]
    [DataRow(0, -230, 45, false)]
    [DataRow(0, -230, 136, true)]
    [DataRow(0, -230, 137, false)]
    [DataRow(4, 130, 86, true)]
    [DataRow(4, 368, 46, true)]
    [DataRow(4, 369, 86, false)]
    [DataRow(4, -230, 86, false)]
    public void Grab_Box(int slot, int x, int y, bool inside) => Assert.AreEqual(inside, BossFight.InGrabBox(slot, 10, 86, CharaBox.At(x, y)));

    [TestMethod]
    public void Grab_CatchesAfterTheReachStarts_HoldsAndKillsAfter20s_ThenComesBack()
    {
        var steps = Grabs(GrabFight(), 21000, OneInTheBox);
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[]
        {
            (0, new(200, "attack1")),
            (500, new(200, null, 1, Held: true)),
            (1400, new(200, "holdStand")), // 1333 ms, on the next 100 ms step
            (20500, new(200, "holdFail", 1, Dies: true)),
        }, steps);
    }

    // A teammate's hit on the holding arm lets him go (the held one's own never does); the next reach is 20 s after the last one started.
    [TestMethod]
    public void Grab_ATeammatesHitOnTheArmLetsGo_AndTheCooldownHolds()
    {
        var fight = GrabFight();
        Grabs(fight, 2000, OneInTheBox);
        fight.ArmStruck(200, 1); // the held one himself
        Assert.AreEqual(0, Grabs(fight, 100, OneInTheBox).Count);
        fight.ArmStruck(201, 2); // another arm
        Assert.AreEqual(0, Grabs(fight, 100, OneInTheBox).Count);
        fight.ArmStruck(200, 2);
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[] { (0, new(200, "holdFail", 1)) }, Grabs(fight, 100, OneInTheBox));
        var later = Grabs(fight, 18500, OneInTheBox); // 2.3 s .. 20.8 s after the reach started
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[] { (17700, new(200, "attack1")), (18200, new(200, null, 1, Held: true)) }, later);
    }

    // A hit from before the catch does not count: the arm was holding nobody then.
    [TestMethod]
    public void Grab_AHitBeforeTheCatch_DoesNotFreeTheOneCaughtAfter()
    {
        var fight = GrabFight();
        Grabs(fight, 100, OneInTheBox);
        fight.ArmStruck(200, 2);
        Assert.IsTrue(Grabs(fight, 1000, OneInTheBox).All(s => s.Step.Action != "holdFail"));
    }

    // At most one player is held: while an arm reaches or holds, no other arm reaches. When he is freed, the next one may.
    [TestMethod]
    public void Grab_AtMostOneHeld()
    {
        var fight = GrabFight();
        fight.ArmRegenerated(4, 201); // Arm 5: its box is the right side
        fight.TickClock(BossFight.RegenPlayMs);
        var both = new List<(int Id, float X, float Y)> { (1, -230, 86), (2, 250, 86) };
        var steps = Grabs(fight, 5000, both);
        Assert.IsTrue(steps.All(s => s.Step.ArmUid == 200), "the other arm stays still");
        Assert.AreEqual(1, steps.Count(s => s.Step.Held));
        fight.ArmStruck(200, 2);
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[] { (0, new(200, "holdFail", 1)), (0, new(201, "attack1")) }, Grabs(fight, 100, both));
    }

    [TestMethod]
    public void Grab_TheHeldOneDeadOrGone_OrTheArmGone_LetsGo()
    {
        var fight = GrabFight();
        Grabs(fight, 1000, OneInTheBox);
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[] { (0, new(200, "holdFail", 1)) }, Grabs(fight, 100, new() { (2, -600, 86) }));

        fight = GrabFight();
        Grabs(fight, 1000, OneInTheBox);
        fight.ArmDown(0);
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[] { (0, new(200, null, 1)) }, Grabs(fight, 1000, OneInTheBox));
    }

    [TestMethod]
    public void Grab_NeverAlone_NorTheInvincible_NorWithABoundArm_NorOutOfStage2()
    {
        Assert.AreEqual(0, Grabs(GrabFight(), 3000, new() { (1, -230, 86) }).Count, "one living player");
        Assert.AreEqual(0, Grabs(GrabFight(), 3000, OneInTheBox, invincible: id => id == 1).Count, "invincible");
        Assert.AreEqual(0, Grabs(GrabFight(), 3000, OneInTheBox, bound: _ => true).Count, "bound");
        var first = SlamFight(); // stage 1
        CollectionAssert.AreEqual(Array.Empty<(int, BossFight.GrabStep)>(), Grabs(first, 3000, OneInTheBox));
    }

    // He left the box before the catch: the arm comes back empty when its reach is over.
    [TestMethod]
    public void Grab_NobodyThereAtTheCatch_ComesBackEmpty()
    {
        var fight = GrabFight();
        Grabs(fight, 100, OneInTheBox);
        CollectionAssert.AreEqual(new (int, BossFight.GrabStep)[] { (1300, new(200, "holdFail")) },
            Grabs(fight, 3000, new() { (1, 0, 86), (2, -600, 86) }));
    }

    // A grabbing arm starts no slam; it slams again when it is back.
    [TestMethod]
    public void Grab_TheArmStartsNoSlamMeanwhile()
    {
        var fight = GrabFight();
        Grabs(fight, 100, OneInTheBox);
        Assert.AreEqual(0, Waves(fight, 10000).Count, "the only arm has the grab running");
        fight.ArmDown(0);
        Grabs(fight, 100, OneInTheBox);
        fight.ArmRegenerated(0, 201);
        fight.TickClock(BossFight.RegenPlayMs);
        Assert.AreEqual(1, Waves(fight, 100).Count);
        Assert.AreEqual(0, Grabs(fight, 100, OneInTheBox).Count, "in its slam: no reach");
    }

    // In the world: the arm a charge brought takes one of two players; only he is told, and he dies 20 s later. Alone, or invincible, nobody is taken.
    [TestMethod]
    [DataRow(2, false, true)]
    [DataRow(1, false, false)]
    [DataRow(2, true, false)]
    public void World_GrabTellsTheHeldOne(int count, bool invincible, bool grabbed)
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -230, 86), (2, Battle, -900, 86) }.Take(count).ToList();
        foreach (var p in players) world.Players.SetPos(p.id, p.map, p.x, p.y, false);
        world.Players.SetInvincible(1, invincible);
        world.ForceBossStage2(Battle);
        world.Tick(100, players); // the first charge: two arms come back
        var fight = world.FightOf(Battle)!;
        fight.CancelCharge(); // no explosion in this test
        // exactly arm 1 (a grab arm) stands, whichever two the charge brought
        foreach (var arm in world.Lives.Where(m => m.MobId is >= 8800103 and <= 8800110).ToList()) KillAt(world, arm);
        typeof(MobWorld).GetMethod("RegenArm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(world, new object[] { fight, 0, 1 });
        int uid = fight.ArmUidOf(0);
        var grabs = new List<GrabEvent>();
        var hurts = new List<FixedHurtEvent>();
        for (int i = 0; i < 230; i++)
        {
            world.Tick(100, players);
            grabs.AddRange(world.Events.Take<GrabEvent>());
            hurts.AddRange(world.Events.Take<FixedHurtEvent>().Cast<FixedHurtEvent>().Where(h => h.Owner == 1 && h.Pct == 100));
        }
        if (!grabbed)
        {
            Assert.AreEqual(0, grabs.Count);
            return;
        }
        CollectionAssert.AreEqual(new[] { new GrabEvent(Battle, uid, 1), new GrabEvent(Battle, 0, 1) }, grabs.Take(2).ToList());
        Assert.IsTrue(hurts.Count > 0);
    }

    // In the world: the held one's own swing and a DoT tick leave him in the hand; a teammate's swing on the arm lets him go.
    [TestMethod]
    public void World_OnlyATeammatesSwingFreesTheHeldOne()
    {
        using var assets = ZakumAssets();
        assets.AddWzSkill(FirePoisonCombatTests.InfernoData());
        var (world, _) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -230, 86), (2, Battle, -900, 86) };
        foreach (var p in players) world.Players.SetPos(p.id, p.map, p.x, p.y, false);
        world.ForceBossStage2(Battle);
        world.Tick(100, players);
        var fight = world.FightOf(Battle)!;
        fight.CancelCharge();
        foreach (var standing in world.Lives.Where(m => m.MobId is >= 8800103 and <= 8800110).ToList()) KillAt(world, standing);
        typeof(MobWorld).GetMethod("RegenArm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(world, new object[] { fight, 0, 1 });
        int uid = fight.ArmUidOf(0);
        var grabs = new List<GrabEvent>();
        void Ticks(int n)
        {
            for (int i = 0; i < n; i++)
            {
                world.Tick(100, players);
                grabs.AddRange(world.Events.Take<GrabEvent>());
            }
        }
        for (int i = 0; i < 60 && grabs.Count == 0; i++) Ticks(1);
        CollectionAssert.AreEqual(new[] { new GrabEvent(Battle, uid, 1) }, grabs);
        var arm = world.Lives.Single(m => m.Uid == uid);
        void Swing(int attacker) =>
            Assert.IsTrue(world.Strike(Battle, arm.X, arm.Y, arm.X >= 10, new Random(7), Progression.Beginner, attacker: attacker).Any(h => h.Uid == uid), "the swing hits the arm");

        Swing(1);
        Ticks(3);
        Assert.AreEqual(1, grabs.Count, "his own swing");
        var pulse = world.SkillStrike(Battle, arm.X, arm.Y, arm.X >= 10, new Random(7), Progression.Beginner, WzSkillData.InfernoAura, 400, attacker: 2);
        Assert.IsTrue(pulse.Any(h => h.Uid == uid), "the aura's pulse hits the arm");
        Ticks(3);
        Assert.AreEqual(1, grabs.Count, "a teammate's switched-on Inferno Aura pulses by itself");
        Swing(2);
        Ticks(1);
        Assert.AreEqual(new GrabEvent(Battle, 0, 1), grabs[^1]);
    }

    // In the world: a slam of another arm judges the held one by his box like anyone (user 2026-12-24): at the hand's height it does not meet the circle's.
    [TestMethod]
    public void World_TheHeldOneTakesASlam_ByHisBox()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -230, 86), (2, Battle, -900, 86) };
        foreach (var p in players) world.Players.SetPos(p.id, p.map, p.x, p.y, false);
        world.ForceBossStage2(Battle);
        world.Tick(100, players);
        var fight = world.FightOf(Battle)!;
        fight.CancelCharge();
        foreach (var standing in world.Lives.Where(m => m.MobId is >= 8800103 and <= 8800110).ToList()) KillAt(world, standing);
        var regen = typeof(MobWorld).GetMethod("RegenArm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        regen.Invoke(world, new object[] { fight, 0, 1 });
        var grabs = new List<GrabEvent>();
        for (int i = 0; i < 60 && grabs.Count == 0; i++)
        {
            world.Tick(100, players);
            grabs.AddRange(world.Events.Take<GrabEvent>());
        }
        Assert.AreEqual(1, grabs.Single().Owner);

        regen.Invoke(world, new object[] { fight, 7, 1 }); // the second arm: it slams, the holding one does not
        float circle = world.Lives.Single(m => m.Uid == fight.ArmUidOf(7)).X + BossFight.SlamCircleX(7);
        players[0] = (1, Battle, circle, -140); // in the hand's height, over the circle
        players[1] = (2, Battle, circle, 86); // the control: on the floor under him
        world.Events.Take<FixedHurtEvent>().Count();
        var hurts = new List<FixedHurtEvent>();
        for (int i = 0; i < 80 && hurts.Count == 0; i++)
        {
            world.Tick(100, players);
            hurts.AddRange(world.Events.Take<FixedHurtEvent>());
        }
        CollectionAssert.AreEqual(new[] { new FixedHurtEvent(Battle, BossFight.SlamDamagePct, 2) }, hurts);
    }

    // A slam reads the player's height too (the local world's player has id 0).
    [TestMethod]
    public void World_ASlamReadsTheHeight()
    {
        using var assets = ZakumAssets();
        var (world, _) = ArrivedFight(assets);
        var players = new List<(int id, int map, float x, float y)> { (0, Battle, -900, 86) };
        world.ForceBossStage2(Battle);
        world.Tick(100, players);
        var fight = world.FightOf(Battle)!;
        fight.CancelCharge();
        foreach (var standing in world.Lives.Where(m => m.MobId is >= 8800103 and <= 8800110).ToList()) KillAt(world, standing);
        typeof(MobWorld).GetMethod("RegenArm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(world, new object[] { fight, 7, 1 });
        float circle = world.Lives.Single(m => m.Uid == fight.ArmUidOf(7)).X + BossFight.SlamCircleX(7);
        world.Events.Take<FixedHurtEvent>().Count();
        List<FixedHurtEvent> Hurts(float y)
        {
            players[0] = (0, Battle, circle, y);
            var hurts = new List<FixedHurtEvent>();
            for (int i = 0; i < 80; i++)
            {
                world.Tick(100, players);
                hurts.AddRange(world.Events.Take<FixedHurtEvent>());
            }
            return hurts;
        }
        Assert.AreEqual(0, Hurts(-140).Count, "up in the air over the circle");
        CollectionAssert.Contains(Hurts(86), new FixedHurtEvent(Battle, BossFight.SlamDamagePct, 0), "the control: on the floor he is hit");
    }

    // The attacks of the summons, from the exported WZ data of the repo (skips without assets/).
    [TestMethod]
    public void MinionMove_ReadsTheWzAttacks()
    {
        DirectoryInfo? d = new(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "assets", "mobskill.json"))) d = d.Parent;
        if (d == null) Assert.Inconclusive("no exported assets above the test output: run `zakum` first");
        var server = new ServerAssets(Path.Combine(d!.FullName, "assets"));
        MinionMove Of(int mob) => server.Minion(mob).Moves[^1];
        (string, int, int, int, int, PlayerStatus?, int) Numbers(MinionMove m) => (m.Action, m.DurationMs, m.JudgeMs, m.CooldownMs, m.Pct, m.Status, m.Prop);

        Assert.AreEqual(("attack1", 1600, 1060, 2600, 10, PlayerStatus.Poison, 100), Numbers(Of(8800113))); // the next one 1 s after the animation
        Assert.AreEqual(("attack1", 1600, 1060, 2600, 10, PlayerStatus.Slow, 100), Numbers(Of(8800114)));
        Assert.AreEqual(("attack1", 1500, 600, 2500, 10, PlayerStatus.Reverse, 8), Numbers(Of(8800115)));
        Assert.AreEqual(("skill1", 900, 900, 60000, 0, PlayerStatus.Stun, 50), Numbers(Of(8800111)));
        Assert.AreEqual((8800113, 0), (Of(8800113).NormalMob, Of(8800111).NormalMob));
        Assert.AreEqual((1, 2), (server.Minion(8800113).Moves.Count, server.Minion(8800111).Moves.Count));
        Assert.AreEqual(0, server.Minion(8800112).Moves.Count);

        var power = server.Minion(8800111).Moves[0]; // MobSkill 110/1, before the stun in WZ list order
        Assert.AreEqual(("skill1", 900, 900, 10000, new MobPowerUp(-300, -200, 300, 200, 115, 30000)), (power.Action, power.DurationMs, power.JudgeMs, power.CooldownMs, power.Power));
        Assert.IsNull(power.Reaches);

        var pachu = server.Minion(8800116);
        var blast = pachu.Blast!;
        Assert.AreEqual(0, pachu.Moves.Count, "nothing while it lives");
        Assert.AreEqual((20000L, 480, 10, 8800116, PlayerStatus.Blind, 100), (blast.Hp, blast.JudgeMs, blast.Pct, blast.NormalMob, blast.Status, blast.Prop));
        Assert.IsTrue(blast.Reaches(CharaBox.At(-124, 0)) && blast.Reaches(CharaBox.At(134, 0)) && blast.Reaches(CharaBox.At(0, 66)));
        Assert.IsFalse(blast.Reaches(CharaBox.At(-125, 0)) || blast.Reaches(CharaBox.At(135, 0)) || blast.Reaches(CharaBox.At(0, 67)) || blast.Reaches(CharaBox.At(0, -121)));

        var punco = Of(8800113).Reaches!; // the circle: the box's nearest point counts
        Assert.IsTrue(punco(CharaBox.At(-29 - 280 - 14.5f, -130 + 25)));
        Assert.IsFalse(punco(CharaBox.At(-29 - 281 - 14.5f, -130 + 25)));
        Assert.IsTrue(Of(8800114).Reaches!(CharaBox.At(-58, -145 + 280 + 50)));
        Assert.IsFalse(Of(8800114).Reaches!(CharaBox.At(-58, -145 + 281 + 50)));
        Assert.IsTrue(Of(8800111).Reaches!(CharaBox.At(314, -120)));
        Assert.IsFalse(Of(8800111).Reaches!(CharaBox.At(315, -120)));
    }

    // The Zakum set with the Cuzco's and the Boogie's attacks (the WZ numbers; the Boogie's chance raised to 100 so the stun is sure).
    private static TempAssets MinionAssets()
    {
        var assets = ZakumAssets();
        string Action(string name, int delay) => "{\"Name\":\"" + name + "\",\"Frames\":[{\"Image\":\"\",\"Delay\":" + delay + "}]}";
        File.WriteAllText(Path.Combine(assets.Dir, "mob", "8800114.json"),
            """{"MobId":8800114,"MaxHp":1000000000,"Boss":true,"Speed":120,"Attacks":[{"Index":0,"Action":1,"FixDamR":10,"Disease":126,"Level":18,"AttackAfter":1060,"Range":{"SpX":-58,"SpY":-145,"R":280}}],"Actions":[""" +
            Action("fly", 800) + "," + Action("attack1", 1600) + "]}");
        File.WriteAllText(Path.Combine(assets.Dir, "mob", "8800111.json"),
            """{"MobId":8800111,"MaxHp":1000000000,"Boss":true,"Speed":100,"Skills":[{"Skill":123,"Level":1,"Action":1}],"Actions":[""" +
            Action("stand", 880) + "," + Action("skill1", 900) + "]}");
        File.WriteAllText(Path.Combine(assets.Dir, "mobskill.json"),
            """{"Skills":[{"SkillId":123,"Level":1,"Interval":60,"Time":3,"Prop":100,"LtX":-300,"LtY":-120,"RbX":300,"RbY":120},{"SkillId":126,"Level":18,"Time":4,"Prop":100}]}""");
        return assets;
    }

    // Stage 2 with its ten summons planted and no explosion; one player at the body's feet.
    private static (MobWorld world, List<(int id, int map, float x, float y)> players) MinionFight(TempAssets assets)
    {
        var (world, body) = ArrivedFight(assets);
        for (int id = 8800103; id <= 8800110; id++)
            KillAt(world, world.Lives.Single(m => m.MobId == id));
        world.Tick(100, new()); // the charge starts: the summons
        world.FightOf(Battle)!.CancelCharge();
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<MobActionEvent>();
        return (world, new() { (1, Battle, body.X, body.Y) });
    }

    // Ticks and records, per tick (1 = the first), the summons' actions and the hits of their attacks (the arms slam on their own clock: left out).
    private static (List<(int At, MobActionEvent Event)> Actions, List<(int At, FixedHurtEvent Event)> Hits) MinionTicks(MobWorld world, int ticks, List<(int id, int map, float x, float y)> players)
    {
        var actions = new List<(int, MobActionEvent)>();
        var hits = new List<(int, FixedHurtEvent)>();
        for (int at = 1; at <= ticks; at++)
        {
            world.Tick(100, players);
            actions.AddRange(world.Events.Take<MobActionEvent>().Where(a => world.Lives.Any(m => m.Uid == a.Uid && m.MobId is >= 8800111 and <= 8800115)).Select(a => (at, a)));
            hits.AddRange(world.Events.Take<FixedHurtEvent>().Where(h => h.NormalMob != 0 || h.Status != null).Select(h => (at, h)));
        }
        return (actions, hits);
    }

    [TestMethod]
    public void Minions_AttackWhenReady_HitAfterTheWzDelay_AndAgainASecondAfterTheAnimation()
    {
        using var assets = MinionAssets();
        var (world, players) = MinionFight(assets);
        var cuzco = world.Lives.First(m => m.MobId == 8800114);
        var (actions, hits) = MinionTicks(world, 11, players);
        var at = (cuzco.X, cuzco.Y);
        Assert.AreEqual(1, actions.Count(a => a.Event.Uid == cuzco.Uid && a.At == 1 && a.Event.Action == "attack1"));
        Assert.AreEqual(0, hits.Count(h => h.Event.NormalMob == 8800114), "1000 ms in: not yet");
        (_, hits) = MinionTicks(world, 1, players);
        Assert.AreEqual(at, (cuzco.X, cuzco.Y), "it stands while it attacks");
        CollectionAssert.AreEqual(new[] { new FixedHurtEvent(Battle, 10, 1, Status: PlayerStatus.Slow, NormalMob: 8800114), new FixedHurtEvent(Battle, 10, 1, Status: PlayerStatus.Slow, NormalMob: 8800114) },
            hits.Select(h => h.Event).Where(h => h.NormalMob == 8800114).ToList(), "the two Cuzco");
        (actions, _) = MinionTicks(world, 14, players); // ticks 13..26: the animation ends on tick 17, and 1 s goes by
        Assert.AreEqual(0, actions.Count(a => a.Event.Uid == cuzco.Uid));
        (actions, _) = MinionTicks(world, 1, players);
        Assert.AreEqual(1, actions.Count(a => a.Event.Uid == cuzco.Uid), "again 1 s after the animation");
    }

    // The Boogie's stun is a skill: no damage, no NormalMob, and the next one comes after WZ interval 60 s.
    [TestMethod]
    public void Minions_TheBoogieStuns_EverySixtySeconds()
    {
        using var assets = MinionAssets();
        var (world, players) = MinionFight(assets);
        var boogies = world.Lives.Where(m => m.MobId == 8800111).Select(m => m.Uid).ToHashSet(); // the next charge brings more: these two only
        var (actions, hits) = MinionTicks(world, 599, players);
        CollectionAssert.AreEqual(new[] { new FixedHurtEvent(Battle, 0, 1, Status: PlayerStatus.Stun), new FixedHurtEvent(Battle, 0, 1, Status: PlayerStatus.Stun) },
            hits.Where(h => h.At <= 20 && h.Event.NormalMob == 0).Select(h => h.Event).ToList(), "the two Boogie, once each");
        Assert.AreEqual(2, actions.Count(a => boogies.Contains(a.Event.Uid)));
        (actions, _) = MinionTicks(world, 20, players);
        Assert.AreEqual(2, actions.Count(a => boogies.Contains(a.Event.Uid)), "again 60 s after the start");
    }

    [TestMethod]
    public void Minions_NothingWithNoLivingPlayerInRange_AndAStunDropsTheBlow()
    {
        using var assets = MinionAssets();
        var (world, players) = MinionFight(assets);
        var far = new List<(int id, int map, float x, float y)> { (1, Battle, players[0].x + 5000, players[0].y) };
        Assert.AreEqual(0, MinionTicks(world, 20, far).Actions.Count);
        world.SetDead(1, true);
        foreach (var m in world.Lives.Where(m => m.MobId is >= 8800111 and <= 8800115)) (m.X, m.Y) = (players[0].x, players[0].y);
        Assert.AreEqual(0, MinionTicks(world, 20, players).Actions.Count, "the dead are no target");
        world.SetDead(1, false);

        var (actions, _) = MinionTicks(world, 5, players);
        Assert.IsTrue(actions.Count > 0);
        foreach (var m in world.Lives.Where(m => m.MobId is >= 8800111 and <= 8800115)) m.Statuses.Add(MobStatusKind.Stun, WzSkillData.FlameHaze, 3000);
        var after = MinionTicks(world, 29, players);
        Assert.AreEqual(0, after.Hits.Count, "the blows not yet struck are gone");
        Assert.AreEqual(0, after.Actions.Count, "a stunned summon starts nothing");
    }

    // A summon that dies after its attack started and before the judge moment hits nobody.
    [TestMethod]
    public void Minions_OneThatDiesBeforeTheBlow_HitsNobody()
    {
        using var assets = MinionAssets();
        var (world, players) = MinionFight(assets);
        var cuzco = world.Lives.Where(m => m.MobId == 8800114).ToList();
        var (actions, _) = MinionTicks(world, 5, players);
        Assert.AreEqual(2, actions.Count(a => cuzco.Any(m => m.Uid == a.Event.Uid)), "both Cuzco have started");
        foreach (var m in cuzco) KillAt(world, m);
        var (_, hits) = MinionTicks(world, 20, players);
        Assert.AreEqual(0, hits.Count(h => h.Event.NormalMob == 8800114));
    }

    // MobSkill 110 (T-20261224201227): the Boogie's first cast, over lt(-300,-200) rb(300,200) round it, every 10 s: those mobs do 115% of their body damage for 30 s.
    [TestMethod]
    public void Minions_TheBoogiePowersUp_BodyDamageOfTheMobsInRange_For30s()
    {
        using var assets = MinionAssets();
        File.WriteAllText(Path.Combine(assets.Dir, "mob", "8800111.json"),
            """{"MobId":8800111,"MaxHp":1000000000,"Boss":true,"Speed":100,"Touch":1000,"Skills":[{"Skill":110,"Level":1,"Action":1}],"Actions":[{"Name":"stand","Frames":[{"Image":"","Delay":880}]},{"Name":"skill1","Frames":[{"Image":"","Delay":900}]}]}""");
        File.WriteAllText(Path.Combine(assets.Dir, "mobskill.json"),
            """{"Skills":[{"SkillId":110,"Level":1,"Interval":10,"Time":30,"X":115,"LtX":-300,"LtY":-200,"RbX":300,"RbY":200},{"SkillId":126,"Level":18,"Time":4,"Prop":100}]}""");
        var (world, players) = MinionFight(assets);
        var boogies = world.Lives.Where(m => m.MobId == 8800111).ToList();
        var far = world.Lives.First(m => m.MobId == 8800112);
        var near = world.Lives.Last(m => m.MobId == 8800112); // one whose body hurts
        foreach (var m in world.Lives.Where(m => m.MobId is >= 8800111 and <= 8800115)) { m.Touch = 1000; (m.X, m.Y) = (players[0].x, players[0].y); }
        far.X += 2000;
        world.Events.Take<MobPowerEvent>();
        var events = new List<MobPowerEvent>();
        void Ticks(int n)
        {
            for (int i = 0; i < n; i++)
            {
                world.Tick(100, players);
                events.AddRange(world.Events.Take<MobPowerEvent>().Cast<MobPowerEvent>());
            }
        }

        Ticks(9);
        Assert.AreEqual(0, events.Count, "as skill1 ends, not before");
        Ticks(1);
        Assert.AreEqual((1150L, 1000L), (near.BodyDamage, far.BodyDamage));
        Assert.IsTrue(boogies.All(b => b.BodyDamage == 1150), "itself too");
        Assert.IsTrue(events.Any(e => e.Uid == near.Uid && e is { Ms: 30000, Cast: false }));
        Assert.IsTrue(events.Any(e => e.Uid == boogies[0].Uid && e.Cast));
        Assert.IsFalse(events.Any(e => e.Uid == far.Uid));
        var bosses = world.Lives.Where(m => m.MobId is >= 8800102 and <= 8800110).ToList(); // the body and the arms stand in the box: not summons
        Assert.IsTrue(bosses.Any(m => m.MobId == 8800102) && bosses.Any(m => m.MobId != 8800102));
        Assert.IsTrue(bosses.All(m => m.PowerMs == 0 && events.All(e => e.Uid != m.Uid)), "no power and no icon for them");
        near.TouchMs = 0;
        (near.X, near.Y) = (players[0].x, players[0].y);
        Assert.IsTrue(world.Tick(100, players).Hurts.Any(h => h.Uid == near.Uid && h.Damage == 1150), "its touch takes 115%");

        events.Clear();
        Ticks(101); // the next cast, 10 s after the first began
        Assert.IsTrue(events.Any(e => e.Uid == near.Uid));
        for (int i = 0; i < 300; i++) // the Boogies killed as they come (the next charge brings more): no new cast
        {
            foreach (var boogie in world.Lives.Where(m => m.MobId == 8800111).ToList()) KillAt(world, boogie);
            Ticks(1);
        }
        Assert.AreEqual(1000L, near.BodyDamage, "30 s after the last cast");
    }

    // The Pachu (T-20261224201227): at WZ selfDestruction.hp 20000 it dies, and 480 ms later takes 10% and blinds the players in lt(-110,-120) rb(120,16).
    [TestMethod]
    public void Pachu_DiesUnder20000_AndItsBlowBlindsThoseInTheBox()
    {
        using var assets = MinionAssets();
        File.WriteAllText(Path.Combine(assets.Dir, "mob", "8800116.json"),
            """{"MobId":8800116,"MaxHp":1000000000,"Boss":true,"Speed":100,"SelfDestruction":{"Action":1,"Hp":20000},"Attacks":[{"Index":0,"Action":1,"FixDamR":10,"Disease":136,"Level":9,"AttackAfter":480,"Range":{"LtX":-110,"LtY":-120,"RbX":120,"RbY":16}}],"Actions":[]}""");
        File.WriteAllText(Path.Combine(assets.Dir, "mobskill.json"),
            """{"Skills":[{"SkillId":123,"Level":1,"Interval":60,"Time":3,"Prop":100,"LtX":-300,"LtY":-120,"RbX":300,"RbY":120},{"SkillId":126,"Level":18,"Time":4,"Prop":100},{"SkillId":136,"Level":9,"Time":3,"Prop":100}]}""");
        var (world, players) = MinionFight(assets);
        KillAt(world, world.Lives.First(m => m.MobId == 8800115));
        var pachu = world.Lives.First(m => m.MobId == 8800116);
        float x = pachu.X, y = pachu.Y;
        players = new() { (1, Battle, x - 124, y), (2, Battle, x + 134, y), (3, Battle, x - 125, y), (4, Battle, x + 135, y) };
        world.Events.Take<FixedHurtEvent>();
        KillAt(world, pachu, 20001); // one swing takes it under 20000: that is its death
        Assert.IsFalse(world.Lives.Any(m => m.Uid == pachu.Uid));

        var hits = new List<(int At, FixedHurtEvent Event)>();
        for (int at = 100; at <= 1000; at += 100)
        {
            world.Tick(100, players);
            hits.AddRange(world.Events.Take<FixedHurtEvent>().Cast<FixedHurtEvent>().Where(h => h.NormalMob == 8800116).Select(h => (at, h)));
        }
        var blow = (int id) => (500, new FixedHurtEvent(Battle, 10, id, Status: PlayerStatus.Blind, NormalMob: 8800116));
        CollectionAssert.AreEqual(new[] { blow(1), blow(2) }, hits);
    }

    // The floor and one side platform (layer 5), for the drops (T-20261222214403).
    private const string Ledge = """[{"X1":-1000,"Y1":86,"X2":1000,"Y2":86,"Layer":0},{"X1":300,"Y1":-19,"X2":589,"Y2":-19,"Layer":5}]""";

    private static TempAssets LedgeAssets()
    {
        var assets = ZakumAssets();
        assets.AddMap(Battle, "[]", Ledge, reactorsJson: Altar, bossMobId: Body);
        return assets;
    }

    private static MobWorld.Drop Mesos(MobWorld world, float x, float y) => world.DropItem(Battle, x, y, "", DropKind.Mesos, 0, 0, 5);

    private static float DropY(MobWorld world, int uid) => world.DropsOn(Battle).Single(d => d.Uid == uid).Y;

    // The flame's time is over: the drop on the platform falls to the floor under it and can be picked up there. A drop on
    // the floor stays, and with no platform standing a drop made above one lands on the floor.
    [TestMethod]
    public void PlatformsGo_TheirDropsFallToTheFloor_AndCanBePickedUp()
    {
        using var assets = LedgeAssets();
        var (world, _) = ArrivedFight(assets);
        Assert.AreEqual(86f, Mesos(world, 400, -50).Y, "before the flame there is no platform to land on");

        Run(world, 700); // the flame stands
        var high = Mesos(world, 400, -19);
        var low = Mesos(world, 0, 86);
        Assert.AreEqual(-19f, high.Y, "a standing platform holds the drop");
        Run(world, 499);
        Assert.AreEqual(-19f, DropY(world, high.Uid), "and keeps it while it stands");
        Assert.IsNull(world.Pickup(high.Uid, Battle, 400, 86), "out of reach from the floor");

        Run(world, 1); // the flame goes
        Assert.AreEqual(86f, DropY(world, high.Uid));
        Assert.AreEqual(86f, DropY(world, low.Uid), "the floor drop stays");
        Assert.AreEqual(86f, Mesos(world, 400, -50).Y, "a later drop falls through where the platform was");
        Assert.IsNotNull(world.Pickup(high.Uid, Battle, 400, 86), "picked up from the floor");
    }

    [TestMethod]
    public void BodyDeath_DropsOnThePlatformsFall()
    {
        using var assets = LedgeAssets();
        var (world, body) = ArrivedFight(assets);
        Run(world, 700);
        var high = Mesos(world, 400, -19);
        KillAt(world, body);
        Assert.AreEqual(86f, DropY(world, high.Uid));
    }

    // Net play: a client who enters after the platforms went gets the drop on the floor, and the server lets him take it there.
    [TestMethod]
    public void Loopback_LateEntrant_GetsTheFallenDropOnTheFloor()
    {
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        using var assets = LedgeAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var host = new NetClient(_ => { });
        using var late = new NetClient(_ => { });
        host.Connect("127.0.0.1", server.Port);
        late.Connect("127.0.0.1", server.Port);
        Gather(host, late);
        host.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        var call = WaitCall(late);
        host.SendBossReady(Battle);
        Assert.IsTrue(host.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        Assert.AreEqual(Body, WaitSpawn(host).Mob);

        var mobs = RoomOf(server, host);
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        lock (mobLock) Run(mobs, 700, mobs.Players.Snapshot());
        host.SendState(Battle, 400, -19, Net.ActStand, 0, false);
        Assert.IsTrue(host.SendDropMesos(5));
        var dropped = WaitDrop(host);
        Assert.AreEqual(-19f, dropped.Y, "on the standing platform");
        lock (mobLock) Run(mobs, 500, mobs.Players.Snapshot()); // the flame goes

        Follow(late, call, 400);
        var seen = WaitDrop(late);
        Assert.AreEqual((dropped.Uid, 400f, 86f), (seen.Uid, seen.X, seen.Y));
        late.SendPickup(seen.Uid);
        var take = WaitDrop(late);
        Assert.AreEqual((false, seen.Uid, late.PlayerId), (take.Spawn, take.Uid, take.Taker));
    }

    private static DropEvent WaitDrop(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeDrop(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a drop event");
        throw new InvalidOperationException("unreachable");
    }

    // The arrival tick, shared by the fight tests: sacrifice, summon, one 1 s tick.
    private static (MobWorld world, Mob body) ArrivedFight(TempAssets assets)
    {
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(Battle);
        var spawn = world.Tick(1000, new()).Spawns.Single(s => s.Mob == Body);
        var body = world.Lives.Single(m => m.Uid == spawn.Uid);
        return (world, body);
    }

    // Kill one mob for real: 1 HP left, then one swing. Since T-20261222174839 the
    // body and all eight arms share one origin, so a swing there reaches
    // every one of them; park the others far away for the swing and put them
    // back before any Tick sees it, so only the target is hit.
    private static MobWorld.Hit KillAt(MobWorld world, Mob target, long hp = 1)
    {
        target.Hp = hp;
        var others = world.Lives.Where(m => m.Uid != target.Uid).Select(m => (m, m.X)).ToList();
        foreach (var (m, _) in others) m.X = 100000;
        try
        {
            var hits = world.Strike(Battle, target.X, target.Y, target.X >= 10, new Random(7), Progression.Beginner, attacker: 0);
            var kill = hits.SingleOrDefault(h => h.Uid == target.Uid && h.HpLeft == 0);
            Assert.IsNotNull(kill, $"the swing kills {target.MobId}");
            return kill;
        }
        finally
        {
            foreach (var (m, x) in others) m.X = x;
        }
    }

    // Every live mob, the ones no attack can pick too (world.Lives is what skills see).
    private static IEnumerable<Mob> All(MobWorld world) => world.Tree.Mobs.Live<Mob>();

    // With no players, unless the test's players must stay: a room a player opened closes (and ends the fight) on a tick with nobody on the map.
    private static void Run(MobWorld world, int ticks, List<(int id, int map, float x, float y)>? players = null)
    {
        for (int i = 0; i < ticks; i++) world.Tick(100, players ?? new());
    }

    // A swing right on an untouchable mob, the hittable ones parked away: nothing is hit.
    private static void AssertStrikeMisses(MobWorld world, Mob target)
    {
        var others = world.Lives.Select(m => (m, m.X)).ToList();
        foreach (var (m, _) in others) m.X = 100000;
        var hits = world.Strike(Battle, target.X, target.Y, target.X >= 10, new Random(7), Progression.Beginner, attacker: 0);
        foreach (var (m, x) in others) m.X = x;
        Assert.AreEqual(0, hits.Count, $"{target.MobId} cannot be hit");
    }

    // The mobs whose touch hurt these players within 5 s (every touch cooldown passes).
    private static HashSet<int> HurtBy(MobWorld world, List<(int id, int map, float x, float y)> players)
    {
        var mobs = new HashSet<int>();
        for (int i = 0; i < 50; i++) mobs.UnionWith(world.Tick(100, players).Hurts.Select(h => h.Mob));
        return mobs;
    }

    // The whole Chaos Zakum set at its real numbers (the no-fake-HP rule): the body,
    // eight arms with their WZ revive targets, eight petrified regens, six summons.
    private static TempAssets ZakumAssets()
    {
        var assets = new TempAssets();
        assets.AddMap(Battle, "[]", Flat, reactorsJson: Altar, bossMobId: Body);
        assets.AddMap(Town, "[]", Flat);
        assets.AddRigMob(Body, Pool);
        for (int i = 0; i < 8; i++)
            assets.AddMob(8800103 + i, 10500000000L, exp: 161280, boss: true, revive: 8800130 + i);
        for (int i = 0; i < 8; i++)
            assets.AddMob(8800130 + i, 5000000, boss: true);
        assets.AddMob(8800111, 1000000000L, exp: StatueExp, boss: true); // the Boogie walks
        for (int i = 0; i < 3; i++)
            assets.AddMob(8800112 + i, 1000000000L, exp: StatueExp, boss: true, fly: true);
        assets.AddMob(8800115, 1000000000L, exp: StatueExp, boss: true, fly: true, revive: 8800116, reviveCount: 2); // the Opachu splits
        assets.AddMob(8800116, 1000000000L, exp: StatueExp, boss: true, fly: true);
        assets.AddMob(8800117, 1000000000L, revive: 8800120); // Fury's Flame stage 1 -> stage 2 (T-20261220213448)
        assets.AddMob(8800120, 5000000, boss: true);
        assets.AddMob(8800118, 5000000, boss: true); // Stone Wall
        assets.AddItem(ItemData.EyeOfFire);
        return assets;
    }

    // T-20261222220534: stage 3's body moves. Every 1 ms of a fresh stage 3 fight whose body stands at x 10 and whose one living player is at x 200.
    private static List<(int At, BossFight.BodyStep Step, bool Gone)> BodyTicks(BossFight fight, int ms, Func<int, bool>? bound = null)
    {
        var rng = new Random(3);
        var steps = new List<(int, BossFight.BodyStep, bool)>();
        for (int i = 0; i < ms; i++)
        {
            fight.TickClock(1);
            foreach (var step in fight.TickBody(1, bound?.Invoke((int)fight.NowMs) ?? false, 10, new[] { 200f }, -660, 690, rng))
                steps.Add(((int)fight.NowMs, step, fight.BodyGone));
        }
        return steps;
    }

    private static BossFight Stage3()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        Assert.IsTrue(fight.ObserveBodyHp(Pool / 5));
        return fight;
    }

    private static List<int> Times(List<(int At, BossFight.BodyStep Step, bool Gone)> steps, BossFight.BodyMoveKind kind) =>
        steps.Where(s => s.Step.Kind == kind).Select(s => s.At).ToList();

    [TestMethod]
    public void Body_SlamAndDive_KeepTheirTimes()
    {
        var steps = BodyTicks(Stage3(), 120000);
        var jumps = Times(steps, BossFight.BodyMoveKind.Jump);
        Assert.AreEqual(4000, jumps[0], "the first slam about 4 s into stage 3");
        foreach (var (a, b) in jumps.Zip(jumps.Skip(1)))
            Assert.IsTrue(b - a >= 7000 && b - a <= 14000 + 3200, $"the next slam 7~14 s later (one due during a dive waits it out): {b - a}");
        var dives = Times(steps, BossFight.BodyMoveKind.Dive);
        Assert.AreEqual(10000, dives[0]);
        foreach (var (a, b) in dives.Zip(dives.Skip(1)))
            Assert.IsTrue(b - a >= 10000 && b - a <= 13600, $"a dive every 10 s (one due during a jump waits it out): {b - a}");
        foreach (int dive in dives)
            Assert.IsFalse(jumps.Any(at => at >= dive && at < dive + 3000), $"no other move starts for 3 s after the dive at {dive}");
    }

    [TestMethod]
    public void Body_Jump_IsGoneFrom1233UntilItLandsAndHitsAt2220()
    {
        var fight = Stage3();
        var gone = new List<(long At, bool Gone)>();
        var rng = new Random(3);
        var steps = new List<(long At, BossFight.BodyMoveKind Kind)>();
        while (fight.NowMs < 8000)
        {
            fight.TickClock(1);
            foreach (var step in fight.TickBody(1, false, 10, new[] { 200f }, -660, 690, rng))
                if (step.Kind is BossFight.BodyMoveKind.Jump or BossFight.BodyMoveKind.Land or BossFight.BodyMoveKind.SlamHit) steps.Add((fight.NowMs, step.Kind));
            if (gone.Count == 0 || gone[^1].Gone != fight.BodyGone) gone.Add((fight.NowMs, fight.BodyGone));
        }
        CollectionAssert.AreEqual(new (long, BossFight.BodyMoveKind)[]
        {
            (4000, BossFight.BodyMoveKind.Jump),
            (4000 + 2053, BossFight.BodyMoveKind.Land), // its feet touch 167 ms later
            (4000 + 2220, BossFight.BodyMoveKind.SlamHit),
        }, steps);
        CollectionAssert.AreEqual(new (long, bool)[] { (1, false), (4000 + 1233, true), (4000 + 2220, false) }, gone);
    }

    [TestMethod]
    public void Body_Dive_IsGoneThenOutAtAPlayer()
    {
        var fight = Stage3();
        var seen = new List<(long At, bool Gone)>();
        var rng = new Random(3);
        (long At, float X) emerged = default;
        while (fight.NowMs < 13000)
        {
            fight.TickClock(1);
            foreach (var step in fight.TickBody(1, false, 10, new[] { 200f }, -660, 690, rng))
                if (step.Kind == BossFight.BodyMoveKind.Emerge) emerged = (fight.NowMs, step.X);
            if (fight.NowMs >= 10000 && (seen.Count == 0 || seen[^1].Gone != fight.BodyGone))
                seen.Add((fight.NowMs, fight.BodyGone));
        }
        CollectionAssert.AreEqual(new (long, bool)[] { (10000, false), (11367, true), (11700, false) }, seen);
        Assert.AreEqual((11700L, 200f), emerged, "it comes out where the player stands");
    }

    [TestMethod]
    public void Body_Rocks_TenPlacesEveryThreeSeconds_EachJudged1530msAfterItShows()
    {
        var steps = BodyTicks(Stage3(), 9000);
        var starts = steps.Where(s => s.Step.Kind == BossFight.BodyMoveKind.RockStart).ToList();
        Assert.IsTrue(starts.Min(s => s.At) >= 3000, "the first round at 3 s");
        var places = BossFight.RockPlaces(10, -660, 690);
        foreach (var start in starts) CollectionAssert.Contains(places, start.Step.X);
        foreach (var start in starts.Where(s => s.At + 1530 <= 9000))
            Assert.IsTrue(steps.Any(s => s.Step.Kind == BossFight.BodyMoveKind.RockHit && s.At == start.At + 1530 && s.Step.X == start.Step.X), $"the rock of {start.At} hits 1530 ms later");

        // One round: two big steps of the clock, to the round and to 4800 ms later (the round made in that step shows nothing before the next one).
        var fight = Stage3();
        var rng = new Random(3);
        fight.TickClock(3000);
        fight.TickBody(1, false, 10, new[] { 200f }, -660, 690, rng);
        fight.TickClock(4800);
        var round = fight.TickBody(1, false, 10, new[] { 200f }, -660, 690, rng).Where(s => s.Kind == BossFight.BodyMoveKind.RockStart).Select(s => s.X).ToList();
        Assert.AreEqual(10, round.Count, "a round is ten rocks");
        Assert.AreEqual(10, round.Distinct().Count(), "at ten of the places");
    }

    [TestMethod]
    public void Body_Bound_TakesTheSlamAndTheRocksThatAreComing_AndStartsNothing()
    {
        // Bound in the jump, before it leaves the ground: no landing, no hit; no rocks of the round that was out; nothing new while the bind lasts.
        var steps = BodyTicks(Stage3(), 20000, at => at >= 4500 && at < 14500);
        Assert.AreEqual(4500, Times(steps, BossFight.BodyMoveKind.JumpGivenUp).Single());
        Assert.AreEqual(0, steps.Count(s => s.At > 4500 && s.At < 14500), "nothing happens while bound");
        Assert.AreEqual(14500, Times(steps, BossFight.BodyMoveKind.Dive)[0], "the dive that was due comes when the bind ends");
        Assert.AreEqual(0, Times(steps, BossFight.BodyMoveKind.SlamHit).Count(at => at < 14500));

        // Bound once the body has left the ground: it still comes down, without the hit.
        var air = BodyTicks(Stage3(), 8000, at => at >= 5500 && at < 8000);
        Assert.AreEqual(6053, Times(air, BossFight.BodyMoveKind.Land).Single());
        Assert.AreEqual(0, Times(air, BossFight.BodyMoveKind.SlamHit).Count);

        // Bound in the dive: the dive runs to its end at its own times (WZ: no stopByBind), and nothing new starts until the bind ends.
        var dive = BodyTicks(Stage3(), 30000, at => at >= 10500 && at < 24500);
        Assert.AreEqual(11700, Times(dive, BossFight.BodyMoveKind.Emerge)[0]);
        Assert.AreEqual(0, dive.Count(s => s.At > 11700 && s.At < 24500), "nothing new while bound");
        Assert.AreEqual(24500, Times(dive, BossFight.BodyMoveKind.Dive)[1]);
    }

    [TestMethod]
    public void Body_Places_AreARowRoundTheBody_InsideTheView()
    {
        CollectionAssert.AreEqual(new float[] { -504, -180, 144, 468 }, BossFight.BodySlamPlaces(-10, -660, 690)); // the body + 154 + i * 324 (the video); the fifth, 792, is past the view
        CollectionAssert.AreEqual(new float[] { -581, -455, -329, -203, -77, 49, 175, 301, 427, 553, 679 }, BossFight.RockPlaces(-10, -660, 690)); // the body + 59 + i * 126 (the video): all eleven at the opening spot
        CollectionAssert.AreEqual(new float[] { 6, 330, 654 }, BossFight.BodySlamPlaces(500, -660, 690), "a place past the view is not used");
    }

    [TestMethod]
    [DataRow(-184, 0, true)]
    [DataRow(-185, 0, false)]
    [DataRow(168, 0, true)]
    [DataRow(169, 0, false)]
    [DataRow(0, -218, true)]
    [DataRow(0, -219, false)]
    [DataRow(0, 50, true)]
    [DataRow(0, 51, false)]
    public void Body_SlamBox(int dx, int dy, bool inside) => Assert.AreEqual(inside, BossFight.InBodySlamBox(10, 86, CharaBox.At(10 + dx, 86 + dy)));

    [TestMethod]
    [DataRow(-81, 0, true)]
    [DataRow(-82, 0, false)]
    [DataRow(73, 0, true)]
    [DataRow(74, 0, false)]
    [DataRow(0, -85, true)]
    [DataRow(0, -86, false)]
    [DataRow(0, 54, true)]
    [DataRow(0, 55, false)]
    public void Body_RockBox(int dx, int dy, bool inside) => Assert.AreEqual(inside, BossFight.InRockBox(10, 86, CharaBox.At(10 + dx, 86 + dy)));

    // Stage 3 in the world, the body at x 10 on the floor.
    private static (MobWorld world, Mob body) Stage3World(TempAssets assets)
    {
        var (world, body) = ArrivedFight(assets);
        body.Hp = Pool / 5;
        world.Tick(100, new());
        Assert.AreEqual(3, world.FightOf(Battle)!.Stage);
        world.Events.Take<MobActionEvent>();
        return (world, body);
    }

    [TestMethod]
    public void World_BodySlam_KillsOutsideTheBox_AndRocksSlow()
    {
        using var assets = ZakumAssets();
        var (world, body) = Stage3World(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -500, 86) };

        float box = float.NaN;
        for (int i = 0; i < 60 && float.IsNaN(box); i++)
        {
            world.Tick(100, players);
            foreach (var warning in world.Events.Take<AreaWarningEvent>().Where(w => w.Action == "attack7")) box = warning.X;
        }
        Assert.IsFalse(float.IsNaN(box), "the slam's box came");
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a == new MobActionEvent(body.Uid, "attack7")));
        players = new() { (1, Battle, box, 86), (2, Battle, box + 200, 86) }; // one in the box, one outside
        var slam = new List<FixedHurtEvent>();
        for (int i = 0; i < 23; i++)
        {
            world.Tick(100, players);
            slam.AddRange(world.Events.Take<FixedHurtEvent>().Where(h => h.Pct == 100 && h.Status == null));
        }
        CollectionAssert.AreEqual(new[] { new FixedHurtEvent(Battle, 100, 2) }, slam);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a == new MobActionEvent(body.Uid, "attackAfter7")), "the body came down");

        var rocks = new List<FixedHurtEvent>();
        world.Events.Take<AreaWarningEvent>(); // the rocks shown during the slam: some have hit already
        players = new() { (1, Battle, box, 86) };
        bool under = false; // he goes under the first rock shown and stays: the rocks fall at random times
        for (int i = 0; i < 100 && rocks.Count == 0; i++)
        {
            world.Tick(100, players);
            foreach (var rock in world.Events.Take<AreaWarningEvent>().Where(w => w.Action == "attack8"))
            {
                if (!under) players = new() { (1, Battle, rock.X, 86) };
                under = true;
            }
            rocks.AddRange(world.Events.Take<FixedHurtEvent>().Where(h => h.Status == PlayerStatus.Slow));
        }
        Assert.AreEqual(new FixedHurtEvent(Battle, 30, 1, Status: PlayerStatus.Slow), rocks[0]);
    }

    [TestMethod]
    public void World_BodyDive_CannotBeHitUnderGround_AndIsHitWhereItComesOut()
    {
        using var assets = ZakumAssets();
        var (world, body) = Stage3World(assets);
        var players = new List<(int id, int map, float x, float y)> { (1, Battle, -400, 86) };
        var actions = new List<string>();
        void Until(string action)
        {
            for (int i = 0; i < 200 && !actions.Contains(action); i++)
            {
                world.Tick(100, players);
                actions.AddRange(world.Events.Take<MobActionEvent>().Where(a => a.Uid == body.Uid).Select(a => a.Action));
            }
            CollectionAssert.Contains(actions, action);
        }

        Until("attack9");
        Assert.AreEqual(body.Y - 372, body.Bounds!.Value.Top, 1f);
        Run(world, 7, players);
        Assert.IsTrue(body.Bounds!.Value.Top > body.Y - 300, "sinking: the box goes down with the rig");
        Run(world, 7, players);
        Assert.IsTrue(body.Untouchable, "under ground");
        Assert.AreEqual(-10f, body.X, "still at the old place");
        AssertStrikeMisses(world, body);

        Until("skillAfter7");
        Assert.AreEqual(-400f, body.X);
        Assert.IsFalse(body.Untouchable);
        var others = world.Lives.Where(m => m.Uid != body.Uid).Select(m => (m, m.X)).ToList();
        foreach (var (m, _) in others) m.X = 100000;
        var hits = world.Strike(Battle, body.X, body.Y, true, new Random(7), Progression.Beginner, attacker: 0);
        Assert.IsTrue(hits.Any(h => h.Uid == body.Uid), "it is hit at its new place");
    }

    // The body is hit by its whole box, not by its feet point: a swing that only reaches the box's right edge (x + 128) lands.
    [TestMethod]
    public void World_Body_IsHitByItsBox_NotByItsFeetPoint()
    {
        using var assets = ZakumAssets();
        var (world, body) = ArrivedFight(assets);
        Assert.AreEqual((body.X - 149, body.Y - 372, body.X + 128, body.Y - 8), body.Bounds);
        foreach (var m in world.Lives.Where(m => m.Uid != body.Uid).ToList()) m.X = 100000;
        List<MobWorld.Hit> Swing(float x) => world.Strike(Battle, x, body.Y, false, new Random(7), Progression.Beginner, attacker: 0);

        Assert.AreEqual(0, Swing(body.X + 219).Count, "the swing ends 1 px short of the box");
        Assert.AreEqual(body.Uid, Swing(body.X + 218).Single().Uid, "90 px of reach to the box's edge");
    }

    // A net game's boss room is one party's (T-20261220213452): the members gather in town, the leader goes in (his State is on the battle map) and each member goes after the call.
    internal const int Town = 100;

    // All in town, in the leader's party.
    internal static void Gather(NetClient leader, params NetClient[] members)
    {
        leader.SendState(Town, 0, 86, Net.ActStand, 0, false);
        foreach (var member in members) member.SendState(Town, 0, 86, Net.ActStand, 0, false);
        foreach (var member in members) WaitTake(member); // the server has the leader's place, and the member's once the leader hears of him
        var heard = new HashSet<int>();
        while (heard.Count < members.Length) heard.Add(WaitTake(leader).Id);
        leader.SendPartyMake();
        for (int i = 0; i < members.Length; i++)
        {
            leader.SendPartyInvite(members[i].PlayerId);
            PartyAskEvent ask = default;
            Assert.IsTrue(SpinWait.SpinUntil(() => members[i].TryTakePartyAsk(out ask), 5000), "timed out waiting for the invite");
            members[i].SendPartyAnswer(true);
            PartyEvent party = default;
            Assert.IsTrue(SpinWait.SpinUntil(() => leader.TryTakeParty(out party) && party.Members.Length == i + 2, 5000), "timed out waiting for the party");
        }
    }

    internal static BossCallEvent WaitCall(NetClient client)
    {
        BossCallEvent call = default;
        Assert.IsTrue(SpinWait.SpinUntil(() => client.TryTakeBossCall(out call), 5000), "timed out waiting for the call");
        return call;
    }

    internal static void Follow(NetClient member, BossCallEvent call, float x)
    {
        member.SendBossJoin(call.Room);
        member.SendState(call.Map, x, 86, Net.ActStand, 0, false);
    }

    // Both in one new room of the battle map, a first: returns once the server has them both there.
    internal static void EnterTogether(NetClient a, float ax, NetClient b, float bx)
    {
        Gather(a, b);
        a.SendState(Battle, ax, 86, Net.ActStand, 0, false);
        Follow(b, WaitCall(b), bx);
        var there = WaitTake(a);
        while (there.Gone || there.Id != b.PlayerId || there.Map != Battle) there = WaitTake(a);
        while (b.TryTake(out _)) { } // what b heard in town
        a.SendBossReady(Battle);
        b.SendBossReady(Battle);
    }

    // The world the server has this player in (his boss room on a battle map). Read it once the server has his State.
    internal static MobWorld RoomOf(GameServer server, NetClient client) =>
        (MobWorld)typeof(GameServer).GetMethod("WorldOf", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(server, new object[] { client.PlayerId })!;

    private static RemoteEvent WaitTake(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a net event");
        throw new InvalidOperationException("unreachable");
    }

    private static MobEvent WaitSpawn(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeMob(out var e) && e.Spawn) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a mob spawn");
        throw new InvalidOperationException("unreachable");
    }

    private static BossPlatformsEvent WaitPlatforms(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake<BossPlatformsEvent>(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for the platforms state");
        throw new InvalidOperationException("unreachable");
    }

    private static BossStateEvent WaitState(NetClient client, Func<BossStateEvent, bool> wanted)
    {
        for (int i = 0; i < 500; i++)
        {
            while (client.TryTake<BossStateEvent>(out var e))
                if (wanted(e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a boss state");
        throw new InvalidOperationException("unreachable");
    }

    [TestMethod]
    public void Ready_ZakumSummonAndClockWaitForWholeParty()
    {
        using var assets = ZakumAssets();
        var world = new MobWorld(assets.Dir) { RequireBossReady = true };
        world.EnterMap(Battle);
        world.JoinRoom(Battle, 1);
        world.MarkBossReady(Battle, 1);
        var players = new List<(int, int, float, float)> { (1, Battle, 10, 86), (2, Battle, 20, 86) };
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        world.SummonBossBody(Battle);
        var fight = world.FightOf(Battle)!;
        world.Tick(2000, players);
        Assert.AreEqual(1000, fight.PendingMs);
        Assert.AreEqual(0, fight.BodyUid);
        Assert.AreEqual(0L, fight.NowMs);
        world.MarkBossReady(Battle, 2);
        world.Tick(1000, players);
        Assert.AreNotEqual(0, fight.BodyUid);
        Assert.AreEqual(0L, fight.NowMs);
        world.Tick(50, players);
        Assert.AreEqual(50L, fight.NowMs);
    }
}
