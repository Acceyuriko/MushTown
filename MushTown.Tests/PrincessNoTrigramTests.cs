using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PrincessNoTrigramTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return Path.Combine(d.FullName, "assets");
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static (MobWorld World, PrincessNoFight Fight, Mob Boss) Setup()
    {
        var world = new MobWorld(AssetsDir());
        world.EnterMap(PrincessNoData.BattleMap);
        world.JoinRoom(PrincessNoData.BattleMap, 1);
        var fight = world.PrincessNoFightOf(PrincessNoData.BattleMap)!;
        fight.Rng = new Random(42);
        var boss = world.FindMob(fight.BossUid)!;
        world.Events.Take<PnoTrigramEvent>();
        world.Events.Take<BossStateEvent>();
        world.Events.Take<MobActionEvent>();
        return (world, fight, boss);
    }

    [TestMethod]
    public void PeriodicActivation_40s_Stopable12s_ToActive_ToInactive()
    {
        var (world, fight, boss) = Setup();
        boss.Statuses.Add(MobStatusKind.Bind, 1, 200_000); // isolate trigram state machine from pattern AI

        // Before 40s: all Inactive.
        world.Tick(39_900, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, fight.PackedTrigramStates());

        // At 40s: exactly one trigram turns Stopable with notice 0.
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        var evs = world.Events.Take<PnoTrigramEvent>();
        Assert.IsTrue(evs.Any(e => e.NoticeIndex == 0));
        int idx = Enumerable.Range(0, 5).Single(i => fight.TrigramStates[i] == PrincessNoData.TrigramStopable);
        Assert.AreEqual(1 << idx, PrincessNoData.TrigramPlatformMask(fight.PackedTrigramStates()));

        // After 12s unanswered: turns Active with notice 1.
        world.Tick(12_000, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(PrincessNoData.TrigramActive, fight.TrigramStates[idx]);
        Assert.IsTrue(world.Events.Take<PnoTrigramEvent>().Any(e => e.NoticeIndex == 1));
        Assert.AreEqual(1 << idx, PrincessNoData.TrigramPlatformMask(fight.PackedTrigramStates()));

        // After 120s Active duration: returns to Inactive and hides platform.
        world.Tick(120_000, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(PrincessNoData.TrigramInactive, fight.TrigramStates[idx]);
    }

    [TestMethod]
    public void HoldSpace_3sDispel_AndInterruptsOnReleaseMoveOrDeath()
    {
        var (world, fight, boss) = Setup();
        boss.Statuses.Add(MobStatusKind.Bind, 1, 60_000);
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 1, PrincessNoData.TrigramStopable));
        var nh1 = PrincessNoData.TrigramPlatforms[1];
        float onPlatX = (nh1.X1 + nh1.X2) / 2f;
        float onPlatY = nh1.Y;
        world.Events.Take<PnoTrigramEvent>();

        // Hold for 1.5s inside NH1 -> progress reaches 1500ms.
        world.SetPnoHold(PrincessNoData.BattleMap, 1, true);
        world.Tick(1_500, [(1, PrincessNoData.BattleMap, onPlatX, onPlatY)]);
        Assert.AreEqual(1, fight.HolderPlayerId);
        Assert.AreEqual(1, fight.HoldTrigramIndex);
        Assert.AreEqual(1_500, fight.HoldMs);

        // Release resets progress to 0.
        world.SetPnoHold(PrincessNoData.BattleMap, 1, false);
        Assert.AreEqual(-1, fight.HolderPlayerId);
        Assert.AreEqual(0, fight.HoldMs);

        // Moving out of range resets progress to 0.
        world.SetPnoHold(PrincessNoData.BattleMap, 1, true);
        world.Tick(1_000, [(1, PrincessNoData.BattleMap, onPlatX, onPlatY)]);
        Assert.AreEqual(1_000, fight.HoldMs);
        world.Tick(100, [(1, PrincessNoData.BattleMap, 0, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(0, fight.HoldMs);

        // Holding continuously for 3s dispels NH1 back to Inactive with notice 3.
        world.Tick(3_000, [(1, PrincessNoData.BattleMap, onPlatX, onPlatY)]);
        Assert.AreEqual(PrincessNoData.TrigramInactive, fight.TrigramStates[1]);
        Assert.AreEqual(0, fight.HoldMs);
        Assert.AreEqual(0, PrincessNoData.TrigramPlatformMask(fight.PackedTrigramStates()));
        Assert.IsTrue(world.Events.Take<PnoTrigramEvent>().Any(e => e.NoticeIndex == 3));

        // Dying cancels hold immediately.
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 0, PrincessNoData.TrigramStopable));
        var nh0 = PrincessNoData.TrigramPlatforms[0];
        world.SetPnoHold(PrincessNoData.BattleMap, 1, true);
        world.Tick(500, [(1, PrincessNoData.BattleMap, (nh0.X1 + nh0.X2) / 2f, nh0.Y)]);
        Assert.AreEqual(500, fight.HoldMs);
        world.SetPnoHold(PrincessNoData.BattleMap, 1, false);
        Assert.AreEqual(0, fight.HoldMs);
    }

    [TestMethod]
    public void LocalSinglePlayer_Id0_CanHoldAndDispelTrigram()
    {
        var (world, fight, boss) = Setup();
        boss.Statuses.Add(MobStatusKind.Bind, 1, 60_000);
        Assert.IsTrue(world.ForceTrigramStateForTest(PrincessNoData.BattleMap, 0, PrincessNoData.TrigramStopable));
        var nh0 = PrincessNoData.TrigramPlatforms[0];
        float px = (nh0.X1 + nh0.X2) / 2f;
        world.Events.Take<PnoTrigramEvent>();

        Assert.AreEqual(-1, fight.HolderPlayerId);
        world.SetPnoHold(PrincessNoData.BattleMap, 0, true);
        world.Tick(1_500, [(0, PrincessNoData.BattleMap, px, nh0.Y)]);
        Assert.AreEqual(0, fight.HolderPlayerId, "local player id 0 must be tracked as active holder");
        Assert.AreEqual(0, fight.HoldTrigramIndex);
        Assert.AreEqual(1_500, fight.HoldMs);

        world.Tick(1_500, [(0, PrincessNoData.BattleMap, px, nh0.Y)]);
        Assert.AreEqual(PrincessNoData.TrigramInactive, fight.TrigramStates[0]);
        Assert.AreEqual(-1, fight.HolderPlayerId);
        Assert.AreEqual(0, fight.HoldMs);
        Assert.IsTrue(world.Events.Take<PnoTrigramEvent>().Any(e => e.NoticeIndex == 3));
    }

    [TestMethod]
    public void PnoTrigramEvent_RoundTripsWire_AndTargetsEveryone()
    {
        var ev = new PnoTrigramEvent(PrincessNoData.BattleMap, 0b01_10_00_01_00, 7, 2, 1200, 3000, 3);
        Assert.AreEqual(IWorldEvent.Everyone, ((IWorldEvent)ev).Audience);
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            ((IWorldEvent)ev).Encode(w);
        ms.Position = 0;
        using var r = new BinaryReader(ms);
        var decoded = PnoTrigramEvent.Decode(r);
        Assert.AreEqual(ev, decoded);
    }
}
