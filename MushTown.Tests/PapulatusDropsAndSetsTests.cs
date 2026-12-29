using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PapulatusDropsAndSetsTests
{
    private static readonly Build Huge = new(
        Str: 1_000_000, Dex: 1_000_000, WeaponAtk: 1_000_000, DmgPct: 1000,
        CritPct: 100, BossPct: 1000, FinalDamagePct: 1000, IedPct: 100,
        Level: 250, Job: StatTables.FirePoisonMage);

    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return d.FullName;
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static Dictionary<int, ItemData> LoadItems(params int[] ids)
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        var dict = new Dictionary<int, ItemData>();
        foreach (int id in ids)
        {
            string path = Path.Combine(assets, "item", $"{id}.json");
            Assert.IsTrue(File.Exists(path), $"missing exported item {id}.json");
            dict[id] = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(path))!;
        }
        return dict;
    }

    [TestMethod]
    public void DropTable_8500022_HasExact5Rows_NoSoulShardOrCubes_AndCrystalScalesWithDropRate()
    {
        foreach (int mobId in PapulatusData.MobIds)
            Assert.IsTrue(File.Exists(Path.Combine(RepoRoot(), "drops", $"{mobId}.json")), $"missing drop table drops/{mobId}.json");

        string dropPath = Path.Combine(RepoRoot(), "drops", "8500022.json");
        var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(dropPath))!;
        var table = new DropTable(data);

        Assert.AreEqual(8500022, data.MobId);
        Assert.AreEqual(5, data.Items.Count);
        Assert.IsFalse(data.Items.Any(i => i.Item == 2437478), "must NOT drop Soul Shard 2437478");
        Assert.IsFalse(data.Items.Any(i => i.Item is 2711000 or 2711001 or 2711002 or 2711003 or 2711004 or 5062009 or 5062010 or 5062500), "must NOT drop cubes");

        void CheckRow(int itemId, double chance, int count, long splitPrice = 0)
        {
            var row = data.Items.SingleOrDefault(i => i.Item == itemId);
            Assert.IsNotNull(row, $"missing drop row for {itemId}");
            Assert.AreEqual(chance, row.Chance, 0.0001, $"chance mismatch for {itemId}");
            Assert.AreEqual(count, row.Count, $"count mismatch for {itemId}");
            Assert.AreEqual(splitPrice, row.SplitPrice, $"splitPrice mismatch for {itemId}");
        }

        CheckRow(PapulatusData.PapulatusMarkId, 0.03, 1);
        CheckRow(PapulatusData.WeeklyCrystalId, 1.0, 1, PapulatusData.WeeklyCrystalPrice);
        CheckRow(ItemData.PowerElixir, 1.0, 25);
        CheckRow(2433103, 1.0, 5);
        CheckRow(4021031, 0.5, 1);

        var rolled = table.Roll(new Random(42), mesoFactor: 1m, dropFactor: 10.0, jobs: new[] { StatTables.FirePoisonMage, StatTables.FirePoisonMage });
        var crystals = rolled.Where(d => d.id == PapulatusData.WeeklyCrystalId).ToList();
        Assert.AreEqual(20, crystals.Count, "crystal SplitPrice > 0 scales with 10x drop rate (10 per player)");
        Assert.IsTrue(crystals.All(c => c.amount == PapulatusData.WeeklyCrystalPrice / 2), "crystal price divides across 2 players");
    }

    [TestMethod]
    public void PapulatusMark_1022277_RollsDefaultEnhancements_AndActivatesSet462_3Piece()
    {
        var items = LoadItems(PapulatusData.PapulatusMarkId, PinkBeanData.PinkHolyCupId, PinkBeanData.GoldenCloverBeltId);
        var markDef = items[PapulatusData.PapulatusMarkId];
        Assert.AreEqual("Ay", markDef.Slot);
        Assert.AreEqual(PinkBeanData.Set462Id, markDef.SetId);

        var chara = new CharaSlot { Job = StatTables.FirePoisonMage, GearBag = new List<EquipPiece?>() };
        var mark = chara.NewPiece(PapulatusData.PapulatusMarkId, items, new Random(7));
        Assert.IsNotNull(mark.Enhance);
        Assert.AreEqual(PotentialGrade.Epic, mark.Enhance!.Grade);
        Assert.AreEqual(EquipEnhance.PotentialLines, mark.Enhance.Potential.Count);
        Assert.AreEqual(Flame.MaxLines, mark.Enhance.Flame.Count);

        string assets = Path.Combine(RepoRoot(), "assets");
        var set462 = JsonSerializer.Deserialize<SetData>(File.ReadAllText(Path.Combine(assets, "set", "462.json")))!;
        var mods = SetRules.Modifiers(
            new Dictionary<int, SetData> { [set462.Id] = set462 },
            new[] { PapulatusData.PapulatusMarkId, PinkBeanData.PinkHolyCupId, PinkBeanData.GoldenCloverBeltId }).ToList();
        Assert.IsTrue(mods.Any(m => m.Key == StatKey.STR && m.Value == 10), "Set 462 3-piece grants +10 All Stat");
        Assert.IsTrue(mods.Any(m => m.Key == StatKey.MATT && m.Value == 5), "Set 462 3-piece grants +5 MATT");
    }

    [TestMethod]
    public void Phase2Kill_CallsDropKillOnce_AndBombFailReleasesCraneGrab()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        var world = new MobWorld(assets, new WorldRates(5, 5, 5));
        world.EnterMap(PapulatusData.BattleMap);
        world.JoinRoom(PapulatusData.BattleMap, 1);
        Assert.IsTrue(world.TryAltarSacrifice(PapulatusData.BattleMap, 300, 0, "etc", PapulatusData.CrackedPieceItemId, 1));
        var players = new List<(int, int, float, float)> { (1, PapulatusData.BattleMap, -300, PapulatusData.GroundY) };
        world.Tick(PapulatusData.OrbRemoveAfterMs, players);

        var fight = world.PapulatusFightOf(PapulatusData.BattleMap)!;
        var p1 = world.Lives.Single(m => m.Uid == fight.Phase1Uid);
        p1.Hp = 1;
        world.Strike(PapulatusData.BattleMap, p1.X, p1.Y, false, new Random(1), Huge, attacker: 1);

        // Bomb fail must release crane grab so the player is not snapped back on the next tick.
        var p2 = world.Lives.Single(m => m.Uid == fight.Phase2Uid);
        fight.Cranes[0].HolderPlayerId = 1;
        fight.Cranes[0].HoldLeftMs = 2_000;
        world.CastPapulatusBomb(fight, p2);
        world.Tick(PapulatusData.BombDurationMs, players);
        Assert.AreEqual(-1, fight.Cranes[0].HolderPlayerId, "bomb fail teleport must release active crane grab");

        // Killing P2 triggers DropKill exactly once before room clear (WorldRates.Min snaps drop rate to 5x, so 1x DropKill = 5 copies; 2x would be 10).
        p2.Hp = 1;
        world.Strike(PapulatusData.BattleMap, p2.X, p2.Y, false, new Random(1), Huge, attacker: 1);
        var drops = world.DropsOn(PapulatusData.BattleMap).ToList();
        Assert.AreEqual(5, drops.Count(d => d.Id == PapulatusData.WeeklyCrystalId));
        Assert.AreEqual(5, drops.Count(d => d.Id == ItemData.PowerElixir && d.Count == 25));
        Assert.AreEqual(5, drops.Count(d => d.Id == 2433103 && d.Count == 5));
    }
}
