using MushTown.Shared;

namespace MushTown.Tests;

// The totem boxes (T-20261208121122): three boxes in the totem window, the id prefix 0120 picks the slot, a worn totem says which box it is in (TotemBox), the new character wears the three
// Red Beryl totems, and the totems take no potential, flame or Star Force.
[TestClass]
public sealed class TotemTests
{
    private const int Arthur = ItemData.StarterTotem1; // 1202326
    private const int Flash = ItemData.StarterTotem2;
    private const int Beryl = ItemData.StarterTotem3;
    private const int Pocket = 1162025;

    private static Dictionary<int, ItemData> Defs() => new[] { Arthur, Flash, Beryl, 1202139 }
        .ToDictionary(id => id, id => new ItemData { ItemId = id, Slot = "To", ReqLevel = 100 });

    // The WZ says Po (a pocket) for the totems: the prefix decides, so they are the totem slot and a pocket is still a pocket.
    [TestMethod]
    public void SlotOf_TotemsAreNotPockets()
    {
        foreach (int id in new[] { Arthur, Flash, Beryl, 1202139 }) Assert.AreEqual("To", EquipSlots.SlotOf(id, "Po"), id.ToString());
        Assert.AreEqual("Po", EquipSlots.SlotOf(Pocket, "Po"));
        Assert.AreEqual("Em", EquipSlots.SlotOf(1190301, "Si")); // the other prefix rows are as they were
        Assert.AreEqual("Hc", EquipSlots.SlotOf(1672079, "Tm"));
        Assert.AreEqual("Si", EquipSlots.SlotOf(1092089, "Si"));
        Assert.IsTrue(EquipSlots.IsTotem(Arthur));
        Assert.IsFalse(EquipSlots.IsTotem(Pocket));
        Assert.AreEqual("Totem", ItemCategory.Of(Arthur, "To"));
        CollectionAssert.AreEqual(new[] { "totem1", "totem2", "totem3" }, EquipSlots.TotemBoxes.ToArray());
    }

    // Three worn totems fill three different boxes, one each; the pocket box is not one of them.
    [TestMethod]
    public void Worn_ThreeTotemsFillThreeDifferentBoxes()
    {
        var defs = Defs();
        var chara = new CharaSlot().Wear(Arthur, Flash, Beryl);
        for (int i = 0; i < 3; i++) chara.Gear![i].TotemBox = 3 - i; // the pieces say where they sit: the boxes follow them, not the order of the list

        CollectionAssert.AreEqual(new[] { ("totem3", Arthur), ("totem2", Flash), ("totem1", Beryl) }, EquipSlots.Worn(chara, defs));
        Assert.IsTrue(EquipSlots.Accepts("totem1", Arthur, defs) && EquipSlots.Accepts("totem2", Arthur, defs) && EquipSlots.Accepts("totem3", Arthur, defs), "a totem fits every totem box");
        Assert.IsFalse(EquipSlots.Accepts("pocket", Arthur, defs), "and no other box");
    }

    // A totem with no box named goes into the first free box; a named box is the one asked for; a totem takes off only the totem in its box.
    [TestMethod]
    public void WearPiece_TotemsTakeTheFirstFreeBox_OrTheBoxAskedFor()
    {
        var defs = Defs();
        var chara = new CharaSlot { Name = "hero" }.Bag(Arthur, Flash, Beryl, 1202139);
        int Uid(int id) => chara.GearBag!.First(p => p?.ItemId == id)!.Uid;
        int Box(int id) => chara.Gear!.First(p => p.ItemId == id).TotemBox;

        Assert.IsTrue(Progression.WearPiece(chara, Uid(Arthur), defs));
        Assert.IsTrue(Progression.WearPiece(chara, Uid(Flash), defs));
        Assert.AreEqual(1, Box(Arthur));
        Assert.AreEqual(2, Box(Flash), "the next one takes the next free box");
        Assert.IsTrue(Progression.WearPiece(chara, Uid(Beryl), defs, totemBox: 3));
        Assert.AreEqual(3, Box(Beryl));
        Assert.AreEqual(3, chara.Gear!.Count);

        Assert.IsTrue(Progression.WearPiece(chara, Uid(1202139), defs, totemBox: 2)); // box 2 is taken: its totem goes back to the bag, the other two stay
        Assert.AreEqual(2, Box(1202139));
        CollectionAssert.AreEquivalent(new[] { Arthur, 1202139, Beryl }, chara.WornIds());
        Assert.AreEqual(1, chara.BagCount(Flash));
        Assert.AreEqual(0, chara.GearBag!.First(p => p?.ItemId == Flash)!.TotemBox, "a piece in the bag has no box");
    }

    // With all three boxes full and no box named (a double click on a bag totem), the first box is the one that changes.
    [TestMethod]
    public void WearPiece_AllFull_NoBoxNamed_ReplacesTheFirst()
    {
        var defs = Defs();
        var chara = new CharaSlot { Name = "hero" }.Bag(Arthur, Flash, Beryl, 1202139);
        foreach (int id in new[] { Arthur, Flash, Beryl })
            Assert.IsTrue(Progression.WearPiece(chara, chara.GearBag!.First(p => p?.ItemId == id)!.Uid, defs));

        Assert.IsTrue(Progression.WearPiece(chara, chara.GearBag!.First(p => p?.ItemId == 1202139)!.Uid, defs));

        CollectionAssert.AreEquivalent(new[] { Flash, Beryl, 1202139 }, chara.WornIds());
        Assert.AreEqual(1, chara.Gear!.First(p => p.ItemId == 1202139).TotemBox);
    }

    // A worn totem moved to another box swaps with the totem there; into its own box, or a box number that does not exist, does nothing.
    [TestMethod]
    public void MoveTotem_SwapsWithTheTotemInThatBox()
    {
        var chara = new CharaSlot().Wear(Arthur, Flash, Beryl);
        for (int i = 0; i < 3; i++) chara.Gear![i].TotemBox = i + 1;
        int arthur = chara.Gear![0].Uid;

        Assert.IsTrue(Progression.MoveTotem(chara, arthur, 3));

        Assert.AreEqual(3, chara.Gear[0].TotemBox);
        Assert.AreEqual(2, chara.Gear[1].TotemBox);
        Assert.AreEqual(1, chara.Gear[2].TotemBox, "the one that sat in box 3 took box 1");
        Assert.IsFalse(Progression.MoveTotem(chara, arthur, 3), "its own box");
        Assert.IsFalse(Progression.MoveTotem(chara, arthur, 0));
        Assert.IsFalse(Progression.MoveTotem(chara, arthur, 4));

        chara.Gear.RemoveAt(2); // box 1 is free now: a move into it is just a move
        Assert.IsTrue(Progression.MoveTotem(chara, arthur, 1));
        Assert.AreEqual(1, chara.Gear[0].TotemBox);
    }

    // Taking a totem off sends it to the bag with no box.
    [TestMethod]
    public void TakeOffPiece_ClearsTheBox()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(Arthur);
        chara.Gear![0].TotemBox = 2;
        Inventory.Ensure(chara);

        Assert.IsTrue(Progression.TakeOffPiece(chara, chara.Gear[0].Uid));

        Assert.AreEqual(0, chara.GearBag!.First(p => p?.ItemId == Arthur)!.TotemBox);
        Assert.AreEqual(0, chara.Gear.Count);
    }

    // A new 200 level Fire/Poison Mage wears the Red Beryl totems: one in each of the three boxes, saved and loaded back in the same boxes.
    [TestMethod]
    public void NewCharacter_WearsTheThreeTotems_InThreeBoxes_AndTheSaveKeepsThem()
    {
        var chara = new SaveStore().CreateChara(0, 0, "mage", StatTables.FirePoisonMage);
        var totems = chara.Gear!.Where(p => EquipSlots.IsTotem(p.ItemId)).ToList();

        CollectionAssert.AreEqual(new[] { Arthur, Flash, Beryl }, totems.Select(p => p.ItemId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, totems.Select(p => p.TotemBox).ToArray());
        CollectionAssert.AreEqual(new[] { ("totem1", Arthur), ("totem2", Flash), ("totem3", Beryl) },
            EquipSlots.Worn(chara, Defs()).ToArray());

        string path = Path.Combine(Path.GetTempPath(), $"saves-totem-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "mage", StatTables.FirePoisonMage);
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            CollectionAssert.AreEqual(new[] { ("totem1", Arthur), ("totem2", Flash), ("totem3", Beryl) }, EquipSlots.Worn(loaded, Defs()).ToArray(), "the three boxes are still full after a reload");
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A totem takes no potential, no flame and no Star Force, and the enhancement window does not take it. The pocket (also Po in the WZ) keeps its own answers.
    [TestMethod]
    public void Totem_TakesNoPotentialFlameOrStars_AndTheWindowRefusesIt()
    {
        var totem = new ItemData { ItemId = Arthur, Slot = "To", ReqLevel = 100 };
        Assert.IsFalse(Potential.CanRoll(totem));
        Assert.IsFalse(Potential.CanReroll(totem));
        Assert.IsFalse(Flame.CanFlame(totem));
        Assert.IsFalse(StarForce.CanStar(totem));
        Assert.IsTrue(EnhanceRules.NoEnhance(totem));

        var piece = new CharaSlot().NewPiece(Arthur, new Dictionary<int, ItemData> { [Arthur] = totem }, new Random(1));
        Assert.IsNull(piece.Enhance, "a new totem is made with no default potential or flame");

        var pocket = new ItemData { ItemId = Pocket, Slot = "Po" };
        Assert.IsFalse(EnhanceRules.NoEnhance(pocket));
        var hat = new ItemData { ItemId = 1004230, Slot = "Cp", ReqLevel = 140 };
        Assert.IsTrue(Potential.CanRoll(hat));
        Assert.IsFalse(EnhanceRules.NoEnhance(hat));
    }
}
