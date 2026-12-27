using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class CraHazardsClientTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (File.Exists(Path.Combine(candidate, "effect", "debuff_cap.json"))) return candidate;
        }
        Assert.Inconclusive("no exported CRA-C2 effects above test output (run: dotnet run --project MushTown.Exporter -- cra)");
        return "";
    }

    [TestMethod]
    public void ExportedHazardsStatusesAndBossMeta_AreComplete()
    {
        string assets = AssetsDir();

        var cap = JsonSerializer.Deserialize<DebuffEffectData>(File.ReadAllText(Path.Combine(assets, "effect", "debuff_cap.json")))!;
        Assert.AreEqual(40, cap.AreaWarning.Frames.Count);
        Assert.AreEqual(2520, cap.AreaWarning.Frames.Sum(f => f.Delay));
        Assert.IsTrue(cap.Start.Frames.Count > 0 && cap.Loop.Frames.Count > 0 && cap.End.Frames.Count > 0);

        var stone = JsonSerializer.Deserialize<DebuffEffectData>(File.ReadAllText(Path.Combine(assets, "effect", "debuff_stone.json")))!;
        Assert.AreEqual(23, stone.AreaWarning.Frames.Count);
        // WZ misspells delay as "dealy" on DropStone; verify our exporter read real timing (1560ms).
        Assert.AreEqual(1560, stone.AreaWarning.Frames.Sum(f => f.Delay));

        foreach (int id in new[] { 22, 23, 24 })
        {
            var atom = JsonSerializer.Deserialize<ObtacleAtomData>(File.ReadAllText(Path.Combine(assets, "effect", $"atom_{id}.json")))!;
            Assert.AreEqual(4, atom.Start.Frames.Count);
            Assert.AreEqual(6, atom.Ing.Frames.Count);
            Assert.AreEqual(6, atom.End.Frames.Count);
            foreach (var f in atom.Start.Frames.Concat(atom.Ing.Frames).Concat(atom.End.Frames))
                Assert.IsTrue(File.Exists(Path.Combine(assets, f.Image)), $"missing {f.Image}");
        }

        foreach (string key in new[] { "seal", "seduce", "burn_0", "burn_1", "burn_2", "petrify", "hat_red", "hat_blue" })
        {
            var seq = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(Path.Combine(assets, "effect", $"{key}.json")))!;
            Assert.IsTrue(seq.Frames.Count > 0, $"empty {key}.json");
            foreach (var f in seq.Frames)
                Assert.IsTrue(File.Exists(Path.Combine(assets, f.Image)), $"missing {f.Image}");
        }
        Assert.IsTrue(File.Exists(Path.Combine(assets, "effect", "hat_red_icon.png")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "effect", "hat_blue_icon.png")));

        var realm = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "105200520.json")))!;
        Assert.IsTrue(realm.Info.IsFixDec);
        Assert.AreEqual(20, realm.Info.DecHpr);
        Assert.AreEqual(1000, realm.Info.DecIntervalMs);

        var pierre = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8900000.json")))!;
        Assert.IsNotNull(pierre.Trans);
        CollectionAssert.Contains(pierre.Trans.Targets, 8900001);
        CollectionAssert.Contains(pierre.Trans.Targets, 8900002);

        var pierreRed = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8900001.json")))!;
        Assert.IsNotNull(pierreRed.LinkMob);
        Assert.AreEqual(8900002, pierreRed.LinkMob.Mob);
        Assert.AreEqual(5, pierreRed.LinkMob.ReviveDelaySec);
        Assert.AreEqual(10, pierreRed.LinkMob.ReviveHpPct);

        var queenSmile = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8920000.json")))!;
        Assert.IsNotNull(queenSmile.BindRemoveMob);
        CollectionAssert.Contains(queenSmile.BindRemoveMob, 8920004);

        var vellum = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8930000.json")))!;
        Assert.IsTrue(vellum.ClearAreaWarningOnBind);
        Assert.IsTrue(vellum.StopByBossBind);
        Assert.IsNotNull(vellum.BindRemoveMob);
        CollectionAssert.Contains(vellum.BindRemoveMob, 8930001);
    }

    [TestMethod]
    public void ClientEventRouter_RegistersAndRoutesHazardAndDebuffEvents()
    {
        foreach (string listName in new[] { "NetEvents", "LocalFxEvents", "ShopDiscardedEvents" })
        {
            var list = (Type[])typeof(MushTownGame)
                .GetField(listName, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .GetValue(null)!;
            CollectionAssert.Contains(list, typeof(HazardSpawnEvent), $"{listName} missing HazardSpawnEvent");
            CollectionAssert.Contains(list, typeof(HazardClearEvent), $"{listName} missing HazardClearEvent");
            CollectionAssert.Contains(list, typeof(PlayerDebuffEvent), $"{listName} missing PlayerDebuffEvent");
        }

        using var game = TestGame.Loaded("cra-c2-router.png", new CharaSlot { Level = 200 });
        var router = TestGame.Get<EventRouter>(game, "_events");
        int mapId = TestGame.Get<MapSession>(game, "_mapSession").Id;
        var hazards = TestGame.Get<System.Collections.IList>(game, "_clientHazards");

        router.Route(new IWorldEvent[]
        {
            new HazardSpawnEvent(42, mapId, Net.HazardAtom, "atom_22", 100f, 300f, 50f, 300f, 0, 50, -1, 0),
            new PlayerDebuffEvent(mapId, Net.DebuffBurnAdd, 2, 10_000, 0f),
        });
        Assert.AreEqual(1, hazards.Count, "HazardSpawnEvent must route into _clientHazards");
        Assert.AreEqual(2, TestGame.Get<CombatSession>(game, "_combat").Fighter.BurnStacks, "PlayerDebuffEvent must route into Fighter.BurnStacks");

        router.Route(new IWorldEvent[] { new HazardClearEvent(0, mapId) });
        Assert.AreEqual(0, hazards.Count, "HazardClearEvent(0) must clear _clientHazards");
    }
}
