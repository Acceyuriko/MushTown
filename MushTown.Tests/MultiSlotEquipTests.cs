using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class MultiSlotEquipTests
{
    private const int RingCracked = 1113072;
    private const int RingSolid = 1113073;
    private const int RingReinforced = 1113074;
    private const int RingSuperior = 1113075;
    private const int RingExtra = 1113155;

    private const int PendCracked = 1122264;
    private const int PendSolid = 1122265;
    private const int PendReinforced = 1122266;

    private const int Totem1 = ItemData.StarterTotem1;
    private const int Totem2 = ItemData.StarterTotem2;
    private const int Totem3 = ItemData.StarterTotem3;
    private const int TotemExtra = 1202139;

    private const int HatId = 1003621;

    private static Dictionary<int, ItemData> Defs() => new()
    {
        [RingCracked] = new() { ItemId = RingCracked, Slot = "Ri", ReqLevel = 120, Int = 4, Mad = 2, SetId = 315 },
        [RingSolid] = new() { ItemId = RingSolid, Slot = "Ri", ReqLevel = 130, Int = 6, Mad = 4, SetId = 316 },
        [RingReinforced] = new() { ItemId = RingReinforced, Slot = "Ri", ReqLevel = 140, Int = 8, Mad = 5, SetId = 317 },
        [RingSuperior] = new() { ItemId = RingSuperior, Slot = "Ri", ReqLevel = 150, Int = 10, Mad = 8, SetId = 318 },
        [RingExtra] = new() { ItemId = RingExtra, Slot = "Ri", ReqLevel = 140, Int = 5, Mad = 3 },
        [PendCracked] = new() { ItemId = PendCracked, Slot = "Pe", ReqLevel = 120, Int = 15, Mad = 3, SetId = 315 },
        [PendSolid] = new() { ItemId = PendSolid, Slot = "Pe", ReqLevel = 130, Int = 19, Mad = 3, SetId = 316 },
        [PendReinforced] = new() { ItemId = PendReinforced, Slot = "Pe", ReqLevel = 140, Int = 24, Mad = 4, SetId = 317 },
        [Totem1] = new() { ItemId = Totem1, Slot = "To", ReqLevel = 100 },
        [Totem2] = new() { ItemId = Totem2, Slot = "To", ReqLevel = 100 },
        [Totem3] = new() { ItemId = Totem3, Slot = "To", ReqLevel = 100 },
        [TotemExtra] = new() { ItemId = TotemExtra, Slot = "To", ReqLevel = 100 },
        [HatId] = new() { ItemId = HatId, Slot = "Cp", ReqLevel = 150 },
    };

    [TestMethod]
    public void FourRings_TwoPendants_ThreeTotems_CanBeWornSimultaneously()
    {
        var defs = Defs();
        var chara = new CharaSlot { Name = "hero" }.Bag(
            RingCracked, RingSolid, RingReinforced, RingSuperior,
            PendCracked, PendSolid,
            Totem1, Totem2, Totem3);

        foreach (var piece in chara.GearBag!.Where(p => p != null).ToList())
            Assert.IsTrue(Progression.WearPiece(chara, piece!.Uid, defs), $"failed wearing {piece.ItemId}");

        var worn = EquipSlots.Worn(chara, defs);
        CollectionAssert.AreEquivalent(new[]
        {
            ("ring1", RingCracked),
            ("ring2", RingSolid),
            ("ring3", RingReinforced),
            ("ring4", RingSuperior),
            ("pendant1", PendCracked),
            ("pendant2", PendSolid),
            ("totem1", Totem1),
            ("totem2", Totem2),
            ("totem3", Totem3),
        }, worn);
    }

    [TestMethod]
    public void DuplicateItemId_BlockedOnDoubleClick_AndDragToOtherSlot()
    {
        var defs = Defs();
        var chara = new CharaSlot { Name = "hero" }.Bag(
            RingSuperior, RingSolid, RingSuperior,
            PendCracked, PendCracked,
            Totem1, Totem1);

        int[] bagUids(int id) => chara.GearBag!.Where(p => p?.ItemId == id).Select(p => p!.Uid).ToArray();
        int ring1Uid = bagUids(RingSuperior)[0];
        int ringDupUid = bagUids(RingSuperior)[1];
        int ring2Uid = bagUids(RingSolid)[0];
        int pend1Uid = bagUids(PendCracked)[0];
        int pendDupUid = bagUids(PendCracked)[1];
        int totem1Uid = bagUids(Totem1)[0];
        int totemDupUid = bagUids(Totem1)[1];

        Assert.IsTrue(Progression.WearPiece(chara, ring1Uid, defs));
        Assert.IsTrue(Progression.WearPiece(chara, ring2Uid, defs));
        Assert.IsTrue(Progression.WearPiece(chara, pend1Uid, defs));
        Assert.IsTrue(Progression.WearPiece(chara, totem1Uid, defs));

        // Double-click (box 0) picks first empty slot -> blocked because same ItemId sits in another slot.
        Assert.IsFalse(Progression.TryWearPiece(chara, ringDupUid, defs, out var reason, totemBox: 0));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);

        // Drag onto empty ring3 or occupied ring2 -> blocked; ring1/ring2 and bag untouched.
        Assert.IsFalse(Progression.TryWearPiece(chara, ringDupUid, defs, out reason, totemBox: 3));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);
        Assert.IsFalse(Progression.TryWearPiece(chara, ringDupUid, defs, out reason, totemBox: 2));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);
        Assert.IsNotNull(Inventory.FindBagPiece(chara, ringDupUid));
        Assert.AreEqual(2, chara.Gear!.Count(p => defs[p.ItemId].Slot == "Ri"));

        // Pendant and totem duplicate rules behave identically.
        Assert.IsFalse(Progression.TryWearPiece(chara, pendDupUid, defs, out reason, totemBox: 0));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);
        Assert.IsFalse(Progression.TryWearPiece(chara, pendDupUid, defs, out reason, totemBox: 2));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);

        Assert.IsFalse(Progression.TryWearPiece(chara, totemDupUid, defs, out reason, totemBox: 0));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);
        Assert.IsFalse(Progression.TryWearPiece(chara, totemDupUid, defs, out reason, totemBox: 2));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);

        // CarryHand double-click returns WearDuplicate and leaves gear/bag untouched.
        var hand = new CarryHand();
        int cell = Enumerable.Range(0, Inventory.Capacity).First(i => Inventory.PieceAt(chara, i)?.Uid == ringDupUid);
        Assert.AreEqual(HandAct.Moved, hand.Click(chara, "equip", RingSuperior, defs, 1000, 1000, 0, cell));
        Assert.AreEqual(HandAct.WearDuplicate, hand.Click(chara, "equip", RingSuperior, defs, 1000, 1000, 100, cell));
        Assert.IsNotNull(Inventory.FindBagPiece(chara, ringDupUid));
    }

    [TestMethod]
    public void DuplicateItemId_SameSlotOverwrite_Allowed()
    {
        var defs = Defs();
        var chara = new CharaSlot { Name = "hero" }.Bag(RingSuperior, RingSuperior, RingSolid, RingCracked, RingReinforced, HatId, HatId);
        int[] ringSup = chara.GearBag!.Where(p => p?.ItemId == RingSuperior).Select(p => p!.Uid).ToArray();
        int[] hats = chara.GearBag!.Where(p => p?.ItemId == HatId).Select(p => p!.Uid).ToArray();

        var oldRing = Inventory.FindBagPiece(chara, ringSup[0])!;
        var newRing = Inventory.FindBagPiece(chara, ringSup[1])!;
        newRing.Enhance = new EquipEnhance { Stars = 10 };

        Assert.IsTrue(Progression.WearPiece(chara, oldRing.Uid, defs, totemBox: 1));
        Assert.IsTrue(Progression.TryWearPiece(chara, newRing.Uid, defs, out var reason, totemBox: 1));
        Assert.IsNull(reason);
        Assert.AreEqual(newRing.Uid, chara.Gear!.Single(p => p.ItemId == RingSuperior).Uid);
        Assert.AreEqual(1, chara.Gear!.Single(p => p.Uid == newRing.Uid).SlotBox);
        Assert.AreEqual(10, chara.Gear!.Single(p => p.Uid == newRing.Uid).Enhance!.Stars);
        Assert.AreEqual(0, Inventory.FindBagPiece(chara, oldRing.Uid)!.SlotBox);

        // Full 4 rings: double-clicking a duplicate of box 1 replaces box 1; duplicate of box 2 is blocked.
        Assert.IsTrue(Progression.WearPiece(chara, chara.GearBag!.First(p => p?.ItemId == RingSolid)!.Uid, defs));
        Assert.IsTrue(Progression.WearPiece(chara, chara.GearBag!.First(p => p?.ItemId == RingCracked)!.Uid, defs));
        Assert.IsTrue(Progression.WearPiece(chara, chara.GearBag!.First(p => p?.ItemId == RingReinforced)!.Uid, defs));
        var dupRing1 = chara.NewPlainPiece(RingSuperior);
        var dupRing2 = chara.NewPlainPiece(RingSolid);
        Inventory.AddPiece(chara, dupRing1);
        Inventory.AddPiece(chara, dupRing2);
        Assert.IsFalse(Progression.TryWearPiece(chara, dupRing2.Uid, defs, out reason, totemBox: 0));
        Assert.AreEqual(Progression.DuplicateEquipText, reason);
        Assert.IsTrue(Progression.TryWearPiece(chara, dupRing1.Uid, defs, out reason, totemBox: 0));
        Assert.AreEqual(dupRing1.Uid, chara.Gear!.Single(p => p.SlotBox == 1 && defs[p.ItemId].Slot == "Ri").Uid);

        // Single-slot overwrite with same ItemId succeeds.
        Assert.IsTrue(Progression.WearPiece(chara, hats[0], defs));
        Assert.IsTrue(Progression.TryWearPiece(chara, hats[1], defs, out reason));
        Assert.IsNull(reason);
        Assert.AreEqual(hats[1], chara.Gear!.Single(p => p.ItemId == HatId).Uid);
    }

    [TestMethod]
    public void IntraGroupSwap_WorksForRingsPendantsTotems_AndRejectsCrossGroup()
    {
        var defs = Defs();
        var chara = new CharaSlot { Name = "hero" }.Bag(RingCracked, RingSolid, PendCracked, PendSolid, Totem1, Totem2);
        foreach (var piece in chara.GearBag!.Where(p => p != null).ToList())
            Assert.IsTrue(Progression.WearPiece(chara, piece!.Uid, defs));

        int r1 = chara.Gear!.Single(p => p.ItemId == RingCracked).Uid;
        int r2 = chara.Gear!.Single(p => p.ItemId == RingSolid).Uid;
        int p1 = chara.Gear!.Single(p => p.ItemId == PendCracked).Uid;
        int p2 = chara.Gear!.Single(p => p.ItemId == PendSolid).Uid;
        int t1 = chara.Gear!.Single(p => p.ItemId == Totem1).Uid;
        int t2 = chara.Gear!.Single(p => p.ItemId == Totem2).Uid;

        // Ring swap & move to empty slot
        Assert.IsTrue(Progression.MoveSlotPiece(chara, r1, "ring2", defs));
        Assert.AreEqual(2, chara.Gear!.Single(p => p.Uid == r1).SlotBox);
        Assert.AreEqual(1, chara.Gear!.Single(p => p.Uid == r2).SlotBox);
        Assert.IsTrue(Progression.MoveSlotPiece(chara, r1, "ring4", defs));
        Assert.AreEqual(4, chara.Gear!.Single(p => p.Uid == r1).SlotBox);
        Assert.IsFalse(Progression.MoveSlotPiece(chara, r1, "ring4", defs));

        // Pendant swap
        Assert.IsTrue(Progression.MoveSlotPiece(chara, p1, "pendant2", defs));
        Assert.AreEqual(2, chara.Gear!.Single(p => p.Uid == p1).SlotBox);
        Assert.AreEqual(1, chara.Gear!.Single(p => p.Uid == p2).SlotBox);

        // Totem swap
        Assert.IsTrue(Progression.MoveSlotPiece(chara, t1, "totem3", defs));
        Assert.AreEqual(3, chara.Gear!.Single(p => p.Uid == t1).SlotBox);
        Assert.IsTrue(Progression.MoveSlotPiece(chara, t2, "totem3", defs));
        Assert.AreEqual(3, chara.Gear!.Single(p => p.Uid == t2).SlotBox);
        Assert.AreEqual(2, chara.Gear!.Single(p => p.Uid == t1).SlotBox);

        // Cross-group refused
        Assert.IsFalse(Progression.MoveSlotPiece(chara, r1, "pendant1", defs));
        Assert.IsFalse(Progression.MoveSlotPiece(chara, p1, "totem1", defs));
        Assert.IsFalse(Progression.MoveSlotPiece(chara, t1, "ring1", defs));
    }

    [TestMethod]
    public void LegacyTotemBoxJson_MigratesToSlotBox_AndDirtySaveAutoSeatsSafely()
    {
        var piece = JsonSerializer.Deserialize<EquipPiece>("""{"Uid":7,"ItemId":1202326,"TotemBox":2}""")!;
        Assert.AreEqual(2, piece.SlotBox);

        var both = JsonSerializer.Deserialize<EquipPiece>("""{"Uid":8,"ItemId":1202326,"SlotBox":3,"TotemBox":2}""")!;
        Assert.AreEqual(3, both.SlotBox);

        string saved = JsonSerializer.Serialize(piece);
        StringAssert.Contains(saved, "\"SlotBox\":2");
        Assert.IsFalse(saved.Contains("\"TotemBox\"", StringComparison.Ordinal));

        var defs = Defs();
        var dirty = new CharaSlot
        {
            Gear = new List<EquipPiece>
            {
                new() { Uid = 1, ItemId = RingCracked, SlotBox = 0 },
                new() { Uid = 2, ItemId = RingSolid, SlotBox = -5 },
                new() { Uid = 3, ItemId = RingReinforced, SlotBox = 99 },
                new() { Uid = 4, ItemId = RingSuperior, SlotBox = 1 }, // collides with valid claim? No, 1 is free after first pass -> keeps 1!
                new() { Uid = 5, ItemId = RingExtra, SlotBox = 1 }, // corrupted 5th ring -> safely ignored, no throw
            },
        };
        var worn = EquipSlots.WornPieces(dirty, defs);
        Assert.AreEqual(4, worn.Count);
        Assert.AreEqual(1, dirty.Gear.Single(p => p.Uid == 4).SlotBox);
        CollectionAssert.AreEquivalent(new[] { "ring1", "ring2", "ring3", "ring4" }, worn.Select(w => w.Slot).ToArray());
    }

    [TestMethod]
    public void CashRing_FillsOnlyFirstBox()
    {
        var defs = Defs();
        var chara = new CharaSlot { CashWorn = new List<int> { RingCracked } };
        var cash = EquipSlots.Cash(chara, defs);
        CollectionAssert.AreEqual(new[] { ("ring1", RingCracked) }, cash);
    }

    [TestMethod]
    public void DistinctRingsAndPendants_AccumulateSetsAndStats()
    {
        var defs = Defs();
        var sets = new Dictionary<int, SetData>
        {
            [315] = new()
            {
                Id = 315,
                Name = "Cracked Gollux Set",
                Parts = new()
                {
                    new() { Slot = "Ri", Ids = new() { RingCracked } },
                    new() { Slot = "Pe", Ids = new() { PendCracked } },
                },
                Tiers = new() { new() { Count = 2, Effects = new() { new() { Key = "incINT", Value = 12 } } } },
            },
            [316] = new()
            {
                Id = 316,
                Name = "Solid Gollux Set",
                Parts = new()
                {
                    new() { Slot = "Ri", Ids = new() { RingSolid } },
                    new() { Slot = "Pe", Ids = new() { PendSolid } },
                },
                Tiers = new() { new() { Count = 2, Effects = new() { new() { Key = "incINT", Value = 15 } } } },
            },
        };

        var chara = new CharaSlot { Name = "hero" }.Bag(RingCracked, RingSolid, RingReinforced, RingSuperior, PendCracked, PendSolid);
        foreach (var piece in chara.GearBag!.Where(p => p != null).ToList())
            Assert.IsTrue(Progression.WearPiece(chara, piece!.Uid, defs));

        var wornIds = chara.WornIds()!;
        Assert.AreEqual(2, SetRules.WornCount(sets[315], wornIds));
        Assert.AreEqual(2, SetRules.WornCount(sets[316], wornIds));
        double setInt = SetRules.Modifiers(sets, wornIds).Where(m => m.Key == StatKey.INT).Sum(m => m.Value);
        Assert.AreEqual(27, setInt);

        double gearInt = WornGear.Modifiers(chara.Gear!, defs, sets).Where(m => m.Key == StatKey.INT).Sum(m => m.Value);
        Assert.AreEqual(4 + 6 + 8 + 10 + 15 + 19 + 12 + 15, gearInt);

        // EquipCompare with a free ring slot reports Shown == null (no displaced ring).
        var singleRing = new CharaSlot { Name = "cmp" }.Wear(RingCracked);
        var candidate = singleRing.NewPlainPiece(RingSolid);
        var cmp = EquipCompare.Of(singleRing.Gear!, candidate, defs, gear =>
        {
            var mods = WornGear.Modifiers(gear, defs, new Dictionary<int, SetData>()).ToList();
            return new GearReading(StatAggregator.Aggregate(mods), (long)mods.Where(m => m.Key == StatKey.INT).Sum(m => m.Value));
        });
        Assert.IsNull(cmp.Shown);
        Assert.AreEqual(6, cmp.PowerDelta);
    }
}
