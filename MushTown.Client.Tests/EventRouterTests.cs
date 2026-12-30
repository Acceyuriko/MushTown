using System.Reflection;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The EventRouter hands each world event to the handler of its type, in the order the events are given.
[TestClass]
public class EventRouterTests
{
    [TestMethod]
    public void Route_CallsTheHandlerOfEachType_InTheOrderGiven()
    {
        var router = new EventRouter();
        var seen = new List<string>();
        router.On<ZoneEvent>(z => seen.Add($"zone {z.Uid}"));
        router.On<SummonEvent>(s => seen.Add($"summon {s.Uid}"));
        router.Route(new IWorldEvent[] { new SummonEvent(2, 1, 7, 0, 0, 0, 0), new ZoneEvent(1, 1, 7, 0, 0, 0, 0, 0), new SummonEvent(3, 1, 7, 0, 0, 0, 0) });
        CollectionAssert.AreEqual(new[] { "summon 2", "zone 1", "summon 3" }, seen);
    }

    [TestMethod]
    public void Route_AnEventWithNoHandler_Throws()
    {
        var router = new EventRouter();
        router.On<ZoneEvent>(_ => { });
        Assert.ThrowsException<KeyNotFoundException>(() => router.Route(new IWorldEvent[] { new BallEvent(1, 7, 0, 0, 0, 0) }));
    }

    [TestMethod]
    public void On_TheSameTypeTwice_Throws()
    {
        var router = new EventRouter();
        router.On<ZoneEvent>(_ => { });
        Assert.ThrowsException<ArgumentException>(() => router.On<ZoneEvent>(_ => { }));
    }

    // The client's CooldownCutEvent handler cuts the player's own cooldown by the ms it carries, never below 0 (Erda Shower's hits).
    [TestMethod]
    public void CooldownCutEvent_CutsTheFightersCooldown()
    {
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        var router = (EventRouter)typeof(MushTownGame).GetField("_events", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        fighter.Cooldowns[400001036] = 5000;
        router.Route(new IWorldEvent[] { new CooldownCutEvent(400001036, 2000, 0) });
        Assert.AreEqual(3000f, fighter.Cooldowns[400001036]);
        fighter.Cooldowns[400001036] = 1000;
        router.Route(new IWorldEvent[] { new CooldownCutEvent(400001036, 4000, 0) });
        Assert.AreEqual(0f, fighter.Cooldowns[400001036]);
    }

    // The game has a handler for every event the NetClient decodes: a type added to the decode table without a handler would throw KeyNotFoundException at run time, when its first frame comes.
    // And the game takes it: a type that is not in NetEvents is decoded into the queue and never taken, so it is dropped quietly and the queue grows.
    // (The handlers are not run: they need the loaded game. The test looks at what the game registered in its router.)
    [TestMethod]
    public void TheGame_HandlesAndTakesEveryEventTheNetClientDecodes()
    {
        IWorldEvent[] samples =
        {
            new BallEvent(2001008, 0, 1, 2, 3, 4, 390), new OrbSpawnEvent(400021001, 0, new[] { new OrbSpawnEvent.Spawn(1, 2, 3, 4, 5) }), new OrbEvent(400021001, 0, new[] { new OrbEvent.Orb(1, 2, 3, 4, 5, 6) }), new ZoneEvent(1, 2111003, 0, 1, 2, 3, 4, 5), new SummonEvent(2, 2121005, 0, 1, 2, 3, 4), new SummonActEvent(2, 1, 2, true, 1),
            new PoolBlastEvent(1, 0, 0, 0, false), new ZoneBlastEvent(2121003, 0, 1, 2, 3, 0), new MeteorDropEvent(0, 1, 2, 3), new CooldownResetEvent(2121011, 0), new CooldownCutEvent(400001036, 30000, 0), new MarkEvent(4, 3, 0),
            new MobDotEvent(3, 2111003, true), new DrainEvent(2, 0), new ChainPoisonEvent(3, 2, 1), new ChainCrystalEvent(3, 0, 1, 2, 1), new BossStateEvent(280030000, 8800102, 2), new BossPlatformsEvent(280030000, true), new MobActionEvent(7, "skill1"), new MobPowerEvent(7, 1000, true), new AreaWarningEvent(7, "attack7", 1, 2), new FixedHurtEvent(280030000, 100), new BossLeaveEvent(280030000), new GrabEvent(280030000, 7), new GolluxBombEvent(GolluxData.HeadMap, 3000),
            new HazardSpawnEvent(1, CraData.VonBonMap, Net.HazardOrb, "vonbon_ball", 0, 0, 0, 250, 0, 100, -1, 0), new HazardClearEvent(1, CraData.VonBonMap), new PlayerDebuffEvent(CraData.PierreMap, Net.DebuffSeal, 0, 3000, 0), new UserEffectEvent(1, 0, Net.EffectLevelUp), new PnoTrigramEvent(PrincessNoData.BattleMap, 0, -1, -1, 0, 3000, -1), new PapulatusRoomEvent(PapulatusData.BattleMap, Array.Empty<short>(), Array.Empty<int>(), -1, 0, 0, 0, 0, 0, 0, 0, 0),
        };
        var decoders = (Dictionary<byte, Func<BinaryReader, IWorldEvent>>)typeof(NetClient).GetField("WorldEventDecoders", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true); // the constructor registers the handlers
        var router = (EventRouter)typeof(MushTownGame).GetField("_events", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        var handlers = (Dictionary<Type, Action<IWorldEvent>>)typeof(EventRouter).GetField("_handlers", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(router)!;
        var netEvents = (Type[])typeof(MushTownGame).GetField("NetEvents", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        foreach (var number in decoders.Keys)
        {
            var type = samples.Single(s => s.Type == number).GetType();
            Assert.IsTrue(handlers.ContainsKey(type), $"message {number} has no handler");
            CollectionAssert.Contains(netEvents, type, $"message {number} is not in NetEvents");
        }
    }
}
