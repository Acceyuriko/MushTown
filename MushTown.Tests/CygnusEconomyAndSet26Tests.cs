using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CygnusEconomyAndSet26Tests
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
    public void DropTable8850011_MatchesGrandisStory_AndCrystalExemptFromRateMultiplier()
    {
        string root = RepoRoot();
        string path = Path.Combine(root, "drops", "8850011.json");
        Assert.IsTrue(File.Exists(path));
        var drop = JsonSerializer.Deserialize<DropData>(File.ReadAllText(path))!;
        Assert.AreEqual(CygnusData.BossMob, drop.MobId);

        // Piece of Darkness (10x 35% + 1x 1%) and Piece of Ruin (15x 35% + 1x 1%)
        Assert.AreEqual(10, drop.Items.Count(i => i.Item == CygnusData.PieceDarkness && Math.Abs(i.Chance - 0.35) < 1e-9));
        Assert.AreEqual(1, drop.Items.Count(i => i.Item == CygnusData.PieceDarkness && Math.Abs(i.Chance - 0.01) < 1e-9));
        Assert.AreEqual(15, drop.Items.Count(i => i.Item == CygnusData.PieceRuin && Math.Abs(i.Chance - 0.35) < 1e-9));
        Assert.AreEqual(1, drop.Items.Count(i => i.Item == CygnusData.PieceRuin && Math.Abs(i.Chance - 0.01) < 1e-9));

        // Direct Shoulder 1%, Heroic Crystal 14.45M, Medal 6x 100%, Twisted Time 100% + 0.5%, Circlet 3x 100%.
        Assert.AreEqual(1, drop.Items.Count(i => i.Item == CygnusData.ShoulderMageId && Math.Abs(i.Chance - 0.01) < 1e-9));
        var crystal = drop.Items.Single(i => i.Item == CygnusData.CrystalId);
        Assert.AreEqual(1.0, crystal.Chance, 1e-9);
        Assert.AreEqual(CygnusData.CrystalPriceHeroic, crystal.SplitPrice);
        Assert.AreEqual(6, drop.Items.Count(i => i.Item == CygnusData.MedalOfHonorId && Math.Abs(i.Chance - 1.0) < 1e-9));
        Assert.AreEqual(1, drop.Items.Count(i => i.Item == CygnusData.TwistedTimeId && Math.Abs(i.Chance - 1.0) < 1e-9));
        Assert.AreEqual(1, drop.Items.Count(i => i.Item == CygnusData.TwistedTimeId && Math.Abs(i.Chance - 0.005) < 1e-9));
        Assert.AreEqual(3, drop.Items.Count(i => i.Item == CygnusData.CircletId && Math.Abs(i.Chance - 1.0) < 1e-9));

        // Must NOT include Dream Stone 4021019, Cubes, Souls, or Scrolls.
        Assert.IsFalse(drop.Items.Any(i => i.Item is 4021019 or 2431711 or 2710028 or 2710029 or 2710030 or 2049400 or 2049401));

        // Rate multiplier 10x multiplies normal drops and SplitPrice crystals (while still splitting price per player).
        var rollTable = new DropTable(drop);
        var solo10x = rollTable.Roll(new Random(42), 1m, 10.0, new List<int> { StatTables.FirePoisonMage });
        var crystals = solo10x.Where(r => r.kind == DropKind.Item && r.id == CygnusData.CrystalId).ToList();
        Assert.AreEqual(10, crystals.Count, "SplitPrice crystal scales with 10x drop rate");
        Assert.IsTrue(crystals.All(c => c.amount == CygnusData.CrystalPriceHeroic));
        Assert.AreEqual(60, solo10x.Count(r => r.kind == DropKind.Item && r.id == CygnusData.MedalOfHonorId), "non-crystal guaranteed drops scale with 10x rate");

        // Duo 10x drops 10 crystals per player (split price).
        var duo10x = rollTable.Roll(new Random(42), 1m, 10.0, new List<int> { StatTables.FirePoisonMage, StatTables.FirePoisonMage });
        var duoCrystals = duo10x.Where(r => r.kind == DropKind.Item && r.id == CygnusData.CrystalId).ToList();
        Assert.AreEqual(20, duoCrystals.Count);
        Assert.IsTrue(duoCrystals.All(c => c.amount == CygnusData.CrystalPriceHeroic / 2));

        // Exported item files for crystal & circlet exist.
        foreach (int id in CygnusData.DropEtcIds)
        {
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", "item", $"{id}.json")), $"missing item/{id}.json");
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", "item", $"{id}.png")), $"missing item/{id}.png");
        }
    }

    [TestMethod]
    public void CygnusPieceExchange_Darkness5ForArmor_Ruin15ForWeapon_NonMageGetsDummy()
    {
        string root = RepoRoot();
        var items = new Dictionary<int, ItemData>();
        foreach (int id in CygnusData.Set26MageIds.Concat(CygnusData.PieceIds).Append(CraData.DummyWeaponId))
            items[id] = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(Path.Combine(root, "assets", "item", $"{id}.json")))!;

        Assert.IsTrue(CraData.IsPiece(CygnusData.PieceDarkness));
        Assert.IsTrue(CraData.IsPiece(CygnusData.PieceRuin));
        Assert.AreEqual(5, CraData.PieceCost(CygnusData.PieceDarkness));
        Assert.AreEqual(15, CraData.PieceCost(CygnusData.PieceRuin));

        var mage = new CharaSlot { Job = StatTables.FirePoisonMage, GearBag = new List<EquipPiece?>() };
        Inventory.Ensure(mage);
        Inventory.Add(mage, "use", CygnusData.PieceDarkness, 5);
        Inventory.Add(mage, "use", CygnusData.PieceRuin, 15);

        var rng = new Random(42);
        Assert.IsTrue(CraData.TryExchangePiece(mage, CygnusData.PieceDarkness, 1072486, items, rng, out string e1), e1);
        Assert.AreEqual(0, Inventory.Count(mage, "use", CygnusData.PieceDarkness));
        var shoes = mage.GearBag!.Single(p => p?.ItemId == 1072486)!;
        Assert.AreEqual(PotentialGrade.Epic, shoes.Enhance?.Grade);
        Assert.AreEqual(3, shoes.Enhance?.Potential.Count);
        Assert.AreEqual(4, shoes.Enhance?.Flame.Count);

        Assert.IsTrue(CraData.TryExchangePiece(mage, CygnusData.PieceRuin, 1382104, items, rng, out string e2), e2);
        Assert.AreEqual(0, Inventory.Count(mage, "use", CygnusData.PieceRuin));
        Assert.IsTrue(mage.GearBag!.Any(p => p?.ItemId == 1382104));

        // CarryHand double-click opens the shared piece exchange dialog.
        Inventory.Add(mage, "use", CygnusData.PieceDarkness, 5);
        var hand = new CarryHand();
        hand.Click(mage, "use", CygnusData.PieceDarkness, items, 1000, 1000, 0, 0);
        Assert.AreEqual(HandAct.CraPieceOpen, hand.Click(mage, "use", CygnusData.PieceDarkness, items, 1000, 1000, 100, 0));

        // Non-Magician receives dummy placeholder 1302312.
        CollectionAssert.AreEqual(new[] { CraData.DummyWeaponId }, CraData.PieceRewards(CygnusData.PieceRuin, 112));
    }

    [TestMethod]
    public void Set26_DragonTail_4PcAnd7Pc_AndCoexistsWithCraSet248()
    {
        string root = RepoRoot();
        var set26 = JsonSerializer.Deserialize<SetData>(File.ReadAllText(Path.Combine(root, "assets", "set", "26.json")))!;
        var set248 = JsonSerializer.Deserialize<SetData>(File.ReadAllText(Path.Combine(root, "assets", "set", "248.json")))!;
        var sets = new Dictionary<int, SetData> { [26] = set26, [248] = set248 };

        // 4-piece Dragon Tail (Shoes/Gloves/Cape/Shoulder): HP/MP +15%, MATT +15, Status Resistance +10%
        int[] dt4 = { 1072486, 1082296, 1102276, 1152110 };
        Assert.AreEqual(4, SetRules.WornCount(set26, dt4));
        var bonuses4 = SetRules.Modifiers(sets, dt4).ToList();
        Assert.IsTrue(bonuses4.Any(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT && m.Value == 15));
        Assert.IsTrue(bonuses4.Any(m => m.Key == StatKey.MAX_MP && m.Type == StatValueType.PERCENT && m.Value == 15));
        Assert.IsTrue(bonuses4.Any(m => m.Key == StatKey.MATT && m.Type == StatValueType.FLAT && m.Value == 15));
        Assert.IsTrue(bonuses4.Any(m => m.Key == StatKey.STATUS_RESISTANCE && m.Value == 10));

        // Full 7-piece Dragon Tail: MATT +55 (15+30+10), BOSS_PCT +30%, HP/MP +30% (15+15)
        int[] dt7 = { 1003173, 1052315, 1072486, 1082296, 1102276, 1152110, 1372084 };
        Assert.AreEqual(7, SetRules.WornCount(set26, dt7));
        var bonuses7 = SetRules.Modifiers(sets, dt7).ToList();
        Assert.AreEqual(55, bonuses7.Where(m => m.Key == StatKey.MATT && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(30, bonuses7.Where(m => m.Key == StatKey.BOSS_PCT).Sum(m => m.Value));
        Assert.AreEqual(30, bonuses7.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT).Sum(m => m.Value));

        // Coexistence: CRA 4-piece (Hat/Top/Bottom/Weapon) + Dragon Tail 4-piece (Shoes/Gloves/Cape/Shoulder)
        int[] hybrid = { 1003798, 1042255, 1062166, 1372177, 1072486, 1082296, 1102276, 1152110 };
        Assert.AreEqual(4, SetRules.WornCount(set26, hybrid));
        Assert.AreEqual(4, SetRules.WornCount(set248, hybrid));
        var hybridMods = SetRules.Modifiers(sets, hybrid).ToList();
        Assert.AreEqual(65, hybridMods.Where(m => m.Key == StatKey.MATT && m.Type == StatValueType.FLAT).Sum(m => m.Value), "Set 248 (+50) + Set 26 (+15) MATT");
        Assert.AreEqual(30, hybridMods.Where(m => m.Key == StatKey.BOSS_PCT).Sum(m => m.Value), "Set 248 4-pc Boss +30% intact");
        Assert.AreEqual(10, hybridMods.Where(m => m.Key == StatKey.STATUS_RESISTANCE).Sum(m => m.Value), "Set 26 4-pc Status Resist +10% active");
    }

    [TestMethod]
    public void CygnusKill_ExplicitlyDropsCrystal4001886()
    {
        string root = RepoRoot();
        var world = new MobWorld(Path.Combine(root, "assets"));
        world.EnterMap(CygnusData.BattleMap);
        world.JoinRoom(CygnusData.BattleMap, 1);
        var fight = world.CygnusFightOf(CygnusData.BattleMap)!;
        var boss = world.FindMob(fight.BossUid)!;
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        var players = new List<(int id, int map, float x, float y)> { (1, CygnusData.BattleMap, boss.X, CygnusData.BossGroundY) };
        world.Tick(100, players);
        boss.Hp = 1;
        var hits = world.Strike(CygnusData.BattleMap, boss.X - 20, boss.Y, true, new Random(7), build, attacker: 1);
        Assert.IsTrue(hits.Any(h => h.Uid == boss.Uid && h.HpLeft == 0));
        var drops = world.DropsOn(CygnusData.BattleMap);
        Assert.IsTrue(drops.Any(d => d.Id == CygnusData.CrystalId && d.Amount == CygnusData.CrystalPriceHeroic),
            "killing 8850011 must explicitly call DropKill and drop 4001886 crystal at 14.45M");
        Assert.IsTrue(drops.Any(d => d.Id == CygnusData.MedalOfHonorId));
    }
}
