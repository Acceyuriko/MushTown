using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207161103: a Star Force attempt destroyed a piece and the game crashed. The equipment window (open, showing the worn piece) was not rebuilt, and a click on
// the stale slot read the destroyed piece (EquipWindow.ClickWorn: Sequence contains no matching element). Every path below runs the real window code with a fixed roll:
// click (Attempt) -> show -> the show ends -> rebuild, then touches what the destroy leaves behind.
[TestClass]
public class DestroyedPieceTests
{
    private const int Glove = 1082609;
    private const int Boots = 1072968; // Pensalir Boots: a second piece of another slot

    private static T Get<T>(object o, string field) =>
        (T)o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    private static void SetField(object o, string name, object? value) =>
        o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    private static object? Call(object o, string method, params object[] args) =>
        o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    private sealed record Rig(MushTownGame Game, EnhanceWindow Enhance, EquipWindow Equip, CharaSlot Chara, EquipPiece Worn, EquipPiece Bagged) : IDisposable
    {
        public void Dispose() => Game.Dispose();
    }

    // A character wearing one 16-star glove and holding another in the bag; the equipment window is open (built) and the enhancement window shows the piece of the given Uid.
    private static Rig Setup(bool enhanceWorn)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 10_000_000_000L };
        var worn = chara.NewPlainPiece(Glove);
        worn.Enhance = new EquipEnhance { Stars = 16 };
        chara.Gear = new List<EquipPiece> { worn };
        var bagged = chara.NewPlainPiece(Boots);
        bagged.Enhance = new EquipEnhance { Stars = 16 };
        Assert.IsTrue(Inventory.AddPiece(chara, bagged));
        var game = TestGame.Loaded("destroyed-piece.png", chara);
        try
        {
            var equip = UiWindow.List.OfType<EquipWindow>().Last(); // TestGame cleared the list, so these are this game's windows
            var enhance = UiWindow.List.OfType<EnhanceWindow>().Last();
            equip.Show = true;
            equip.Sync(); // built with the worn glove in its box
            enhance.SelectPiece(enhanceWorn ? worn.Uid : bagged.Uid);
            return new Rig(game, enhance, equip, chara, worn, bagged);
        }
        catch { game.Dispose(); throw; }
    }

    // The show runs to its end through the window's own tree (the layer's Update ends it).
    private static void RunShowToTheEnd(EnhanceWindow window)
    {
        var play = Get<EnhanceFxPlay?>(window, "_play")!;
        window.Build();
        TreeUpdate.UpdateObject(window.Host, (play.Show!.TotalMs + 1) / 1000f);
    }

    // Every box of the equipment window that holds a piece: what a player can click or hover.
    private static List<GameObject> WornBoxes(EquipWindow window)
    {
        var found = new List<GameObject>();
        void Walk(GameObject o)
        {
            if (o.Get<ItemTip>() != null && o.Get<Button>() != null) found.Add(o);
            foreach (var c in o.Children) Walk(c);
        }
        Walk(window.Host);
        return found;
    }

    [TestMethod]
    public void WornPieceDestroyed_TheEquipWindowDropsItsBox_AndNothingStaleCanBeClicked()
    {
        using var rig = Setup(enhanceWorn: true);
        using (rig.Game)
        {
            Assert.AreEqual(1, WornBoxes(rig.Equip).Count, "the worn glove has a box before the attempt");
            Call(rig.Enhance, "Attempt", 0.999); // 16 stars: a roll of 0.999 destroys
            RunShowToTheEnd(rig.Enhance);

            Assert.IsNull(rig.Chara.FindPiece(rig.Worn.Uid), "the worn piece is gone from the character (the SaveData holds this object: it is gone from the save)");
            rig.Equip.Sync(); // what the game does each frame
            Assert.AreEqual(0, WornBoxes(rig.Equip).Count, "the equipment window shows no box for it");
            Assert.AreEqual(0, (int)Call(rig.Enhance, "Piece")!, "the enhancement window shows an empty slot");
            rig.Enhance.Sync(); // the enhancement window rebuilds its page with the empty slot
        }
    }

    // The destroyed worn piece is in the hand (picked up from its box, then the attempt on it): putting it down or taking it off finds no piece and does nothing.
    [TestMethod]
    public void WornPieceDestroyedWhileHeld_TakingItOffDoesNotCrash()
    {
        using var rig = Setup(enhanceWorn: true);
        using (rig.Game)
        {
            rig.Game.PickUpWorn(Glove, false, rig.Worn.Uid);
            Call(rig.Enhance, "Attempt", 0.999);
            RunShowToTheEnd(rig.Enhance);
            Assert.IsFalse(rig.Game.TakeOffWorn(), "no piece to take off");
            rig.Game.ClearWornHand();
            Assert.AreEqual(0, rig.Chara.Gear!.Count);
            Assert.AreEqual(2, Inventory.Used(rig.Chara, "equip"), "the bagged boots and the trace of the destroyed gloves");
        }
    }

    [TestMethod]
    public void BaggedPieceDestroyed_TheBagAndTheWornPieceAreUntouched()
    {
        using var rig = Setup(enhanceWorn: false);
        using (rig.Game)
        {
            Call(rig.Enhance, "Attempt", 0.999);
            RunShowToTheEnd(rig.Enhance);
            Assert.IsNull(Inventory.FindBagPiece(rig.Chara, rig.Bagged.Uid));
            Assert.IsNotNull(rig.Chara.FindPiece(rig.Worn.Uid), "the worn piece stays");
            rig.Equip.Sync();
            Assert.AreEqual(1, WornBoxes(rig.Equip).Count);
            WornBoxes(rig.Equip).Single().Get<Button>()!.Press();
            rig.Enhance.Sync(); // the enhancement window rebuilds its page after the show
        }
    }

    [TestMethod]
    public void SafeguardedWornPiece_SurvivesTheDestroyRoll()
    {
        using var rig = Setup(enhanceWorn: true);
        using (rig.Game)
        {
            SetField(rig.Enhance, "_safeguard", true);
            Call(rig.Enhance, "Attempt", 0.999);
            RunShowToTheEnd(rig.Enhance);
            rig.Equip.Sync();
            Assert.IsNotNull(rig.Chara.FindPiece(rig.Worn.Uid));
            Assert.AreEqual(1, WornBoxes(rig.Equip).Count);
            Assert.AreEqual(1, Inventory.Used(rig.Chara, "equip"), "a safeguarded destroy is a fail: the bag still holds only the bagged piece, no trace");
            Assert.IsFalse(Enumerable.Range(0, Inventory.Capacity).Any(i => Inventory.PieceAt(rig.Chara, i)?.IsTrace == true), "no trace is made");
            WornBoxes(rig.Equip).Single().Get<Button>()!.Press();
            rig.Enhance.Sync(); // the enhancement window rebuilds its page after the show
        }
    }
}
