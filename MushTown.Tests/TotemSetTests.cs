using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The Red Beryl Totem Set (T-20261208121126), read from the exported assets (assets/set/1116.json, assets/item/1202326..28.json; run the export first):
// the WZ SetItemInfo.img/1116 has completeCount 3 and one tier, Effect/3 = incPAD 15 + incMAD 15 (no 2 piece tier). Each totem is a part of its own (the three
// totem slots take one piece each). Each totem also gives incARC 20 and incAUT 10, which go to Arcane Power and Sacred Power.
[TestClass]
public sealed class TotemSetTests
{
    private static readonly int[] Totems = { ItemData.StarterTotem1, ItemData.StarterTotem2, ItemData.StarterTotem3 };
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static T Load<T>(params string[] path)
    {
        string file = Path.Combine(new[] { Root, "assets" }.Concat(path).ToArray());
        if (!File.Exists(file)) Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        return JsonSerializer.Deserialize<T>(File.ReadAllText(file))!;
    }

    // Read for each test (a missing export makes the test inconclusive, not a type failure).
    private SetData Beryl = null!;
    private Dictionary<int, ItemData> Defs = null!;
    private Dictionary<int, SetData> Sets = null!;

    [TestInitialize]
    public void LoadAssets()
    {
        Beryl = Load<SetData>("set", "1116.json");
        Defs = Totems.ToDictionary(id => id, id => Load<ItemData>("item", id + ".json"));
        Sets = new() { [1116] = Beryl };
    }

    private StatSnapshot Worn(params int[] ids)
    {
        var chara = new CharaSlot();
        chara.Gear = ids.Select(id => chara.NewPlainPiece(id)).ToList();
        EquipSlots.SeatTotems(chara.Gear);
        return StatAggregator.Aggregate(WornGear.Modifiers(chara.Gear, Defs, Sets));
    }

    // The export: three parts, one per totem (not merged into one choose-one part), and one tier of three pieces with the two WZ lines.
    [TestMethod]
    public void RedBerylSet_IsThreeTotemParts_AndOnlyTheThreePieceTier()
    {
        Assert.AreEqual("Red Beryl Totem Set", Beryl.Name);
        Assert.AreEqual(3, Beryl.Parts.Count);
        CollectionAssert.AreEqual(Totems, Beryl.Parts.Select(p => p.Ids.Single()).ToArray());
        Assert.IsTrue(Beryl.Parts.All(p => p.Slot == "To" && p.Label == "Totem" && p.Name != ""));
        var tier = Beryl.Tiers.Single();
        Assert.AreEqual(3, tier.Count);
        CollectionAssert.AreEqual(new[] { ("incPAD", 15), ("incMAD", 15) }, tier.Effects.Select(e => (e.Key, e.Value)).ToArray());
        foreach (int id in Totems) Assert.AreEqual(1116, Defs[id].SetId, "the totem names its set");
    }

    // Three totems light the 3 piece tier once: Attack and Magic Attack +15 over the totems' own numbers; two totems light nothing.
    [TestMethod]
    public void ThreeTotems_TriggerEffect3Once_TwoTrigger_Nothing()
    {
        var mods = SetRules.Modifiers(Sets, Totems).ToList();
        Assert.AreEqual(2, mods.Count, "one tier, two lines, once");
        var three = Worn(Totems);
        Assert.AreEqual(3 * 15 + 15, three.Value(StatKey.ATT), "the totems' own PAD 3 x 15 (every piece's attack is summed) and the set's incPAD 15");
        Assert.AreEqual(3 * 15 + 15, three.Value(StatKey.MATT), "the totems' own MAD 3 x 15 and the set's 15");

        foreach (var two in new[] { Totems.Take(2), Totems.Skip(1) })
        {
            var s = Worn(two.ToArray());
            Assert.AreEqual(2 * 15, s.Value(StatKey.ATT), "the two totems' own PAD, no set");
            Assert.AreEqual(2 * 15, s.Value(StatKey.MATT));
            Assert.AreEqual(0, SetRules.Modifiers(Sets, two.ToList()).Count());
        }
        Assert.AreEqual(1, SetRules.WornCount(Beryl, new List<int> { Totems[0], Totems[0] }), "the same totem twice is one piece");
    }

    // incARC / incAUT are on the item, sum over the worn totems into the two keys the stat panel reads, and leave with the piece.
    [TestMethod]
    public void ArcAndAut_AreInTheAggregator()
    {
        foreach (int id in Totems)
        {
            Assert.AreEqual(20, Defs[id].Arc);
            Assert.AreEqual(10, Defs[id].Aut);
        }
        var three = Worn(Totems);
        Assert.AreEqual(60, three.Value(StatKey.ARCANE_POWER));
        Assert.AreEqual(30, three.Value(StatKey.SACRED_POWER));
        Assert.AreEqual(40, Worn(Totems.Take(2).ToArray()).Value(StatKey.ARCANE_POWER));
        Assert.AreEqual(0, Worn().Value(StatKey.ARCANE_POWER));
        Assert.AreEqual(0, Worn().Value(StatKey.SACRED_POWER));
        Assert.IsTrue(three.Modifiers.Where(m => m.Key is StatKey.ARCANE_POWER or StatKey.SACRED_POWER).All(m => m.Source == StatSource.Equipment));
    }

    // The totems' ARC shows in the panel and counts in the combat (the user decided, T-20261211095050): the Arcane Force a new character has on the ARC 30 map 450001010 is the
    // symbol's 30 (100%, x1.0) without the totems and 90 (300%, x1.5) with them. The combat reads the whole ARCANE_POWER (GameCombat.PlayerArc, GameStats.CurrentBuild).
    [TestMethod]
    public void TotemArc_ShowsInThePanel_AndInTheCombat()
    {
        string mapFile = Path.Combine(Root, "assets", "maps", "450001010.json");
        if (!File.Exists(mapFile)) Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
        var map = ServerAssets.LoadJson<MapData>(mapFile);
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        var job = StatTables.Job(StatTables.FirePoisonMage);
        StatSnapshot Stats(int totems)
        {
            var gear = new List<EquipPiece>();
            foreach (int id in Totems.Take(totems)) gear.Add(chara.NewPlainPiece(id));
            EquipSlots.SeatTotems(gear);
            return StatAggregator.Aggregate(SymbolStats.Modifiers(ArcaneLoadout.Owned(chara), job).Concat(WornGear.Modifiers(gear, Defs, Sets)));
        }
        var bare = Stats(0);
        var dressed = Stats(3);
        Assert.AreEqual(30, bare.IntValue(StatKey.ARCANE_POWER), "the new character's symbol");
        Assert.AreEqual(90, dressed.IntValue(StatKey.ARCANE_POWER), "the panel adds the totems' 60");
        Assert.AreEqual(30, map.Info.BarrierArc);
        Assert.AreEqual(1.0, DamageChain.MapMultiplier(map.Info.BarrierArc, (int)bare.IntValue(StatKey.ARCANE_POWER)), 1e-9, "the symbol alone: 100%");
        Assert.AreEqual(1.5, DamageChain.MapMultiplier(map.Info.BarrierArc, (int)dressed.IntValue(StatKey.ARCANE_POWER)), 1e-9, "with the three totems: 300%");
    }

    // The 8th Magician Set is as it was: six parts, the weapon part still a choose-one part of many ids, the six tiers.
    [TestMethod]
    public void MagicianSet_IsUnchanged()
    {
        var set = Load<SetData>("set", "448.json");
        Assert.AreEqual(6, set.Parts.Count);
        CollectionAssert.AreEqual(new[] { "Cp", "MaPn", "So", "Gv", "Wp", "Sr" }, set.Parts.Select(p => p.Slot).ToArray());
        Assert.IsTrue(set.Parts.Single(p => p.Slot == "Wp").Ids.Count > 1);
        Assert.IsTrue(set.Parts.Where(p => p.Slot != "Wp").All(p => p.Ids.Count == 1));
        CollectionAssert.AreEqual(new[] { 2, 3, 4, 5, 6 }, set.Tiers.Select(t => t.Count).ToArray());
    }
}
