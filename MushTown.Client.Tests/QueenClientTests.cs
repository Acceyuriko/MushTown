using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class QueenClientTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void QueenAssets_AndMap105200710_HideMinimap_AreExported()
    {
        string root = RepoRoot();
        string bhJson = Path.Combine(root, "assets", "effect", "queen_blackhole.json");
        Assert.IsTrue(File.Exists(bhJson), "missing assets/effect/queen_blackhole.json (run: dotnet run --project MushTown.Exporter -- cra)");
        var bh = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(bhJson))!;
        Assert.AreEqual(66, bh.Frames.Count, "WZ MobSkill 186/1/tile/0 has 66 frames");
        foreach (var f in bh.Frames)
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");

        var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(root, "assets", "maps", "105200710.json")))!;
        Assert.IsTrue(map.Info.HideMinimap, "105200710 must export HideMinimap=true");
        Assert.IsTrue(CraData.IsGateNpc(9091021), "Queen exit Gate NPC 9091021 must be in CraData.GateNpcs");

        foreach (int id in new[] { CraData.QueenSmileMob, CraData.QueenJoyMob, CraData.QueenWrathMob })
        {
            var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "assets", "mob", $"{id}.json")))!;
            Assert.AreEqual(CraData.QueenMaxHp, mob.MaxHp);
            Assert.IsTrue(mob.Gage && !string.IsNullOrEmpty(mob.GageIcon));
        }

        // Hidden Reactor 1058019 returns null from ReactorAt once _bossStage > 0.
        using var game = TestGame.Loaded("cra-c5-check.png", new CharaSlot { Level = 200 });
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(CraData.QueenMap);
        TestGame.Set(game, "_bossStage", 1);
        Assert.IsNull(game.ReactorAt(0, 0));

        // DebuffSeduce with Ms == 0 clears active seduce immediately instead of falling back to 3000ms.
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        TestGame.Call(game, "ApplyPlayerDebuff", new PlayerDebuffEvent(CraData.QueenMap, Net.DebuffSeduce, 0, 5_000, -480));
        Assert.IsTrue(fighter.Seduced);
        TestGame.Call(game, "ApplyPlayerDebuff", new PlayerDebuffEvent(CraData.QueenMap, Net.DebuffSeduce, 0, 0, 0));
        Assert.IsFalse(fighter.Seduced, "DebuffSeduce Ms==0 must clear seduce");
        Assert.AreEqual(0f, fighter.SeduceLeftMs);

        // Boss FixedHurtEvent (NormalMob == 0, FlatDamage > 0) bypasses 1s passive hurt invincibility.
        var chara = TestGame.Get<CharaSession>(game, "_session").Save!.Slots[0]!;
        chara.Hp = 100_000;
        var hurt = TestGame.Get<CombatSession>(game, "_combat").Hurt;
        long before = chara.Hp;
        hurt.Apply(chara, 1_000); // triggers 1s passive hurt invincibility
        Assert.IsTrue(hurt.Invincible, "passive hurt invincibility must be active");
        long hpAfterFirst = chara.Hp;
        Assert.AreEqual(before - 1_000, hpAfterFirst);

        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(CraData.QueenMap, 0, FlatDamage: 35_000));
        Assert.AreEqual(hpAfterFirst - 35_000, chara.Hp, "boss FlatDamage must deal full damage despite 1s passive hurt invincibility");
    }
}
