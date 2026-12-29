using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PinkBeanDropsAndSetsTests
{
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
    public void DropTable_8820212_MatchesPlan_CrystalExempt1x_NonCrystalScales()
    {
        string dropPath = Path.Combine(RepoRoot(), "drops", "8820212.json");
        var data = JsonSerializer.Deserialize<DropData>(File.ReadAllText(dropPath))!;
        var table = new DropTable(data);

        // No Dea Sidus Earring (1032241) or Soul Shard (2431661) per plan/project scope.
        Assert.IsFalse(data.Items.Any(i => i.Item == 1032241), "must NOT drop Dea Sidus Earring");
        Assert.IsFalse(data.Items.Any(i => i.Item == 2431661), "must NOT drop Soul Shard 2431661");
        Assert.AreEqual(9, data.Items.Count);

        void CheckRow(int itemId, double chance, long splitPrice = 0)
        {
            var row = data.Items.SingleOrDefault(i => i.Item == itemId);
            Assert.IsNotNull(row, $"missing drop row for {itemId}");
            Assert.AreEqual(chance, row.Chance, 0.0001, $"chance mismatch for {itemId}");
            Assert.AreEqual(splitPrice, row.SplitPrice, $"splitPrice mismatch for {itemId}");
        }

        CheckRow(PinkBeanData.DailyCrystalId, 1.0, PinkBeanData.DailyCrystalPrice);
        CheckRow(PinkBeanData.PinkHolyCupId, 0.6);
        CheckRow(PinkBeanData.GoldenCloverBeltId, 0.6);
        CheckRow(PinkBeanData.BlackBeanMarkId, 0.35);
        CheckRow(PinkBeanData.ChaosHatId, 0.2);
        CheckRow(PinkBeanData.ChaosSuitId, 0.2);

        // At 10x drop rate: crystal scales with drop rate (10 per player) while keeping split price.
        var rolled = table.Roll(new Random(42), mesoFactor: 1m, dropFactor: 10.0, jobs: new[] { StatTables.FirePoisonMage, StatTables.FirePoisonMage });
        int crystals = rolled.Count(d => d.id == PinkBeanData.DailyCrystalId);
        Assert.AreEqual(20, crystals, "crystal SplitPrice > 0 scales with 10x drop rate (10 per player)");
        int cups = rolled.Count(d => d.id == PinkBeanData.PinkHolyCupId);
        Assert.IsTrue(cups >= 6, $"non-crystal 60% item at 10x should roll >= 6x (got {cups})");
    }

    [TestMethod]
    public void PinkHolyCup_1162025_NewPiece_HasNoPotential_FourFlames_AndEquipsInPocket()
    {
        var items = LoadItems(PinkBeanData.PinkHolyCupId);
        var def = items[PinkBeanData.PinkHolyCupId];
        Assert.AreEqual("Po", def.Slot);
        Assert.IsTrue(EnhanceRules.NoPotential(def), "Po pocket slot must disallow potential");
        Assert.IsTrue(Flame.CanFlame(def), "1162025 must support flames");

        var chara = new CharaSlot { Job = StatTables.FirePoisonMage, GearBag = new List<EquipPiece?>() };
        var cup = chara.NewPiece(PinkBeanData.PinkHolyCupId, items, new Random(123));
        Assert.IsNotNull(cup.Enhance, "1162025 must receive default flames even without potential");
        Assert.AreEqual(PotentialGrade.None, cup.Enhance!.Grade, "1162025 must have no potential grade");
        Assert.AreEqual(0, cup.Enhance.Potential.Count, "1162025 must have 0 potential lines");
        Assert.AreEqual(4, cup.Enhance.Flame.Count, "1162025 must roll 4 flame lines");
        Assert.AreEqual(PinkBeanData.Set462Id, def.SetId);
    }

    [TestMethod]
    public void Sets_462And119_ExportedWithExpectedPartsAndTiers()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        var set462 = JsonSerializer.Deserialize<SetData>(File.ReadAllText(Path.Combine(assets, "set", "462.json")))!;
        var ids462 = set462.Parts.SelectMany(p => p.Ids).ToHashSet();
        Assert.IsTrue(ids462.Contains(PinkBeanData.PinkHolyCupId));
        Assert.IsTrue(ids462.Contains(PinkBeanData.GoldenCloverBeltId));
        Assert.IsTrue(ids462.Contains(PinkBeanData.BlackBeanMarkId));
        var mods462 = SetRules.Modifiers(
            new Dictionary<int, SetData> { [set462.Id] = set462 },
            new[] { PinkBeanData.PinkHolyCupId, PinkBeanData.GoldenCloverBeltId, PinkBeanData.BlackBeanMarkId }).ToList();
        Assert.IsTrue(mods462.Any(m => m.Key == StatKey.STR && m.Value == 10), "Set 462 3-piece grants +10 All Stat");
        Assert.IsTrue(mods462.Any(m => m.Key == StatKey.MATT && m.Value == 5), "Set 462 3-piece grants +5 MATT");

        string path119 = Path.Combine(assets, "set", "119.json");
        Assert.IsTrue(File.Exists(path119), "missing assets/set/119.json");
        var set119 = JsonSerializer.Deserialize<SetData>(File.ReadAllText(path119))!;
        var ids119 = set119.Parts.SelectMany(p => p.Ids).ToHashSet();
        Assert.IsTrue(ids119.Contains(PinkBeanData.ChaosHatId));
        Assert.IsTrue(ids119.Contains(PinkBeanData.ChaosSuitId));
        var mods119 = SetRules.Modifiers(
            new Dictionary<int, SetData> { [set119.Id] = set119 },
            new[] { PinkBeanData.ChaosHatId, PinkBeanData.ChaosSuitId }).ToList();
        Assert.IsTrue(mods119.Any(m => m.Key == StatKey.STR && m.Value == 3), "Set 119 2-piece grants +3 All Stat");
        Assert.IsTrue(mods119.Any(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT && m.Value == 15), "Set 119 2-piece grants +15% HP");
    }

    [TestMethod]
    public void Bar3Kill_ImmediatelyBroadcasts5mClearedMsState()
    {
        string assets = Path.Combine(RepoRoot(), "assets");
        var world = new MobWorld(assets);
        world.EnterMap(PinkBeanData.BattleMap);
        var room = world.JoinRoom(PinkBeanData.BattleMap, 1)!;
        var fight = world.PinkBeanFightOf(PinkBeanData.BattleMap)!;
        var bar3 = world.SpawnPinkBeanBody(fight, stage: 3, PinkBeanData.StatueSpawnX, PinkBeanData.BattleGroundY, facingRight: false);
        bar3.Hp = 1;
        var b = bar3.AimBounds ?? (bar3.X - 20, bar3.Y - 60, bar3.X + 20, bar3.Y);

        world.Events.Take<BossStateEvent>();
        world.Strike(PinkBeanData.BattleMap, (b.Left + b.Right) / 2f - 20f, b.Bottom - 20f, true, new Random(1), Progression.Beginner, attacker: 1);

        Assert.IsTrue(room.Ended);
        Assert.AreEqual(BossRoomState.ClearedMs, room.LeftMs);
        var states = world.Events.Take<BossStateEvent>();
        Assert.IsTrue(states.Count >= 2);
        var resolved = world.StateFor(states.Last(s => s.Map == PinkBeanData.BattleMap), 1);
        Assert.AreEqual(0, resolved.MobId);
        Assert.AreEqual(0, resolved.Stage);
        Assert.AreEqual(BossRoomState.ClearedMs, resolved.LeftMs, "immediate bar-3 BossStateEvent must carry 5m ClearedMs");
    }
}
