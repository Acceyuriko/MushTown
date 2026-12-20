using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class MobDataTests
{
    [TestMethod]
    public void BodyHeight_IsTheIdleOriginOrTheSpineHeight()
    {
        var normal = new MobData();
        normal.Actions.Add(new MobAction
        {
            Name = "stand",
            Frames = { new MobFrame { OriginY = 55 }, new MobFrame { OriginY = 58 } },
        });
        normal.Actions.Add(new MobAction { Name = "hit1", Frames = { new MobFrame { OriginY = 90 } } });
        Assert.AreEqual("stand", normal.Idle);
        Assert.AreEqual(55f, normal.BodyHeight);

        normal.Spine = new MobSpine { Idle = "attack4", Height = 401 };
        Assert.AreEqual("attack4", normal.Idle);
        Assert.AreEqual(401f, normal.BodyHeight);
    }
}
