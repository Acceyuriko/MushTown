using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class PetThresholdTests
{
    private sealed record Rig(MushTownGame Game, EquipWindow Equip, Scene Scene, CharaSlot Chara) : IDisposable
    {
        public void Dispose() => Game.Dispose();
    }

    private static Rig Setup()
    {
        var chara = new CharaSlot { Name = "hero" };
        var game = TestGame.Loaded("pet-threshold-tests.png", chara);
        try
        {
            var equip = UiWindow.List.OfType<EquipWindow>().Last();
            var scene = TestGame.Get<Scene>(game, "_uiScene");
            equip.Scene = scene;
            equip.Pos = new Point(500, 162);
            equip.Show = true;
            equip.ShowPet();
            scene.Add(equip.Host);
            equip.Sync();
            scene.Layout();
            return new Rig(game, equip, scene, chara);
        }
        catch { game.Dispose(); throw; }
    }

    private static void Click(Rig rig, int x, int y) => rig.Scene.Click(rig.Equip.Pos.X + x, rig.Equip.Pos.Y + y);

    [TestMethod]
    public void ThresholdButtonsAndSliders_AreIndependentAndReachBothEnds()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            Click(rig, 268, 398); // HP +
            Click(rig, 327, 398); // MP +
            Assert.AreEqual(1, rig.Chara.PetHpThreshold);
            Assert.AreEqual(1, rig.Chara.PetMpThreshold);
            Click(rig, 245, 398); // HP -
            Assert.AreEqual(0, rig.Chara.PetHpThreshold);
            Assert.AreEqual(1, rig.Chara.PetMpThreshold);
            Click(rig, 235, 419); // HP track, left end
            rig.Equip.DragPart(false, rig.Equip.Pos.X + 500, rig.Equip.Pos.Y + 419);
            Assert.AreEqual(100, rig.Chara.PetHpThreshold);
            Assert.AreEqual(1, rig.Chara.PetMpThreshold);
            Click(rig, 245, 398); // HP - from 100
            Assert.AreEqual(99, rig.Chara.PetHpThreshold);
            Click(rig, 273, 419); // grab the displayed knob without moving it
            rig.Equip.DragPart(false, rig.Equip.Pos.X + 273, 0);
            Assert.AreEqual(99, rig.Chara.PetHpThreshold);
            Click(rig, 294, 419); // MP track
            rig.Equip.DragPart(false, rig.Equip.Pos.X - 100, rig.Equip.Pos.Y + 419);
            Assert.AreEqual(0, rig.Chara.PetMpThreshold);
            Assert.AreEqual(99, rig.Chara.PetHpThreshold);
        }
    }

    [TestMethod]
    public void ReleaseOutsideCloseAndPageSwitch_StopDragging()
    {
        using var rig = Setup();
        using (rig.Game)
        {
            Click(rig, 235, 419);
            rig.Equip.DragPart(false, rig.Equip.Pos.X + 600, 0);
            int value = rig.Chara.PetHpThreshold;
            rig.Equip.DragPart(true, rig.Equip.Pos.X, 0);
            Assert.AreEqual(value, rig.Chara.PetHpThreshold);

            Click(rig, 235, 419);
            rig.Equip.Hide();
            value = rig.Chara.PetHpThreshold;
            rig.Equip.DragPart(true, rig.Equip.Pos.X + 600, 0);
            Assert.AreEqual(value, rig.Chara.PetHpThreshold);

            rig.Equip.Show = true;
            Click(rig, 294, 419);
            rig.Equip.ShowOutfits();
            value = rig.Chara.PetMpThreshold;
            rig.Equip.DragPart(true, rig.Equip.Pos.X + 600, 0);
            Assert.AreEqual(value, rig.Chara.PetMpThreshold);
        }
    }
}
