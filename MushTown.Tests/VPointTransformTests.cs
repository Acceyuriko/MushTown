using MushTown.Shared;

namespace MushTown.Tests;

// The V point -> Nodestone conversion (T-20261201163908, C2): 2 V points become 1 Nodestone (VMatrixData.TransformValue), the V points are paid and the Nodestones go to the USE bag.
[TestClass]
public class VPointTransformTests
{
    [TestMethod]
    public void TryTransform_PaysTwoVPointsPerNodestone_AndPutsThemInTheBag()
    {
        var data = new VMatrixData(); // TransformValue 2
        var chara = new CharaSlot { VPoints = 1000 };
        Inventory.Ensure(chara);
        Assert.AreEqual(500, data.MaxTransform(chara));
        Assert.IsTrue(data.TryTransform(chara, 7));
        Assert.AreEqual(986, chara.VPoints); // 1000 - 2 x 7
        Assert.AreEqual(7, Inventory.Count(chara, "use", ItemData.Nodestone));
    }

    [TestMethod]
    public void TryTransform_RefusesWhenTheVPointsAreShort_OrTheCountIsUnderOne()
    {
        var data = new VMatrixData();
        var chara = new CharaSlot { VPoints = 10 };
        Inventory.Ensure(chara);
        Assert.IsFalse(data.TryTransform(chara, 6)); // 12 V points, the character has 10
        Assert.IsFalse(data.TryTransform(chara, 0));
        Assert.AreEqual((10, 0), (chara.VPoints, Inventory.Count(chara, "use", ItemData.Nodestone)));
    }

    // The V points and the bag keep the conversion across a save and a load.
    [TestMethod]
    public void TryTransform_SurvivesTheSaveRoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.VPoints = 500;
            int before = Inventory.Count(chara, "use", ItemData.Nodestone);
            Assert.IsTrue(new VMatrixData().TryTransform(chara, 20));
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(460, loaded.VPoints); // 500 - 2 x 20
            Assert.AreEqual(before + 20, Inventory.Count(loaded, "use", ItemData.Nodestone));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
