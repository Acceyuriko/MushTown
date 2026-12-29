using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class GolluxAcceptFixesTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MushTown.sln")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "repo root not found");
        return dir.FullName;
    }

    [TestMethod]
    public void SceneMath_FindPortal_SkipsNoTargetByDefault_AllowsExplicitScriptPortal()
    {
        var in01 = new PortalItem { Pn = "in01", Pt = 7, X = -508, Y = -46, Tm = PortalRules.NoTarget, Tn = "" };
        var dummy = new PortalItem { Pn = "boat", Pt = 7, X = 100, Y = 0, Tm = PortalRules.NoTarget, Tn = "" };
        var portals = new List<PortalItem> { in01, dummy };

        // Default: both NoTarget portals are skipped.
        Assert.IsNull(SceneMath.FindPortal(portals, -508, -46));
        Assert.IsNull(SceneMath.FindPortal(portals, 100, 0));

        // Explicit script portal matcher: only in01 matches, unrelated NoTarget portals stay skipped.
        Func<PortalItem, bool> allowIn01 = p => p.Pn == "in01";
        Assert.AreSame(in01, SceneMath.FindPortal(portals, -508, -46, allowNoTarget: allowIn01));
        Assert.IsNull(SceneMath.FindPortal(portals, 100, 0, allowNoTarget: allowIn01));
    }

    [TestMethod]
    public void FlameHaze_OnP2Gollux_SpawnsPoisonMistAtAimBoundsBottom_NotFloor1()
    {
        var world = new MobWorld(Path.Combine(RepoRoot(), "assets"));
        world.EnterMap(GolluxData.HeadMap);
        world.JoinRoom(GolluxData.HeadMap, 1);
        world.Players.SetPos(1, GolluxData.HeadMap, -260, GolluxData.P2PlatformY, true);
        var g = world.GolluxOf(GolluxData.HeadMap)!;

        // Kill P1 jaw to advance cleanly to P2 eyes (9390601).
        var huge = new Build(Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000, CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100, Level: 250, Job: StatTables.FirePoisonMage);
        var jaw = world.MobsOn(GolluxData.HeadMap).Single(m => m.Uid == g.BossUid);
        for (int i = 0; i < 100 && g.Phase == 1; i++)
            world.Strike(GolluxData.HeadMap, jaw.X, GolluxData.GroundY, false, new Random(i), huge, attacker: 1);
        Assert.AreEqual(2, g.Phase);

        // Cast Flame Haze from P2 left platform facing right at 9390601.
        var caster = new Build(Str: 1000, Dex: 1000, WeaponAtk: 1000, DmgPct: 100, CritPct: 100, Level: 250, Job: StatTables.FirePoisonMage);
        world.SkillStrike(GolluxData.HeadMap, -260, GolluxData.P2PlatformY, true, new Random(7), caster, WzSkillData.FlameHaze, 200, attacker: 1);

        var zone = world.Events.Take<ZoneEvent>().Single(z => z.Skill == WzSkillData.PoisonMist);
        // 9390601 stand0 box bottom is -372 relative to BossY 62 => world Y = -310 (far above ground Y=62).
        Assert.AreEqual(-310f, zone.Y, 2f, $"PoisonMist should spawn at P2 AimBounds bottom (~-310), not floor 1 (62); got {zone.Y}");
        Assert.AreEqual(-25.5f, zone.OriginX, 2f);

        // Now force 9390601 into hit1 and attack1 (box bottom shifts up to -406 -> world Y=-344, outside old Dy=75).
        var p2Boss = world.Lives.Single(m => m.Uid == g.BossUid);
        foreach (string action in new[] { "hit1", "attack1" })
        {
            p2Boss.Pose!.Play(action);
            foreach (var (px, facingRight) in new[] { (-570f, true), (560f, false) })
            {
                world.Events.Take<ZoneEvent>();
                world.SkillStrike(GolluxData.HeadMap, px, GolluxData.P2PlatformY, facingRight, new Random(11), caster, WzSkillData.FlameHaze, 200, attacker: 1);
                var mist = world.Events.Take<ZoneEvent>().SingleOrDefault(z => z.Skill == WzSkillData.PoisonMist);
                Assert.IsTrue(mist.Skill == WzSkillData.PoisonMist, $"Flame Haze must hit P2 {action} from x={px} facingRight={facingRight}");
                Assert.AreEqual(-344f, mist.Y, 2f, $"PoisonMist should land at P2 {action} box bottom (-344), got {mist.Y}");
            }
        }
    }

    [TestMethod]
    public void MobWorld_TickRooms_HeartKeepsRoomAlive_LeavingBothClearsRoom()
    {
        using var assets = new TempAssets();
        assets.AddMap(GolluxData.HeartMap);
        assets.AddMap(GolluxData.HeadMap, bossMobId: GolluxData.P1JawMob);
        assets.AddMob(GolluxData.P1JawMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P2EyesMob, 350_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.P3JewelMob, 70_000_000_000L, def: 1.5);
        assets.AddMob(GolluxData.VeilstoneHardMob, 3_510_000L, def: 0.2, speed: 30);

        var world = new MobWorld(assets.Dir);
        world.EnterMap(GolluxData.HeadMap);
        world.JoinRoom(GolluxData.HeadMap, 1);

        // Stepping back to Heart keeps the room alive without failing.
        world.Tick(16, new List<(int id, int map, float x, float y)> { (1, GolluxData.HeartMap, 214, 220) });
        var g = world.GolluxOf(GolluxData.HeadMap);
        Assert.IsNotNull(g);
        Assert.IsFalse(g!.Failed);
        Assert.AreEqual(1, g.Phase);

        // Leaving both Heart and Head destroys the room cleanly.
        world.Tick(16, new List<(int id, int map, float x, float y)>());
        Assert.IsNull(world.GolluxOf(GolluxData.HeadMap));
    }
}
