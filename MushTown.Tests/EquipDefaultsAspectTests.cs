using System.Text.Json;
using System.Text.RegularExpressions;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class EquipDefaultsAspectTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return d.FullName;
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static Dictionary<int, ItemData> LoadItems(string root, params int[] ids)
    {
        var dict = new Dictionary<int, ItemData>();
        foreach (int id in ids)
        {
            string path = Path.Combine(root, "assets", "item", $"{id}.json");
            if (File.Exists(path)) dict[id] = JsonSerializer.Deserialize<ItemData>(File.ReadAllText(path))!;
        }
        return dict;
    }

    [TestMethod]
    public void EquipDefaults_IndependentPotentialAndFlame_NoFixedPotentialException()
    {
        string root = RepoRoot();
        var defs = LoadItems(root, 1162000, 1142922, 1103725);
        var chara = new CharaSlot { Job = StatTables.FirePoisonMage, GearBag = new List<EquipPiece?>() };
        var rng = new Random(7);

        // Pocket slot (Po): NO potential, YES 4 flame lines (was silently killed by early !Potential.CanRoll return!).
        var pocket = chara.NewPiece(1162000, defs, rng);
        Assert.IsNotNull(pocket.Enhance, "pocket item must receive default flames even without potential");
        Assert.AreEqual(PotentialGrade.None, pocket.Enhance!.Grade);
        Assert.AreEqual(0, pocket.Enhance.Potential.Count);
        Assert.AreEqual(4, pocket.Enhance.Flame.Count);

        // Medal slot (Me): neither potential nor flame.
        var medal = chara.NewPiece(1142922, defs, rng);
        Assert.IsNull(medal.Enhance);

        // Cash item: neither potential nor flame.
        var cashDef = new ItemData { ItemId = 1009999, Slot = "Cp", Cash = true, ReqLevel = 140 };
        defs[cashDef.ItemId] = cashDef;
        Assert.IsNull(chara.NewPiece(cashDef.ItemId, defs, rng).Enhance);

        // FixedPotential (1103725 Challenger Cape): user 2026-12-28 decided NO special case — gets Epic potential AND can be rerolled.
        if (defs.TryGetValue(1103725, out var fixedDef))
        {
            Assert.IsTrue(Potential.CanRoll(fixedDef));
            Assert.IsTrue(Potential.CanReroll(fixedDef));
            var fixedPiece = chara.NewPiece(1103725, defs, rng);
            Assert.AreEqual(PotentialGrade.Epic, fixedPiece.Enhance?.Grade);
            Assert.AreEqual(3, fixedPiece.Enhance?.Potential.Count);
        }
    }

    [TestMethod]
    public void InventoryAdd_EquipWithoutDefsOrRng_FailsLoud_AndWirePlainStaysPlain()
    {
        var chara = new CharaSlot { GearBag = new List<EquipPiece?>() };
        Inventory.Ensure(chara);
        Assert.ThrowsException<ArgumentNullException>(() => Inventory.Add(chara, "equip", 1003798, 1));
        Assert.ThrowsException<ArgumentNullException>(() => Inventory.Add(chara, "equip", 1003798, 1, new Dictionary<int, ItemData>(), null));
        Assert.ThrowsException<ArgumentNullException>(() => Inventory.Add(chara, "equip", 1003798, 1, null, new Random(1)));

        // Taking in a plain wire piece (Uid==0, Enhance==null) must stay plain.
        var wirePlain = new EquipPiece { Uid = 0, ItemId = 1003798, Enhance = null };
        Assert.IsTrue(Inventory.TakeIn(chara, "equip", 1003798, 1, wirePlain));
        Assert.IsNull(chara.GearBag!.Single(p => p?.ItemId == 1003798)!.Enhance);
    }

    [TestMethod]
    public void PieceExchange_GrantsEpicPotentialAnd4Flames_DummyRemainsPlain()
    {
        string root = RepoRoot();
        var defs = LoadItems(root, 1003798, 1372177, 1003173, 1382104, CraData.DummyWeaponId);
        var rng = new Random(123);

        var mage = new CharaSlot { Job = StatTables.FirePoisonMage, GearBag = new List<EquipPiece?>() };
        Inventory.Ensure(mage);
        Inventory.Add(mage, "use", CraData.PieceAnguish, 5);
        Inventory.Add(mage, "use", CygnusData.PieceRuin, 15);
        Assert.IsTrue(CraData.TryExchangePiece(mage, CraData.PieceAnguish, 1003798, defs, rng, out _));
        Assert.IsTrue(CraData.TryExchangePiece(mage, CygnusData.PieceRuin, 1382104, defs, rng, out _));

        foreach (int id in new[] { 1003798, 1382104 })
        {
            var p = mage.GearBag!.Single(x => x?.ItemId == id)!;
            Assert.IsNotNull(p.Enhance, $"exchanged {id} must have Enhance");
            Assert.AreEqual(PotentialGrade.Epic, p.Enhance!.Grade);
            Assert.AreEqual(3, p.Enhance.Potential.Count);
            Assert.AreEqual(4, p.Enhance.Flame.Count);
        }

        // Non-magician DummyWeaponId remains plain.
        var warrior = new CharaSlot { Job = 112, GearBag = new List<EquipPiece?>() };
        Inventory.Ensure(warrior);
        Inventory.Add(warrior, "use", CraData.PieceDestruction, 15);
        Assert.IsTrue(CraData.TryExchangePiece(warrior, CraData.PieceDestruction, CraData.DummyWeaponId, defs, rng, out _));
        Assert.IsNull(warrior.GearBag!.Single(x => x?.ItemId == CraData.DummyWeaponId)!.Enhance);
    }

    [TestMethod]
    public void SourceGuard_NoUnauthorizedRawEquipPieceOrNewPlainPieceInProductionCode()
    {
        string root = RepoRoot();
        var rawEquipAllow = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Saves.cs", "GameDrops.cs", "GameStats.cs", "HudEnhanceFx.cs",
        };
        var plainAllow = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Saves.cs", "Inventory.cs", "CraData.cs", "MedalCollection.cs",
            "GameBoss.cs", "GameHazards.cs", "HudInventory.cs",
        };

        foreach (string proj in new[] { "MushTown.Shared", "MushTown.Server", "MushTown.Client" })
        {
            foreach (string file in Directory.GetFiles(Path.Combine(root, proj), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                    file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
                if (name.Contains("Shot", StringComparison.OrdinalIgnoreCase)) continue;
                string text = File.ReadAllText(file);
                if (Regex.IsMatch(text, @"\bnew\s+EquipPiece\b"))
                    Assert.IsTrue(rawEquipAllow.Contains(name), $"unauthorized 'new EquipPiece' in {proj}/{name}");
                if (text.Contains("NewPlainPiece(", StringComparison.Ordinal))
                    Assert.IsTrue(plainAllow.Contains(name), $"unauthorized 'NewPlainPiece(' in {proj}/{name}");
            }
        }
    }
}
