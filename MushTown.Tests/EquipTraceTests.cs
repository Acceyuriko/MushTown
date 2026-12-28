using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261207163805: a Star Force destroy leaves an Equipment Trace in the equip bag (EquipPiece.TraceOf), keeping the destroyed piece's item id and what it
// carried (stars it broke at, flame, potential); an unidentified potential is not kept. The trace saves with the character (the field is new: an old save reads
// it as 0, a real piece), cannot be sold, and its restore-star table picks the full-screen show's destroy info bar.
[TestClass]
public class EquipTraceTests
{
    private static List<EnhanceLine> Flame() => new()
    {
        new(StatKey.INT, StatValueType.FLAT, 24, 4),
        new(StatKey.MAX_HP, StatValueType.FLAT, 180, 5),
    };

    private static List<EnhanceLine> Potential() => new()
    {
        new(StatKey.INT, StatValueType.PERCENT, 6, 2),
        new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 2),
    };

    // A worn piece broken at 19 stars leaves one trace in the bag: same item id, the marker, a copy of the flame/potential and the stars it broke at.
    [TestMethod]
    public void Destroy_LeavesATraceOfThePiece_WithItsItemIdAndWhatItCarried()
    {
        var chara = new CharaSlot();
        var piece = chara.NewPlainPiece(100);
        piece.Enhance = new EquipEnhance { Stars = 19, Grade = PotentialGrade.Epic, Flame = Flame(), Potential = Potential() };
        chara.Gear = new List<EquipPiece> { piece };

        Assert.IsTrue(chara.DestroyPiece(piece.Uid));

        Assert.IsNull(chara.FindPiece(piece.Uid), "the piece is gone");
        Assert.AreEqual(0, chara.Gear.Count);
        var trace = chara.GearBag!.Single(p => p != null)!;
        Assert.AreEqual(100, trace.TraceOf, "the trace names the item it is the trace of");
        Assert.AreEqual(100, trace.ItemId, "it keeps the item id so it draws and names the original piece");
        Assert.IsTrue(trace.IsTrace);
        Assert.AreEqual(19, trace.Enhance!.Stars, "the stars it broke at");
        Assert.AreEqual(PotentialGrade.Epic, trace.Enhance.Grade);
        CollectionAssert.AreEqual(Flame(), trace.Enhance.Flame);
        CollectionAssert.AreEqual(Potential(), trace.Enhance.Potential);
        Assert.AreNotEqual(piece.Uid, trace.Uid, "the trace is a new piece with its own Uid");
    }

    // Destroying a bagged piece frees its own cell: the trace lands in that tab, the bag keeps one cell used.
    [TestMethod]
    public void Destroy_ABaggedPiece_TakesItsOwnCell()
    {
        var chara = new CharaSlot();
        Assert.IsTrue(TestGear.AddPlain(chara, 100, 1));
        var bagged = Inventory.PieceAt(chara, 0)!;
        bagged.Enhance = new EquipEnhance { Stars = 15 };

        Assert.IsTrue(chara.DestroyPiece(bagged.Uid));

        Assert.AreEqual(1, Inventory.Used(chara, "equip"), "the destroyed piece's cell holds its trace");
        var trace = Inventory.PieceAt(chara, 0)!;
        Assert.AreEqual(100, trace.TraceOf);
        Assert.AreEqual(15, trace.Enhance!.Stars);
        Assert.IsNull(Inventory.PieceAt(chara, 1));
    }

    // An unidentified potential (no grade) is not kept on the trace; the identified data around it is.
    [TestMethod]
    public void Destroy_DoesNotKeepAnUnidentifiedPotential()
    {
        var chara = new CharaSlot();
        var piece = chara.NewPlainPiece(100);
        piece.Enhance = new EquipEnhance { Stars = 16, Grade = PotentialGrade.None, Flame = Flame(), Potential = Potential() };
        chara.Gear = new List<EquipPiece> { piece };

        Assert.IsTrue(chara.DestroyPiece(piece.Uid));

        var trace = chara.GearBag!.Single(p => p != null)!;
        Assert.AreEqual(PotentialGrade.None, trace.Enhance!.Grade);
        Assert.AreEqual(0, trace.Enhance.Potential.Count, "an unidentified potential is not saved");
        CollectionAssert.AreEqual(Flame(), trace.Enhance.Flame, "the identified flame is kept");
    }

    // A trace cannot be sold to a shop: SellPiece refuses it and the piece stays; a real piece sells as before.
    [TestMethod]
    public void ATrace_CannotBeSold()
    {
        var chara = new CharaSlot();
        Assert.IsTrue(TestGear.AddPlain(chara, 100, 2));
        var trace = Inventory.PieceAt(chara, 0)!;
        trace.TraceOf = 100;
        var real = Inventory.PieceAt(chara, 1)!;

        Assert.IsFalse(Shop.SellPiece(chara, trace.Uid, 1900), "a trace is not sold");
        CollectionAssert.Contains(chara.GearBag!, trace, "the trace stays in the bag");
        Assert.AreEqual(0L, chara.Mesos);

        Assert.IsTrue(Shop.SellPiece(chara, real.Uid, 1900), "a real piece still sells");
        Assert.AreEqual(950L, chara.Mesos);
    }

    // The new field round-trips through a real save file, and a piece written before the field existed reads as a real piece (TraceOf 0).
    [TestMethod]
    public void Saves_RoundTripATrace_AndAnOldPieceReadsAsReal()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mushtown-trace-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "saves.json");
        try
        {
            var store = new SaveStore();
            var chara = new CharaSlot { Name = "hero" };
            Inventory.Ensure(chara);
            var trace = chara.NewPlainPiece(100);
            trace.TraceOf = 100;
            trace.Enhance = new EquipEnhance { Stars = 19, Grade = PotentialGrade.Epic, Flame = Flame(), Potential = Potential() };
            Assert.IsTrue(Inventory.AddPiece(chara, trace));
            store.Saves[0]!.Slots[0] = chara;
            store.Save(path);

            var back = SaveStore.Load(path).Saves[0]!.Slots[0]!.GearBag!.Single(p => p != null)!;
            Assert.AreEqual(100, back.TraceOf);
            Assert.IsTrue(back.IsTrace);
            Assert.AreEqual(19, back.Enhance!.Stars);
            Assert.AreEqual(PotentialGrade.Epic, back.Enhance.Grade);
            CollectionAssert.AreEqual(Flame(), back.Enhance.Flame);
            CollectionAssert.AreEqual(Potential(), back.Enhance.Potential);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        // An old piece has no TraceOf field at all: the JSON reader leaves it at 0 and the piece is a real one.
        var old = JsonSerializer.Deserialize<EquipPiece>("{\"Uid\":7,\"ItemId\":100,\"Enhance\":null}")!;
        Assert.AreEqual(0, old.TraceOf);
        Assert.IsFalse(old.IsTrace);
    }

    // The destroy info bar of the full-screen show is picked by the star a trace restores to (the GMS table, exactly the WZ's 12/15/17/19/20 bars).
    [TestMethod]
    public void RestoreStars_FollowTheGmsTable()
    {
        Assert.AreEqual(12, EquipTrace.RestoreStars(15));
        Assert.AreEqual(12, EquipTrace.RestoreStars(19));
        Assert.AreEqual(15, EquipTrace.RestoreStars(20));
        Assert.AreEqual(17, EquipTrace.RestoreStars(21));
        Assert.AreEqual(17, EquipTrace.RestoreStars(22));
        Assert.AreEqual(19, EquipTrace.RestoreStars(23));
        Assert.AreEqual(19, EquipTrace.RestoreStars(25));
        Assert.AreEqual(20, EquipTrace.RestoreStars(26));
        Assert.AreEqual(20, EquipTrace.RestoreStars(30));
    }
}
