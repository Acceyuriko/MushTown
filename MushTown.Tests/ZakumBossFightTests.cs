using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261220213446: the Chaos Zakum body fight. The altar's sacrifice brings one
// 8800102 body (56.7B, one pool) into the map; the fight's stages are: 1 opening,
// 2 = all eight arms down while the body is above 20%, 3 = the body at or below
// 20%. A stage change never resets the HP. The body's death ends the fight: no
// grave, no ordinary drops, and the altar mark resets so a fresh fight can start.
[TestClass]
public sealed class ZakumBossFightTests
{
    private const int Battle = 280030000;
    private const int Body = 8800102;
    private const long Pool = 56700000000L; // 56.7B, the exported 8800102 max HP (ZakumChaosDataTests pins it)
    private const string Flat = """[{"X1":-1000,"Y1":86,"X2":1000,"Y2":86,"Layer":0}]""";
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

    // ArmKilled returns true exactly on the click into stage 2 (the helper above
    // only counted; this is the real sequence).
    [TestMethod]
    public void Fight_AllArmsDownAbove20_ClicksStage2()
    {
        var fight = new BossFight(Battle, Body, 42, armsAlive: 8, Pool);
        Assert.IsFalse(fight.ObserveBodyHp(Pool / 2)); // 50%
        for (int i = 0; i < 7; i++) Assert.IsFalse(fight.ArmKilled(), $"arm {i + 1} of 8");
        Assert.AreEqual(1, fight.Stage);
        Assert.IsTrue(fight.ArmKilled(), "the eighth down");
        Assert.AreEqual(2, fight.Stage);
        Assert.AreEqual(0, fight.ArmsAlive);
        Assert.IsFalse(fight.ArmKilled(), "extra arm reports stay harmless");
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
        Assert.IsTrue(viaArms.ArmKilled());
        Assert.AreEqual(2, viaArms.Stage);
        Assert.IsTrue(viaArms.ObserveBodyHp(Pool / 5 - 1));
        Assert.AreEqual(3, viaArms.Stage);
        Assert.AreEqual(Pool, viaArms.BodyMaxHp, "one pool for the whole fight");

        var late = new BossFight(Battle, Body, 42, armsAlive: 1, Pool);
        Assert.IsTrue(late.ObserveBodyHp(Pool / 10)); // 10%: stage 3 first
        Assert.IsFalse(late.ArmKilled(), "arms down below 20% never make a stage 2");
        Assert.AreEqual(3, late.Stage);
    }

    // The wire shape: map, mob, stage byte.
    [TestMethod]
    public void BossStateEvent_Wire_RoundTrips()
    {
        var e = new BossStateEvent(Battle, Body, 3);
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
        Assert.AreEqual(10f, spawn.X); // the altar anchor's x
        Assert.AreEqual(86f, spawn.Y); // the ground under it
        Assert.AreEqual(0, fight.PendingMs);
        Assert.AreEqual(spawn.Uid, fight.BodyUid);
        Assert.AreEqual(1, fight.Stage);
        Assert.AreEqual(8, fight.ArmsAlive);
        CollectionAssert.Contains(world.Events.Take<BossStateEvent>(), new BossStateEvent(Battle, Body, 1));

        Assert.IsNull(world.SummonBossBody(Battle), "one fight per map: a second summon does nothing");

        var body = world.Lives.Single(m => m.Uid == spawn.Uid);
        for (int i = 0; i < 50; i++) world.Tick(100, new());
        Assert.AreEqual(10f, body.X, "the body never wanders");
        Assert.AreEqual(86f, body.Y);
        Assert.AreEqual(Pool, body.Hp);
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

    // r2 R9: an altar with a BossMobId but no ground under its anchor must not eat
    // the Eye or lock either: SummonBossBody would throw there and plant nothing,
    // so the judge refuses up front (the throw stays for direct summon callers).
    [TestMethod]
    public void AltarWithNoGroundUnderAnchor_EyeStaysAnOrdinaryDrop()
    {
        using var assets = new TempAssets();
        // The only foothold sits far from the altar anchor (10,60): no ground below it.
        assets.AddMap(Battle, "[]", """[{"X1":500,"Y1":86,"X2":1000,"Y2":86,"Layer":0}]""", reactorsJson: Altar, bossMobId: Body);
        assets.AddItem(ItemData.EyeOfFire);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Battle);

        Assert.IsFalse(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1),
            "no ground under the anchor: the altar cannot fire, the Eye is not eaten");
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

    // The world turns the body's HP into the stage (at 20% the clients hear
    // stage 3, HP untouched), and the body's death ends everything: no grave
    // replant, no drops, altar reset, stage 0 told.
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

        body.Hp = 1;
        var hits = world.Strike(Battle, 10, 86, true, new Random(3), Progression.Beginner, attacker: 0);
        Assert.IsTrue(hits.Any(h => h.Uid == spawn.Uid && h.HpLeft == 0), "the blow kills the body");
        Assert.IsNull(world.FightOf(Battle), "the fight is over");
        Assert.IsFalse(world.AltarSummoned(Battle), "the altar mark resets at the body's death");
        Assert.AreEqual(0, world.DropsOn(Battle).Count, "the body drops nothing ordinary");
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "the body is gone, not resting");
        CollectionAssert.Contains(world.Events.Take<BossStateEvent>(), new BossStateEvent(Battle, Body, 0));

        for (int i = 0; i < 30; i++) world.Tick(100, new()); // past any short grave: nothing re-plants
        Assert.AreEqual(0, world.MobsOn(Battle).Count, "no grave, no replant: the altar alone brings it back");

        // A fresh sacrifice starts a fresh fight at full HP (after its wait again).
        Assert.IsTrue(world.TryAltarSacrifice(Battle, 10, 86, "etc", ItemData.EyeOfFire, 1));
        Assert.IsNull(world.SummonBossBody(Battle), "the fresh fight waits again before it stands");
        var again = world.Tick(1000, new()).Spawns.Single(s => s.Mob == Body);
        Assert.AreEqual(Pool, again.Hp);
        Assert.AreEqual(1, world.FightOf(Battle)!.Stage);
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
        a.SendState(Battle, 10, 86, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);
        b.SendState(Battle, 12, 86, Net.ActStand, 0, false);
        WaitTake(a);

        Assert.IsTrue(a.SendDropItem(ItemData.EyeOfFire, 1, "etc", sacrifice: true));
        var spawn = WaitSpawn(b);
        Assert.AreEqual(Body, spawn.Mob);
        Assert.AreEqual(Pool, spawn.MaxHp);
        Assert.AreEqual(Pool, spawn.HpLeft); // the spawn frame's live HP (full)
        var state = WaitState(b);
        Assert.AreEqual(new BossStateEvent(Battle, Body, 1), state);

        var ownSpawn = WaitSpawn(a); // the sacrificer sees his own summon too
        Assert.AreEqual(Body, ownSpawn.Mob);
    }

    private static TempAssets ZakumAssets()
    {
        var assets = new TempAssets();
        assets.AddMap(Battle, "[]", Flat, reactorsJson: Altar, bossMobId: Body);
        assets.AddMob(Body, Pool, boss: true);
        assets.AddItem(ItemData.EyeOfFire);
        return assets;
    }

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

    private static BossStateEvent WaitState(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake<BossStateEvent>(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a boss state");
        throw new InvalidOperationException("unreachable");
    }
}

