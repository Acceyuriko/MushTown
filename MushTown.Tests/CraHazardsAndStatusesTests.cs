using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CraHazardsAndStatusesTests
{
    [TestMethod]
    public void Fighter_SealSeducePetrifyBurnAndPierreHatWork()
    {
        var f = new Fighter();

        f.SetStatus(PlayerStatus.Seal, 3000);
        Assert.IsTrue(f.Sealed);
        f.Tick(3000);
        Assert.IsFalse(f.Sealed);

        f.SetSeduce(2000, 420f);
        Assert.IsTrue(f.Seduced);
        Assert.AreEqual(420f, f.SeduceTargetX);
        f.Tick(1000);
        Assert.IsTrue(f.Seduced);
        f.Tick(1000);
        Assert.IsFalse(f.Seduced);

        f.SetStatus(PlayerStatus.Petrify, 5000);
        Assert.IsTrue(f.Petrified);
        Assert.IsFalse(f.TapPetrify(-1));
        Assert.IsFalse(f.TapPetrify(-1), "repeated same direction must not advance break counter");
        Assert.AreEqual(1, f.PetrifyTaps);
        for (int i = 1; i < Fighter.PetrifyRequiredTaps - 1; i++)
            Assert.IsFalse(f.TapPetrify(i % 2 == 1 ? 1 : -1));
        Assert.IsTrue(f.TapPetrify(Fighter.PetrifyRequiredTaps % 2 == 0 ? 1 : -1), "final alternating press breaks Petrify");
        Assert.IsFalse(f.Petrified);

        f.AddBurnStack(10_000);
        f.AddBurnStack(10_000);
        f.AddBurnStack(10_000);
        f.AddBurnStack(10_000);
        Assert.AreEqual(3, f.BurnStacks, "burn caps at 3 stacks");
        f.Tick(1000);
        Assert.AreEqual(1, f.BurnDue);
        f.ClearBurn();
        Assert.AreEqual(0, f.BurnStacks);

        f.SetPierreHat(BossRules.HatRed, 5000);
        Assert.AreEqual(BossRules.HatRed, f.PierreHat);
        f.ClearStatuses();
        Assert.AreEqual(BossRules.HatNone, f.PierreHat, "death/ClearStatuses removes Pierre hat");
    }

    [TestMethod]
    public void BossRules_DamageShareAndPierreHatMultipliers()
    {
        Assert.AreEqual(70_000L, BossRules.DamageShare(70_000L, 1));
        Assert.AreEqual(23_333L, BossRules.DamageShare(70_000L, 3));
        Assert.AreEqual(0L, BossRules.DamageShare(0L, 3));

        Assert.AreEqual(1.0, BossRules.PierreHatDamageFactor(BossRules.HatNone, BossRules.HatRed));
        Assert.AreEqual(1.0, BossRules.PierreHatDamageFactor(BossRules.HatRed, BossRules.HatNone));
        Assert.AreEqual(0.0, BossRules.PierreHatDamageFactor(BossRules.HatRed, BossRules.HatRed));
        Assert.AreEqual(2.0, BossRules.PierreHatDamageFactor(BossRules.HatRed, BossRules.HatBlue));
        Assert.AreEqual(1000L, BossRules.PierreHatHealAmount(1000L, BossRules.HatBlue, BossRules.HatBlue));
        Assert.AreEqual(0L, BossRules.PierreHatHealAmount(1000L, BossRules.HatRed, BossRules.HatBlue));
    }

    [TestMethod]
    public void HazardAndDebuffEvents_RoundTripWireEncoding()
    {
        static T RoundTrip<T>(T evt) where T : IWorldEvent
        {
            byte[] frame = Net.Frame(evt);
            var reader = new NetReader();
            byte[] payload = reader.Feed(frame, frame.Length).Single();
            using var ms = new MemoryStream(payload, 1, payload.Length - 1);
            using var br = new BinaryReader(ms);
            return typeof(T) switch
            {
                var t when t == typeof(HazardSpawnEvent) => (T)(object)HazardSpawnEvent.Decode(br),
                var t when t == typeof(HazardClearEvent) => (T)(object)HazardClearEvent.Decode(br),
                _ => (T)(object)PlayerDebuffEvent.Decode(br),
            };
        }

        var spawn = new HazardSpawnEvent(7, 105200610, Net.HazardDebuff, "debuff_cap", 100f, 550f, 150f, 400f, 2520, 0, (int)PlayerStatus.Petrify, 5000);
        Assert.AreEqual(spawn, RoundTrip(spawn));
        var clear = new HazardClearEvent(7, 105200610);
        Assert.AreEqual(clear, RoundTrip(clear));
        var debuff = new PlayerDebuffEvent(105200710, Net.DebuffSeduce, 0, 3000, -120f);
        Assert.AreEqual(debuff, RoundTrip(debuff));
    }

    [TestMethod]
    public void MobWorld_HazardsHitAndClear_AndFixDecDrainsPeriodically()
    {
        using var assets = new TempAssets();
        assets.AddMap(105200610);
        assets.AddMap(105200520);
        string realmPath = Path.Combine(assets.Dir, "maps", "105200520.json");
        var realm = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(realmPath))!;
        realm.Info.IsFixDec = true;
        realm.Info.DecHpr = 20;
        realm.Info.DecIntervalMs = 1000;
        File.WriteAllText(realmPath, System.Text.Json.JsonSerializer.Serialize(realm));

        var world = new MobWorld(assets.Dir);

        // 1. Falling ObtacleAtom hits player 1, misses player 2 outside X bounds.
        world.SpawnHazard(105200610, Net.HazardAtom, "atom_22", x: 100, y: 400, startY: 200, fallSpeed: 400, damagePct: 50, hitHalfW: 40);
        world.Tick(500, new() { (1, 105200610, 110, 400), (2, 105200610, 250, 400) });
        Assert.AreEqual(0, world.ActiveHazardCount(105200610));
        var hurts1 = world.Events.Take<FixedHurtEvent>().ToList();
        Assert.IsTrue(hurts1.Any(e => e.Owner == 1 && e.Pct == 50));
        Assert.IsFalse(hurts1.Any(e => e.Owner == 2));

        // 2. DebuffEffect waits warnMs and inflicts Petrify via PlayerDebuffEvent.
        world.SpawnHazard(105200610, Net.HazardDebuff, "debuff_cap", x: 0, y: 400, warnMs: 1000, status: PlayerStatus.Petrify, statusMs: 5000);
        world.Tick(500, new() { (1, 105200610, 0, 400) });
        Assert.AreEqual(1, world.ActiveHazardCount(105200610));
        world.Tick(500, new() { (1, 105200610, 0, 400) });
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Owner == 1 && e.Kind == Net.DebuffPetrify && e.Ms == 5000));

        // 3. ClearHazards wipes active hazards on map.
        world.Events.Take<HazardClearEvent>();
        world.SpawnHazard(105200610, Net.HazardAtom, "atom_24", x: 0, y: 400, startY: 0, fallSpeed: 100, damagePct: 30);
        world.ClearHazards(105200610);
        Assert.AreEqual(0, world.ActiveHazardCount(105200610));
        Assert.IsTrue(world.Events.Take<HazardClearEvent>().Any(e => e.Uid == 0 && e.Map == 105200610));

        // 4. Map isFixDec/decHPr drains 20% every 1000ms and skips dead players.
        world.EnterMap(105200520);
        world.SetDead(2, true);
        world.Tick(2500, new() { (1, 105200520, 0, 0), (2, 105200520, 0, 0) });
        var fixHurts = world.Events.Take<FixedHurtEvent>().Where(e => e.Map == 105200520).ToList();
        Assert.AreEqual(2, fixHurts.Count(e => e.Owner == 1 && e.Pct == 20));
        Assert.AreEqual(0, fixHurts.Count(e => e.Owner == 2), "TickFixDec must skip dead players");

        // 5. Empty room teardown in TickRooms clears leftover hazards automatically.
        world.JoinRoom(105200610, 1);
        world.SpawnHazard(105200610, Net.HazardAtom, "atom_22", x: 0, y: 400, startY: 0, fallSpeed: 10, damagePct: 50);
        Assert.AreEqual(1, world.ActiveHazardCount(105200610));
        world.Tick(100, new());
        Assert.AreEqual(0, world.ActiveHazardCount(105200610), "empty room teardown must clear hazards");

        // 6. GameServer.TickEvents must include all 3 CRA-C2 world event types.
        var tickEvents = (Type[])typeof(GameServer)
            .GetField("TickEvents", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(null)!;
        CollectionAssert.Contains(tickEvents, typeof(HazardSpawnEvent));
        CollectionAssert.Contains(tickEvents, typeof(HazardClearEvent));
        CollectionAssert.Contains(tickEvents, typeof(PlayerDebuffEvent));
    }
}
