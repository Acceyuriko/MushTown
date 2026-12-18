using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The scroll every tip shares (the world map tip feeds it a key per node or link): a tall tip moves by the wheel
// to its end, and another hovered object or another content starts the offset again.
[TestClass]
public class TipScrollTests
{
    [TestMethod]
    public void ATallTipScrollsToTheEndAndStops()
    {
        var scroll = new TipScroll();
        var source = new GameObject();
        var size = new TipSize("a", 200, MushTownGame.GameHeight + 300);
        int max = size.Height - scroll.ViewHeight(size); // the room a tall tip has: the screen less the hint strip (layouts/panel-map.json tipScrollViewH)
        Assert.IsFalse(scroll.Update(source, size, 0, false)); // the first frame only records the wheel
        Assert.IsTrue(scroll.Update(source, size, -120, false)); // a notch down
        Assert.AreEqual(70, scroll.Y);
        for (int i = 2; i < 50; i++) Assert.IsTrue(scroll.Update(source, size, -120 * i, false));
        Assert.AreEqual(max, scroll.Y); // the end
        Assert.IsTrue(scroll.Update(source, size, -120 * 50, false)); // a notch at the end is still taken (the world must not scroll)
        Assert.AreEqual(max, scroll.Y);
        // A short tip has no room on that side: it never takes the wheel.
        Assert.IsFalse(scroll.Update(source, new TipSize("b", 200, 300), -120 * 51, false));
        Assert.AreEqual(0, scroll.Y);
    }

    [TestMethod]
    public void ANewSourceOrKeyStartsAtTheTop()
    {
        var scroll = new TipScroll();
        var source = new GameObject();
        var size = new TipSize("a", 200, MushTownGame.GameHeight + 300);
        scroll.Update(source, size, 0, false);
        Assert.IsTrue(scroll.Update(source, size, -120, false));
        Assert.AreEqual(70, scroll.Y);

        // The same text on another row: the source change starts again (no wheel delta in this frame).
        var other = new GameObject();
        Assert.IsFalse(scroll.Update(other, size, -120, false));
        Assert.AreEqual(0, scroll.Y);
        Assert.IsTrue(scroll.Update(other, size, -240, false));
        Assert.AreEqual(70, scroll.Y);

        // The same row, another content (the world map's next node or link): the key starts again.
        Assert.IsFalse(scroll.Update(other, new TipSize("b", 200, size.Height), -240, false));
        Assert.AreEqual(0, scroll.Y);
    }
}
