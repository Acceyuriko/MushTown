using MushTown.Client;

namespace MushTown.Client.Tests;

// The anchor rule of a cast effect (MushTownGame.FxAnchorAt): a buff's cast layer follows its caster's feet every draw; every other effect stays at its spawn anchor. Spawn anchor here is (100,200), local feet (300,400).
[TestClass]
public class FxAnchorTests
{
    private static (float X, float Y) Anchor(bool follow, int actor, Func<int, (float X, float Y)?> peerAt)
        => MushTownGame.FxAnchorAt(follow, actor, 100f, 200f, 300f, 400f, peerAt);

    // A skill that does not follow (an attack) stays at the anchor it was spawned with, even if a peer is known.
    [TestMethod]
    public void FxAnchor_NotAFollower_StaysAtSpawnAnchor()
        => Assert.AreEqual((100f, 200f), Anchor(false, SkillFx.LocalActor, _ => (9f, 9f)));

    // A buff's cast layer on the local character draws at the local feet.
    [TestMethod]
    public void FxAnchor_ALocalFollower_DrawsAtTheLocalFeet()
        => Assert.AreEqual((300f, 400f), Anchor(true, SkillFx.LocalActor, _ => (9f, 9f)));

    // A buff's cast layer on a peer draws at that peer's position.
    [TestMethod]
    public void FxAnchor_APeerFollower_DrawsAtThePeer()
        => Assert.AreEqual((50f, 60f), Anchor(true, 2, id => id == 2 ? (50f, 60f) : null));

    // A follower whose actor has no position yet falls back to its spawn anchor.
    [TestMethod]
    public void FxAnchor_AFollowerWithNoPosition_FallsBackToSpawnAnchor()
        => Assert.AreEqual((100f, 200f), Anchor(true, 7, _ => null));
}
