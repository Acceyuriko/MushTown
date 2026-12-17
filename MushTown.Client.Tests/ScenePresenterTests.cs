namespace MushTown.Client.Tests;

// T-20261212103424: the window point to game pixel conversion for several back buffer sizes, with no game.
[TestClass]
public class ScenePresenterTests
{
    [TestMethod]
    public void ToGame_AtTheGameSize_IsTheIdentity()
    {
        Assert.AreEqual((100, 50), ScenePresenter.ToGame(100, 50, 1366, 768));
        Assert.AreEqual((0, 0), ScenePresenter.ToGame(0, 0, 1366, 768));
        Assert.AreEqual((1365, 767), ScenePresenter.ToGame(1365, 767, 1366, 768));
    }

    [TestMethod]
    public void ToGame_AtDoubleSize_HalvesThePoint()
    {
        Assert.AreEqual((100, 50), ScenePresenter.ToGame(200, 100, 2732, 1536));
        Assert.AreEqual((1365, 767), ScenePresenter.ToGame(2731, 1535, 2732, 1536));
    }

    [TestMethod]
    public void ToGame_OnAWideWindow_SkipsTheBarsOnTheSides()
    {
        // 3000x1536: the image is 2732 wide, 134 pixels of bar on each side
        Assert.AreEqual((100, 50), ScenePresenter.ToGame(134 + 200, 100, 3000, 1536));
        Assert.AreEqual((-67, 0), ScenePresenter.ToGame(0, 0, 3000, 1536), "a point in the bar is outside the game image");
        Assert.AreEqual((-1, 50), ScenePresenter.ToGame(133, 100, 3000, 1536), "a point just left of the image rounds down, not toward zero");
    }

    [TestMethod]
    public void ToGame_OnATallWindow_SkipsTheBarsAboveAndBelow()
    {
        // 1366x1000: scale 1, the image is 768 high, 116 pixels of bar above and below
        Assert.AreEqual((100, 50), ScenePresenter.ToGame(100, 116 + 50, 1366, 1000));
        Assert.AreEqual((100, -116), ScenePresenter.ToGame(100, 0, 1366, 1000));
    }
}
