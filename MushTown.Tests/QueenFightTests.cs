using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class QueenFightTests
{
    private static string RepoAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string assets = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(assets) && File.Exists(Path.Combine(assets, "mob", "8920002.json")))
                return assets;
        }
        Assert.Inconclusive("exported Queen assets not found above test output");
        return "";
    }

    private static (MobWorld world, QueenFight fight) CreateQueenWorld()
    {
        var world = new MobWorld(RepoAssetsDir());
        world.EnterMap(CraData.QueenMap);
        Assert.IsNotNull(world.JoinRoom(CraData.QueenMap, 1));
        var fight = world.StartQueenFight(CraData.QueenMap);
        return (world, fight);
    }

    [TestMethod]
    public void Reactor1058019_WakesOn4thClick_AndLastDeathKeepsFight()
    {
        var world = new MobWorld(RepoAssetsDir());
        world.EnterMap(CraData.QueenMap);
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, -200, CraData.QueenGroundY) };
        world.Tick(100, players);

        Assert.IsTrue(world.TryClickReactor(CraData.QueenMap, CraData.QueenReactor));
        Assert.IsNull(world.QueenFightOf(CraData.QueenMap));
        Assert.IsTrue(world.TryClickReactor(CraData.QueenMap, CraData.QueenReactor));
        Assert.IsTrue(world.TryClickReactor(CraData.QueenMap, CraData.QueenReactor));
        Assert.AreEqual(3, world.QueenReactorHitsOf(CraData.QueenMap));
        Assert.IsNull(world.QueenFightOf(CraData.QueenMap));

        // 4th hit via basic Strike near Reactor 1058019 also wakes Wrath Queen (8920002, 140B HP).
        var hitBuild = new Build(1000, 1000, 1000, 0, 0, Level: 200);
        world.Strike(CraData.QueenMap, CraData.QueenReactorX, CraData.QueenReactorY, true, new Random(1), hitBuild, attacker: 1);
        var fight = world.QueenFightOf(CraData.QueenMap);
        Assert.IsNotNull(fight);
        Assert.AreEqual(CraData.QueenWrathMob, fight!.FaceMobId);
        Assert.AreEqual(CraData.QueenMaxHp, world.Lives.First(m => m.Uid == fight.BossUid).MaxHp);
        Assert.IsFalse(world.TryClickReactor(CraData.QueenMap, CraData.QueenReactor));

        var room = world.JoinRoom(CraData.QueenMap, 1)!;
        world.SetDead(1, true);
        room.Deaths[1] = 0;
        world.Tick(100, players);
        Assert.IsFalse(room.Ended);
        Assert.IsNotNull(world.FindMob(fight.BossUid));
        Assert.IsFalse(world.TryClickReactor(CraData.QueenMap, CraData.QueenReactor));
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(CraData.QueenMap));
    }

    [TestMethod]
    public void ThreeFacesRotate_Sharing140BHp_AndWrathFlameBreathSharesDamageAndClearsBurn()
    {
        var (world, fight) = CreateQueenWorld();
        var boss = world.Lives.First(m => m.Uid == fight.BossUid);
        boss.Hp = 110_000_000_000L;
        var twoPlayers = new List<(int id, int map, float x, float y)>
        {
            (1, CraData.QueenMap, -300, CraData.QueenGroundY),
            (2, CraData.QueenMap, -420, CraData.QueenGroundY),
        };

        // Wrath applies Burn (183/1).
        fight.ActionBusyMs = 0;
        fight.BurnCdMs = 0;
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(100, twoPlayers);
        var burns = world.Events.Take<PlayerDebuffEvent>().Where(e => e.Kind == Net.DebuffBurnAdd).ToList();
        Assert.AreEqual(2, burns.Count);

        // Wrath Flame Breath shares 45% + 70,000 flat damage (22% + 35,000 each) across 2 players and clears Burn.
        fight.ActionBusyMs = 0;
        fight.BurnCdMs = 99_000;
        fight.FlameBreathCdMs = 0;
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(100, twoPlayers);
        world.Tick(CraData.QueenFlameBreathAfterMs, twoPlayers);
        var breathHurts = world.Events.Take<FixedHurtEvent>().ToList();
        var pctHurts = breathHurts.Where(h => h.Pct > 0).ToList();
        var flatHurts = breathHurts.Where(h => h.FlatDamage > 0).ToList();
        Assert.AreEqual(2, pctHurts.Count);
        Assert.IsTrue(pctHurts.All(h => h.Pct == 22), "45% must split across 2 players (45 / 2 = 22%)");
        Assert.AreEqual(2, flatHurts.Count);
        Assert.IsTrue(flatHurts.All(h => h.FlatDamage == 35_000), "70,000 flat damage must split equally across 2 players");
        var clears = world.Events.Take<PlayerDebuffEvent>().Where(e => e.Kind == Net.DebuffBurnClear).ToList();
        Assert.AreEqual(2, clears.Count, "Flame Breath must clear Burn stacks");

        // Claw attack1 fires 2 hits (WZ attackCount=2 x 20%).
        var clawPlayers = new List<(int id, int map, float x, float y)>
        {
            (1, CraData.QueenMap, -260, CraData.QueenGroundY),
            (2, CraData.QueenMap, -320, CraData.QueenGroundY),
        };
        fight.ActionBusyMs = 0;
        fight.ClawCdMs = 0;
        world.Events.Take<FixedHurtEvent>();
        world.Tick(100, clawPlayers);
        world.Tick(CraData.QueenClawAfterMs, clawPlayers);
        int claw1 = world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == CraData.QueenClawPct);
        world.Tick(200, clawPlayers);
        int claw2 = world.Events.Take<FixedHurtEvent>().Count(h => h.Pct == CraData.QueenClawPct);
        Assert.AreEqual(2, claw1, "first claw segment hits both players");
        Assert.AreEqual(2, claw2, "second claw segment hits both players (attackCount=2)");

        // 35s rotation: Wrath -> Smile -> Joy -> Wrath sharing exact Hp.
        fight.FaceRotateLeftMs = 0;
        world.Tick(100, twoPlayers);
        Assert.AreEqual(CraData.QueenSmileMob, fight.FaceMobId);
        Assert.AreEqual(110_000_000_000L, world.Lives.First(m => m.Uid == fight.BossUid).Hp);

        fight.FaceRotateLeftMs = 0;
        world.Tick(100, twoPlayers);
        Assert.AreEqual(CraData.QueenJoyMob, fight.FaceMobId);
        Assert.AreEqual(110_000_000_000L, world.Lives.First(m => m.Uid == fight.BossUid).Hp);

        fight.FaceRotateLeftMs = 0;
        world.Tick(100, twoPlayers);
        Assert.AreEqual(CraData.QueenWrathMob, fight.FaceMobId);
        Assert.AreEqual(110_000_000_000L, world.Lives.First(m => m.Uid == fight.BossUid).Hp);
    }

    [TestMethod]
    public void Smile_MirrorSeduceHeals20Pct_HeartsSpawnAndClearOnBind_AndChestBreaksIn30Hits()
    {
        var (world, fight) = CreateQueenWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, -260, CraData.QueenGroundY) };

        // Rotate to Smile (8920000).
        fight.FaceRotateLeftMs = 0;
        world.Tick(100, players);
        Assert.AreEqual(CraData.QueenSmileMob, fight.FaceMobId);
        var smileBoss = world.Lives.First(m => m.Uid == fight.BossUid);
        smileBoss.Hp = 90_000_000_000L;

        // Summon Mirror (550M HP) & seduce player -> touching mirror kills player and heals 20% MaxHP (+28B).
        fight.ActionBusyMs = 0;
        fight.MirrorCdMs = 0;
        world.Tick(100, players);
        Assert.IsTrue(fight.MirrorUid > 0);
        var mirror = world.Lives.First(m => m.Uid == fight.MirrorUid);
        Assert.AreEqual(CraData.QueenMirrorMaxHp, mirror.MaxHp);
        fight.MirrorSeduceCdMs = 0;
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(100, players);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Kind == Net.DebuffSeduce));
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        var healTick = world.Tick(100, new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, mirror.X, CraData.QueenGroundY) });
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == 100 && h.IgnoreInvincible));
        Assert.AreEqual(118_000_000_000L, smileBoss.Hp, "mirror touch must heal Queen 20% MaxHP (+28B)");
        Assert.IsTrue(healTick.Strikes.Any(s => s.hit.Uid == smileBoss.Uid && s.hit.Damage == 0 && s.hit.HpLeft == 118_000_000_000L && s.hit.Settle && s.hit.Dot),
            "mirror heal must emit HP-sync Hit so client MobGage updates immediately");
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Kind == Net.DebuffSeduce && e.Ms == 0 && e.Owner == 1),
            "clearing mirror must send DebuffSeduce Ms==0 to release seduced player");
        Assert.AreEqual(0, fight.MirrorUid);

        // Killing mirror while player is seduced also clears Seduce immediately.
        fight.ActionBusyMs = 0;
        fight.MirrorCdMs = 0;
        world.Tick(100, players);
        var mirror2 = world.Lives.First(m => m.Uid == fight.MirrorUid);
        fight.MirrorSeduceCdMs = 0;
        world.Tick(100, players);
        world.Events.Take<PlayerDebuffEvent>();
        mirror2.Hp = 1;
        var hitBuild = new Build(1000, 1000, 1000, 0, 0, Level: 200);
        world.Pipeline.Resolve(new[] { mirror2 }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(1), Attacker = 1, Map = CraData.QueenMap, Pct = 100 });
        Assert.AreEqual(0, fight.MirrorUid);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Kind == Net.DebuffSeduce && e.Ms == 0 && e.Owner == 1),
            "killing mirror must send DebuffSeduce Ms==0 to clear seduce");

        // Summon 12 Heart Bombs (8920004, invincible=1), then Bind Smile Queen -> bindRemoveMob clears all hearts immediately!
        fight.ActionBusyMs = 0;
        fight.MirrorCdMs = 99_000;
        fight.HeartCdMs = 0;
        world.Tick(100, players);
        Assert.AreEqual(CraData.QueenHeartCount, fight.Hearts.Count);
        Assert.IsTrue(world.Lives.Where(m => fight.Hearts.Any(h => h.Uid == m.Uid)).All(m => m.Invincible));

        smileBoss.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        fight.FaceRotateLeftMs = 0; // Bind must ALSO block rotation!
        world.Tick(100, players);
        Assert.AreEqual(0, fight.Hearts.Count, "bindRemoveMob=8920004 must clear all heart bombs when Smile Queen is bound");
        Assert.AreEqual(CraData.QueenSmileMob, fight.FaceMobId, "Bind must block face rotation");

        // Kill Queen -> spawns Chest 8920006 (30,000 / 1,000 = 30 hits); breaking clears fight & sets Ended.
        smileBoss.Hp = 1;
        world.Pipeline.Resolve(new[] { smileBoss }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(1), Attacker = 1, Map = CraData.QueenMap, Pct = 100 });
        Assert.AreEqual(2, fight.Phase);
        var chest = world.Lives.First(m => m.Uid == fight.BossUid);
        Assert.AreEqual(CraData.QueenChestMob, chest.MobId);
        Assert.AreEqual(CraData.QueenChestMaxHp, chest.MaxHp);
        Assert.AreEqual(CraData.QueenChestFixedDamage, chest.FixedDamage);
        for (int i = 0; i < 29; i++)
            world.Pipeline.Resolve(new[] { chest }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(i + 2), Attacker = 1, Map = CraData.QueenMap, Pct = 100 });
        Assert.AreEqual(1_000L, chest.Hp);
        world.Pipeline.Resolve(new[] { chest }, new HitPipeline.Attack { Build = hitBuild, Rng = new Random(40), Attacker = 1, Map = CraData.QueenMap, Pct = 100 });
        Assert.AreEqual(0, chest.Hp);
        Assert.IsNull(world.QueenFightOf(CraData.QueenMap));
        Assert.IsTrue(world.JoinRoom(CraData.QueenMap, 1)?.Ended ?? true);
    }

    [TestMethod]
    public void Joy_BlackHoleAndInhalePull_Work_AndRealAssetsMatch()
    {
        var (world, fight) = CreateQueenWorld();
        var players = new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, -300, CraData.QueenGroundY) };

        // Rotate Wrath -> Smile -> Joy.
        fight.FaceRotateLeftMs = 0;
        world.Tick(100, players);
        fight.FaceRotateLeftMs = 0;
        world.Tick(100, players);
        Assert.AreEqual(CraData.QueenJoyMob, fight.FaceMobId);

        // Black Hole (186/1): spawns queen_blackhole hazard (10,000 flat dmg/s), locks skill1 (3420ms), + pulls with Value=1.
        fight.ActionBusyMs = 0;
        fight.BlackHoleCdMs = 0;
        world.Events.Take<HazardSpawnEvent>();
        world.Events.Take<PlayerDebuffEvent>();
        world.Tick(100, players);
        Assert.IsTrue(world.Events.Take<HazardSpawnEvent>().Any(e => e.Kind == Net.HazardGround && e.ArtKey == "queen_blackhole"));
        Assert.AreEqual(CraData.QueenBlackHoleCastMs, fight.ActionBusyMs, "Black Hole must lock skill1 duration so attack2 cannot cut it off");
        Assert.AreEqual(1, fight.BlackHoles.Count);
        world.Tick(100, players);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Kind == Net.DebuffPull && e.Value == 1));

        // Inhale (attack2..6): pulls players in front with Value=1; chains attack3..6; close front takes 100% hit.
        fight.ActionBusyMs = 0;
        fight.BlackHoleCdMs = 99_000;
        fight.InhaleCdMs = 0;
        world.Events.Take<PlayerDebuffEvent>();
        world.Events.Take<MobActionEvent>();
        world.Tick(100, new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, -100, CraData.QueenGroundY) });
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(e => e.Kind == Net.DebuffPull && e.Value == 1));
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "attack2"));
        world.Events.Take<FixedHurtEvent>();
        world.Tick(CraData.QueenInhaleAfterMs, new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, -60, CraData.QueenGroundY) });
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == CraData.QueenInhalePct));
        world.Tick(700, new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, 250, CraData.QueenGroundY) });
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Action == "attack3"), "inhale must chain attack2 -> attack3");

        // Behind Queen evades remaining inhale hits cleanly.
        world.Events.Take<FixedHurtEvent>();
        world.Tick(200, new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, 250, CraData.QueenGroundY) });
        Assert.AreEqual(0, world.Events.Take<FixedHurtEvent>().Count());

        // Rotating face mid-inhale must clear InhaleNextAction and emit no stale attack3..6.
        fight.ActionBusyMs = 0;
        fight.InhaleCdMs = 0;
        fight.BlackHoleCdMs = 99_000;
        world.Tick(100, new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, -100, CraData.QueenGroundY) });
        Assert.IsTrue(fight.InhaleNextAction is >= 3 and <= 6);
        fight.FaceRotateLeftMs = 0;
        world.Events.Take<MobActionEvent>();
        world.Tick(100, players);
        Assert.AreEqual(CraData.QueenWrathMob, fight.FaceMobId);
        Assert.AreEqual(0, fight.InhaleNextAction, "RotateQueenFace must clear pending inhale animation chain");
        Assert.AreEqual(0, fight.InhaleStepMs);
        world.Tick(2_000, players);
        Assert.IsFalse(world.Events.Take<MobActionEvent>().Any(a => a.Action is "attack3" or "attack4" or "attack5" or "attack6"));

        // Real exported assets sanity check via RepoAssetsDir.
        string dir = RepoAssetsDir();
        Assert.IsTrue(File.Exists(Path.Combine(dir, "effect", "queen_blackhole.json")));
    }
}
