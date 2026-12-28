using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207163805 on the client side: an Equipment Trace in the bag cannot be dropped (the hand keeps it, the local ground and the online path get nothing), and
// the enhancement window forbids an attempt that can break a piece while the equip bag is full (a break needs one empty cell for the trace).
[TestClass]
public class EquipTraceClientTests
{
    private const int Glove = 1082609;
    private const int MapId = 10000;

    private static T Field<T>(object o, string name) =>
        (T)typeof(MushTownGame).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    private static void SetField(object o, string name, object? value) =>
        typeof(MushTownGame).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    private static object? Call(object o, string method, params object[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    // A game on the map with one character and the glove in its item table (the shot path keeps it silent and off the disk).
    private static MushTownGame NewGame(CharaSlot chara)
    {
        var game = new MushTownGame(new ShotOptions { Path = "equip-trace.png" }, false, null);
        try
        {
            TestGame.EmptyInput(game);
            var save = new SaveData();
            save.Slots[0] = chara;
            TestGame.Get<CharaSession>(game, "_session").Save = save;
            TestGame.Get<CharaSession>(game, "_session").Slot = 0;
            TestGame.Get<MapSession>(game, "_mapSession").StandUp(MapId);
            Field<Dictionary<int, ItemData>>(game, "_items")[Glove] = new ItemData { ItemId = Glove, Name = "Glove", Slot = "Gv", ReqLevel = 140 };
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    // A real local world; DropFromBag with a trace returns before it ever reaches the ground.
    [TestMethod]
    public void ATrace_CannotBeDropped()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        Inventory.Ensure(chara);
        var trace = chara.NewPlainPiece(Glove);
        trace.TraceOf = Glove;
        trace.Enhance = new EquipEnhance { Stars = 17 };
        Assert.IsTrue(Inventory.AddPiece(chara, trace));

        using var game = NewGame(chara);
        typeof(MushTownGame).GetMethod("StartLocalWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, null);

        game.DropFromBag(chara, "equip", Glove, 1, trace.Uid);

        Assert.AreEqual(1, Inventory.Used(chara, "equip"), "the trace stays in the bag");
        Assert.AreSame(trace, Inventory.FindBagPiece(chara, trace.Uid));
        Assert.AreEqual(0, Field<Dictionary<int, DropArt>>(game, "_drops").Count, "nothing falls on the ground");
    }

    // The full bag blocks a 19-star (can break) attempt before the click; a 14-star one (cannot break) is fine; with one cell freed the 19-star one is fine again.
    [TestMethod]
    public void AFullBag_BlocksAnAttemptThatCanBreakThePiece()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var worn = chara.NewPlainPiece(Glove);
        worn.Enhance = new EquipEnhance { Stars = 19 };
        chara.Gear = new List<EquipPiece> { worn };
        Inventory.Ensure(chara);
        while (Inventory.Used(chara, "equip") < Inventory.Capacity) Inventory.AddPiece(chara, chara.NewPlainPiece(Glove));

        using var game = TestGame.Loaded("equip-trace-bagfull.png", chara);
        var window = UiWindow.List.OfType<EnhanceWindow>().Last();
        window.SelectPiece(worn.Uid);

        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));
        Assert.IsFalse((bool)Call(window, "CanEnhance")!, "19 stars can break and the bag is full: the Enhance button is disabled");

        worn.Enhance!.Stars = 14;
        Assert.IsTrue((bool)Call(window, "CanEnhance")!, "14 stars cannot break: a full bag is fine");

        worn.Enhance!.Stars = 19;
        Assert.IsTrue(Inventory.RemovePiece(chara, Inventory.PieceAt(chara, 0)!.Uid), "clear one cell");
        Assert.IsTrue((bool)Call(window, "CanEnhance")!, "an empty cell lets the 19-star attempt run");
    }

    // A trace cannot go into the enhancement window (its ItemId is the original piece's, but enhancing it would pollute the stars the next ticket restores):
    // SelectPiece refuses it and nothing is on show. A real piece still goes in.
    [TestMethod]
    public void ATrace_CannotBeSelectedIntoTheEnhanceWindow()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        Inventory.Ensure(chara);
        var trace = chara.NewPlainPiece(Glove);
        trace.TraceOf = Glove;
        trace.Enhance = new EquipEnhance { Stars = 19 };
        Assert.IsTrue(Inventory.AddPiece(chara, trace));
        var real = chara.NewPlainPiece(Glove);
        real.Enhance = new EquipEnhance { Stars = 10 };
        Assert.IsTrue(Inventory.AddPiece(chara, real));

        using var game = TestGame.Loaded("equip-trace-select.png", chara);
        var window = UiWindow.List.OfType<EnhanceWindow>().Last();

        Assert.IsFalse(window.SelectPiece(trace.Uid), "a trace is refused");
        Assert.IsNull(Call(window, "Selected"), "nothing is on show after the refused trace");

        Assert.IsTrue(window.SelectPiece(real.Uid), "a real piece still goes in");
    }

    // Safeguard changes the bag-full rule: with Safeguard on, a 16-star attempt turns a destroy into a fail, so it leaves no trace and needs
    // no empty cell (a full bag is fine); with Safeguard off the same attempt can break the piece, so a full bag disables it.
    [TestMethod]
    public void Safeguard_On_AFullBag_DoesNotBlockTheAttempt()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var worn = chara.NewPlainPiece(Glove);
        worn.Enhance = new EquipEnhance { Stars = 16 };
        chara.Gear = new List<EquipPiece> { worn };
        Inventory.Ensure(chara);
        while (Inventory.Used(chara, "equip") < Inventory.Capacity) Inventory.AddPiece(chara, chara.NewPlainPiece(Glove));

        using var game = TestGame.Loaded("equip-trace-safeguard.png", chara);
        var window = UiWindow.List.OfType<EnhanceWindow>().Last();
        window.SelectPiece(worn.Uid);

        SetSafeguard(window, true);
        Assert.IsTrue((bool)Call(window, "CanEnhance")!, "Safeguard turns the destroy into a fail: no trace, no cell needed, a full bag is fine");

        SetSafeguard(window, false);
        Assert.IsFalse((bool)Call(window, "CanEnhance")!, "without Safeguard the attempt can break the piece: a full bag disables it");

        static void SetSafeguard(EnhanceWindow w, bool value) =>
            w.GetType().GetField("_safeguard", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(w, value);
    }
}
