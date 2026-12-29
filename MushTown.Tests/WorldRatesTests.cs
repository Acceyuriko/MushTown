using System.Collections;
using System.Net.Sockets;
using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class WorldRatesTests
{
    private const int Mob = 100000;
    private const string Life = """[{"MobId":100000,"X":0,"Cy":100}]""";
    private const string Ground = """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""";

    private sealed class FixedRoll(double value = 0.45) : Random
    {
        public override double NextDouble() => value;
    }

    // The Nodestone rolls at the drop factor like every item (T-20261222110325): world DropRate x
    // the killer's Drop% (+5000 here), EXP rate ignored. On a river map a level-200 kill pays it by the curve
    // (T-20261229213208: no stone row in the mob's table), chance 0.00054631; the ordinary row is 0.001.
    // Drop 5 x 1.5 = 7.5 (stone 0.41%, ordinary 0.75%), drop 100 x 1.5 = 150 (8.2% / 15%).
    [TestMethod]
    [DataRow(100, 5, 0.025, false, false)] // EXP 100 no longer buys the stone; drop 7.5 misses both at 2.5%
    [DataRow(5, 100, 0.025, true, true)] // EXP 5 is ignored; drop 150 pays both at 2.5%
    [DataRow(100, 5, 0.004, true, true)] // at 0.4% the drop-7.5 chances (0.41% / 0.75%) both pay
    public void KillUsesDropRateForNodestonesLikeEveryItem(int expRate, int dropRate, double roll, bool stone, bool ordinary)
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops("""{"Areas":[{"Name":"A","Symbol":0,"BaseChance1x":0,"Maps":[450001010]}]}""");
        assets.AddMap(450001010, Life, Ground);
        assets.AddMob(Mob, 1, exp: 100, level: 200);
        assets.AddItem(ItemData.Nodestone);
        assets.AddDrops(Mob, """[{"Item":2000000,"Chance":0.001,"Count":1}]""");
        var world = new MobWorld(assets.Dir, new WorldRates(5, expRate, dropRate));
        world.EnterMap(450001010);
        var build = Progression.Beginner.WithPassive(RewardStats.DropPct, 5000);
        var hit = world.Strike(450001010, -50, 100, true, new FixedRoll(roll), build).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        var drops = world.DropsOn(450001010);
        Assert.AreEqual(stone, drops.Any(d => d.Id == ItemData.Nodestone));
        Assert.AreEqual(ordinary, drops.Any(d => d.Id == 2000000));
    }

    [TestMethod]
    public void SettingsMigrateClampAndKeepBothKindsOfChange()
    {
        using var assets = new TempAssets();
        string path = Path.Combine(Path.GetDirectoryName(assets.Dir)!, "data", "settings.json");
        Assert.AreEqual(WorldRates.Default, GameSettings.Load(path).Rates);
        assets.AddSettings("""{"Bgm":10,"Sfx":12,"ExpRate":1}""");
        var old = GameSettings.Load(path);
        Assert.AreEqual(WorldRates.Default, old.Rates);
        Assert.AreEqual(10, old.Bgm);
        Assert.AreEqual(12, old.Sfx);
        Assert.AreEqual(12, old.SkillSfx, "a file from before the Skill SFX slider keeps skill sounds as loud as they were");
        assets.AddSettings("""{"Sfx":12,"SkillSfx":0}""");
        Assert.AreEqual(0, GameSettings.Load(path).SkillSfx);
        assets.AddSettings("""{"ExpRate":25}""");
        Assert.AreEqual(new WorldRates(10, 25, 10), GameSettings.Load(path).Rates);
        assets.AddSettings("""{"Bgm":10,"Sfx":12,"MesoRate":2,"ExpRate":1,"DropRate":103}""");
        Assert.AreEqual(new WorldRates(5, 5, 100), GameSettings.Load(path).Rates);

        GameSettings.Save(path, s => s.Rates = new WorldRates(1, 88, 200));
        GameSettings.Save(path, s => s.Bgm = 31);
        var reloaded = GameSettings.Load(path);
        Assert.AreEqual(new WorldRates(5, 90, 100), reloaded.Rates);
        Assert.AreEqual(31, reloaded.Bgm);
        Assert.AreEqual(12, reloaded.Sfx);
    }

    [TestMethod]
    public void ALocalKillMultipliesEachRewardAndOnlyMesosGetHeroic()
    {
        using var assets = new TempAssets();
        AddMap(assets, 9);
        var world = new MobWorld(assets.Dir, new WorldRates(5, 15, 20));
        world.EnterMap(9);
        var build = Progression.Beginner
            .WithPassive(RewardStats.MesoPct, 2500)
            .WithPassive(RewardStats.ExpPct, 2500)
            .WithPassive(RewardStats.DropPct, 2500);
        var hit = world.Strike(9, -50, 100, true, new FixedRoll(), build).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.AreEqual(1_875L, world.KillExp(hit.Exp, build)); // 100 × 15 × 1.25
        var drops = world.DropsOn(9);
        Assert.AreEqual(1_500L, drops.Single(d => d.Kind == DropKind.Mesos).Amount); // 40 × 5 × 1.25 × 6
        Assert.IsTrue(drops.Any(d => d.Id == 2000000)); // 0.02 × 20 × 1.25 = 0.50 > 0.45

        AddMap(assets, 10);
        world.EnterMap(10);
        var ordinary = build.WithPassive(RewardStats.DropPct, 0);
        world.Strike(10, -50, 100, true, new FixedRoll(), ordinary);
        Assert.IsFalse(world.DropsOn(10).Any(d => d.Id == 2000000)); // 0.02 × 20 = 0.40 < 0.45
    }

    // T-20261220005101: the world's drop rate is the multiplier of the drop rule: 50% x 10 = 500% gives five copies of the item.
    [TestMethod]
    public void Kill_DropRateWholeHundredsAreSureDrops()
    {
        using var assets = new TempAssets();
        AddMap(assets, 9);
        assets.AddDrops(Mob, """[{"Item":2000000,"Chance":0.5,"Count":1}]""", 40, 40);
        var world = new MobWorld(assets.Dir, new WorldRates(5, 5, 10));
        world.EnterMap(9);

        var hit = world.Strike(9, -50, 100, true, new FixedRoll(), Progression.Beginner).Single();
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.AreEqual(5, world.DropsOn(9).Count(d => d.Kind == DropKind.Item && d.Id == 2000000));
    }

    [TestMethod]
    public void HostBroadcastsAndPersistsItsRatesAndGuestKillsUseThem()
    {
        using var assets = new TempAssets();
        AddMap(assets, 9, 10, 11);
        var initial = new WorldRates(5, 10, 5);
        var changed = new WorldRates(100, 25, 100);
        using var rejected = new ManualResetEventSlim();
        using (var server = new GameServer(line =>
        {
            if (line.EndsWith($"bad message type {Net.WorldRates}", StringComparison.Ordinal)) rejected.Set();
        }, assets.Dir, 0))
        {
            server.SetWorldRates(initial);
            server.Start();
            int port = server.Port;
            using var guest = new NetClient(_ => { });
            using var host = new NetClient(_ => { });
            guest.Connect("127.0.0.1", port);
            host.Connect("127.0.0.1", port);
            Wait(() => guest.Rates == initial && host.Rates == initial);
            guest.SendBuild(Progression.Beginner.WithPassive(RewardStats.ExpPct, 2_000));
            Kill(guest, 9, 1_200, 1_200);

            server.SetWorldRates(changed);
            Wait(() => guest.Rates == changed && host.Rates == changed);
            Kill(guest, 10, 3_000, 24_000);

            using var late = new NetClient(_ => { });
            late.Connect("127.0.0.1", port);
            Wait(() => late.Rates == changed);

            // The rates message is server-to-client only: the server rejects a peer sending it.
            using var peer = new TcpClient("127.0.0.1", port);
            var stream = peer.GetStream();
            stream.Write(Net.Encode(Net.WorldRates, w => { w.Write((byte)5); w.Write((byte)5); w.Write((byte)5); }));
            Assert.IsTrue(rejected.Wait(5000));
            Assert.AreEqual(changed, server.Rates);
            Assert.AreEqual(changed, guest.Rates);
            Kill(guest, 11, 3_000, 24_000);
        }
        using var restarted = new GameServer(_ => { }, assets.Dir, 0);
        Assert.AreEqual(changed, restarted.Rates);
    }

    [TestMethod]
    public void RatesSavedDuringAnOnlineKillApplyToTheNextKill()
    {
        using var assets = new TempAssets();
        AddMap(assets, 9, 10);
        assets.AddSettings("""{"MesoRate":5,"ExpRate":5,"DropRate":5}""");
        var initial = new WorldRates(5, 5, 5);
        var changed = new WorldRates(100, 100, 100);
        using var settling = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        var world = (MobWorld)typeof(GameServer).GetField("_mobs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        // Ordinary drops were calculated. Keep the kill under the world lock before it sends EXP.
        world.BonusDrops = (_, _) =>
        {
            if (!settling.IsSet)
            {
                settling.Set();
                if (!finish.Wait(10_000)) throw new TimeoutException("the test did not release the kill");
            }
            return new();
        };
        server.Start();
        int port = server.Port;
        using var guest = new NetClient(_ => { });
        guest.Connect("127.0.0.1", port);
        Wait(() => guest.Rates == initial);
        guest.SendState(9, -50, 100, Net.ActStand, 0, true);
        Wait(() => guest.TryTakeMob(out var e) && e.Spawn && e.Map == 9);
        guest.SendAttack();
        try
        {
            Assert.IsTrue(settling.Wait(5000), "the kill reached the drop hook");
            Task.Run(() => server.SetWorldRates(changed)).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Assert.AreEqual(changed, server.Rates);
            Assert.AreEqual(changed, GameSettings.Load(Path.Combine(Path.GetDirectoryName(assets.Dir)!, "data", "settings.json")).Rates);
            Assert.AreEqual(initial, world.Rates);
            Assert.AreEqual(initial, guest.Rates);
        }
        finally { finish.Set(); }

        WaitForKill(guest, 9, 500, 1_200);
        Wait(() => guest.Rates == changed);
        Kill(guest, 10, 10_000, 24_000);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NewCombatUsesSavedRatesBeforeTheNextTick(bool skill)
    {
        using var assets = new TempAssets();
        AddMap(assets, 9);
        const int skillId = 1000;
        assets.AddStrikeSkill(skillId);
        assets.AddSettings("""{"MesoRate":5,"ExpRate":5,"DropRate":5}""");
        var initial = new WorldRates(5, 5, 5);
        var changed = new WorldRates(100, 100, 100);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        int port = server.Port;
        using var guest = new NetClient(_ => { });
        guest.Connect("127.0.0.1", port);
        Wait(() => guest.Rates == initial);
        guest.SendState(9, -50, 100, Net.ActStand, 0, true);
        Wait(() => guest.TryTakeMob(out var e) && e.Spawn && e.Map == 9);

        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var mobLock = typeof(GameServer).GetField("_mobLock", flags)!.GetValue(server)!;
        var fight = typeof(GameServer).GetMethod(skill ? "OnSkill" : "OnAttack", flags)!;
        lock (mobLock) // call the real handler, with the tick unable to apply the new rates first
        {
            server.SetWorldRates(changed);
            Assert.AreEqual(initial, guest.Rates);
            fight.Invoke(server, skill ? new object[] { guest.PlayerId, skillId, 100 } : new object[] { guest.PlayerId });
            WaitForKill(guest, 9, 10_000, 24_000);
            Assert.AreEqual(changed, guest.Rates, "the rate frame reached the peer before the kill");
        }
    }

    [TestMethod]
    public void ClosingTheRoomClosesAPeerWaitingForItsWelcome()
    {
        using var assets = new TempAssets();
        using var accepted = new ManualResetEventSlim();
        var server = new GameServer(line => { if (line == "client 2 connected") accepted.Set(); }, assets.Dir, 0);
        bool disposed = false;
        try
        {
            server.Start();
            int port = server.Port;
            using var guest = new NetClient(_ => { });
            guest.Connect("127.0.0.1", port);
            Wait(() => guest.Rates == WorldRates.Default);
            using var pending = new TcpClient { ReceiveTimeout = 5000 };
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var mobLock = typeof(GameServer).GetField("_mobLock", flags)!.GetValue(server)!;
            var clients = (IDictionary)typeof(GameServer).GetField("_clients", flags)!.GetValue(server)!;
            lock (mobLock)
            {
                pending.Connect("127.0.0.1", port);
                Assert.IsTrue(accepted.Wait(5000));
                Assert.AreEqual(1, clients.Count, "the second socket is accepted but has not been welcomed");
                disposed = true;
                server.Dispose();
                Assert.AreEqual(-1, pending.GetStream().ReadByte(), "shutdown closes the socket without a welcome while the world lock is still held");
            }
            Wait(() => !guest.Connected && clients.Count == 0);
        }
        finally
        {
            if (!disposed) server.Dispose();
        }
    }

    private static void AddMap(TempAssets assets, params int[] maps)
    {
        foreach (int map in maps) assets.AddMap(map, Life, Ground);
        assets.AddMob(Mob, 1, exp: 100);
        assets.AddDrops(Mob, """[{"Item":2000000,"Chance":0.02,"Count":1}]""", 40, 40);
    }

    private static void Kill(NetClient guest, int map, long exp, long meso)
    {
        guest.SendState(map, -50, 100, Net.ActStand, 0, true);
        Wait(() => guest.TryTakeMob(out var e) && e.Spawn && e.Map == map);
        guest.SendAttack();
        WaitForKill(guest, map, exp, meso);
        if (guest.Rates!.Drop == 100)
            Wait(() => guest.TryTakeDrop(out var item) && item.Map == map && item.Id == 2000000);
    }

    private static void WaitForKill(NetClient guest, int map, long exp, long meso)
    {
        MobEvent hit = default;
        Wait(() => guest.TryTakeMob(out hit) && !hit.Spawn && hit.Map == map);
        Assert.AreEqual(0L, hit.HpLeft);
        Assert.AreEqual(exp, hit.Exp);
        DropEvent drop = default;
        Wait(() => guest.TryTakeDrop(out drop) && drop.Map == map && drop.Kind == DropKind.Mesos);
        Assert.AreEqual(meso, drop.Amount);
    }

    private static void Wait(Func<bool> condition) => Assert.IsTrue(SpinWait.SpinUntil(condition, 5000));
}
