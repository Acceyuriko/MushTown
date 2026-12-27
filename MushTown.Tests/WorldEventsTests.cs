using System.Net;
using System.Net.Sockets;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// R8 (T-20261129214143): the events of the world. The bytes of each event are its baseline bytes (Drop one is updated to the new protocol with the owner; the others were written by the old encoders of GameServer, taken from the old code, logs/T-20261129214143/old-bytes.txt, and kept here);
// the WorldEvents component keeps them by type; the GameServer sends them type by type in the order of each place that sends, to each audience; the NetClient decodes them by message number.
[TestClass]
public class WorldEventsTests
{
    // One sample of each event and its baseline payload (the type byte and the body, no length header); Drop is the new protocol with the owner.
    private static readonly (IWorldEvent Event, string Hex)[] Samples =
    {
        (new ZoneEvent(1001, 2111003, 7, -123.5f, 456.25f, 78.75f, 60000, 540, true, 12.5f, 1500, 2500, 9), "2AE90300001B362000070000000000F7C20020E44300809D4260EA00001C0200000100004841DC050000C409000009000000"),
        (new SummonEvent(2002, 2121005, 7, 10.5f, 20.25f, 30000, 600, true, 3, 777), "2CD20700002D5D200007000000000028410000A2413075000058020000010300000009030000"),
        (new SummonActEvent(2002, 11.5f, 22.25f, true, 2), "31D2070000000038410000B2410102"),
        (new PoolBlastEvent(1001, 5, 7, 3, true), "2DE903000005070000000300000001"),
        (new ZoneBlastEvent(2121003, 7, 33.5f, -44.25f, 1001, 5, 9), "2E2B5D20000700000000000642000031C2E90300000509000000"),
        (new MeteorDropEvent(7, 55.5f, 66.25f, 4, 9), "2F0700000000005E42008084420409000000"),
        (new CooldownResetEvent(2121011, 1), "30335D2000"),
        (new MobDotEvent(3003, 2111003, true), "2BBB0B00001B36200001"),
        (new MarkEvent(4004, 3, 1), "28A40F000003000000"),
        (new DrainEvent(0, 1), "2900"),
        (new BallEvent(2001008, 450001010, 140, 160, 440, 160, 390, 9), "2770881E007278D21A00000C43000020430000DC43000020438601000009000000"),
        (new MobWorld.Drop(5005, 7, 100.5f, 200.25f, 1, 2000000, 3, 999999999999L, 90.5f, 80.25f, true, "cash"), "0D8D130000070000000000C942004048430000B5420080A0420100000080841E0003000000FF0FA5D4E80000000102FFFFFFFF00"), // ends with owner -1 and the state length 0 (a drop with no piece state)
    };

    // Whose skill picture it is rides on every event that shows one (the settings window draws my effects and the others' at their own opacity).
    [TestMethod]
    public void Decode_TheOtherSkillPictureEvents_KeepTheCaster()
    {
        var orbs = OrbEvent.Decode(Reader(PayloadHex(new OrbEvent(2121007, 7, new[] { new OrbEvent.Orb(1, 2, 3, 4, 5, 6) }, 9))));
        Assert.AreEqual((9, 1), (orbs.Attacker, orbs.Orbs.Length));
        var spawns = OrbSpawnEvent.Decode(Reader(PayloadHex(new OrbSpawnEvent(2121007, 7, new[] { new OrbSpawnEvent.Spawn(5, 10, 20, 0, 60000) }, 9))));
        Assert.AreEqual((9, 1), (spawns.Attacker, spawns.Orbs.Length));
        Assert.AreEqual(new ChainPoisonEvent(3, 2, 1, 9), ChainPoisonEvent.Decode(Reader(PayloadHex(new ChainPoisonEvent(3, 2, 1, 9)))));
        Assert.AreEqual(new ChainCrystalEvent(3, 7, 1, 2, 1, 9), ChainCrystalEvent.Decode(Reader(PayloadHex(new ChainCrystalEvent(3, 7, 1, 2, 1, 9)))));
    }

    [TestMethod]
    public void Decode_GolluxBossActionAndFixedHurtNewFields_RoundTrip()
    {
        var actLeft = MobActionEvent.Decode(Reader(PayloadHex(new MobActionEvent(9001, "attack6", -1))));
        Assert.AreEqual((9001, "attack6", (sbyte)-1), (actLeft.Uid, actLeft.Action, actLeft.Facing));
        var actRight = MobActionEvent.Decode(Reader(PayloadHex(new MobActionEvent(9001, "attack4", 1))));
        Assert.AreEqual((9001, "attack4", (sbyte)1), (actRight.Uid, actRight.Action, actRight.Facing));

        var src = new FixedHurtEvent(
            GolluxData.HeadMap, 50, Owner: 7, Stun: true, Status: PlayerStatus.Reverse, NormalMob: 9390600,
            IgnoreInvincible: true, MpBurn: 800, KnockDir: -1, ShakeForce: 400, IgnoreResist: true, StatusMs: 2000, PullToX: 0, PullMs: 1800, IgnoreShield: true);
        var dec = FixedHurtEvent.Decode(Reader(PayloadHex(src)));
        Assert.AreEqual(src.Map, dec.Map);
        Assert.AreEqual(src.Pct, dec.Pct);
        Assert.AreEqual(src.Stun, dec.Stun);
        Assert.AreEqual(src.Status, dec.Status);
        Assert.AreEqual(src.NormalMob, dec.NormalMob);
        Assert.AreEqual(src.IgnoreInvincible, dec.IgnoreInvincible);
        Assert.AreEqual(src.MpBurn, dec.MpBurn);
        Assert.AreEqual(src.KnockDir, dec.KnockDir);
        Assert.AreEqual(src.ShakeForce, dec.ShakeForce);
        Assert.AreEqual(src.IgnoreResist, dec.IgnoreResist);
        Assert.AreEqual(src.StatusMs, dec.StatusMs);
        Assert.AreEqual(src.PullToX, dec.PullToX);
        Assert.AreEqual(src.PullMs, dec.PullMs);
        Assert.AreEqual(src.FlatDamage, dec.FlatDamage);
        Assert.AreEqual(src.IgnoreShield, dec.IgnoreShield);

        var bomb = GolluxBombEvent.Decode(Reader(PayloadHex(new GolluxBombEvent(GolluxData.HeadMap, 2500, 9))));
        Assert.AreEqual((GolluxData.HeadMap, 2500), (bomb.Map, bomb.LeftMs));

        var bs = BossStateEvent.Decode(Reader(PayloadHex(new BossStateEvent(GolluxData.HeadMap, GolluxData.P2EyesMob, 2, 120000, 5, 2, 0, GolluxData.FlagReflect))));
        Assert.AreEqual(GolluxData.FlagReflect, bs.BossFlags);
    }

    // A drop that carries a piece's state writes its length (one byte) and the bytes after the bag code.
    [TestMethod]
    public void Encode_DropWithState_EndsWithTheStateLengthAndBytes()
    {
        var state = new byte[] { 17, 2, 0, 0 };
        string hex = PayloadHex(new MobWorld.Drop(5005, 7, 100.5f, 200.25f, 1, 2000000, 3, 0, 90.5f, 80.25f, true, "equip", state));
        Assert.IsTrue(hex.EndsWith("04" + "11020000"), hex);
        Assert.AreEqual((51 + 1 + 4) * 2, hex.Length);
    }

    // Owner rides just before the state length: 52 bytes plus the state, and the state still ends the frame.
    [TestMethod]
    public void DropSpawn_OwnerRidesBeforeStateLength()
    {
        var state = new byte[] { 17, 2, 0, 0 };
        var frame = Net.Frame(new MobWorld.Drop(5005, 7, 100.5f, 200.25f, 1, 2000000, 3, 0, 90.5f, 80.25f, true, "equip", state, 7));
        var body = frame[4..];
        Assert.AreEqual(52 + state.Length, body.Length);
        Assert.AreEqual(Net.DropSpawn, body[0]);
        Assert.AreEqual(7, BitConverter.ToInt32(body, 47));
        Assert.AreEqual((byte)state.Length, body[51]);
        CollectionAssert.AreEqual(state, body[52..]);
        Assert.AreEqual(52, Net.Frame(new MobWorld.Drop(5006, 7, 100.5f, 200.25f, 1, 2000000, 3, 0)).Length - 4);
    }

    [TestMethod]
    public void DropTake_Stays33Bytes()
    {
        var body = Net.Encode(Net.DropTake, w =>
        {
            w.Write(5005);
            w.Write(7);
            w.Write(9);
            w.Write(DropKind.Item);
            w.Write(2000002);
            w.Write(3);
            w.Write(123L);
        })[4..];
        Assert.AreEqual(33, body.Length);
        Assert.AreEqual(Net.DropTake, body[0]);
        Assert.AreEqual(5005, BitConverter.ToInt32(body, 1));
        Assert.AreEqual(9, BitConverter.ToInt32(body, 9));
        Assert.AreEqual(123L, BitConverter.ToInt64(body, 25));
    }

    private static string PayloadHex(IWorldEvent e) => Convert.ToHexString(Net.Frame(e)[4..]);

    [TestMethod]
    public void Encode_EachEvent_GivesTheBaselineBytes()
    {
        foreach (var (e, hex) in Samples)
            Assert.AreEqual(hex, PayloadHex(e), e.GetType().Name);
    }

    [TestMethod]
    public void Encode_FrameHasTheLengthHeader_AndTheDrainByteIsTheCount()
    {
        foreach (var (e, hex) in Samples)
        {
            var frame = Net.Frame(e);
            Assert.AreEqual(hex.Length / 2, BitConverter.ToInt32(frame, 0), e.GetType().Name);
            Assert.AreEqual(hex.Length / 2 + 4, frame.Length, e.GetType().Name);
        }
        Assert.AreEqual("2903", PayloadHex(new DrainEvent(3, 1))); // (byte)layers, as the old encoder wrote it
    }

    // The events the client decodes (all but the drop, which the client reads as a DropEvent): the decode of the bytes gives the event back (the owner is not on the wire).
    [TestMethod]
    public void Decode_EachEvent_GivesTheEventBack()
    {
        var decoded = new IWorldEvent[]
        {
            ZoneEvent.Decode(Reader(Samples[0].Hex)), SummonEvent.Decode(Reader(Samples[1].Hex)), SummonActEvent.Decode(Reader(Samples[2].Hex)), PoolBlastEvent.Decode(Reader(Samples[3].Hex)),
            ZoneBlastEvent.Decode(Reader(Samples[4].Hex)), MeteorDropEvent.Decode(Reader(Samples[5].Hex)), CooldownResetEvent.Decode(Reader(Samples[6].Hex)), MobDotEvent.Decode(Reader(Samples[7].Hex)),
            MarkEvent.Decode(Reader(Samples[8].Hex)), DrainEvent.Decode(Reader(Samples[9].Hex)), BallEvent.Decode(Reader(Samples[10].Hex)),
        };
        for (int i = 0; i < decoded.Length; i++)
        {
            var want = Samples[i].Event switch
            {
                CooldownResetEvent c => new CooldownResetEvent(c.Skill),
                MarkEvent m => new MarkEvent(m.Uid, m.Stacks),
                DrainEvent d => new DrainEvent(d.Stacks),
                var other => other,
            };
            Assert.AreEqual(want, decoded[i]);
        }
    }

    private static int BadLines(List<string> log)
    {
        lock (log) return log.Count(l => l.StartsWith("bad message"));
    }

    // A share hit (T-20261222220526, extended for Gollux P1/wipe in T-20261223102906..07):
    // int map, byte pct, bool stun, byte status, int normalMob, bool ignoreInvincible, int mpBurn, sbyte knockDir, int shakeForce, bool ignoreResist, int statusMs, int pullToX, int pullMs, int flatDamage, bool ignoreShield; the owner is not on the wire.
    [TestMethod]
    public void FixedHurtEvent_RoundTrips_AndIsForTheOwner()
    {
        IWorldEvent e = new FixedHurtEvent(280030000, 100, 1);
        string hex = PayloadHex(e);
        Assert.AreEqual(40 * 2, hex.Length);
        Assert.AreEqual(1, e.Audience);
        Assert.AreEqual(new FixedHurtEvent(280030000, 100), FixedHurtEvent.Decode(Reader(hex)));
        var minion = new FixedHurtEvent(280030000, 10, Status: PlayerStatus.Reverse, NormalMob: 8800115);
        Assert.AreEqual(minion, FixedHurtEvent.Decode(Reader(PayloadHex(minion))));
        Assert.AreEqual(new FixedHurtEvent(280030000, 99, Stun: true), FixedHurtEvent.Decode(Reader(PayloadHex(new FixedHurtEvent(280030000, 99, 1, Stun: true)))));
    }

    // The Boogie's power-up (T-20261224201227): int uid, int ms, bool cast, to everyone.
    [TestMethod]
    public void MobPowerEvent_RoundTrips_AndIsForEveryone()
    {
        IWorldEvent e = new MobPowerEvent(5004, 30000, true);
        string hex = PayloadHex(e);
        Assert.AreEqual(10 * 2, hex.Length);
        Assert.AreEqual(IWorldEvent.Everyone, e.Audience);
        Assert.AreEqual(e, MobPowerEvent.Decode(Reader(hex)));
    }

    // The boss room sends one player back to lobby (TargetMap=0) or forward to reward map: int map, int targetMap; owner is not on the wire.
    [TestMethod]
    public void BossLeaveEvent_RoundTrips_AndIsForTheOwner()
    {
        IWorldEvent e = new BossLeaveEvent(280030000, 1);
        string hex = PayloadHex(e);
        Assert.AreEqual(9 * 2, hex.Length);
        Assert.AreEqual(1, e.Audience);
        Assert.AreEqual(new BossLeaveEvent(280030000), BossLeaveEvent.Decode(Reader(hex)));

        IWorldEvent toReward = new BossLeaveEvent(GolluxData.HeadMap, 2, GolluxData.RewardMap);
        Assert.AreEqual(2, toReward.Audience);
        Assert.AreEqual(new BossLeaveEvent(GolluxData.HeadMap, 0, GolluxData.RewardMap), BossLeaveEvent.Decode(Reader(PayloadHex(toReward))));
    }

    // Erda Shower's cooldown cut: int skill, int ms, for the caster only; the owner is not on the wire.
    [TestMethod]
    public void CooldownCutEvent_RoundTrips_AndIsForTheOwner()
    {
        IWorldEvent e = new CooldownCutEvent(WzSkillData.ErdaShower, 30_000, 1);
        Assert.AreEqual("380C88D71730750000", PayloadHex(e));
        Assert.AreEqual(1, e.Audience);
        Assert.AreEqual(new CooldownCutEvent(WzSkillData.ErdaShower, 30_000), CooldownCutEvent.Decode(Reader("380C88D71730750000")));
    }

    // Elemental Fury's modes (SummonMode.Fury 3, FuryEnd 4) go over the wire as the last byte of the act and come back the same.
    [TestMethod]
    public void SummonActEvent_FuryModes_GoOverTheWireAndBack()
    {
        foreach (var mode in new[] { SummonMode.Fury, SummonMode.FuryEnd })
        {
            var e = new SummonActEvent(2002, 11.5f, 22.25f, true, (byte)mode);
            string hex = PayloadHex(e);
            Assert.AreEqual($"31D2070000000038410000B24101{(byte)mode:X2}", hex);
            Assert.AreEqual(e, SummonActEvent.Decode(Reader(hex)));
        }
    }

    private static BinaryReader Reader(string hex) => new(new MemoryStream(Convert.FromHexString(hex), 1, hex.Length / 2 - 1)); // the type byte is not part of the body

    [TestMethod]
    public void Audience_IsEveryoneOrTheOwner()
    {
        foreach (var (e, _) in Samples)
            Assert.AreEqual(e is CooldownResetEvent or MarkEvent or DrainEvent ? 1 : IWorldEvent.Everyone, e.Audience, e.GetType().Name);
    }

    [TestMethod]
    public void WorldEvents_KeepOneListForEachType_AndTakeEmptiesIt()
    {
        var events = new WorldEvents();
        events.Raise(new ZoneEvent(1, 10, 7, 0, 0, 0, 0, 0));
        events.Raise(new SummonEvent(5, 20, 7, 0, 0, 0, 0));
        events.Raise(new ZoneEvent(2, 10, 7, 0, 0, 0, 0, 0));
        Assert.AreEqual(0, events.Take<MobDotEvent>().Count);
        Assert.AreEqual(0, events.Take(typeof(BallEvent)).Count);
        CollectionAssert.AreEqual(new[] { 1, 2 }, events.Take<ZoneEvent>().Select(z => z.Uid).ToArray()); // the order of raising, inside a type
        Assert.AreEqual(0, events.Take<ZoneEvent>().Count, "taken once");
        Assert.AreEqual(1, events.Take(typeof(SummonEvent)).Count, "the summon stayed while the zones went");
        events.Raise(new MobDotEvent(1, 2, true));
        events.Discard<MobDotEvent>();
        Assert.AreEqual(0, events.Take<MobDotEvent>().Count);
    }

    // The MobWorld keeps its public Take methods (the tests and a local world read them): they read the same lists the server's events are raised into.
    [TestMethod]
    public void MobWorld_TakeMethods_ReadTheRaisedEvents()
    {
        using var assets = new TempAssets();
        var world = new MobWorld(assets.Dir);
        world.Events.Raise(new CooldownResetEvent(2121011, 4));
        world.Events.Raise(new MarkEvent(9, 2, 4));
        world.Events.Raise(new MobDotEvent(9, 2111003, true));
        world.Events.Raise(new SummonEvent(1, 2, 7, 0, 0, 0, 0));
        world.Events.Raise(new ZoneEvent(1, 2, 7, 0, 0, 0, 0, 0));
        CollectionAssert.AreEqual(new[] { (4, 2121011) }, world.TakeCooldownResets());
        CollectionAssert.AreEqual(new[] { (4, 9, 2) }, world.TakeMarkChanges().ToArray());
        world.DiscardChangeQueues();
        Assert.AreEqual(0, world.TakeDotChanges().Count);
        var both = world.TakeEvents(new[] { typeof(ZoneEvent), typeof(SummonEvent) }); // the order of the types is the caller's
        CollectionAssert.AreEqual(new[] { typeof(ZoneEvent), typeof(SummonEvent) }, both.Select(e => e.GetType()).ToArray());
    }

    private static byte[] ReadFrame(NetworkStream s)
    {
        var head = new byte[4];
        int got = 0;
        while (got < 4) got += s.Read(head, got, 4 - got);
        var body = new byte[BitConverter.ToInt32(head)];
        got = 0;
        while (got < body.Length) got += s.Read(body, got, body.Length - got);
        return body;
    }

    private static (TcpClient Client, int Id) Connect(int port)
    {
        var raw = new TcpClient("127.0.0.1", port) { ReceiveTimeout = 5000 };
        var stream = raw.GetStream();
        var welcome = ReadFrame(stream);
        Assert.AreEqual(Net.Welcome, welcome[0]);
        Assert.AreEqual(Net.WorldRates, ReadFrame(stream)[0]);
        return (raw, BitConverter.ToInt32(welcome, 1));
    }

    private const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;

    // The order of each place that sends is the order its sends had when each type had its own method (the cast and the swing send fewer types than the tick, the cancel the least): the events are raised
    // scrambled, then the frames of that order arrive in the order of the list, and the types that the list does not hold wait for the tick.
    [TestMethod]
    public void SendEvents_EachOrder_SendsTheTypesInItsOrder_AndKeepsTheOthers()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        var (rawA, a) = Connect(server.Port);
        var (rawB, _) = Connect(server.Port);
        using var _ra = rawA;
        using var _rb = rawB;
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        object mobLock = typeof(GameServer).GetField("_mobLock", Priv)!.GetValue(server)!;
        var send = typeof(GameServer).GetMethod("SendEvents", Priv)!;
        (string Order, byte[] Types)[] cases =
        {
            ("CastEvents", new[] { Net.Ball, Net.Zone, Net.ZoneBlast, Net.MeteorDrop, Net.CooldownReset, Net.Summon, Net.PoolBlast, Net.MarkStack, Net.DropSpawn }),
            ("SwingEvents", new[] { Net.MarkStack, Net.DropSpawn }),
            ("CancelEvents", new[] { Net.Zone, Net.Summon, Net.PoolBlast }),
            ("DropEvents", new[] { Net.DropSpawn }),
        };
        foreach (var (order, types) in cases)
        {
            lock (mobLock) // the tick takes the lock too: it must not find what this test raised before the check below
            {
                var all = Scrambled(a);
                foreach (var e in all) mobs.Events.Raise(e);
                send.Invoke(server, new[] { mobs, typeof(GameServer).GetField(order, Priv)!.GetValue(null) });
                foreach (var e in all) // what the order does not hold is still there (and is taken away here), the rest is gone
                    Assert.AreEqual(types.Contains(e.Type) ? 0 : 1, mobs.Events.Take(e.GetType()).Count, $"{order} {e.GetType().Name}");
            }
            var streamA = rawA.GetStream();
            CollectionAssert.AreEqual(types, types.Select(_ => ReadFrame(streamA)[0]).ToArray(), order);
        }
        // B never got the frames of the owner's events: the next frame B gets is the first of the broadcast ones of the very last send (the drop), or none of the owner's
        var streamB = rawB.GetStream();
        var typesB = new List<byte>();
        rawB.ReceiveTimeout = 300;
        try
        {
            while (true) typesB.Add(ReadFrame(streamB)[0]);
        }
        catch (IOException)
        {
        }
        CollectionAssert.DoesNotContain(typesB, Net.CooldownReset);
        CollectionAssert.DoesNotContain(typesB, Net.MarkStack);
        CollectionAssert.DoesNotContain(typesB, Net.DrainStacks);
        CollectionAssert.Contains(typesB, Net.Zone);
        CollectionAssert.Contains(typesB, Net.DropSpawn);
    }

    // An owner event whose owner is 0 (nobody) is for nobody: it is not broadcast (the old code sent nothing for it either). The zone raised after them shows the sends happened.
    [TestMethod]
    public void SendEvents_OwnerZero_IsNotBroadcast()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        var (rawA, _) = Connect(server.Port);
        var (rawB, _) = Connect(server.Port);
        using var _ra = rawA;
        using var _rb = rawB;
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        object mobLock = typeof(GameServer).GetField("_mobLock", Priv)!.GetValue(server)!;
        var send = typeof(GameServer).GetMethod("SendEvents", Priv)!;
        lock (mobLock)
        {
            mobs.Events.Raise(new CooldownResetEvent(2121011, 0));
            mobs.Events.Raise(new MarkEvent(4, 3, 0));
            mobs.Events.Raise(new DrainEvent(2, 0));
            mobs.Events.Raise(new ZoneEvent(1, 2111003, 7, 1, 2, 3, 4, 5));
            send.Invoke(server, new[] { mobs, typeof(GameServer).GetField("TickEvents", Priv)!.GetValue(null) });
        }
        foreach (var raw in new[] { rawA, rawB })
        {
            var stream = raw.GetStream();
            Assert.AreEqual(Net.Zone, ReadFrame(stream)[0]);
            raw.ReceiveTimeout = 300;
            Assert.ThrowsException<IOException>(() => ReadFrame(stream)); // nothing else came
        }
    }

    // One of each type the server sends, raised in an order that is none of the send orders. The owner events are for player a.
    private static IWorldEvent[] Scrambled(int a) => new IWorldEvent[]
    {
        new MobWorld.Drop(5005, 7, 1, 2, 1, 2000000, 3, 0, 1, 2, true, "use"), new MarkEvent(4, 3, a), new SummonEvent(2, 2121005, 7, 1, 2, 3, 4), new MobDotEvent(3, 2111003, true),
        new ZoneEvent(1, 2111003, 7, 1, 2, 3, 4, 5), new CooldownResetEvent(2121011, a), new PoolBlastEvent(1, 0, 7, a, true), new DrainEvent(2, a), new MeteorDropEvent(7, 1, 2, 3),
        new SummonActEvent(2, 1, 2, true, 1), new ZoneBlastEvent(2121003, 7, 1, 2, 3, 0), new BallEvent(2001008, 7, 1, 2, 3, 4, 390),
        new ChainPoisonEvent(3, 2, 1), new ChainCrystalEvent(3, 7, 1, 2, 1), new FixedHurtEvent(7, 100, a), new BossLeaveEvent(7, a),
    };

    // The tick sends all of its types, in its order, to the right audience: the owner events only to the owner.
    [TestMethod]
    public void TickLoop_SendsTheEventsInTheTickOrder()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        var (rawA, a) = Connect(server.Port);
        var (rawB, _) = Connect(server.Port);
        using var _ra = rawA;
        using var _rb = rawB;
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", Priv)!.GetValue(server)!;
        object mobLock = typeof(GameServer).GetField("_mobLock", Priv)!.GetValue(server)!;
        lock (mobLock)
            foreach (var e in Scrambled(a).Where(e => e is not BallEvent and not ZoneBlastEvent)) mobs.Events.Raise(e); // the cast types are sent by the cast, not the tick
        byte[] forA = { Net.Zone, Net.MeteorDrop, Net.CooldownReset, Net.Summon, Net.SummonAct, Net.PoolBlast, Net.DropSpawn, Net.MarkStack, Net.MobDot, Net.DrainStacks, Net.PoisonChain, Net.PoisonCrystal, Net.FixedHurt, Net.BossLeave };
        var streamA = rawA.GetStream();
        CollectionAssert.AreEqual(forA, forA.Select(_ => ReadFrame(streamA)[0]).ToArray());
        byte[] forB = forA.Where(t => t is not (Net.CooldownReset or Net.MarkStack or Net.DrainStacks or Net.FixedHurt or Net.BossLeave)).ToArray();
        var streamB = rawB.GetStream();
        CollectionAssert.AreEqual(forB, forB.Select(_ => ReadFrame(streamB)[0]).ToArray());
    }

    // The client side: a frame of each event type decodes by its message number into the event, the types come out in the order the caller asks, the others stay, and a frame of a known number that is
    // too short or too long is dropped and logged, like any bad frame.
    [TestMethod]
    public void NetClient_DecodesTheEventsByNumber_AndDropsTheBadFrames()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var log = new List<string>();
        using var client = new NetClient(line => { lock (log) log.Add(line); });
        var accept = listener.AcceptTcpClientAsync();
        var connect = Task.Run(() => client.Connect("127.0.0.1", port));
        using var server = accept.Result;
        var stream = server.GetStream();
        stream.Write(Net.Encode(Net.Welcome, w => w.Write(1)));
        connect.Wait();
        foreach (var (e, hex) in Samples.Where(s => s.Event is not MobWorld.Drop))
            stream.Write(Net.Frame(Convert.FromHexString(hex)));
        stream.Write(Net.Frame(Convert.FromHexString(Samples[0].Hex + "00"))); // a zone with a byte too many
        stream.Write(Net.Frame(Convert.FromHexString(Samples[1].Hex[..^2]))); // a summon with a byte missing
        for (int i = 0; i < 500 && BadLines(log) < 2; i++) Thread.Sleep(10); // the bad frames are the last two: the others are in by then
        Assert.AreEqual(2, BadLines(log));
        var types = new[] { typeof(SummonActEvent), typeof(ZoneEvent), typeof(DrainEvent), typeof(BallEvent), typeof(MarkEvent) };
        var got = client.TakeWorldEvents(types);
        CollectionAssert.AreEqual(types, got.Select(e => e.GetType()).ToArray(), "the order of the caller");
        Assert.AreEqual(new ZoneEvent(1001, 2111003, 7, -123.5f, 456.25f, 78.75f, 60000, 540, true, 12.5f, 1500, 2500, 9), got[1]);
        Assert.IsTrue(client.TryTake<SummonEvent>(out var summon) && summon.Uid == 2002, "the types the caller did not ask for stayed");
        Assert.IsFalse(client.TryTake<SummonEvent>(out _), "the short summon was dropped");
        Assert.IsTrue(client.TryTake<MobDotEvent>(out _) && client.TryTake<PoolBlastEvent>(out _) && client.TryTake<ZoneBlastEvent>(out _) && client.TryTake<MeteorDropEvent>(out _) && client.TryTake<CooldownResetEvent>(out _));
        Assert.IsFalse(client.TryTake<ZoneEvent>(out _), "the long zone was dropped");
        listener.Stop();
    }
}
