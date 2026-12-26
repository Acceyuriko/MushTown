using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxFightTests
{
    private const int Head = GolluxData.HeadMap;

    private static TempAssets CreateGolluxAssets()
    {
        var assets = new TempAssets();
        string fhJson = """
            [
              {"X1":-895,"Y1":62,"X2":913,"Y2":62,"Layer":4},
              {"X1":-570,"Y1":-264,"X2":-28,"Y2":-264,"Layer":5},
              {"X1":18,"Y1":-264,"X2":560,"Y2":-264,"Layer":5},
              {"X1":-286,"Y1":-446,"X2":256,"Y2":-446,"Layer":5}
            ]
            """;
        assets.AddMap(Head, fhJson: fhJson, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 75_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 15_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 2_510_000L, def: 0.2, speed: 20);
        return assets;
    }

    [TestMethod]
    public void DynamicPlatformsAndPortals_FollowPhase()
    {
        var fhGround = new FootholdItem { X1 = -895, Y1 = 62, X2 = 913, Y2 = 62, Layer = 4 };
        var fhP2 = new FootholdItem { X1 = -570, Y1 = -264, X2 = -28, Y2 = -264, Layer = 5 };
        var fhP3 = new FootholdItem { X1 = -286, Y1 = -446, X2 = 256, Y2 = -446, Layer = 5 };

        Assert.IsTrue(GolluxData.FootholdEnabledForPhase(fhGround, 1));
        Assert.IsFalse(GolluxData.FootholdEnabledForPhase(fhP2, 1));
        Assert.IsFalse(GolluxData.FootholdEnabledForPhase(fhP3, 1));
        Assert.IsFalse(GolluxData.PortalEnabledForPhase("cx1_1", 1));
        Assert.IsFalse(GolluxData.PortalEnabledForPhase("cx2_2", 1));

        Assert.IsTrue(GolluxData.FootholdEnabledForPhase(fhP2, 2));
        Assert.IsFalse(GolluxData.FootholdEnabledForPhase(fhP3, 2));
        Assert.IsTrue(GolluxData.PortalEnabledForPhase("cx1_1", 2));
        Assert.IsTrue(GolluxData.PortalEnabledForPhase("cx2_1", 2));
        Assert.IsFalse(GolluxData.PortalEnabledForPhase("cx2_2", 2));

        Assert.IsTrue(GolluxData.FootholdEnabledForPhase(fhP3, 3));
        Assert.IsTrue(GolluxData.PortalEnabledForPhase("cx2_2", 3));
        Assert.IsTrue(GolluxData.PortalEnabledForPhase("cx3_1", 3));
    }

    [TestMethod]
    public void ThreePhases_P3Timeout_AndVeilstoneStacksWipe()
    {
        using var assets = CreateGolluxAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var players = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };

        world.Tick(16, players);
        var g = world.GolluxOf(Head)!;
        Assert.AreEqual(1, g.Phase);
        Assert.AreEqual(GolluxData.P1JawMob, g.BossMobId);
        Assert.IsTrue(g.AllowReentry);

        // Advance P1 -> P2 -> P3 directly through GolluxFight + verify 90s timeout
        Assert.AreEqual(2, g.AdvancePhase());
        Assert.AreEqual(GolluxData.P2EyesMob, g.BossMobId);
        Assert.AreEqual(3, g.AdvancePhase());
        Assert.AreEqual(GolluxData.P3JewelMob, g.BossMobId);
        Assert.AreEqual(GolluxData.P3TimeLimitMs, g.P3LeftMs);

        // 5 Veilstone center hits wipe the room; >=1 blocks re-entry.
        Assert.IsFalse(g.RecordCenterHit());
        Assert.AreEqual(1, g.Stacks);
        Assert.IsFalse(g.AllowReentry, "1+ stacks must block re-entry");
        Assert.IsFalse(g.RecordCenterHit());
        Assert.IsFalse(g.RecordCenterHit());
        Assert.IsFalse(g.RecordCenterHit());
        Assert.IsTrue(g.RecordCenterHit(), "5th stack wipes all players");
        Assert.AreEqual(5, g.Stacks);

        // P3 timeout fails fight and kicks player out.
        world.Tick(GolluxData.P3TimeLimitMs, players);
        Assert.IsTrue(g.Failed);
        Assert.AreEqual(0, g.Phase);
        Assert.IsTrue(world.Events.Take<BossLeaveEvent>().Any(e => e.Map == Head && e.Owner == 1));
    }

    [TestMethod]
    public void EmptyRoom_PreservedOnlyWhileStacksZero()
    {
        using var assets = CreateGolluxAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var one = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };
        world.Tick(16, one);
        var g = world.GolluxOf(Head)!;
        Assert.IsTrue(g.AllowReentry);

        // Leave empty with 0 stacks -> preserved!
        world.Tick(500, new List<(int id, int map, float x, float y)>());
        Assert.AreSame(g, world.GolluxOf(Head));

        // Leave empty with 1 stack -> room discarded (no re-entry).
        g.RecordCenterHit();
        Assert.IsFalse(g.AllowReentry);
        world.Tick(500, new List<(int id, int map, float x, float y)>());
        Assert.IsNull(world.GolluxOf(Head));
    }

    [TestMethod]
    public void VeilstoneMarchesToCenter_AndFifthStackWipesIgnoringInvincibleAndEndsFight()
    {
        using var assets = CreateGolluxAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var players = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };
        world.Players.SetInvincible(1, true);
        world.Tick(16, players);
        var g = world.GolluxOf(Head)!;

        // Drive MobWorld ticks until 5 real 9390622 Veilstones spawn and walk to x=0.
        // At speed=20 px/s from x=+-835..853, each takes ~42s, spawning every 6s.
        var fixedHurts = new List<FixedHurtEvent>();
        var leaves = new List<BossLeaveEvent>();
        for (int i = 0; i < 400 && g.Phase is >= 1 and <= 3; i++)
        {
            world.Tick(500, players);
            fixedHurts.AddRange(world.Events.Take<FixedHurtEvent>());
            leaves.AddRange(world.Events.Take<BossLeaveEvent>());
        }

        Assert.AreEqual(5, g.Stacks, "5 Veilstones must have marched to x=0");
        Assert.IsTrue(g.Failed, "5th stack must immediately terminate the fight");
        Assert.AreEqual(0, g.Phase);
        Assert.IsTrue(fixedHurts.Any(e => e.Map == Head && e.Owner == 1 && e.Pct == 100 && e.IgnoreInvincible),
            "5th stack wipe must bypass normal invincibility");
        Assert.IsTrue(leaves.Any(e => e.Map == Head && e.Owner == 1),
            "5th stack wipe must send players back to lobby");

        // Subsequent ticks must not repeat wipe kills.
        world.Tick(1000, players);
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count);
    }

    [TestMethod]
    public void EmptyRoom_P3TimerContinuesTicking()
    {
        using var assets = CreateGolluxAssets();
        var world = new MobWorld(assets.Dir);
        world.EnterMap(Head);
        var players = new List<(int id, int map, float x, float y)> { (1, Head, -300, 62) };
        world.Tick(16, players);
        var g = world.GolluxOf(Head)!;
        g.AdvancePhase();
        g.AdvancePhase();
        Assert.AreEqual(3, g.Phase);
        Assert.AreEqual(GolluxData.P3TimeLimitMs, g.P3LeftMs);

        // Leave room empty with 0 stacks: P3 90s timer must keep ticking down.
        var empty = new List<(int id, int map, float x, float y)>();
        world.Tick(30_000, empty);
        Assert.AreEqual(60_000, g.P3LeftMs);
        Assert.AreEqual(3, g.Phase);

        world.Tick(60_000, empty);
        Assert.IsTrue(g.Failed);
        Assert.AreEqual(0, g.Phase);
    }
}
