using MushTown.Exporter;

namespace MushTown.Tests;

// The map bake applies a fixed t=0 draw order (410013608 back 1: slot 8 at
// -8 and slot 10 at -9), while a rig without the flag keeps setup slot order.
[TestClass]
public sealed class MapSpineBakeTests
{
    private static SkelReader.Rig Rig(List<SkelReader.DrawOrderKey> drawOrders)
    {
        var slots = new List<SkelReader.Slot>();
        var skin = new Dictionary<string, Dictionary<string, SkelReader.SkinAtt>>();
        for (int i = 0; i < 12; i++)
        {
            slots.Add(new SkelReader.Slot($"s{i}", 0, "box", -1, 0, -1));
            skin[$"s{i}"] = new Dictionary<string, SkelReader.SkinAtt>
            {
                ["box"] = new SkelReader.RegionAtt("box", "box", i * 100, 0, 0, 1, 1, 2, 2, -1, null),
            };
        }
        return new SkelReader.Rig(30, new List<SkelReader.Bone> { new("root", -1, 0, 0, 0, 1, 1, 0, 0, 0) },
            slots, new Dictionary<string, Dictionary<string, Dictionary<string, SkelReader.SkinAtt>>> { ["default"] = skin },
            new List<SkelReader.Anim>
            {
                new("", new(), new(), new(), drawOrders, 0, 0),
            });
    }

    private static int[] Order(RigBaker.BakedAnim baked)
    {
        var order = new int[baked.Slots.Count];
        for (int i = 0; i < order.Length; i++)
        {
            var v = baked.Slots[i].Frames[0].Verts;
            float cx = (v[0] + v[2] + v[4] + v[6]) / 4;
            order[i] = (int)Math.Round(cx / 100);
        }
        return order;
    }

    private static RigBaker.BakedAnim Bake(List<SkelReader.DrawOrderKey> drawOrders, bool apply)
    {
        var atlas = Atlas.Parse("page.png\nsize: 16,16\npma: true\n\nbox\nbounds: 0,0,2,2\n");
        return RigBaker.Bake(Rig(drawOrders), atlas, 0, 0, 1, null, apply);
    }

    [TestMethod]
    public void FixedT0DrawOrder_MovesSlots8And10ToTheFront()
    {
        var keys = new List<SkelReader.DrawOrderKey>
        {
            new(0, new List<(int, int)> { (8, -8), (10, -9) }),
        };
        CollectionAssert.AreEqual(
            new[] { 8, 10, 0, 1, 2, 3, 4, 5, 6, 7, 9, 11 },
            Order(Bake(keys, true)));
    }

    [TestMethod]
    public void WithoutApply_OrWithoutTimeline_KeepsSetupOrder()
    {
        var keys = new List<SkelReader.DrawOrderKey>
        {
            new(0, new List<(int, int)> { (8, -8), (10, -9) }),
        };
        CollectionAssert.AreEqual(Enumerable.Range(0, 12).ToArray(), Order(Bake(keys, false)));
        CollectionAssert.AreEqual(Enumerable.Range(0, 12).ToArray(), Order(Bake(new(), true)));
    }

    [TestMethod]
    public void DrawOrderAfterT0_IsNotBaked()
    {
        var keys = new List<SkelReader.DrawOrderKey>
        {
            new(0, new List<(int, int)> { (8, -8) }),
            new(1, new List<(int, int)> { (8, -8) }),
        };
        Assert.ThrowsException<InvalidDataException>(() => Bake(keys, true));
    }
}
