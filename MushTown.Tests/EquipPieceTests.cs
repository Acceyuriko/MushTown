using MushTown.Shared;

namespace MushTown.Tests;

// One equipment piece = one thing: its own Uid, its own enhancement. Two pieces of one item id never share a record.
[TestClass]
public sealed class EquipPieceTests
{
    private const int Glove = 1082609; // the same kind twice
    private const int Sword = 1302000;

    private static Dictionary<int, ItemData> Defs() => new()
    {
        [Glove] = new ItemData { ItemId = Glove, Slot = "Gv" },
        [Sword] = new ItemData { ItemId = Sword, Slot = "Wp" },
    };

    private static EquipEnhance Rich() => new()
    {
        Stars = 7,
        Grade = PotentialGrade.Epic,
        Flame = new List<EnhanceLine> { new(StatKey.STR, StatValueType.FLAT, 12, 3) },
        Potential = new List<EnhanceLine> { new(StatKey.DEX, StatValueType.PERCENT, 6, 2) },
    };

    // A character with two gloves in the bag; the second one is enhanced.
    private static (CharaSlot Chara, EquipPiece Plain, EquipPiece Strong) TwoGloves()
    {
        var chara = new CharaSlot { Name = "hero" }.Bag(Glove, Glove);
        var plain = Inventory.PieceAt(chara, 0)!;
        var strong = Inventory.PieceAt(chara, 1)!;
        strong.Enhance = new EquipEnhance { Stars = 5 };
        return (chara, plain, strong);
    }

    [TestMethod]
    public void SameKindPieces_EnhancingOneLeavesTheOtherAlone()
    {
        var (_, plain, strong) = TwoGloves();

        Assert.AreEqual(Glove, plain.ItemId);
        Assert.AreEqual(Glove, strong.ItemId);
        Assert.AreNotEqual(plain.Uid, strong.Uid);
        Assert.IsNull(plain.Enhance);
        Assert.AreEqual(5, strong.Enhance!.Stars);

        strong.Enhance.Stars = 9;
        Assert.IsNull(plain.Enhance);
    }

    [TestMethod]
    public void Enhancement_FollowsThePiece_ThroughWearTakeOffMoveAndSort()
    {
        var (chara, plain, strong) = TwoGloves();
        var defs = Defs();

        Assert.IsTrue(Progression.WearPiece(chara, strong.Uid, defs));
        Assert.AreSame(strong, chara.Gear!.Single());
        Assert.AreEqual(5, chara.Gear!.Single().Enhance!.Stars);
        Assert.IsNull(Inventory.FindBagPiece(chara, plain.Uid)!.Enhance);

        Assert.IsTrue(Progression.WearPiece(chara, plain.Uid, defs)); // swaps: the strong one goes back to the bag
        Assert.AreSame(plain, chara.Gear!.Single());
        Assert.AreEqual(5, Inventory.FindBagPiece(chara, strong.Uid)!.Enhance!.Stars);

        Assert.IsTrue(Progression.TakeOffPiece(chara, plain.Uid));
        Assert.AreEqual(0, chara.Gear!.Count);
        Assert.IsNull(Inventory.FindBagPiece(chara, plain.Uid)!.Enhance);
        Assert.AreEqual(5, Inventory.FindBagPiece(chara, strong.Uid)!.Enhance!.Stars);

        int cell = Enumerable.Range(0, Inventory.Capacity).First(c => Inventory.PieceAt(chara, c)?.Uid == strong.Uid);
        Assert.IsTrue(Inventory.Move(chara, "equip", cell, 50));
        Assert.AreEqual(5, Inventory.PieceAt(chara, 50)!.Enhance!.Stars);

        Inventory.Sort(chara, "equip", defs);
        Assert.AreEqual(5, Inventory.FindBagPiece(chara, strong.Uid)!.Enhance!.Stars);
        Assert.IsNull(Inventory.FindBagPiece(chara, plain.Uid)!.Enhance);
    }

    [TestMethod]
    public void Uids_AreUniqueAndIncreasing_AcrossEveryWayToMakeAPiece()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1000 };
        var made = new List<EquipPiece> { chara.NewPlainPiece(Sword) };
        TestGear.AddPlain(chara, Glove, 3);
        TestGear.AddPlain(chara, Sword, 2);
        chara.Wear(Sword); // a Wear after the rest: still the next number
        made.AddRange(chara.GearBag!.Where(p => p != null).Select(p => p!));
        made.AddRange(chara.Gear!);

        var uids = made.Select(p => p.Uid).ToList();
        CollectionAssert.AreEqual(uids.Distinct().ToList(), uids);
        Assert.AreEqual(1, uids.Min());
        Assert.AreEqual(uids.Max() + 1, chara.NextUid);
        Assert.IsTrue(chara.GearBag!.Where(p => p != null).Select(p => p!.Uid).SequenceEqual(new[] { 2, 3, 4, 5, 6 })); // bag order = making order
    }

    [TestMethod]
    public void Uids_AreNotReused_AfterAPieceIsRemoved()
    {
        var chara = new CharaSlot().Bag(Glove, Glove);
        int last = Inventory.PieceAt(chara, 1)!.Uid;
        Assert.IsTrue(Inventory.RemovePiece(chara, last));

        TestGear.AddPlain(chara, Glove, 1);

        Assert.IsTrue(chara.GearBag!.Where(p => p != null).Min(p => p!.Uid) < last);
        Assert.AreEqual(last + 1, chara.GearBag!.Where(p => p != null).Max(p => p!.Uid));
    }

    [TestMethod]
    public void Shop_BuyThree_GivesThreeUids_AndSellPieceTakesOnlyThatOne()
    {
        var chara = new CharaSlot { Mesos = 1000 };
        Assert.IsTrue(TestGear.AddPlain(chara, Glove, 3));
        chara.Mesos -= 300;
        var pieces = Enumerable.Range(0, 3).Select(c => Inventory.PieceAt(chara, c)!).ToList();
        Assert.AreEqual(3, pieces.Select(p => p.Uid).Distinct().Count());
        pieces[1].Enhance = new EquipEnhance { Stars = 3 };

        Assert.IsTrue(Shop.SellPiece(chara, pieces[0].Uid, 100));

        Assert.AreEqual(750, chara.Mesos); // 1000 - 300 + 50
        Assert.IsNull(Inventory.FindBagPiece(chara, pieces[0].Uid));
        Assert.AreSame(pieces[1], Inventory.FindBagPiece(chara, pieces[1].Uid));
        Assert.AreEqual(3, Inventory.FindBagPiece(chara, pieces[1].Uid)!.Enhance!.Stars);
        Assert.AreSame(pieces[2], Inventory.FindBagPiece(chara, pieces[2].Uid));
        Assert.IsFalse(Shop.SellPiece(chara, pieces[0].Uid, 100)); // already gone
    }

    [TestMethod]
    public void CarryHand_HoldsAndWearsTheClickedPiece()
    {
        var (chara, plain, strong) = TwoGloves();
        var defs = Defs();
        var hand = new CarryHand();

        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "equip", Glove, defs, 100, 100, 1000, 1));
        Assert.AreEqual(strong.Uid, hand.Uid);
        Assert.AreEqual(HandAct.Wore, hand.Click(chara, "equip", Glove, defs, 100, 100, 1200, 1));

        Assert.AreSame(strong, chara.Gear!.Single());
        Assert.AreEqual(5, chara.Gear!.Single().Enhance!.Stars);
        Assert.AreSame(plain, Inventory.PieceAt(chara, 0));
    }

    [TestMethod]
    public void CarryHand_TheHeldPieceMovedAway_IsNoLongerThere()
    {
        var (chara, _, strong) = TwoGloves();
        var defs = Defs();
        var hand = new CarryHand();
        hand.Click(chara, "equip", Glove, defs, 100, 100, 1000, 1);

        Inventory.Move(chara, "equip", 1, 0); // the two gloves swap cells: cell 1 now holds the other piece

        Assert.IsFalse(hand.StillThere(chara));
        Assert.AreEqual(strong.Uid, Inventory.PieceAt(chara, 0)!.Uid);
    }

    [TestMethod]
    public void SaveLoad_KeepsEveryUidAndEnhancement_AndNextUidNeverGoesBack()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-pieces-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Bag(Glove, Glove, Sword);
            Inventory.PieceAt(chara, 1)!.Enhance = Rich();
            chara.Gear![0].Enhance = new EquipEnhance { Stars = 3 };
            // the highest Uid goes away: NextUid must still be past it after the round trip
            int top = Inventory.PieceAt(chara, 2)!.Uid;
            Assert.IsTrue(Inventory.RemovePiece(chara, top));
            store.Save(path);

            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;

            CollectionAssert.AreEqual(chara.Gear!.Select(p => p.Uid).ToArray(), loaded.Gear!.Select(p => p.Uid).ToArray());
            CollectionAssert.AreEqual(chara.Gear!.Select(p => p.ItemId).ToArray(), loaded.Gear!.Select(p => p.ItemId).ToArray());
            Assert.AreEqual(3, loaded.Gear![0].Enhance!.Stars);
            Assert.IsNull(loaded.Gear![1].Enhance);
            for (int c = 0; c < Inventory.Capacity; c++)
                Assert.AreEqual(Inventory.PieceAt(chara, c)?.Uid, Inventory.PieceAt(loaded, c)?.Uid, $"cell {c}");
            var rich = Inventory.PieceAt(loaded, 1)!.Enhance!;
            Assert.AreEqual(7, rich.Stars);
            Assert.AreEqual(PotentialGrade.Epic, rich.Grade);
            CollectionAssert.AreEqual(Rich().Flame, rich.Flame);
            CollectionAssert.AreEqual(Rich().Potential, rich.Potential);
            Assert.IsNull(Inventory.PieceAt(loaded, 0)!.Enhance);
            Assert.AreEqual(chara.NextUid, loaded.NextUid);
            Assert.IsTrue(loaded.NextUid > top);
            Assert.AreEqual(top + 1, loaded.NewPlainPiece(Sword).Uid); // not the removed Uid again
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_OldFormatFile_DoesNotThrow_IsKeptAsOld_AndLogsOneLine()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-oldformat-{Guid.NewGuid():N}.json");
        string oldPath = path + ".old";
        try
        {
            string old = "{\"Version\":1,\"Saves\":[{\"Slots\":[{\"Name\":\"hero\",\"Equips\":[1004230,1052800],\"EquipBag\":{\"1372207\":2},\"EquipOrder\":[1372207,1372207],\"Enhance\":{\"1004230\":{\"Stars\":5}}}]}]}";
            File.WriteAllText(path, old);
            var lines = new List<string>();

            var loaded = SaveStore.Load(path, null, lines.Add);

            Assert.IsTrue(loaded.Saves.All(s => s!.Slots.All(h => h == null)));
            Assert.AreEqual(SaveStore.MaxSaves, loaded.Saves.Count);
            Assert.IsFalse(File.Exists(path)); // the old bytes sit in .old
            Assert.AreEqual(old, File.ReadAllText(oldPath));
            Assert.AreEqual(1, lines.Count);
            StringAssert.Contains(lines[0], ".old");
            loaded.CreateChara(0, 0, "hero", 210); // the slot and the name are free
        }
        finally
        {
            File.Delete(path);
            File.Delete(oldPath);
        }
    }

    [TestMethod]
    public void DropAndPickUp_PutsTheSamePieceBack()
    {
        var (chara, _, strong) = TwoGloves();

        Assert.IsTrue(Inventory.RemovePiece(chara, strong.Uid)); // dropped: the piece leaves the bag (the ground drop keeps it)
        Assert.IsNull(Inventory.FindBagPiece(chara, strong.Uid));
        Assert.IsTrue(Inventory.AddPiece(chara, strong)); // picked up

        var back = Inventory.FindBagPiece(chara, strong.Uid)!;
        Assert.AreSame(strong, back);
        Assert.AreEqual(5, back.Enhance!.Stars);
        Assert.AreEqual(2, Inventory.Used(chara, "equip"));
    }

    [TestMethod]
    public void BuyBack_ReturnsTheSoldPiecesAsTheyWere_AtTheItemPrice()
    {
        var (chara, plain, strong) = TwoGloves();
        chara.Mesos = 1000;
        Assert.IsTrue(Shop.SellPiece(chara, strong.Uid, 100));
        Assert.AreEqual(1050, chara.Mesos);

        Assert.IsTrue(Shop.BuyBack(chara, strong, 100));

        Assert.AreEqual(950, chara.Mesos);
        Assert.AreSame(strong, Inventory.FindBagPiece(chara, strong.Uid));
        Assert.AreEqual(5, strong.Enhance!.Stars);
        Assert.IsNull(plain.Enhance);
    }

    [TestMethod]
    public void BuyBack_ShortPurseOrFullBag_ChangesNothing()
    {
        var chara = new CharaSlot { Mesos = 99 };
        var piece = chara.NewPlainPiece(Glove);
        Assert.IsFalse(Shop.BuyBack(chara, piece, 100));
        Assert.AreEqual(99, chara.Mesos);
        Assert.AreEqual(0, Inventory.Used(chara, "equip"));

        chara.Mesos = 1000;
        chara.Bag(Enumerable.Repeat(Sword, Inventory.Capacity).ToArray());
        Assert.IsFalse(Shop.BuyBack(chara, piece, 100));
        Assert.AreEqual(1000, chara.Mesos);
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));
    }

    [TestMethod]
    public void WornPieces_NamesThePieceInEachBox()
    {
        var chara = new CharaSlot().Wear(Glove, Sword);
        var defs = Defs();

        var worn = EquipSlots.WornPieces(chara, defs);

        CollectionAssert.AreEqual(new[] { "gloves", "weapon" }, worn.Select(x => x.Slot).ToArray());
        Assert.AreSame(chara.Gear![0], worn[0].Piece);
        Assert.AreSame(chara.Gear![1], worn[1].Piece);
        CollectionAssert.AreEqual(EquipSlots.Worn(chara, defs), worn.Select(x => (x.Slot, x.Piece.ItemId)).ToList());
    }

    [TestMethod]
    public void WearAndTakeOff_AnEnhancedPiece_KeepsItsStars()
    {
        var (chara, _, strong) = TwoGloves();

        Assert.IsTrue(Progression.WearPiece(chara, strong.Uid, Defs()));
        Assert.AreEqual(5, chara.Gear!.Single().Enhance!.Stars);
        Assert.IsTrue(Progression.TakeOffPiece(chara, strong.Uid));

        Assert.AreEqual(5, Inventory.FindBagPiece(chara, strong.Uid)!.Enhance!.Stars);
    }

    [TestMethod]
    public void TakeIn_ADropThatCarriesAPiece_PutsThatPieceBack()
    {
        var (chara, _, strong) = TwoGloves();
        Inventory.RemovePiece(chara, strong.Uid); // dropped

        Assert.IsTrue(Inventory.TakeIn(chara, "equip", Glove, 1, strong));

        Assert.AreSame(strong, Inventory.FindBagPiece(chara, strong.Uid));
        Assert.AreEqual(5, strong.Enhance!.Stars);
    }

    [TestMethod]
    public void TakeIn_ADropWithoutAPiece_MakesANewOne_AndAFullBagRefuses()
    {
        var chara = new CharaSlot();

        Assert.IsTrue(Inventory.TakeIn(chara, "equip", Sword, 1, new EquipPiece { ItemId = Sword }));
        var made = Inventory.PieceAt(chara, 0)!;
        Assert.AreEqual(Sword, made.ItemId);
        Assert.IsNull(made.Enhance);

        chara.Bag(Enumerable.Repeat(Glove, Inventory.Capacity - 1).ToArray());
        Assert.IsFalse(Inventory.TakeIn(chara, "equip", Sword, 1, new EquipPiece { ItemId = Sword }));
        Assert.IsFalse(Inventory.TakeIn(chara, "equip", Glove, 1, new EquipPiece { Uid = 99, ItemId = Glove }));
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));
    }

    // The enhancement on the wire (a drop): every number comes back, with and without lines; a plain record is 4 bytes.
    [TestMethod]
    public void Enhance_EncodeDecode_RoundTrips()
    {
        var rich = new EquipEnhance
        {
            Stars = 30,
            Grade = PotentialGrade.Legendary,
            Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 2400, 7), new(StatKey.MATT, StatValueType.FLAT, 12, 3), new(StatKey.STR, StatValueType.FLAT, 1, 1) },
            Potential = new List<EnhanceLine> { new(StatKey.INT, StatValueType.PERCENT, 12, 2), new(StatKey.MATT, StatValueType.PERCENT, 9, 2), new(StatKey.MAX_HP, StatValueType.PERCENT, 9, 2) },
        };
        var back = EquipEnhance.Decode(rich.Encode());

        Assert.AreEqual(30, back.Stars);
        Assert.AreEqual(PotentialGrade.Legendary, back.Grade);
        CollectionAssert.AreEqual(rich.Flame, back.Flame);
        CollectionAssert.AreEqual(rich.Potential, back.Potential);

        var plain = new EquipEnhance { Stars = 5 };
        Assert.AreEqual(4, plain.Encode().Length);
        var plainBack = EquipEnhance.Decode(plain.Encode());
        Assert.AreEqual(5, plainBack.Stars);
        Assert.AreEqual(0, plainBack.Flame.Count + plainBack.Potential.Count);
        Assert.AreEqual(PotentialGrade.None, plainBack.Grade);
    }

    // A piece from the wire that carries no record stays a plain piece: sending a white piece to a friend does not make it
    // stronger, so the taker does not fill in the default enhancement a brand-new piece gets (EquipDefaults).
    [TestMethod]
    public void TakeIn_APlainPieceFromTheWire_StaysPlain()
    {
        var chara = new CharaSlot().Bag(Glove);
        var items = new Dictionary<int, ItemData> { [Glove] = new ItemData { ItemId = Glove, Slot = "Gv", ReqLevel = 140 } };

        Assert.IsTrue(Inventory.TakeIn(chara, "equip", Glove, 1, new EquipPiece { ItemId = Glove }, items, new Random(1)));

        Assert.IsNull(Inventory.PieceAt(chara, 1)!.Enhance);
    }

    // A piece that came over the wire has Uid 0: the character that takes it makes it its own piece (a new Uid) with the same enhancement; a full bag refuses and burns no Uid.
    [TestMethod]
    public void TakeIn_APieceFromTheWire_BecomesAPieceOfTheTaker()
    {
        var chara = new CharaSlot().Bag(Glove);
        int next = chara.NextUid;
        var wire = new EquipPiece { ItemId = Glove, Enhance = Rich() };

        Assert.IsTrue(Inventory.TakeIn(chara, "equip", Glove, 1, wire));

        var own = Inventory.PieceAt(chara, 1)!;
        Assert.AreEqual(next, own.Uid);
        Assert.AreEqual(next + 1, chara.NextUid);
        Assert.AreEqual(7, own.Enhance!.Stars);
        Assert.AreEqual(1, own.Enhance.Flame.Count);
        Assert.AreEqual(0, wire.Uid); // the wire piece is left as it was (a failed take can send it again)

        var full = new CharaSlot().Bag(Enumerable.Repeat(Glove, Inventory.Capacity).ToArray());
        int before = full.NextUid;
        Assert.IsFalse(Inventory.TakeIn(full, "equip", Glove, 1, wire));
        Assert.AreEqual(before, full.NextUid);
    }
}
