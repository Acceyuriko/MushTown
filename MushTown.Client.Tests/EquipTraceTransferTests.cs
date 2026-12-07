using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207163806: the Enchant window's Trace Restoration page moves a trace's potential, flame and the table's stars onto a same-item
// recipient and uses the trace up. These run the window's real SelectTrace / SelectRecipient / TryTransfer, the way a drag and the
// Transfer click do.
[TestClass]
public class EquipTraceTransferTests
{
    private const int Glove = 1082609;
    private const int Boots = 1072968; // a different item id

    private static object? Call(object o, string method, params object[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    // The window's own answer for "can the two chosen pieces transfer": its note is null when yes.
    private static bool CanTransfer(EnhanceWindow window) => Call(window, "TransferNote") is null;

    private static List<EnhanceLine> Flame(int value) => new()
    {
        new(StatKey.INT, StatValueType.FLAT, value, 4),
        new(StatKey.MAX_HP, StatValueType.FLAT, value * 5, 5),
    };

    private static List<EnhanceLine> Potential(int value) => new()
    {
        new(StatKey.MATT, StatValueType.PERCENT, value, 2),
        new(StatKey.MAX_HP, StatValueType.PERCENT, value, 2),
    };

    private sealed record Rig(MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Trace, EquipPiece Recipient);

    // A character with a trace (breakStars, Epic potential, flame, potential) and a recipient (recStars, its own records), both in the
    // bag unless the recipient is worn. The window has both slots chosen so the transfer can run.
    private static Rig Setup(int breakStars, int recStars, bool wornRecipient = false, int recipientId = Glove)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        Inventory.Ensure(chara);
        var trace = chara.NewPiece(Glove);
        trace.TraceOf = Glove;
        trace.Enhance = new EquipEnhance { Stars = breakStars, Grade = PotentialGrade.Epic, Flame = Flame(24), Potential = Potential(9) };
        Assert.IsTrue(Inventory.AddPiece(chara, trace));
        var rec = chara.NewPiece(recipientId);
        rec.Enhance = new EquipEnhance { Stars = recStars, Grade = PotentialGrade.Rare, Flame = Flame(1), Potential = Potential(1) };
        if (wornRecipient) chara.Gear = new List<EquipPiece> { rec };
        else Assert.IsTrue(Inventory.AddPiece(chara, rec));

        var game = TestGame.Loaded("equip-trace-transfer.png", chara);
        var window = UiWindow.List.OfType<EnhanceWindow>().Last();
        Assert.IsTrue(window.SelectTrace(trace.Uid), "the trace goes into the top slot");
        Assert.IsTrue(window.SelectRecipient(rec.Uid), "the recipient goes into the bottom slot");
        return new Rig(game, window, chara, trace, rec);
    }

    // The GMS table: 15~19 -> 12, 20 -> 15, 21~22 -> 17, 23~25 -> 19, 26~30 -> 20. One case per band.
    [TestMethod]
    public void Transfer_SetsTheRestoreStarsOfTheTable()
    {
        foreach ((int breakStars, int expected) in new[] { (15, 12), (20, 15), (22, 17), (25, 19), (30, 20) })
        {
            var rig = Setup(breakStars, recStars: 0);
            using (rig.Game)
            {
                Assert.IsTrue(CanTransfer(rig.Window), $"{breakStars} stars can transfer");
                Call(rig.Window, "TryTransfer");
                Assert.AreEqual(expected, rig.Recipient.Enhance!.Stars, $"a {breakStars}-star break restores to {expected}");
            }
        }
    }

    // The recipient's own potential, flame and grade are overwritten by the trace's, and the trace is used up.
    [TestMethod]
    public void Transfer_CopiesTheTraceRecords_AndUsesTheTraceUp()
    {
        var rig = Setup(22, recStars: 10);
        using (rig.Game)
        {
            Call(rig.Window, "TryTransfer");

            Assert.AreEqual(PotentialGrade.Epic, rig.Recipient.Enhance!.Grade, "the trace's grade wins");
            CollectionAssert.AreEqual(Potential(9), rig.Recipient.Enhance.Potential, "the trace's potential wins");
            CollectionAssert.AreEqual(Flame(24), rig.Recipient.Enhance.Flame, "the trace's flame wins");
            Assert.AreEqual(17, rig.Recipient.Enhance.Stars, "and the table's stars");
            Assert.IsNull(Inventory.FindBagPiece(rig.Chara, rig.Trace.Uid), "the trace is gone from the bag");
            Assert.AreEqual(1, Inventory.Used(rig.Chara, "equip"), "the bag keeps only the recipient");
        }
    }

    // A recipient of another item id does not transfer; nothing changes and the reason is the item id.
    [TestMethod]
    public void Transfer_RefusesADifferentItemId()
    {
        var rig = Setup(22, recStars: 10, recipientId: Boots);
        using (rig.Game)
        {
            Assert.IsFalse(CanTransfer(rig.Window), "different item ids cannot transfer");
            Call(rig.Window, "TryTransfer");
            Assert.AreEqual(10, rig.Recipient.Enhance!.Stars, "the recipient is untouched");
            Assert.AreEqual(PotentialGrade.Rare, rig.Recipient.Enhance.Grade);
            Assert.IsNotNull(Inventory.FindBagPiece(rig.Chara, rig.Trace.Uid), "the trace is still there");
        }
    }

    // A recipient whose stars are above the table value is refused (the trace may not pull them down); nothing changes.
    [TestMethod]
    public void Transfer_RefusesARecipientAboveTheTable()
    {
        var rig = Setup(22, recStars: 20); // 22 stars restore to 17, so 20 is too high
        using (rig.Game)
        {
            Assert.IsFalse(CanTransfer(rig.Window), "20 stars is above the 17 the trace restores");
            Call(rig.Window, "TryTransfer");
            Assert.AreEqual(20, rig.Recipient.Enhance!.Stars, "the recipient keeps its stars");
            Assert.IsNotNull(Inventory.FindBagPiece(rig.Chara, rig.Trace.Uid), "the trace is still there");
        }
    }

    // A worn recipient: the equipment window is already built (it holds the piece with its old 5 stars). The transfer rebuilds it
    // from the restored piece, so the box a player hovers and clicks shows the new stars, and the stats and appearance follow, no crash.
    [TestMethod]
    public void Transfer_AWornRecipient_RefreshesTheBuiltEquipWindow()
    {
        var rig = Setup(22, recStars: 5, wornRecipient: true);
        using (rig.Game)
        {
            var equip = UiWindow.List.OfType<EquipWindow>().Last();
            equip.Show = true;
            equip.Sync(); // the window is built with the worn recipient as it is now (5 stars)
            Assert.IsTrue(rig.Chara.Gear!.Contains(rig.Recipient), "the recipient is worn");
            Assert.AreEqual(5, WornPieceStars(equip), "the built box shows the old stars");

            Call(rig.Window, "TryTransfer");

            Assert.AreEqual(17, rig.Recipient.Enhance!.Stars, "the worn recipient takes the table's stars");
            Assert.IsNull(Inventory.FindBagPiece(rig.Chara, rig.Trace.Uid), "the trace is gone");
            equip.Sync(); // the game's per-frame sync: the box is rebuilt from the restored piece
            Assert.AreEqual(17, WornPieceStars(equip), "the rebuilt box shows the restored stars");
            Assert.AreSame(rig.Recipient, rig.Chara.Gear!.Single());
        }
    }

    // The stars of the piece the one worn box of the equipment window holds (what a player hovers and clicks).
    private static int WornPieceStars(EquipWindow window) => WornBox(window).Get<ItemTip>()!.Piece!()!.Enhance!.Stars;

    private static GameObject WornBox(EquipWindow window)
    {
        var found = new List<GameObject>();
        void Walk(GameObject o)
        {
            if (o.Get<ItemTip>() != null && o.Get<Button>() != null) found.Add(o);
            foreach (var c in o.Children) Walk(c);
        }
        Walk(window.Host);
        return found.Single();
    }

    // The two slots take only the right kind: the top slot a trace, the recipient slot a real equip (never a trace, never a
    // non-equipment item).
    [TestMethod]
    public void SelectSlots_RefuseTheWrongKind()
    {
        var rig = Setup(22, recStars: 0);
        using (rig.Game)
        {
            Assert.IsFalse(rig.Window.SelectTrace(rig.Recipient.Uid), "the trace slot refuses a real equip");
            Assert.IsFalse(rig.Window.SelectRecipient(rig.Trace.Uid), "the recipient slot refuses a trace");

            int potion = TestGame.Get<List<int>>(rig.Game, "_potions")[0]; // a consumable: no equip slot, so CanEnhancePiece says no
            var potionPiece = rig.Chara.NewPiece(potion);
            Assert.IsTrue(Inventory.AddPiece(rig.Chara, potionPiece));
            Assert.IsFalse(rig.Window.SelectRecipient(potionPiece.Uid), "the recipient slot refuses a non-equipment item");
        }
    }
}
