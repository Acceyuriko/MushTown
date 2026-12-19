using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261218142536: --final-ratio must reach the local world, not only the hit pipeline.
[TestClass]
public class FinalRatioTests
{
    [TestMethod]
    public void FinalRatio_ReachesTheLocalWorld()
    {
        using var game = TestGame.Loaded("final-ratio.png", new CharaSlot(), finalRatio: 2);
        var map = TestGame.Get<MapSession>(game, "_mapSession");
        map.StandUp(10000);
        TestGame.Call(game, "StartLocalWorld");
        Assert.AreEqual(2, map.Local!.FinalRatio);
    }
}
