using MushTown.Shared;

namespace MushTown.Client.Tests;

// The runtime samples every 2.1 timeline the Boss rig uses: bones, slots,
// FFD, draw order and flips, plus loop/once/end and exact-time seeking.
[TestClass]
public sealed class BossSpineAnimatorTests
{
    private static SpineRigData Rig()
    {
        var data = new SpineRigData();
        data.Bones.Add(new SpineRigBone { Name = "root", Parent = -1, X = 10, Y = 20, FlipX = true });
        data.Bones.Add(new SpineRigBone { Name = "child", Parent = 0, X = 5 });
        data.Slots.Add(new SpineRigSlot { Name = "body", Bone = 0, Attachment = "a" });
        data.Slots.Add(new SpineRigSlot { Name = "mesh", Bone = 0, Attachment = "mesh" });
        data.Slots.Add(new SpineRigSlot { Name = "z1", Bone = 0 });
        data.Slots.Add(new SpineRigSlot { Name = "z2", Bone = 0 });
        data.Actions["stand"] = "anim";
        data.Animations["anim"] = new SpineRigAnimation
        {
            Duration = 2f,
            Bones = new List<SpineRigBoneTimeline>
            {
                new()
                {
                    Bone = 0,
                    Rotate = new List<SpineRigKey1>
                    {
                        new() { T = 0, V = 0 },
                        new() { T = 2, V = 90 },
                    },
                    Translate = new List<SpineRigKey2>
                    {
                        new() { T = 0, X = 0, Y = 0 },
                        new() { T = 2, X = 20, Y = 40 },
                    },
                    Scale = new List<SpineRigKey2>
                    {
                        new() { T = 0, X = 1, Y = 1 },
                        new() { T = 2, X = 2, Y = 1 },
                    },
                    FlipX = new List<SpineRigKeyFlip>
                    {
                        new() { T = 0, V = false },
                        new() { T = 1.5f, V = true },
                    },
                    FlipY = new List<SpineRigKeyFlip>
                    {
                        new() { T = 0, V = false },
                        new() { T = 2, V = true },
                    },
                },
            },
            Slots = new List<SpineRigSlotTimeline>
            {
                new()
                {
                    Slot = 0,
                    Attachment = new List<SpineRigAttachmentKey>
                    {
                        new() { T = 0, Name = "a" },
                        new() { T = 1, Name = "b" },
                        new() { T = 2, Name = null },
                    },
                    Color = new List<SpineRigColorKey>
                    {
                        new() { T = 0, R = 1, G = 1, B = 1, A = 1 },
                        new() { T = 2, R = 0, G = 0, B = 0, A = 0.5f },
                    },
                },
            },
            Ffd = new List<SpineRigFfdTimeline>
            {
                new()
                {
                    Slot = 1,
                    Attachment = "mesh",
                    Frames = new List<SpineRigFfdKey>
                    {
                        new() { T = 0, V = new[] { 0f, 0f, 0f, 0f } },
                        new() { T = 2, V = new[] { 10f, 20f, 30f, 40f } },
                    },
                },
            },
            DrawOrder = new List<SpineRigDrawOrder>
            {
                new() { T = 0, Offsets = new List<SpineRigDrawOrderOffset>() },
                new()
                {
                    T = 0.5f,
                    Offsets = new List<SpineRigDrawOrderOffset>
                    {
                        new() { Slot = 1, Offset = -1 },
                    },
                },
                new()
                {
                    T = 1f,
                    Offsets = new List<SpineRigDrawOrderOffset>
                    {
                        new() { Slot = 1, Offset = -1 },
                        new() { Slot = 3, Offset = -1 },
                    },
                },
                new() { T = 2f, Offsets = new List<SpineRigDrawOrderOffset>() },
            },
        };
        return data;
    }

    [TestMethod]
    public void Seek_SamplesBonesAndFlips()
    {
        var animator = new BossSpineAnimator(Rig());
        Assert.IsTrue(animator.Bones[0].FlipX); // the setup flip, before any animation

        animator.Play("stand", false);
        Assert.IsFalse(animator.Bones[0].FlipX); // the flip timeline overrides setup, it does not XOR

        animator.Seek(1f);
        float scaleX = 1.5f;
        float cos = MathF.Cos(MathF.PI / 4f) * scaleX;
        float sin = MathF.Sin(MathF.PI / 4f);
        Assert.AreEqual(20f, animator.Bones[0].X, 1e-4f);
        Assert.AreEqual(40f, animator.Bones[0].Y, 1e-4f);
        Assert.AreEqual(cos, animator.Bones[0].M00, 1e-4f);
        Assert.AreEqual(-sin, animator.Bones[0].M01, 1e-4f);
        Assert.AreEqual(cos, animator.Bones[0].M10, 1e-4f);
        Assert.AreEqual(sin, animator.Bones[0].M11, 1e-4f);
        Assert.AreEqual(5f * cos + 20f, animator.Bones[1].X, 1e-4f);
        Assert.AreEqual(5f * cos + 40f, animator.Bones[1].Y, 1e-4f);
        Assert.IsFalse(animator.Bones[0].FlipX);
        Assert.IsFalse(animator.Bones[0].FlipY);

        animator.Seek(1.6f);
        Assert.IsTrue(animator.Bones[0].FlipX);
        Assert.IsFalse(animator.Bones[0].FlipY);

        animator.Seek(2f);
        Assert.IsTrue(animator.Bones[0].FlipY);
    }

    [TestMethod]
    public void Seek_SamplesSlotsFfdAndDrawOrder()
    {
        var animator = new BossSpineAnimator(Rig());
        animator.Play("stand", false);

        animator.Seek(0.25f);
        Assert.AreEqual("a", animator.Attachments[0]);
        Assert.AreEqual(0.875f, animator.Colors[0], 1e-5f);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, animator.DrawOrder);
        CollectionAssert.AreEqual(new[] { 1.25f, 2.5f, 3.75f, 5f }, animator.Ffds[1]);

        animator.Seek(0.5f);
        Assert.AreEqual(0.75f, animator.Colors[0], 1e-5f);
        CollectionAssert.AreEqual(new[] { 1, 0, 2, 3 }, animator.DrawOrder);
        CollectionAssert.AreEqual(new[] { 2.5f, 5f, 7.5f, 10f }, animator.Ffds[1]);

        animator.Seek(0.75f);
        CollectionAssert.AreEqual(new[] { 1, 0, 2, 3 }, animator.DrawOrder);

        animator.Seek(1f);
        Assert.AreEqual("b", animator.Attachments[0]);
        Assert.AreEqual(0.5f, animator.Colors[0], 1e-5f);
        Assert.AreEqual(0.75f, animator.Colors[3], 1e-5f);
        CollectionAssert.AreEqual(new[] { 5f, 10f, 15f, 20f }, animator.Ffds[1]);
        CollectionAssert.AreEqual(new[] { 1, 0, 3, 2 }, animator.DrawOrder);

        animator.Seek(1.5f);
        CollectionAssert.AreEqual(new[] { 1, 0, 3, 2 }, animator.DrawOrder);

        animator.Seek(2f);
        Assert.IsNull(animator.Attachments[0]);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, animator.DrawOrder);
    }

    [TestMethod]
    public void Seek_SamplesSteppedAndBezierCurves()
    {
        var data = new SpineRigData();
        data.Bones.Add(new SpineRigBone { Name = "step" });
        data.Bones.Add(new SpineRigBone { Name = "bezier" });
        data.Animations["curve"] = new SpineRigAnimation
        {
            Duration = 2f,
            Bones = new List<SpineRigBoneTimeline>
            {
                new()
                {
                    Bone = 0,
                    Translate = new List<SpineRigKey2>
                    {
                        new() { T = 0, X = 1, Y = 2, C = Array.Empty<float>() },
                        new() { T = 2, X = 10, Y = 20 },
                    },
                },
                new()
                {
                    Bone = 1,
                    Translate = new List<SpineRigKey2>
                    {
                        new() { T = 0, X = 0, Y = 0, C = new[] { 1f / 3f, 0f, 2f / 3f, 1f } },
                        new() { T = 2, X = 100, Y = 200 },
                    },
                },
            },
        };
        var animator = new BossSpineAnimator(data);
        animator.Play("curve", false);
        animator.Seek(0.5f);
        Assert.AreEqual(1f, animator.Bones[0].X, 1e-5f);
        Assert.AreEqual(2f, animator.Bones[0].Y, 1e-5f);
        Assert.AreEqual(15.625f, animator.Bones[1].X, 1e-3f);
        Assert.AreEqual(31.25f, animator.Bones[1].Y, 1e-3f);
    }

    [TestMethod]
    public void Update_LoopsAndEnds_AndSeekIsDeterministic()
    {
        var animator = new BossSpineAnimator(Rig());
        animator.Play("stand", true);
        animator.Update(5f);
        Assert.AreEqual(1f, animator.Time, 1e-5f);
        Assert.IsFalse(animator.Ended);

        animator.Play("anim", false);
        animator.Update(2.5f);
        Assert.AreEqual(2f, animator.Time, 1e-5f);
        Assert.IsTrue(animator.Ended);
        Assert.IsTrue(animator.Bones[0].FlipY);
        animator.Update(5f);
        Assert.AreEqual(2f, animator.Time, 1e-5f);

        animator.Seek(0.5f);
        Assert.IsFalse(animator.Ended);
        float x = animator.Bones[0].X;
        float y = animator.Bones[0].Y;
        animator.Seek(1.5f);
        animator.Seek(0.5f);
        Assert.AreEqual(x, animator.Bones[0].X, 1e-6f);
        Assert.AreEqual(y, animator.Bones[0].Y, 1e-6f);
    }

    [TestMethod]
    public void Play_ResolvesWzActionAndSkeletonAnimation()
    {
        var animator = new BossSpineAnimator(Rig());
        animator.Play("stand", false);
        Assert.AreEqual("anim", animator.AnimationName);
        animator.Play("anim", false);
        Assert.AreEqual("anim", animator.AnimationName);
        animator.PlayAnimation("anim", false);
        Assert.AreEqual("anim", animator.AnimationName);
        Assert.ThrowsException<InvalidDataException>(() => animator.Play("hit1", false));
    }

    [TestMethod]
    public void SlotVisibility_StaysHiddenAcrossPlayAndSeek()
    {
        var animator = new BossSpineAnimator(Rig());
        Assert.IsFalse(animator.IsSlotHidden(0));
        animator.SetSlotVisible("body", false);
        Assert.IsTrue(animator.IsSlotHidden(0));
        animator.Play("stand", true);
        animator.Seek(1f);
        Assert.IsTrue(animator.IsSlotHidden(0));
        animator.SetSlotVisible("body", true);
        Assert.IsFalse(animator.IsSlotHidden(0));
        Assert.ThrowsException<InvalidDataException>(() => animator.SetSlotVisible("missing", false));
    }

    [TestMethod]
    public void Seek_CanIgnoreFlipTimelinesForPreview()
    {
        var animator = new BossSpineAnimator(Rig());
        animator.Play("stand", false);
        animator.Seek(0.5f);
        Assert.IsFalse(animator.Bones[0].FlipX);

        animator.IgnoreFlipTimelines = true;
        animator.Seek(0.5f);
        Assert.IsTrue(animator.Bones[0].FlipX);
        animator.Seek(2f);
        Assert.IsTrue(animator.Bones[0].FlipX);
        Assert.IsFalse(animator.Bones[0].FlipY);

        animator.IgnoreFlipTimelines = false;
        animator.Seek(2f);
        Assert.IsTrue(animator.Bones[0].FlipY);
    }

    [TestMethod]
    public void NoFlip_DecidesFlip_AndMirroredVertexXIsAroundTheRoot()
    {
        Assert.IsFalse(BossSpineRig.ShouldFlip(true, true)); // NoFlip, facing right: no flip
        Assert.IsFalse(BossSpineRig.ShouldFlip(false, true));
        Assert.IsTrue(BossSpineRig.ShouldFlip(true, false));
        Assert.IsFalse(BossSpineRig.ShouldFlip(false, false));
        Assert.AreEqual(70f, BossSpineRig.VertexX(20f, 50, false));
        Assert.AreEqual(30f, BossSpineRig.VertexX(20f, 50, true));
    }

    [TestMethod]
    public void Seek_WrapsRotateDeltaBetweenKeys()
    {
        var data = new SpineRigData();
        data.Bones.Add(new SpineRigBone { Name = "root", Parent = -1 });
        data.Animations["turn"] = new SpineRigAnimation
        {
            Duration = 1f,
            Bones = new List<SpineRigBoneTimeline>
            {
                new()
                {
                    Bone = 0,
                    Rotate = new List<SpineRigKey1>
                    {
                        new() { T = 0, V = 0 },
                        new() { T = 1, V = 270 },
                    },
                },
            },
        };
        var animator = new BossSpineAnimator(data);
        animator.Play("turn", false);
        animator.Seek(0.5f);
        Assert.AreEqual(-45f, animator.Bones[0].Rotation, 1e-4f);
        animator.Seek(1f);
        Assert.AreEqual(270f, animator.Bones[0].Rotation, 1e-4f);
    }
}
