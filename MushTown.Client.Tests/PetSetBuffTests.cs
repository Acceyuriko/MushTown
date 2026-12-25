using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The pet sets on the top right Buff bar (T-20261216115107): one icon for each set that has a pet out, no count and no time, by set id;
// the icon is the set skill of the set's current count, and the tip names the set and the totals (8 / 18 / 36).
[TestClass]
public sealed class PetSetBuffTests
{
    private const int DuskA = 5002197, DuskB = 5002198, DuskC = 5002199; // set 812
    private const int TimeA = 5002561, TimeB = 5002562; // set 940
    private const int FloraA = 5002665; // set 985

    private static MushTownGame Game(CharaSlot chara)
    {
        chara.PetSlots = Enumerable.Range(0, PetEquipment.Capacity).Select(_ => (CashPiece?)null).ToList();
        var game = TestGame.Loaded("pet-set-buff-tests.png", chara);
        try
        {
            string assets = TestGame.Get<string>(game, "_assetsDir");
            TestGame.Set(game, "_petSets", JsonSerializer.Deserialize<PetSetsData>(File.ReadAllText(Path.Combine(assets, "pet", "set", "sets.json")))!.Sets);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static void Pets(CharaSlot chara, params int[] ids)
    {
        for (int i = 0; i < PetEquipment.Capacity; i++)
            chara.PetSlots![i] = i < ids.Length ? new CashPiece { ItemId = ids[i], Uid = i + 1 } : null;
    }

    private static List<BuffCount> SetIcons(MushTownGame game) =>
        ((List<BuffCount>)TestGame.Call(game, "CountedIcons")!).Where(c => c.Icon.StartsWith("pet/set/", StringComparison.Ordinal)).ToList();

    private static SkillView? TipAt(MushTownGame game, int place) => (SkillView?)TestGame.Call(game, "BuffViewAt", place);

    [TestMethod]
    public void OneIconPerSet_TheTierAndTheTipFollowTheCountOfDifferentPets()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = Game(chara);
        Assert.AreEqual(0, SetIcons(game).Count, "no pet, no icon");

        (int[] pets, string icon, int bonus, int level)[] steps =
        {
            (new[] { DuskA }, "pet/set/80000643.png", 8, 1),
            (new[] { DuskA, DuskB }, "pet/set/80000644.png", 18, 2),
            (new[] { DuskA, DuskB, DuskC }, "pet/set/80000645.png", 36, 3),
            (new[] { DuskA, DuskB, DuskA }, "pet/set/80000644.png", 18, 2), // a repeated pet counts once
        };
        foreach (var step in steps)
        {
            Pets(chara, step.pets);
            var icons = SetIcons(game);
            Assert.AreEqual(1, icons.Count);
            Assert.AreEqual(step.icon, icons[0].Icon);
            Assert.AreEqual(0, icons[0].Layers, "no count over the icon");
            var tip = TipAt(game, 0)!;
            Assert.AreEqual("Lil Glowy Butterfly Set", tip.Name);
            Assert.AreEqual(step.icon, tip.Icon);
            Assert.AreEqual(3, tip.MaxLevel);
            Assert.AreEqual(step.level, tip.Level);
            Assert.AreEqual("Different pets of this set are summoned: Attack and Magic ATT go up.", tip.Desc.Single());
            Assert.AreEqual($"Attack Power: +{step.bonus}, Magic ATT: +{step.bonus}", tip.Effect.Single());
            Assert.IsTrue(File.Exists(Path.Combine(TestGame.Get<string>(game, "_assetsDir"), step.icon)), "the icon is exported");
        }
    }

    [TestMethod]
    public void TakingPetsOffOrBack_ChangesTheTierAndAtZeroTheIconGoes()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = Game(chara);
        Pets(chara, DuskA, DuskB, DuskC);
        Assert.AreEqual("pet/set/80000645.png", SetIcons(game).Single().Icon);
        chara.PetSlots![2] = null; // one pet taken back
        Assert.AreEqual("pet/set/80000644.png", SetIcons(game).Single().Icon);
        chara.PetSlots[1] = null;
        Assert.AreEqual("pet/set/80000643.png", SetIcons(game).Single().Icon);
        chara.PetSlots[0] = null;
        Assert.AreEqual(0, SetIcons(game).Count, "no pet, nothing on the bar");
        Assert.IsNull(TipAt(game, 0), "and no tip");
    }

    [TestMethod]
    public void SeveralSets_ShowOneIconEachBySetId_RightmostIsTheLastSet()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = Game(chara);
        Pets(chara, FloraA, DuskA, DuskB); // the boxes are not in set order
        var icons = SetIcons(game);
        CollectionAssert.AreEqual(new[] { "pet/set/80000644.png", "pet/set/80000806.png" }, icons.Select(i => i.Icon).ToList(), "812 (two pets) then 985 (one)");
        Assert.AreEqual("Lil Flora Set", TipAt(game, 0)!.Name, "the rightmost place holds the last icon");
        Assert.AreEqual("Lil Glowy Butterfly Set", TipAt(game, 1)!.Name);
        Assert.AreEqual("Attack Power: +8, Magic ATT: +8", TipAt(game, 0)!.Effect.Single());
        Assert.AreEqual("Attack Power: +18, Magic ATT: +18", TipAt(game, 1)!.Effect.Single());
        Assert.IsNull(TipAt(game, 2));

        Pets(chara, DuskA, TimeA, FloraA); // all three sets, one pet each
        CollectionAssert.AreEqual(new[] { "pet/set/80000643.png", "pet/set/80000773.png", "pet/set/80000806.png" }, SetIcons(game).Select(i => i.Icon).ToList());
        Assert.AreEqual("Lil Time Set", TipAt(game, 1)!.Name);

        Pets(chara, TimeA, TimeB, DuskA); // 940 reaches its second tier while 812 stays on its first
        CollectionAssert.AreEqual(new[] { "pet/set/80000643.png", "pet/set/80000774.png" }, SetIcons(game).Select(i => i.Icon).ToList());
    }

    [TestMethod]
    public void TheTipNumbersAreTheSetBonusThePanelGets_AndNothingElseOnTheBarChanges()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = Game(chara);
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        Pets(chara, DuskA, DuskB, TimeA);
        int fromTips = Enumerable.Range(0, 2).Sum(p => int.Parse(TipAt(game, p)!.Effect.Single().Split('+')[1].Split(',')[0]));
        Assert.AreEqual(PetSetRule.AttackBonus(chara, items), fromTips, "18 + 8 on the bar, the same as the sum the stats take");
        Assert.AreEqual(fromTips, PetStats.Total(chara, items).Att, "no pet equipment here, so the pet's Attack is the set bonus alone");
        Assert.IsTrue(PetStats.Modifiers(chara, items).All(m => m.Source == StatSource.Equipment), "the stats window stays an equipment source (not pink)");
    }

    [TestMethod]
    public void WearingAndTakingOffPetEquipment_DoesNotChangeTheSetIconOrItsTip()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = Game(chara);
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        Pets(chara, DuskA, DuskB);
        Inventory.Ensure(chara);
        string Look() => string.Join("|", SetIcons(game).Select(i => i.Icon)) + "|" + TipAt(game, 0)!.Level + "|" + TipAt(game, 0)!.Effect.Single();
        string bare = Look();
        Assert.AreEqual("pet/set/80000644.png|2|Attack Power: +18, Magic ATT: +18", bare);

        Assert.IsTrue(Inventory.Add(chara, "cash", 1802771, 1));
        Assert.IsTrue(PetEquipment.WearGear(chara, 0, chara.CashPieces!.Last().Uid, items));
        Assert.AreEqual(bare, Look(), "the piece is worn: the set count is the pets, so the icon and the tip stay");
        Assert.IsTrue(PetEquipment.TakeOffGear(chara, 0));
        Assert.AreEqual(bare, Look(), "the piece is off: the same");
    }

    [TestMethod]
    public void AfterSync_TheEnabledHoverCellsAreTheIconsOnTheBar()
    {
        var chara = new CharaSlot { Name = "hero" };
        using var game = Game(chara);
        var bar = (GameObject)TestGame.Call(game, "BuildBuffBar")!;
        var cells = bar.Children.Skip(1).ToList(); // the first child is the art, the rest are the hover cells
        var sync = TestGame.Get<BuffCells>(game, "_buffCells");
        foreach (var (pets, icons) in new[] { (new int[0], 0), (new[] { DuskA }, 1), (new[] { DuskA, DuskB, TimeA }, 2), (new[] { DuskA, TimeA, FloraA }, 3) })
        {
            Pets(chara, pets);
            sync.Sync();
            Assert.AreEqual(icons, cells.Count(c => c.Enabled), $"{pets.Length} pets");
            Assert.AreEqual(icons, SetIcons(game).Count);
            for (int place = 0; place < cells.Count; place++) Assert.AreEqual(place < icons, cells[place].Enabled);
        }
    }
}
