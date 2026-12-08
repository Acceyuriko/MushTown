namespace MushTown.Tests;

using MushTown.Server;
using MushTown.Shared;

// T-20261114000522: the Arcane Equipment window's rules. The gold and the symbol counts of one upgrade, the six slots with
// one symbol per area, the level riding on the symbol, and the save that keeps both. The upgrade is the client's: nothing
// goes over the net, so a click pays once and no answer can pay again.
[TestClass]
public class ArcaneEquipTests
{
    private static CharaSlot NewChara() => new() { Level = 200, Hp = 1000, Mp = 1000, Mesos = 1_000_000_000 };

    // The gold of one upgrade: 10,000 x floor((area coefficient + 0.1 x level) x the symbols that level takes).
    [TestMethod]
    public void Meso_IsTheAreaCoefficientAndTheLevel()
    {
        Assert.AreEqual(970_000, ArcaneSymbol.Meso(0, 1));        // Vanishing Journey, 1 -> 2: 12 symbols
        Assert.AreEqual(2_170_000, ArcaneSymbol.Meso(5, 1));      // Esfera: coefficient 18
        Assert.AreEqual(36_820_000, ArcaneSymbol.Meso(0, 19));    // 99 x 372 / 10 = 3682 (the fraction is dropped)
        Assert.AreEqual(5_220_000, ArcaneSymbol.Meso(0, 7));      // 87 x 60 / 10 = 522
    }

    // Level 1 to 20 in Vanishing Journey: 2,679 symbols and 252,470,000 mesos (the ticket's acceptance numbers).
    [TestMethod]
    public void OneToTwenty_Costs2679SymbolsAnd252470000Mesos()
    {
        int symbols = 0;
        long gold = 0;
        for (int level = 1; level < ArcaneSymbol.MaxLevel; level++)
        {
            symbols += ArcaneSymbol.NextLevelCost(level);
            gold += ArcaneSymbol.Meso(0, level);
        }
        Assert.AreEqual(2_679, symbols);
        Assert.AreEqual(252_470_000, gold);
    }

    // What the ENHANCE button asks: a symbol in the slot, below the cap, the bag holding the symbols the next level takes and
    // the purse the mesos it costs (1 -> 2 takes 12 symbols and 970,000 in Vanishing Journey).
    [TestMethod]
    public void CanUpgrade_NeedsASymbolUnderTheCap_TheSymbolsAndTheMesos()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712001, 12);
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // the slot is empty
        Assert.IsTrue(ArcaneLoadout.Equip(chara, 1712001)); // 11 left in the bag
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0));
        Inventory.Add(chara, "use", 1712001, 1);
        Assert.IsTrue(ArcaneLoadout.CanUpgrade(chara, 0));
        chara.Mesos = 969_999;
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // the purse is short
        chara.Mesos = 970_000;
        Assert.IsTrue(ArcaneLoadout.CanUpgrade(chara, 0));
        ArcaneLoadout.InSlot(chara, 0)!.Level = ArcaneSymbol.MaxLevel;
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // level 20 is the cap
    }

    // A fresh symbol comes out of the bag at level 1 and fills its area's slot; the same area never takes a second one.
    [TestMethod]
    public void Equip_FillsTheSlot_OnePerArea()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712001, 2);
        Assert.IsTrue(ArcaneLoadout.Equip(chara, 1712001));
        Assert.AreEqual(1, Inventory.Count(chara, "use", 1712001));
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Level);
        Assert.IsNull(ArcaneLoadout.InSlot(chara, 1)); // the other areas are empty
        Assert.IsFalse(ArcaneLoadout.Equip(chara, 1712001)); // the slot already holds one
        Assert.AreEqual(1, Inventory.Count(chara, "use", 1712001));
    }

    // An item that is no symbol has no area: it stays in the bag and no entry is made.
    [TestMethod]
    public void Equip_RefusesAnItemThatIsNoSymbol()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712000, 3); // the temporary 5th job symbol
        Assert.IsFalse(ArcaneLoadout.Equip(chara, 1712000));
        Assert.AreEqual(3, Inventory.Count(chara, "use", 1712000));
        Assert.AreEqual(0, ArcaneLoadout.Owned(chara).Count);
    }

    // One upgrade: the symbol takes the new level, and the bag and the purse pay what the old one costs (level 2 -> 3 takes
    // 15 symbols and 1,230,000 mesos: 82 x 15 / 10 = 123).
    [TestMethod]
    public void ApplyUpgrade_PaysTheSymbolsAndTheMesos()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712001, 17);
        Assert.IsTrue(ArcaneLoadout.Equip(chara, 1712001)); // 16 left in the bag
        ArcaneLoadout.InSlot(chara, 0)!.Level = 2;
        Assert.AreEqual(16, ArcaneLoadout.BagCount(chara, 0));

        ArcaneLoadout.ApplyUpgrade(chara, 0);

        Assert.AreEqual(3, ArcaneLoadout.InSlot(chara, 0)!.Level);
        Assert.AreEqual(1, ArcaneLoadout.BagCount(chara, 0));
        Assert.AreEqual(1_000_000_000 - 1_230_000, chara.Mesos);
    }

    // Two clicks in a row are two upgrades, each paid for: 1 -> 2 and then 2 -> 3 (the case an answer in flight used to
    // double-charge, which no longer exists).
    [TestMethod]
    public void ApplyUpgrade_Twice_TakesTwoLevelsAndPaysTwice()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712001, 1 + 12 + 15);
        Assert.IsTrue(ArcaneLoadout.Equip(chara, 1712001));
        Assert.AreEqual(27, ArcaneLoadout.BagCount(chara, 0));

        ArcaneLoadout.ApplyUpgrade(chara, 0); // 12 symbols and 970,000
        ArcaneLoadout.ApplyUpgrade(chara, 0); // 15 symbols and 1,230,000

        Assert.AreEqual(3, ArcaneLoadout.InSlot(chara, 0)!.Level);
        Assert.AreEqual(0, ArcaneLoadout.BagCount(chara, 0));
        Assert.AreEqual(1_000_000_000 - 970_000 - 1_230_000, chara.Mesos);
    }

    // The in-game way in: a double click on a symbol in the USE bag puts it in its slot (HandAct.SymbolWorn, which the client
    // turns into a save and a new ARC), and a second one on the same area does nothing because the slot is taken.
    [TestMethod]
    public void DoubleClickInTheBag_EquipsTheSymbol()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712001, 2);
        var defs = new Dictionary<int, ItemData> { [1712001] = new() { ItemId = 1712001, Arc = 30, Image = "item/1712001.png" } };
        var hand = new CarryHand();
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "use", 1712001, defs, 1000, 1000, 0, 0));
        Assert.AreEqual(HandAct.SymbolWorn, hand.Click(chara, "use", 1712001, defs, 1000, 1000, 100, 0));
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Level);
        Assert.AreEqual(1, Inventory.Count(chara, "use", 1712001));

        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "use", 1712001, defs, 1000, 1000, 1000, 0));
        Assert.AreEqual(HandAct.None, hand.Click(chara, "use", 1712001, defs, 1000, 1000, 1100, 0));
        Assert.AreEqual(1, Inventory.Count(chara, "use", 1712001)); // the second symbol stays in the bag
    }

    // The stat panel adds the symbols of every area.
    [TestMethod]
    public void SymbolStats_AddTheSymbolsOfEveryArea()
    {
        var job = StatTables.Job(StatTables.FirePoisonMage);
        var symbols = new List<ArcaneSymbolSlot>
        {
            new() { ItemId = 1712001, Level = 2 },
            new() { ItemId = 1712002, Level = 5 },
        };
        var stats = StatAggregator.Aggregate(SymbolStats.Modifiers(symbols, job));
        Assert.AreEqual(ArcaneSymbol.Arc(2) + ArcaneSymbol.Arc(5), stats.IntValue(StatKey.ARCANE_POWER));
        Assert.AreEqual(ArcaneSymbol.MainStat(2) + ArcaneSymbol.MainStat(5), stats.IntValue(job.Main));
    }

    // The save keeps each symbol's item and level (the acceptance's fifth line).
    [TestMethod]
    public void SaveLoad_RoundTripsTheSymbols()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-symbols-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            ArcaneLoadout.Owned(chara).Add(new ArcaneSymbolSlot { ItemId = 1712001, Level = 8 });
            ArcaneLoadout.Owned(chara).Add(new ArcaneSymbolSlot { ItemId = 1712004, Level = 20 });

            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;

            Assert.AreEqual(8, ArcaneLoadout.InSlot(loaded, 0)!.Level);
            Assert.AreEqual(1712004, ArcaneLoadout.InSlot(loaded, 3)!.ItemId);
            Assert.AreEqual(20, ArcaneLoadout.InSlot(loaded, 3)!.Level);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The acceptance case end to end: Vanishing Journey's barrier map asks for ARC 30, one level 1 symbol gives exactly 30,
    // and the same hit stops being cut (with no symbol it keeps the 10% floor). These are the numbers the stat panel shows
    // and the Build carries, so equipping one symbol is enough to see the change in the game.
    [TestMethod]
    public void OneLevelOneSymbol_LiftsTheBarrierOf450001010()
    {
        string file = Path.Combine(Root, "assets", "maps", "450001010.json");
        if (!File.Exists(file))
        {
            Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- export)");
            return;
        }
        var map = ServerAssets.LoadJson<MapData>(file);
        Assert.AreEqual(30, map.Info.BarrierArc);
        var job = StatTables.Job(StatTables.FirePoisonMage);
        var one = new[] { new ArcaneSymbolSlot { ItemId = 1712001, Level = 1 } };
        int ArcOf(IReadOnlyList<ArcaneSymbolSlot> symbols) =>
            (int)StatAggregator.Aggregate(SymbolStats.Modifiers(symbols, job)).IntValue(StatKey.ARCANE_POWER);
        Assert.AreEqual(0, ArcOf(Array.Empty<ArcaneSymbolSlot>()));
        Assert.AreEqual(30, ArcOf(one));
        Assert.AreEqual(0.1, DamageChain.MapMultiplier(map.Info.BarrierArc, ArcOf(Array.Empty<ArcaneSymbolSlot>())), 1e-9);
        Assert.AreEqual(1.0, DamageChain.MapMultiplier(map.Info.BarrierArc, ArcOf(one)), 1e-9);
    }

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
}
