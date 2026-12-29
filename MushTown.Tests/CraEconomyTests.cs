using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CraEconomyTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    private static DropData LoadDrop(int mobId)
    {
        string path = Path.Combine(RepoRoot(), "drops", $"{mobId}.json");
        Assert.IsTrue(File.Exists(path), $"missing {path}");
        return JsonSerializer.Deserialize<DropData>(File.ReadAllText(path))!;
    }

    [TestMethod]
    public void CraDropTables_RespectCrystalPricingAnd10xDropRate()
    {
        var specs = new (int MobId, int PieceId, int PieceGuaranteed, int HatN, int HatC, long CrystalPrice)[]
        {
            (8900003, CraData.PieceMockery, 3, 1003715, 1003719, CraData.CrystalPriceBase),
            (8910000, CraData.PieceTime, 3, 1003716, 1003720, CraData.CrystalPriceBase),
            (8920006, CraData.PieceAnguish, 3, 1003717, 1003721, CraData.CrystalPriceBase),
            (8930000, CraData.PieceDestruction, 5, 1003718, 1003722, CraData.CrystalPriceVellum),
        };

        var soloJobs = new List<int> { StatTables.FirePoisonMage };
        var duoJobs = new List<int> { StatTables.FirePoisonMage, StatTables.FirePoisonMage };

        foreach (var (mobId, pieceId, pieceMin, hatN, hatC, crystalPrice) in specs)
        {
            var table = LoadDrop(mobId);
            Assert.IsFalse(table.Items.Any(i => i.Item == 4009096), $"{mobId} must skip non-existent GMS 271 item 4009096");
            Assert.IsTrue(table.Items.Any(i => i.Item == hatN && i.Chance == 0.7));
            Assert.IsTrue(table.Items.Any(i => i.Item == hatC && i.Chance == 0.5));
            Assert.IsTrue(table.Items.Any(i => i.Item == 4021031));
            Assert.IsTrue(table.Items.Any(i => i.Item == 4310064));
            Assert.IsTrue(table.Items.Any(i => i.Item == 4310065));

            var crystalRow = table.Items.Single(i => i.Item == ItemData.WeeklyPowerCrystal);
            Assert.AreEqual(crystalPrice, crystalRow.SplitPrice, $"wrong Heroic crystal price for mob {mobId}");

            var rollTable = new DropTable(table);
            // At 10x drop rate: crystal scales with drop rate (10 per player) while keeping exact source split price.
            var solo10x = rollTable.Roll(new Random(42), 1m, 10.0, soloJobs);
            var soloCrystals = solo10x.Where(p => p.kind == DropKind.Item && p.id == ItemData.WeeklyPowerCrystal).ToList();
            Assert.AreEqual(10, soloCrystals.Count, $"{mobId} solo 10x must drop 10 crystals");
            Assert.IsTrue(soloCrystals.All(c => c.amount == crystalPrice), $"{mobId} crystal sell price mismatch");

            int twisted = solo10x.Count(p => p.kind == DropKind.Item && p.id == 4021031);
            Assert.AreEqual(10, twisted, $"{mobId} Twisted Time must multiply to 10x under 10x drop rate");
            int pieces = solo10x.Count(p => p.kind == DropKind.Item && p.id == pieceId);
            Assert.IsTrue(pieces >= pieceMin * 10, $"{mobId} pieces must multiply under 10x drop rate (got {pieces})");

            var duo10x = rollTable.Roll(new Random(42), 1m, 10.0, duoJobs);
            var duoCrystals = duo10x.Where(p => p.kind == DropKind.Item && p.id == ItemData.WeeklyPowerCrystal).ToList();
            Assert.AreEqual(20, duoCrystals.Count, $"{mobId} duo 10x must drop 10 crystals per player (20 total)");
            Assert.IsTrue(duoCrystals.All(c => c.amount == crystalPrice / 2));
        }

        // Zakum crystal stays 81,000,000.
        Assert.AreEqual(CraData.CrystalPriceBase, LoadDrop(8800102).Items.Single(i => i.Item == ItemData.WeeklyPowerCrystal).SplitPrice);
    }

    [TestMethod]
    public void AllFourCraBossKills_ExplicitlyTriggerDropKill()
    {
        string assetsDir = Path.Combine(RepoRoot(), "assets");
        var killBuild = new Build(10_000_000_000L, 1000, 1000, 0, 0, Level: 200, Job: StatTables.FirePoisonMage);

        // 1. Pierre Chest 8900003
        {
            var w = new MobWorld(assetsDir);
            w.EnterMap(CraData.PierreMap);
            w.JoinRoom(CraData.PierreMap, 1);
            var p = w.PierreFightOf(CraData.PierreMap)!;
            var single = w.FindMob(p.SingleUid)!;
            single.Hp = 1;
            var players = new List<(int id, int map, float x, float y)> { (1, CraData.PierreMap, single.X, CraData.PierreGroundY) };
            // Burst straight from Phase 1 to 0 HP (skipping Tick split) -> spawns chest 8900003.
            w.Strike(CraData.PierreMap, single.X, CraData.PierreGroundY, true, new Random(1), killBuild, attacker: 1);
            Assert.AreEqual(3, p.Phase, "Pierre must spawn reward chest 8900003");
            var chest = w.FindMob(p.SingleUid)!;
            chest.Hp = 1;
            w.Tick(100, players);
            w.Strike(CraData.PierreMap, chest.X, CraData.PierreGroundY, true, new Random(1), killBuild, attacker: 1);
            Assert.IsTrue(w.DropsOn(CraData.PierreMap).Any(d => d.Id == ItemData.WeeklyPowerCrystal && d.Amount == CraData.CrystalPriceBase),
                "Pierre chest 8900003 kill must drop 81M crystal");
        }

        // 2. Von Bon 8910000
        {
            var w = new MobWorld(assetsDir);
            w.EnterMap(CraData.VonBonMap);
            var vb = w.StartVonBonFight(CraData.VonBonMap);
            w.JoinRoom(CraData.VonBonMap, 1);
            var boss = w.FindMob(vb.BossUid)!;
            boss.Hp = 1;
            var players = new List<(int id, int map, float x, float y)> { (1, CraData.VonBonMap, boss.X, CraData.VonBonGroundY) };
            w.Tick(100, players);
            w.Strike(CraData.VonBonMap, boss.X, CraData.VonBonGroundY, true, new Random(1), killBuild, attacker: 1);
            Assert.IsTrue(w.DropsOn(CraData.VonBonMap).Any(d => d.Id == ItemData.WeeklyPowerCrystal && d.Amount == CraData.CrystalPriceBase),
                "Von Bon 8910000 kill must drop 81M crystal");
        }

        // 3. Crimson Queen Chest 8920006
        {
            var w = new MobWorld(assetsDir);
            w.EnterMap(CraData.QueenMap);
            var q = w.StartQueenFight(CraData.QueenMap);
            w.JoinRoom(CraData.QueenMap, 1);
            var boss = w.FindMob(q.BossUid)!;
            boss.Hp = 1;
            var players = new List<(int id, int map, float x, float y)> { (1, CraData.QueenMap, boss.X, CraData.QueenGroundY) };
            w.Tick(100, players);
            w.Strike(CraData.QueenMap, boss.X, CraData.QueenGroundY, true, new Random(1), killBuild, attacker: 1);
            Assert.AreEqual(2, q.Phase, "Queen must spawn reward chest 8920006");
            var chest = w.FindMob(q.BossUid)!;
            chest.Hp = 1;
            w.Strike(CraData.QueenMap, chest.X, CraData.QueenGroundY, true, new Random(1), killBuild, attacker: 1);
            Assert.IsTrue(w.DropsOn(CraData.QueenMap).Any(d => d.Id == ItemData.WeeklyPowerCrystal && d.Amount == CraData.CrystalPriceBase),
                "Queen chest 8920006 kill must drop 81M crystal");
        }

        // 4. Vellum 8930000
        {
            var w = new MobWorld(assetsDir);
            w.EnterMap(CraData.VellumMap);
            var v = w.StartVellumFight(CraData.VellumMap);
            w.JoinRoom(CraData.VellumMap, 1);
            var boss = w.FindMob(v.BossUid)!;
            var players = new List<(int id, int map, float x, float y)> { (1, CraData.VellumMap, -300, CraData.VellumGroundY) };
            w.StartVellumAttack(v, boss, 0, players, new List<MobWorld.Move>());
            boss.Hp = 1;
            boss.X = -300;
            w.Tick(100, players);
            w.Strike(CraData.VellumMap, -300, CraData.VellumGroundY, true, new Random(1), killBuild, attacker: 1);
            Assert.IsTrue(w.DropsOn(CraData.VellumMap).Any(d => d.Id == ItemData.WeeklyPowerCrystal && d.Amount == CraData.CrystalPriceVellum),
                "Vellum 8930000 kill must drop 105,062,500 crystal");
        }
    }

    [TestMethod]
    public void CraPieceExchange_DoubleClick_DeductsCostAndAwardsGear_AndNonMageGetsDummy()
    {
        var defs = new Dictionary<int, ItemData>();
        foreach (int id in CraData.PieceIds.Concat(new[] { 1003798, 1042255, 1062166, 1372177, 1382208, CraData.DummyWeaponId }))
            defs[id] = new ItemData { ItemId = id, Name = $"Item {id}", Slot = id < 2000000 ? "Wp" : null };

        var mage = new CharaSlot { Job = StatTables.FirePoisonMage, GearBag = new List<EquipPiece?>() };
        Inventory.Ensure(mage);
        Inventory.Add(mage, "use", CraData.PieceAnguish, 5);
        Inventory.Add(mage, "use", CraData.PieceDestruction, 14); // 1 short

        // Double-click opens CraPieceOpen without consuming immediately.
        var hand = new CarryHand();
        hand.Click(mage, "use", CraData.PieceAnguish, defs, 1000, 1000, 0, 0);
        Assert.AreEqual(HandAct.CraPieceOpen, hand.Click(mage, "use", CraData.PieceAnguish, defs, 1000, 1000, 100, 0));
        Assert.AreEqual(5, Inventory.Count(mage, "use", CraData.PieceAnguish));

        // 5x Piece of Anguish -> Royal Dunwitch Hat 1003798 (with default Epic potential + 4 flames).
        var rng = new Random(42);
        Assert.IsTrue(CraData.TryExchangePiece(mage, CraData.PieceAnguish, 1003798, defs, rng, out _));
        Assert.AreEqual(0, Inventory.Count(mage, "use", CraData.PieceAnguish));
        var hat = mage.GearBag!.Single(p => p?.ItemId == 1003798)!;
        Assert.AreEqual(PotentialGrade.Epic, hat.Enhance?.Grade);
        Assert.AreEqual(3, hat.Enhance?.Potential.Count);
        Assert.AreEqual(4, hat.Enhance?.Flame.Count);

        // 14x Piece of Destruction is short of 15.
        Assert.IsFalse(CraData.TryExchangePiece(mage, CraData.PieceDestruction, 1372177, defs, rng, out string err));
        Assert.IsTrue(err.Contains("15"));
        Inventory.Add(mage, "use", CraData.PieceDestruction, 1);
        Assert.IsTrue(CraData.TryExchangePiece(mage, CraData.PieceDestruction, 1382208, defs, rng, out _));
        Assert.IsTrue(mage.GearBag!.Any(p => p?.ItemId == 1382208));

        // Non-magician gets plain dummy placeholder 1302312.
        var nonMage = new CharaSlot { Job = 112, GearBag = new List<EquipPiece?>() };
        Inventory.Ensure(nonMage);
        Inventory.Add(nonMage, "use", CraData.PieceDestruction, 15);
        CollectionAssert.AreEqual(new[] { CraData.DummyWeaponId }, CraData.PieceRewards(CraData.PieceDestruction, nonMage.Job));
        Assert.IsTrue(CraData.TryExchangePiece(nonMage, CraData.PieceDestruction, CraData.DummyWeaponId, defs, rng, out _));
        Assert.IsNull(nonMage.GearBag!.Single(p => p?.ItemId == CraData.DummyWeaponId)!.Enhance);
    }

    [TestMethod]
    public void Set248_ExportedJsonAndModifiers_Grant30PctBossDamage()
    {
        string setDir = Path.Combine(RepoRoot(), "assets", "set");
        foreach (int id in new[] { 247, 248, 249, 250, 251 })
            Assert.IsTrue(File.Exists(Path.Combine(setDir, $"{id}.json")), $"missing set/{id}.json (rerun cra export)");

        var set248 = JsonSerializer.Deserialize<SetData>(File.ReadAllText(Path.Combine(setDir, "248.json")))!;
        var sets = new Dictionary<int, SetData> { [248] = set248 };
        int[] worn = { 1003798, 1042255, 1062166, 1372177 };
        Assert.AreEqual(4, SetRules.WornCount(set248, worn));

        var mods = SetRules.Modifiers(sets, worn).ToList();
        Assert.AreEqual(20, mods.Where(m => m.Key == StatKey.INT && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(20, mods.Where(m => m.Key == StatKey.LUK && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(1000, mods.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(1000, mods.Where(m => m.Key == StatKey.MAX_MP && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(50, mods.Where(m => m.Key == StatKey.MATT && m.Type == StatValueType.FLAT).Sum(m => m.Value));
        Assert.AreEqual(10, mods.Where(m => m.Key == StatKey.MAX_HP && m.Type == StatValueType.PERCENT).Sum(m => m.Value));
        Assert.AreEqual(10, mods.Where(m => m.Key == StatKey.MAX_MP && m.Type == StatValueType.PERCENT).Sum(m => m.Value));
        Assert.AreEqual(30, mods.Where(m => m.Key == StatKey.BOSS_PCT && m.Type == StatValueType.FLAT).Sum(m => m.Value),
            "Set 248 4-set Option 30602 lv.15 must grant +30% Boss Damage");
    }
}
