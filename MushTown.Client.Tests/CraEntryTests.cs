using System.Text.Json;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class CraEntryTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (File.Exists(Path.Combine(candidate, "maps", "105200000.json"))) return candidate;
        }
        Assert.Inconclusive("no exported CRA assets above test output (run: dotnet run --project MushTown.Exporter -- cra)");
        return "";
    }

    [TestMethod]
    public void ExportedCraMobs_MatchFinalMaxHpAndAttackMeta()
    {
        string assets = AssetsDir();
        var expected = new Dictionary<int, long>
        {
            [8900000] = 80_000_000_000L,
            [8900001] = 80_000_000_000L,
            [8900002] = 80_000_000_000L,
            [8900003] = 30_000L,
            [8910000] = 100_000_000_000L,
            [8910001] = 800_000_000L,
            [8920000] = 140_000_000_000L,
            [8920001] = 140_000_000_000L,
            [8920002] = 140_000_000_000L,
            [8920004] = 20L,
            [8920005] = 550_000_000L,
            [8920006] = 30_000L,
            [8930000] = 200_000_000_000L,
            [8930001] = 200_000_000_000L,
        };
        foreach (var (id, hp) in expected)
        {
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", $"{id}.json")))!;
            Assert.AreEqual(hp, mob.MaxHp, $"mob {id} MaxHp mismatch");
            Assert.IsTrue(mob.Actions.Any(a => a.Name == mob.Idle), $"mob {id} missing idle");
            Assert.IsTrue(mob.Actions.Any(a => a.Name == "hit1"), $"mob {id} missing hit1");
            Assert.IsTrue(mob.Actions.Any(a => a.Name == "die1"), $"mob {id} missing die1");
        }

        var vonBon = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8910000.json")))!;
        Assert.IsNotNull(vonBon.AttackBalls);
        Assert.IsTrue(vonBon.AttackBalls.Count > 0, "Von Bon must export staff orb ball frames");
        Assert.IsTrue(vonBon.Attacks!.Any(a => a.OnlyAfterAttack && a.AfterAttack > 0), "Von Bon must export tornado chain metadata");

        var vellum = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8930000.json")))!;
        Assert.IsNotNull(vellum.AreaWarnings);
        Assert.AreEqual(3, vellum.AreaWarnings.Count, "Vellum must export attack 13..15 areaWarning frames");
        Assert.IsTrue(vellum.Attacks!.Any(a => a.Range?.AreaCount > 0), "Vellum must export areaWarning range metadata");

        var pierreChest = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8900003.json")))!;
        var queenChest = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8920006.json")))!;
        Assert.AreEqual(1000L, pierreChest.FixedDamage);
        Assert.AreEqual(1000L, queenChest.FixedDamage);
    }

    [TestMethod]
    public void ExportedCraMaps_HaveExpectedPortalsReactorsAndBossUiArt()
    {
        string assets = AssetsDir();
        var lobby = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "105200000.json")))!;
        Assert.IsTrue(lobby.Portals.Any(p => p.Pn == "goOut00" && p.Return));
        Assert.IsTrue(lobby.Portals.Any(p => p.Pn == "goOut01" && p.Return));
        foreach (string pn in new[] { "boss00", "boss01", "boss02", "boss03" })
        {
            var portal = lobby.Portals.Single(p => p.Pn == pn);
            Assert.IsTrue(portal.Frames.Count > 0, $"lobby portal {pn} missing frames");
            Assert.AreNotEqual(0, CraData.PortalFamily(CraData.LobbyMap, pn));
        }

        foreach (var (mapId, reactorId) in new[] { (CraData.VonBonMap, CraData.VonBonReactor), (CraData.QueenMap, CraData.QueenReactor), (CraData.VellumMap, CraData.VellumReactor) })
        {
            var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", $"{mapId}.json")))!;
            Assert.IsTrue(map.Portals.Any(p => p.Pn == "hid00" && p.Tm == CraData.LobbyMap), $"map {mapId} hid00 must return to lobby");
            Assert.IsTrue(map.Reactors.Any(r => r.Id == reactorId && r.Frames.Count > 0), $"map {mapId} missing reactor {reactorId}");
        }

        var pierre = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", $"{CraData.PierreMap}.json")))!;
        Assert.IsTrue(pierre.Portals.Any(p => p.Pn == "hid00" && p.Tm == CraData.LobbyMap));
        Assert.AreEqual(0, pierre.Reactors.Count, "Pierre map spawns boss directly without a reactor");

        foreach (int fam in new[] { 4, 5, 6, 7 })
            Assert.IsTrue(File.Exists(Path.Combine(assets, "ui", $"bossenter_mob_{fam}.png")), $"missing bossenter_mob_{fam}.png");
    }

    [TestMethod]
    public void CraBossEntry_OpensCorrectFamilyInSharedLobbyAndEntersDirectly()
    {
        string assets = AssetsDir();
        using var game = TestGame.Loaded("cra-entry.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadBossParty");
        var party = game.BossParty;
        var enter = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");

        var expected = new[]
        {
            (Family: CraData.PierreFamily, Map: CraData.PierreMap, Portal: "boss00"),
            (Family: CraData.VonBonFamily, Map: CraData.VonBonMap, Portal: "boss01"),
            (Family: CraData.QueenFamily, Map: CraData.QueenMap, Portal: "boss02"),
            (Family: CraData.VellumFamily, Map: CraData.VellumMap, Portal: "boss03"),
        };

        var world = new MobWorld(assets);
        foreach (var (familyId, battleMap, portal) in expected)
        {
            Assert.AreEqual(familyId, CraData.PortalFamily(CraData.LobbyMap, portal));
            var family = party.Family(familyId)!;
            Assert.IsTrue(game.BossOpen(family));
            var diffs = MushTownGame.ImplementedDifficulties(family);
            CollectionAssert.AreEqual(new[] { CraData.ChaosDifficulty }, diffs.Select(d => d.Difficulty).ToArray());
            Assert.AreEqual(battleMap, MushTownGame.BattleMap(family, diffs[0]));

            enter.OpenForFamily(familyId);
            Assert.IsTrue(enter.Show);
            CollectionAssert.AreEqual(new[] { CraData.ChaosDifficulty }, enter.Difficulties.Select(d => d.Difficulty).ToArray());
            enter.OnClosed();
            enter.Show = false;

            Assert.IsTrue(world.IsBossBattleMap(battleMap));
            var room = world.JoinRoom(battleMap, 1);
            Assert.IsNotNull(room);
            Assert.AreEqual(CraData.TimeLimitMs(battleMap), room.LeftMs);
        }

        // Switching doors while BossEnterWindow is already open must reset _picked, mark Dirty, and switch to the new family.
        enter.OpenForFamily(CraData.PierreFamily);
        enter.Dirty = false;
        typeof(BossEnterWindow).GetField("_picked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(enter, 1);
        enter.OpenForFamily(CraData.VellumFamily);
        Assert.IsTrue(enter.Show);
        Assert.IsTrue(enter.Dirty, "switching family while open must mark window Dirty");
        Assert.AreEqual(0, typeof(BossEnterWindow).GetField("_picked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(enter));
        var selected = (BossFamily)typeof(BossEnterWindow).GetProperty("Family", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(enter)!;
        Assert.AreEqual(CraData.VellumFamily, selected.Id);
    }
}
