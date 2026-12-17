using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class TextureResourcesTests
{
    [TestMethod]
    public void UploadBudgetUsesPreviousBusyTimeAndMinimum()
    {
        using var game = TestGame.Loaded("budget.png", new CharaSlot());
        TestGame.Set(game, "_perfBusyMs", 1.0);
        Assert.AreEqual(10.0, (double)TestGame.Call(game, "NextUploadBudgetMs")!);
        TestGame.Set(game, "_perfBusyMs", 30.0);
        Assert.AreEqual(2.0, (double)TestGame.Call(game, "NextUploadBudgetMs")!);
    }
}
