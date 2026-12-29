using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PapulatusClientTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MushTown.sln")))
            dir = dir.Parent;
        Assert.IsNotNull(dir);
        return dir.FullName;
    }

    [TestMethod]
    public void ExportedPapulatusAssets_ExistAndExcludeSoulShard()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "maps", "220080000.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "maps", "220080300.json")));
        foreach (int mobId in PapulatusData.MobIds)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "mob", $"{mobId}.json")), $"missing mob/{mobId}.json");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{PapulatusData.PapulatusMarkId}.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{PapulatusData.CrackedPieceItemId}.json")));
        Assert.IsFalse(File.Exists(Path.Combine(assets, "item", "2437478.json")), "Soul Shard 2437478 must not be exported");
        string configPath = Path.Combine(assets, "papulatus", "config.json");
        Assert.IsTrue(File.Exists(configPath));
        string configText = File.ReadAllText(configPath);
        Assert.IsFalse(configText.Contains("Wz_Vector", StringComparison.Ordinal), "config.json must serialize Wz_Vector as {x,y}, not type name");
        using (var doc = System.Text.Json.JsonDocument.Parse(configText))
        {
            var crane = doc.RootElement.GetProperty("ticktockCrane");
            Assert.IsTrue(crane.GetProperty("TweezerHoldFrontFrames").GetInt32() > 0, "tweezer/hold/front frames missing");
            Assert.IsTrue(crane.GetProperty("TweezerHoldBackFrames").GetInt32() > 0, "tweezer/hold/back frames missing");
            Assert.IsTrue(crane.GetProperty("TweezerIdleBackFrames").GetInt32() > 0, "tweezer/idle/back frames missing");
            var laser0 = doc.RootElement.GetProperty("ticktockLaser").GetProperty("Types").GetProperty("0");
            Assert.IsTrue(laser0.GetProperty("repeat").GetInt32() > 0, "laser/type/0/repeat frames missing");
        }

        var battleMap = System.Text.Json.JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "220080300.json")))!;
        var summon = battleMap.Reactors.SingleOrDefault(r => r.Id == PapulatusData.ReactorId);
        Assert.IsNotNull(summon, "220080300.json must include summon reactor 2201004");
        Assert.AreEqual(PapulatusData.ReactorX, summon.X);
        Assert.AreEqual(PapulatusData.ReactorY, summon.Y);
        Assert.AreEqual(PapulatusData.CrackedPieceItemId, summon.ItemId);
        Assert.AreEqual(PapulatusData.ReactorLtX, summon.LtX);
        Assert.AreEqual(PapulatusData.ReactorLtY, summon.LtY);
        Assert.AreEqual(PapulatusData.ReactorRbX, summon.RbX);
        Assert.AreEqual(PapulatusData.ReactorRbY, summon.RbY);
        Assert.IsTrue(summon.Frames.Count > 0, "summon reactor 2201004 must have frames");
        foreach (var vr in battleMap.Reactors.Where(r => PapulatusData.IsVisualReactor(r.Id)))
            Assert.IsTrue(vr.Frames.Count > 0, $"visual reactor {vr.Id} must not be empty");

        foreach (string skillFile in new[] { "skill_241_3.json", "skill_241_4.json" })
        {
            string p = Path.Combine(assets, "papulatus", skillFile);
            Assert.IsTrue(File.Exists(p), $"missing papulatus/{skillFile}");
            var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(p))!;
            Assert.IsTrue(dict.Count > 0 && dict.Values.All(v => v > 0), $"papulatus/{skillFile} must contain real frames, not empty JSON");
        }
    }

    [TestMethod]
    public void BossUi_EnterGrantsCrackedPiece_AndGateNpcHasLeave()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200 };
        Inventory.Ensure(chara);
        using var game = TestGame.Loaded("cpap-flow.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");

        var pap = MushTownGame.ImplementedFamilies(game.BossParty).SingleOrDefault(f => f.Id == PapulatusData.Family);
        Assert.IsNotNull(pap, "Family 22 (Papulatus) must be implemented");
        var diff = MushTownGame.ImplementedDifficulties(pap).Single();
        Assert.AreEqual(PapulatusData.ChaosDifficulty, diff.Difficulty);
        Assert.AreEqual(PapulatusData.LobbyMap, diff.EnterFieldId);
        Assert.AreEqual(PapulatusData.CrackedPieceItemId, diff.ReqItem?.ItemId);

        Assert.IsTrue(game.NpcHasLeave(PapulatusData.GateNpc));
        Assert.IsTrue(game.EnterBossRoom(pap, diff));
        Assert.AreEqual(PapulatusData.BattleMap, game.GameMap.MapId);
        Assert.AreEqual(1, Inventory.Count(chara, "etc", PapulatusData.CrackedPieceItemId));
    }

    [TestMethod]
    public void AlarmPotionCooldown_Is6sDuringAlarm_AndRestores5sAfter()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200 };
        Inventory.Ensure(chara);
        using var game = TestGame.Loaded("cpap-cd.png", chara);
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        var pap = MushTownGame.ImplementedFamilies(game.BossParty).Single(f => f.Id == PapulatusData.Family);
        var diff = MushTownGame.ImplementedDifficulties(pap).Single();
        Assert.IsTrue(game.EnterBossRoom(pap, diff));

        int baseMs = PapulatusData.ConsumeItemCoolTimeSec * 1000;
        Assert.AreEqual(5000, game.EffectivePotionCooldownMs(baseMs));

        TestGame.Call(game, "ApplyPapulatusRoom", new PapulatusRoomEvent(
            PapulatusData.BattleMap, new short[6], new[] { -1, -1, -1, -1, -1, -1 },
            -1, 0f, 0f, 0f, 0f, -1, -1, AlarmLeftMs: 15_000, ExplosionMs: 0));
        Assert.AreEqual(6000, game.EffectivePotionCooldownMs(baseMs));

        TestGame.Call(game, "ApplyPapulatusRoom", new PapulatusRoomEvent(
            PapulatusData.BattleMap, new short[6], new[] { -1, -1, -1, -1, -1, -1 },
            -1, 0f, 0f, 0f, 0f, -1, -1, AlarmLeftMs: 0, ExplosionMs: 0));
        Assert.AreEqual(5000, game.EffectivePotionCooldownMs(baseMs));

        // Leaving battle map clears _cpapRoom even if alarm was active.
        TestGame.Call(game, "ApplyPapulatusRoom", new PapulatusRoomEvent(
            PapulatusData.BattleMap, new short[6], new[] { -1, -1, -1, -1, -1, -1 },
            -1, 0f, 0f, 0f, 0f, -1, -1, AlarmLeftMs: 15_000, ExplosionMs: 0));
        game.LeaveBossRoom();
        Assert.IsNull(game.PapulatusRoomState);
        Assert.AreEqual(5000, game.EffectivePotionCooldownMs(baseMs));
    }
}
