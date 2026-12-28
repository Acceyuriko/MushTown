using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CraR5LiveFixesTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && Directory.Exists(Path.Combine(d.FullName, "drops")))
                return d.FullName;
        Assert.Inconclusive("repo root with assets/ and drops/ not found");
        return "";
    }

    [TestMethod]
    public void QueenReactor1058019_HasFourStates_AndBroadcastsStateOnEachHit()
    {
        string root = RepoRoot();
        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(root, "assets", "maps", "105200710.json")))!;
        var reactor = map.Reactors.Single(r => r.Id == CraData.QueenReactor);
        Assert.IsNotNull(reactor.States, "1058019 must export multi-state States[]");
        Assert.AreEqual(4, reactor.States!.Count, "1058019 has 4 visible stages (0..3) before blank state 4");
        for (int s = 0; s < 4; s++)
        {
            Assert.IsTrue(reactor.States[s].Idle.Count > 0, $"state {s} missing Idle");
            Assert.IsTrue(reactor.States[s].Hit.Count > 0, $"state {s} missing Hit transition");
        }

        var world = new MobWorld(Path.Combine(root, "assets"));
        world.EnterMap(CraData.QueenMap);
        world.JoinRoom(CraData.QueenMap, 1);

        for (int hit = 1; hit <= 3; hit++)
        {
            world.Events.Take<BossStateEvent>();
            Assert.IsTrue(world.TryHitQueenReactor(CraData.QueenMap));
            var st = world.Events.Take<BossStateEvent>().Single(e => e.Map == CraData.QueenMap);
            Assert.AreEqual(0, st.Stage);
            Assert.AreEqual(hit, CraData.QueenReactorStateOf(st.BossFlags), $"hit {hit} must broadcast reactor state {hit}");
            Assert.AreEqual(0, st.BossFlags & CraData.QueenFlagReactorHidden);
        }

        // 4th hit wakes Wrath Queen and hides reactor.
        world.Events.Take<BossStateEvent>();
        Assert.IsTrue(world.TryHitQueenReactor(CraData.QueenMap));
        var wake = world.Events.Take<BossStateEvent>().Single(e => e.Map == CraData.QueenMap);
        Assert.AreEqual(1, wake.Stage);
        Assert.AreEqual(CraData.QueenWrathMob, wake.MobId);
        Assert.AreNotEqual(0, wake.BossFlags & CraData.QueenFlagReactorHidden);
    }

    [TestMethod]
    public void VellumDeepBreath_Attack10Loops4210ms_AndMaintainsPull()
    {
        string root = RepoRoot();
        var world = new MobWorld(Path.Combine(root, "assets"));
        world.EnterMap(CraData.VellumMap);
        world.JoinRoom(CraData.VellumMap, 1);
        var v = world.StartVellumFight(CraData.VellumMap);
        var boss = world.FindMob(v.BossUid)!;
        boss.X = CraData.VellumLeftCornerX;
        boss.FacingRight = true;
        var player = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -700, CraData.VellumGroundY) };

        // Start attack10 (idx 9): must lock for 4210ms (NOT 1440ms / 720ms early exit!), pull for 4210ms, and schedule periodic beam checks.
        world.Events.Take<PlayerDebuffEvent>();
        world.StartVellumAttack(v, boss, 9, player, new List<MobWorld.Move>());
        Assert.AreEqual(CraData.VellumDeepBreathRepeatMs, v.ActionBusyMs);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Kind == Net.DebuffPull && d.Ms == CraData.VellumDeepBreathRepeatMs));
        Assert.IsTrue(v.PendingAttacks.Count >= 5, $"expected periodic beam ticks across 4210ms, got {v.PendingAttacks.Count}");

        // After 720ms, deep breath must still be active (not dead early!).
        world.Tick(720, player);
        Assert.IsTrue(v.ActionBusyMs > 3_000, $"breath must stay alive well past 720ms (left={v.ActionBusyMs})");

        // Binding Vellum mid-breath exits attack10 by broadcasting "stand" and clears pending breath ticks.
        world.Events.Take<MobActionEvent>();
        boss.Statuses.Add(MobStatusKind.Bind, 1, 10_000);
        world.Tick(100, player);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Uid == boss.Uid && a.Action == "stand"), "binding Vellum mid-breath must emit stand");
        Assert.AreEqual(0, v.PendingAttacks.Count(a => a.IsDeepBreath), "binding Vellum mid-breath must clear pending breath ticks");
    }

    [TestMethod]
    public void VonBon_CollapseSkillAfter1_RealmIsDecView_AndSkillFailFlag()
    {
        string root = RepoRoot();
        var realmMap = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(root, "assets", "maps", "105200520.json")))!;
        Assert.IsTrue(realmMap.Info.IsDecView, "105200520 must export IsDecView = true for Viewrange/3 darkness");

        var world = new MobWorld(Path.Combine(root, "assets"));
        world.EnterMap(CraData.VonBonMap);
        world.EnterMap(CraData.VonBonRealmMap);
        world.JoinRoom(CraData.VonBonMap, 1);
        var vb = world.StartVonBonFight(CraData.VonBonMap);
        var boss = world.FindMob(vb.BossUid)!;
        boss.Hp = (long)(boss.MaxHp * 0.35);
        vb.ActionBusyMs = 0;
        vb.CollapseCdMs = 0;

        var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, -200, CraData.VonBonGroundY) };
        world.Events.Take<MobActionEvent>();
        world.Tick(100, players);
        Assert.IsTrue(vb.CollapseActive);
        Assert.IsTrue(world.Events.Take<MobActionEvent>().Any(a => a.Uid == boss.Uid && a.Action == "skillAfter1"));
        Assert.AreEqual("skillAfter1", world.MobsOn(CraData.VonBonMap).Single(m => m.Uid == boss.Uid).FirstAction);

        // Simulate killing soul: enters 5s vulnerable skillFail window with BossFlags bit and MobsOn firstAction = "skillFail".
        var soul = world.FindMob(vb.SoulUid)!;
        soul.Hp = 1;
        var realmPlayers = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonRealmMap, soul.X, CraData.VonBonRealmGroundY) };
        world.Tick(100, realmPlayers);
        world.Strike(CraData.VonBonRealmMap, soul.X - 20, soul.Y, true, new Random(1), Progression.Beginner with { Level = 200, WeaponAtk = 10_000 }, attacker: 1);
        Assert.IsTrue(vb.VulnerableLeftMs > 0);
        Assert.AreNotEqual(0, vb.BossFlags & CraData.VonBonFlagVulnerable);
        Assert.AreEqual("skillFail", world.MobsOn(CraData.VonBonMap).Single(m => m.Uid == boss.Uid).FirstAction);
    }

    [TestMethod]
    public void CraBossDrops_IncludeChairs3010512To3010515_AndScaleWithDropRate()
    {
        string root = RepoRoot();
        var specs = new (int MobId, int ChairId, int ExpectedBaseCount, double FirstChance)[]
        {
            (8910000, 3010512, 2, 0.1), // Von Bon: 10% + 1%
            (8900003, 3010513, 1, 0.1), // Pierre chest: 10%
            (8920006, 3010514, 1, 0.1), // Queen chest: 10%
            (8930000, 3010515, 1, 0.1), // Vellum: 10%
        };
        foreach (var (mobId, chairId, count, chance) in specs)
        {
            var drop = JsonSerializer.Deserialize<DropData>(File.ReadAllText(Path.Combine(root, "drops", $"{mobId}.json")))!;
            var rows = drop.Items.Where(i => i.Item == chairId).ToList();
            Assert.AreEqual(count, rows.Count, $"mob {mobId} missing chair {chairId}");
            Assert.AreEqual(chance, rows[0].Chance, 1e-9);
            Assert.IsTrue(rows.All(r => r.SplitPrice == 0), "chairs must not have SplitPrice so DropTable rate multiplier scales them");
        }
    }
}
