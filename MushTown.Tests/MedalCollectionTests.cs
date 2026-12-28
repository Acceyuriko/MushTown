using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class MedalCollectionTests
{
    private static Dictionary<int, ItemData> MedalDefs() => new()
    {
        [1140002] = new() { ItemId = 1140002, Name = "2010 Winter Adventurer", Slot = "Me", MedalTag = 54 },
        [1142100] = new() { ItemId = 1142100, Name = "Maple Lover", Slot = "Me", MedalTag = 34 },
        [1142500] = new() { ItemId = 1142500, Name = "Mystic Von Leon's Nightmare", Slot = "Me", MedalTag = 367 },
        [1142922] = new() { ItemId = 1142922, Name = "Seven Day Monster Parker", Slot = "Me", MedalTag = 727, IedPct = 10 },
        [1003798] = new() { ItemId = 1003798, Name = "Royal Dunwitch Hat", Slot = "Cp" },
    };

    [TestMethod]
    public void OldSaveWithoutCollectedMedals_DeserializesAndBackfillsCleanly()
    {
        var oldJson = """{"Name":"hero","Job":212,"Level":200,"Gear":[{"Uid":1,"ItemId":1142100}],"GearBag":[{"Uid":2,"ItemId":1142500}]}""";
        var chara = JsonSerializer.Deserialize<CharaSlot>(oldJson)!;
        Assert.IsNull(chara.CollectedMedals, "old save lacks CollectedMedals");

        int backfilled = MedalCollection.SyncFromChara(chara, MedalDefs());
        Assert.AreEqual(2, backfilled);
        CollectionAssert.AreEqual(new[] { 1142100, 1142500 }, chara.CollectedMedals);

        // JSON round-trip preserves collection order.
        string saved = JsonSerializer.Serialize(chara);
        var reloaded = JsonSerializer.Deserialize<CharaSlot>(saved)!;
        CollectionAssert.AreEqual(new[] { 1142100, 1142500 }, reloaded.CollectedMedals);
    }

    [TestMethod]
    public void AddPieceAndWearPiece_AutoRecordMedals_Deduplicated()
    {
        var defs = MedalDefs();
        var chara = new CharaSlot { Job = StatTables.FirePoisonMage };
        Inventory.Ensure(chara);

        // Non-medal gear is ignored.
        var hat = chara.NewPlainPiece(1003798);
        Assert.IsTrue(Inventory.AddPiece(chara, hat));
        Assert.AreEqual(0, MedalCollection.Ensure(chara).Count);

        // Adding a medal records it automatically once.
        var m1 = chara.NewPlainPiece(1142922);
        Assert.IsTrue(Inventory.AddPiece(chara, m1));
        CollectionAssert.AreEqual(new[] { 1142922 }, chara.CollectedMedals);

        // Wearing records it without duplicating.
        Assert.IsTrue(Progression.WearPiece(chara, m1.Uid, defs));
        CollectionAssert.AreEqual(new[] { 1142922 }, chara.CollectedMedals);

        // Wearing a second medal displaces the first into bag and keeps both in acquisition order.
        var m2 = chara.NewPlainPiece(1142100);
        Assert.IsTrue(Inventory.AddPiece(chara, m2));
        Assert.IsTrue(Progression.WearPiece(chara, m2.Uid, defs));
        CollectionAssert.AreEqual(new[] { 1142922, 1142100 }, chara.CollectedMedals);
    }

    [TestMethod]
    public void Reissue_AllowedOnlyWhenCollectedAndNoCopyExists()
    {
        var defs = MedalDefs();
        var chara = new CharaSlot { Job = StatTables.FirePoisonMage };
        Inventory.Ensure(chara);

        // Uncollected medal cannot be reissued.
        Assert.IsFalse(MedalCollection.CanReissue(chara, 1142922, defs));
        Assert.IsFalse(MedalCollection.TryReissue(chara, 1142922, defs, out _));

        // Obtain and wear 1142922 -> blocked while worn.
        var p = chara.NewPlainPiece(1142922);
        Inventory.AddPiece(chara, p);
        Progression.WearPiece(chara, p.Uid, defs);
        Assert.IsFalse(MedalCollection.CanReissue(chara, 1142922, defs));
        Assert.IsFalse(MedalCollection.TryReissue(chara, 1142922, defs, out _));

        // Discard worn medal -> reissue now succeeds into EQUIP bag!
        chara.Gear!.Clear();
        Assert.IsTrue(MedalCollection.CanReissue(chara, 1142922, defs));
        Assert.IsTrue(MedalCollection.TryReissue(chara, 1142922, defs, out _));
        Assert.IsTrue(MedalCollection.IsInBag(chara, 1142922));

        // Duplicate reissue immediately blocked while copy is in EQUIP bag.
        Assert.IsFalse(MedalCollection.CanReissue(chara, 1142922, defs));
        Assert.IsFalse(MedalCollection.TryReissue(chara, 1142922, defs, out _));
    }
}
