namespace MushTown.Tests;

using MushTown.Server;
using MushTown.Shared;

// T-20261208224304: the Arcane Symbols' exp. A symbol picked up off the ground goes straight into its area's slot (never into
// the bag), each further one adds a point of exp, a full bar offers the ENHANCE button, and the upgrade pays mesos from the
// purse and spends the exp of that level (what passed it stays). The upgrade is the client's: nothing goes over the net, so a
// click pays once.
[TestClass]
public class ArcaneEquipTests
{
    private static CharaSlot NewChara() => new() { Level = 200, Hp = 1000, Mp = 1000, Mesos = 1_000_000_000 };

    // The gold of one upgrade: 10,000 x floor((area coefficient + 0.1 x level) x the exp that level takes / 10).
    [TestMethod]
    public void Meso_IsTheAreaCoefficientAndTheLevel()
    {
        Assert.AreEqual(970_000, ArcaneSymbol.Meso(0, 1));        // Vanishing Journey, 1 -> 2: 12 exp
        Assert.AreEqual(2_170_000, ArcaneSymbol.Meso(5, 1));      // Esfera: coefficient 18
        Assert.AreEqual(36_820_000, ArcaneSymbol.Meso(0, 19));    // 99 x 372 / 10 = 3682 (the fraction is dropped)
        Assert.AreEqual(5_220_000, ArcaneSymbol.Meso(0, 7));      // 87 x 60 / 10 = 522
    }

    // Level 1 to 20 in Vanishing Journey: 2,679 exp and 252,470,000 mesos (the acceptance numbers of the previous ticket).
    [TestMethod]
    public void OneToTwenty_Takes2679ExpAnd252470000Mesos()
    {
        int exp = 0;
        long gold = 0;
        for (int level = 1; level < ArcaneSymbol.MaxLevel; level++)
        {
            exp += ArcaneSymbol.NextLevelCost(level);
            gold += ArcaneSymbol.Meso(0, level);
        }
        Assert.AreEqual(2_679, exp);
        Assert.AreEqual(252_470_000, gold);
    }

    // The first symbol of an area fills the slot at level 1 with no exp; the other areas stay empty. An item that is no
    // symbol is refused and makes no entry (it belongs in the bag).
    [TestMethod]
    public void Gain_PutsTheFirstSymbolInItsSlot_AndRefusesWhatIsNoSymbol()
    {
        var chara = NewChara();
        Assert.IsTrue(ArcaneLoadout.Gain(chara, 1712001));
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Level);
        Assert.AreEqual(0, ArcaneLoadout.InSlot(chara, 0)!.Exp);
        Assert.IsNull(ArcaneLoadout.InSlot(chara, 1));

        Assert.IsFalse(ArcaneLoadout.Gain(chara, 1712000)); // the temporary 5th job symbol
        Assert.AreEqual(1, ArcaneLoadout.Owned(chara).Count);
    }

    // Each further symbol of the area adds one point of exp, and the exp of a level may pass what that level takes: the extra
    // stays for the level after (level 1 takes 12).
    [TestMethod]
    public void Gain_AddsOneExp_AndMayPassWhatTheLevelTakes()
    {
        var chara = NewChara();
        ArcaneLoadout.Gain(chara, 1712001); // the slot is filled first: a pickup that fills it earns no exp
        for (int i = 0; i < 12; i++) ArcaneLoadout.Gain(chara, 1712001);
        Assert.AreEqual(12, ArcaneLoadout.InSlot(chara, 0)!.Exp);
        Assert.IsTrue(ArcaneLoadout.Gain(chara, 1712001));
        Assert.AreEqual(13, ArcaneLoadout.InSlot(chara, 0)!.Exp); // the bar is full, the pickup still counts
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Level); // a pickup never levels the symbol up by itself
    }

    // A level 20 symbol is taken off the ground all the same (it is a symbol, so it must not land in the bag) and has no room
    // for exp.
    [TestMethod]
    public void Gain_OnALevelTwentySymbol_AddsNoExp()
    {
        var chara = NewChara();
        ArcaneLoadout.Gain(chara, 1712001);
        ArcaneLoadout.InSlot(chara, 0)!.Level = ArcaneSymbol.MaxLevel;
        Assert.IsTrue(ArcaneLoadout.Gain(chara, 1712001));
        Assert.AreEqual(0, ArcaneLoadout.InSlot(chara, 0)!.Exp);
        Assert.AreEqual(ArcaneSymbol.MaxLevel, ArcaneLoadout.InSlot(chara, 0)!.Level);
    }

    // What the ENHANCE button asks: a symbol in the slot, its exp full, and the purse holding the mesos (1 -> 2 costs 970,000
    // in Vanishing Journey).
    [TestMethod]
    public void CanUpgrade_NeedsFullExpAndTheMesos()
    {
        var chara = NewChara();
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // the slot is empty
        ArcaneLoadout.Gain(chara, 1712001);
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // no exp yet
        ArcaneLoadout.InSlot(chara, 0)!.Exp = ArcaneSymbol.NextLevelCost(1) - 1;
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0));
        ArcaneLoadout.InSlot(chara, 0)!.Exp = ArcaneSymbol.NextLevelCost(1);
        Assert.IsTrue(ArcaneLoadout.CanUpgrade(chara, 0));
        chara.Mesos = 969_999;
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // the purse is short
        chara.Mesos = 970_000;
        Assert.IsTrue(ArcaneLoadout.CanUpgrade(chara, 0));
        ArcaneLoadout.InSlot(chara, 0)!.Level = ArcaneSymbol.MaxLevel;
        Assert.IsFalse(ArcaneLoadout.CanUpgrade(chara, 0)); // level 20 is the cap
    }

    // One upgrade: the symbol takes the next level, the exp of that level is spent, and the purse pays what the old level costs
    // (level 2 -> 3 is 1,230,000 mesos).
    [TestMethod]
    public void ApplyUpgrade_TakesTheLevel_SpendsTheExp_AndPays()
    {
        var chara = NewChara();
        ArcaneLoadout.Gain(chara, 1712001);
        var symbol = ArcaneLoadout.InSlot(chara, 0)!;
        symbol.Level = 2;
        symbol.Exp = ArcaneSymbol.NextLevelCost(2);

        ArcaneLoadout.ApplyUpgrade(chara, 0);

        Assert.AreEqual(3, symbol.Level);
        Assert.AreEqual(0, symbol.Exp);
        Assert.AreEqual(1_000_000_000 - 1_230_000, chara.Mesos);
    }

    // Only the exp the level took is spent: what passed it stays for the level after (level 1 takes 12, so 3 of the 15 stay).
    [TestMethod]
    public void ApplyUpgrade_KeepsTheExpPastWhatTheLevelTook()
    {
        var chara = NewChara();
        ArcaneLoadout.Gain(chara, 1712001);
        var symbol = ArcaneLoadout.InSlot(chara, 0)!;
        symbol.Exp = ArcaneSymbol.NextLevelCost(1) + 3;

        ArcaneLoadout.ApplyUpgrade(chara, 0);

        Assert.AreEqual(2, symbol.Level);
        Assert.AreEqual(3, symbol.Exp);
        Assert.IsFalse(ArcaneLoadout.ExpFull(symbol)); // 3 of the 15 level 2 takes
    }

    // Two upgrades in a row are two levels, each paid for: 1 -> 2 (970,000) and 2 -> 3 (1,230,000).
    [TestMethod]
    public void ApplyUpgrade_Twice_TakesTwoLevelsAndPaysTwice()
    {
        var chara = NewChara();
        ArcaneLoadout.Gain(chara, 1712001);
        var symbol = ArcaneLoadout.InSlot(chara, 0)!;
        symbol.Exp = ArcaneSymbol.NextLevelCost(1);

        ArcaneLoadout.ApplyUpgrade(chara, 0);
        symbol.Exp = ArcaneSymbol.NextLevelCost(2);
        ArcaneLoadout.ApplyUpgrade(chara, 0);

        Assert.AreEqual(3, symbol.Level);
        Assert.AreEqual(0, symbol.Exp);
        Assert.AreEqual(1_000_000_000 - 970_000 - 1_230_000, chara.Mesos);
    }

    // A symbol can no longer be put on by hand: one that sits in an old save's bag drinks nothing and adds no entry.
    [TestMethod]
    public void DoubleClickInTheBag_DoesNothing()
    {
        var chara = NewChara();
        Inventory.Add(chara, "use", 1712001, 2);
        var defs = new Dictionary<int, ItemData> { [1712001] = new() { ItemId = 1712001, Arc = 30, Image = "item/1712001.png" } };
        var hand = new CarryHand();
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "use", 1712001, defs, 1000, 1000, 0, 0));
        Assert.AreEqual(HandAct.None, hand.Click(chara, "use", 1712001, defs, 1000, 1000, 100, 0));
        Assert.IsNull(ArcaneLoadout.InSlot(chara, 0)); // no slot was made
        Assert.AreEqual(2, Inventory.Count(chara, "use", 1712001)); // nothing was drunk or moved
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

    // A new character starts with one level 1 Vanishing Journey symbol in its slot: ARC 30 and 300 main stat, the numbers the
    // stat panel shows and the ARC 30 barrier of the first mob map reads (T-20261114000926).
    [TestMethod]
    public void NewChara_StartsWithOneLevelOneSymbol()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        Assert.AreEqual(1, ArcaneLoadout.Owned(chara).Count);
        var symbol = ArcaneLoadout.InSlot(chara, 0)!;
        Assert.AreEqual(ArcaneSymbol.ItemIds[0], symbol.ItemId);
        Assert.AreEqual(1, symbol.Level);
        Assert.AreEqual(0, symbol.Exp);
        Assert.IsNull(ArcaneLoadout.InSlot(chara, 1)); // the other five areas start empty

        var job = StatTables.Job(StatTables.FirePoisonMage);
        var stats = StatAggregator.Aggregate(SymbolStats.Modifiers(ArcaneLoadout.Owned(chara), job));
        Assert.AreEqual(30, stats.IntValue(StatKey.ARCANE_POWER));
        Assert.AreEqual(300, stats.IntValue(job.Main));
    }

    // The save keeps each symbol's item, level and exp.
    [TestMethod]
    public void SaveLoad_RoundTripsTheSymbols()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-symbols-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            var starter = ArcaneLoadout.InSlot(chara, 0)!; // the level 1 Vanishing Journey of the starter kit
            starter.Level = 8;
            starter.Exp = 41;
            ArcaneLoadout.Owned(chara).Add(new ArcaneSymbolSlot { ItemId = 1712004, Level = 20 });

            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;

            Assert.AreEqual(8, ArcaneLoadout.InSlot(loaded, 0)!.Level);
            Assert.AreEqual(41, ArcaneLoadout.InSlot(loaded, 0)!.Exp);
            Assert.AreEqual(1712004, ArcaneLoadout.InSlot(loaded, 3)!.ItemId);
            Assert.AreEqual(20, ArcaneLoadout.InSlot(loaded, 3)!.Level);
            Assert.AreEqual(0, ArcaneLoadout.InSlot(loaded, 3)!.Exp);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The acceptance case end to end: Vanishing Journey's barrier map asks for ARC 30, one level 1 symbol gives exactly 30,
    // and the same hit stops being cut (with no symbol it keeps the 10% floor). These are the numbers the stat panel shows
    // and the Build carries, so one symbol picked up is enough to see the change in the game.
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
