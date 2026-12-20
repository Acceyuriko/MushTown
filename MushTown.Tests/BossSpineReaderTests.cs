using System.Buffers.Binary;
using System.Text;
using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

// A hand-built 2.1 binary with nonessential fields, a weighted mesh using
// the 2.1 float-length influence stream, every timeline kind, curves, and
// event string fallback. It checks values, not just that parsing returns.
[TestClass]
public sealed class BossSpineReaderTests
{
    private const string AtlasText =
        "page.png\nsize: 8,8\nformat: RGBA8888\nfilter: Linear,Linear\nrepeat: none\n" +
        "box\n  rotate: false\n  xy: 0, 0\n  size: 2, 2\n  orig: 2, 2\n  offset: 0, 0\n  index: -1\n";

    [TestMethod]
    public void Read_TwoOneBinary_ParsesRigAndAllTimelineKinds()
    {
        var result = SkelReader21.Read(BuildRig(), Atlas.Parse(AtlasText));
        var data = result.Data;

        Assert.AreEqual("2.1.27", result.Version);
        Assert.AreEqual("h", result.Hash);
        Assert.AreEqual(10f, data.Width, 1e-5f);
        Assert.AreEqual(20f, data.Height, 1e-5f);
        Assert.AreEqual("page.png", data.Pages[0].Name);
        Assert.IsFalse(data.Pages[0].Pma);

        Assert.AreEqual(2, data.Bones.Count);
        var root = data.Bones[0];
        Assert.AreEqual("root", root.Name);
        Assert.AreEqual(-1, root.Parent);
        Assert.AreEqual(5f, root.X, 1e-5f);
        Assert.AreEqual(6f, root.Y, 1e-5f);
        var child = data.Bones[1];
        Assert.AreEqual("child", child.Name);
        Assert.AreEqual(0, child.Parent);
        Assert.AreEqual(30f, child.Rotation, 1e-5f);
        Assert.AreEqual(3f, child.Length, 1e-5f);
        Assert.IsTrue(child.FlipX);
        Assert.IsFalse(child.InheritScale);
        Assert.IsTrue(child.InheritRotation);

        Assert.AreEqual(1, data.Ik.Count);
        Assert.AreEqual("ik", data.Ik[0].Name);
        CollectionAssert.AreEqual(new[] { 0 }, data.Ik[0].Bones);
        Assert.AreEqual(0, data.Ik[0].Target);
        Assert.AreEqual(0.5f, data.Ik[0].Mix, 1e-5f);
        Assert.AreEqual(-1, data.Ik[0].BendDirection);

        Assert.AreEqual(1, data.Slots.Count);
        var slot = data.Slots[0];
        Assert.AreEqual("body", slot.Name);
        Assert.AreEqual(0, slot.Bone);
        Assert.AreEqual("box", slot.Attachment);
        Assert.AreEqual(128f / 255f, slot.Color[0], 1e-4f);
        Assert.AreEqual(1f, slot.Color[1], 1e-4f);
        Assert.AreEqual(0f, slot.Color[2], 1e-4f);
        Assert.AreEqual(0f, slot.Color[3], 1e-4f);
        Assert.AreEqual(0, slot.Blend);

        Assert.AreEqual(1, data.Events.Count);
        Assert.AreEqual("ev", data.Events[0].Name);
        Assert.AreEqual(-3, data.Events[0].Int);
        Assert.AreEqual(2.5f, data.Events[0].Float, 1e-5f);
        Assert.AreEqual("def", data.Events[0].String);

        var skin = data.Skins["default"]["body"];
        Assert.AreEqual(4, skin.Count);
        var region = skin["box"];
        Assert.AreEqual(0, region.Type);
        Assert.AreEqual(0, region.Page);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3 }, region.Triangles);
        float[] regionVerts = { 0, 1, 0, 3, 2, 3, 2, 1 };
        for (int i = 0; i < regionVerts.Length; i++)
            Assert.AreEqual(regionVerts[i], region.Vertices[i], 1e-4f, $"region vertex {i}");
        float[] regionUvs = { 0, 0.25f, 0, 0, 0.25f, 0, 0.25f, 0.25f };
        for (int i = 0; i < regionUvs.Length; i++)
            Assert.AreEqual(regionUvs[i], region.Uvs[i], 1e-4f, $"region uv {i}");

        Assert.AreEqual(1, skin["hit"].Type);
        CollectionAssert.AreEqual(new[] { -1f, 0f, 1f, 0f, 1f, 2f }, skin["hit"].Vertices);

        var mesh = skin["mesh"];
        Assert.AreEqual(2, mesh.Type);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 2f, 0f, 2f, 3f }, mesh.Vertices);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, mesh.Triangles);
        Assert.AreEqual(0.25f, mesh.Uvs[2], 1e-4f);

        var skinned = skin["skinned"];
        Assert.AreEqual(3, skinned.Type);
        CollectionAssert.AreEqual(new[] { 1f, 0f, 1f, 2f, 1f, 1f, 0f, 3f, 4f, 1f, 1f, 0f, 5f, 6f, 1f }, skinned.Vertices);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, skinned.Triangles);
        Assert.AreEqual(0.25f, skinned.Uvs[4], 1e-4f);

        Assert.AreEqual(1, data.Animations.Count);
        var anim = data.Animations["play"];
        Assert.AreEqual(1f, anim.Duration, 1e-5f);

        Assert.AreEqual(1, anim.Bones!.Count);
        var bone = anim.Bones[0];
        Assert.AreEqual(0, bone.Bone);
        Assert.AreEqual(2, bone.Rotate!.Count);
        CollectionAssert.AreEqual(new[] { 0.25f, 0f, 0.75f, 1f }, bone.Rotate[0].C);
        Assert.IsNull(bone.Rotate[1].C);
        Assert.AreEqual(90f, bone.Rotate[1].V, 1e-5f);
        Assert.AreEqual(2, bone.Translate!.Count);
        Assert.AreEqual(0, bone.Translate[0].C!.Length); // stepped
        Assert.AreEqual(5f, bone.Translate[1].X, 1e-5f);
        Assert.IsNull(bone.Scale![0].C); // linear
        Assert.AreEqual(2f, bone.Scale[1].X, 1e-5f);
        Assert.IsFalse(bone.FlipX![0].V);
        Assert.IsTrue(bone.FlipX[1].V);
        Assert.IsTrue(bone.FlipY![0].V);
        Assert.IsFalse(bone.FlipY[1].V);

        Assert.AreEqual(1, anim.Slots!.Count);
        var slotAnim = anim.Slots[0];
        Assert.AreEqual(0, slotAnim.Slot);
        Assert.AreEqual("box", slotAnim.Attachment![0].Name);
        Assert.AreEqual("mesh", slotAnim.Attachment[1].Name);
        Assert.AreEqual(0x11 / 255f, slotAnim.Color![0].R, 1e-4f);
        Assert.AreEqual(0x44 / 255f, slotAnim.Color[0].A, 1e-4f);
        CollectionAssert.AreEqual(new[] { 0.1f, 0.2f, 0.3f, 0.4f }, slotAnim.Color[0].C);
        Assert.AreEqual(1f, slotAnim.Color[1].A, 1e-5f);

        Assert.AreEqual(1, anim.Ik!.Count);
        Assert.AreEqual(2, anim.Ik[0].Frames.Count);
        Assert.AreEqual(-1, anim.Ik[0].Frames[0].Bend);
        Assert.AreEqual(0f, anim.Ik[0].Frames[0].C!.Length); // stepped
        Assert.AreEqual(1f, anim.Ik[0].Frames[1].Mix, 1e-5f);

        Assert.AreEqual(2, anim.Ffd!.Count);
        Assert.AreEqual("mesh", anim.Ffd[0].Attachment);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 2f, 0f, 2f, 3f }, anim.Ffd[0].Frames[0].V);
        CollectionAssert.AreEqual(new[] { 1f, 1f, 2f, 0f, 2f, 3f }, anim.Ffd[0].Frames[1].V);
        Assert.AreEqual("skinned", anim.Ffd[1].Attachment);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 0f, 0f, 0f, 0f }, anim.Ffd[1].Frames[0].V);
        CollectionAssert.AreEqual(new[] { 0.5f, 0.25f, 0f, 0f, 0f, 0f }, anim.Ffd[1].Frames[1].V);

        Assert.AreEqual(2, anim.DrawOrder!.Count);
        Assert.AreEqual(0.5f, anim.DrawOrder[0].T, 1e-5f);
        Assert.AreEqual(0, anim.DrawOrder[0].Offsets[0].Slot);
        Assert.AreEqual(-11, anim.DrawOrder[0].Offsets[0].Offset);
        Assert.AreEqual(1f, anim.DrawOrder[1].T, 1e-5f);
        Assert.AreEqual(0, anim.DrawOrder[1].Offsets[0].Slot);
        Assert.AreEqual(15, anim.DrawOrder[1].Offsets[0].Offset);

        Assert.AreEqual(2, anim.Events!.Count);
        Assert.AreEqual(-7, anim.Events[0].Int);
        Assert.AreEqual("evx", anim.Events[0].String);
        Assert.AreEqual("def", anim.Events[1].String); // no override: event default
    }

    [TestMethod]
    public void Read_Non21Version_Throws()
    {
        var b = new Bin();
        b.Str("h");
        b.Str("4.1.24");
        b.Float(1);
        b.Float(1);
        b.Bool(false);
        var ex = Assert.ThrowsException<InvalidDataException>(() => SkelReader21.Read(b.ToArray(), Atlas.Parse(AtlasText)));
        StringAssert.Contains(ex.Message, "not 2.1");
    }

    [TestMethod]
    public void Read_Utf8Names_KeepsFollowingFieldsAligned()
    {
        var b = new Bin();
        b.Str("h");
        b.Str("2.1.27");
        b.Float(10);
        b.Float(20);
        b.Bool(false);

        b.Varint(2);
        b.Str("骨"); // 3-byte UTF-8
        b.Varint(0);
        b.Float(1); b.Float(2); b.Float(1); b.Float(1); b.Float(0); b.Float(0);
        b.Bool(false); b.Bool(false); b.Bool(true); b.Bool(true);
        b.Str("é"); // 2-byte UTF-8
        b.Varint(1);
        b.Float(3); b.Float(4); b.Float(1); b.Float(1); b.Float(30); b.Float(5);
        b.Bool(false); b.Bool(false); b.Bool(true); b.Bool(true);

        b.Varint(0); // IK
        b.Varint(1); // slots
        b.Str("槽");
        b.Varint(0);
        b.Int(0xFFFFFFFF);
        b.Str(null);
        b.Bool(false);

        b.Varint(0); // default skin (empty)
        b.Varint(0); // extra skins
        b.Varint(0); // events
        b.Varint(1); // animations
        b.Str("é骨");
        b.Varint(0); // slot timelines
        b.Varint(0); // bone timelines
        b.Varint(0); // IK timelines
        b.Varint(0); // FFD timelines
        b.Varint(0); // draw order
        b.Varint(0); // event frames

        var data = SkelReader21.Read(b.ToArray(), Atlas.Parse(AtlasText)).Data;
        Assert.AreEqual("骨", data.Bones[0].Name);
        Assert.AreEqual("é", data.Bones[1].Name);
        Assert.AreEqual(0, data.Bones[1].Parent);
        Assert.AreEqual(30f, data.Bones[1].Rotation, 1e-5f);
        Assert.AreEqual("槽", data.Slots[0].Name);
        Assert.IsTrue(data.Animations.ContainsKey("é骨"));
    }

    private static byte[] BuildRig()
    {
        var b = new Bin();
        b.Str("h");
        b.Str("2.1.27");
        b.Float(10);
        b.Float(20);
        b.Bool(true);
        b.Str("img/");

        b.Varint(2);
        b.Str("root");
        b.Varint(0); // parent -1
        b.Float(5); b.Float(6); b.Float(1); b.Float(1); b.Float(0); b.Float(0);
        b.Bool(false); b.Bool(false); b.Bool(true); b.Bool(true);
        b.Int(0xFFFFFFFF); // nonessential bone colour
        b.Str("child");
        b.Varint(1); // parent 0
        b.Float(0); b.Float(0); b.Float(1); b.Float(1); b.Float(30); b.Float(3);
        b.Bool(true); b.Bool(false); b.Bool(false); b.Bool(true);
        b.Int(0xFFFFFFFF);

        b.Varint(1); // IK
        b.Str("ik");
        b.Varint(1); b.Varint(0);
        b.Varint(0);
        b.Float(0.5f);
        b.Byte(unchecked((byte)-1));

        b.Varint(1); // slots
        b.Str("body");
        b.Varint(0);
        b.Int(0x80FF0000);
        b.Str("box");
        b.Bool(false);

        b.Varint(1); // default skin: one slot
        b.Varint(0);
        b.Varint(4);

        b.Str("box"); b.Str(null); b.Byte(0); b.Str("box");
        b.Float(1); b.Float(2); b.Float(1); b.Float(1); b.Float(0); b.Float(2); b.Float(2);
        b.Int(0xFFFFFFFF);

        b.Str("hit"); b.Str(null); b.Byte(1);
        b.Varint(6);
        b.Float(-1); b.Float(0); b.Float(1); b.Float(0); b.Float(1); b.Float(2);

        b.Str("mesh"); b.Str(null); b.Byte(2); b.Str("box");
        b.Varint(6);
        b.Float(0); b.Float(0); b.Float(1); b.Float(0); b.Float(1); b.Float(1);
        b.Varint(3);
        b.Short(0); b.Short(1); b.Short(2);
        b.Varint(6); b.Float(0); b.Float(0); b.Float(2); b.Float(0); b.Float(2); b.Float(3);
        b.Int(0xFFFFFFFF);
        b.Varint(3); // hull
        b.Varint(0); // nonessential edges
        b.Float(2); b.Float(3);

        b.Str("skinned"); b.Str(null); b.Byte(3); b.Str("box");
        b.Varint(6);
        b.Float(0); b.Float(0); b.Float(1); b.Float(0); b.Float(1); b.Float(1);
        b.Varint(3);
        b.Short(0); b.Short(1); b.Short(2);
        b.Varint(15); // total floats of the influence stream
        for (int v = 0; v < 3; v++)
        {
            b.Float(1); b.Float(0); b.Float(1 + v * 2); b.Float(2 + v * 2); b.Float(1);
        }
        b.Int(0xFFFFFFFF);
        b.Varint(3);
        b.Varint(0);
        b.Float(2); b.Float(3);

        b.Varint(0); // extra skins

        b.Varint(1); // events
        b.Str("ev");
        b.Varint(-3, false);
        b.Float(2.5f);
        b.Str("def");

        b.Varint(1); // animations
        b.Str("play");
        b.Varint(1); // slot timelines
        b.Varint(0); // slot 0
        b.Varint(2);
        b.Byte(3); // attachment
        b.Varint(2);
        b.Float(0); b.Str("box");
        b.Float(1); b.Str("mesh");
        b.Byte(4); // colour
        b.Varint(2);
        b.Float(0); b.Int(0x11223344);
        b.Byte(2); b.Float(0.1f); b.Float(0.2f); b.Float(0.3f); b.Float(0.4f);
        b.Float(1); b.Int(unchecked((int)0xFFFFFFFF));

        b.Varint(1); // bone timelines
        b.Varint(0); // bone 0
        b.Varint(5);
        b.Byte(0); b.Varint(2); // scale
        b.Float(0); b.Float(1); b.Float(1); b.Byte(0);
        b.Float(1); b.Float(2); b.Float(2);
        b.Byte(1); b.Varint(2); // rotate
        b.Float(0); b.Float(0); b.Byte(2); b.Float(0.25f); b.Float(0); b.Float(0.75f); b.Float(1);
        b.Float(1); b.Float(90);
        b.Byte(2); b.Varint(2); // translate
        b.Float(0); b.Float(0); b.Float(0); b.Byte(1);
        b.Float(1); b.Float(5); b.Float(6);
        b.Byte(5); b.Varint(2); // flip X
        b.Float(0); b.Bool(false);
        b.Float(1); b.Bool(true);
        b.Byte(6); b.Varint(2); // flip Y
        b.Float(0); b.Bool(true);
        b.Float(1); b.Bool(false);

        b.Varint(1); // IK timelines
        b.Varint(0); b.Varint(2);
        b.Float(0); b.Float(0.5f); b.Byte(unchecked((byte)-1)); b.Byte(1);
        b.Float(1); b.Float(1); b.Byte(1);

        b.Varint(1); // one FFD group, holding both attachments
        b.Varint(0); // skin 0
        b.Varint(1); b.Varint(0); // one slot, index 0
        b.Varint(2);
        b.Str("mesh"); b.Varint(2);
        b.Float(0); b.Varint(0); b.Byte(0);
        b.Float(1); b.Varint(2); b.Varint(0); b.Float(1); b.Float(1);
        b.Str("skinned"); b.Varint(2);
        b.Float(0); b.Varint(0); b.Byte(0);
        b.Float(1); b.Varint(2); b.Varint(0); b.Float(0.5f); b.Float(0.25f);

        b.Varint(2); // draw order
        b.Varint(1); b.Varint(0); b.Varint(-11, true); // one offset, slot 0, offset -11
        b.Float(0.5f);
        b.Varint(1); b.Varint(0); b.Varint(15, true); // one offset, slot 0, offset 15
        b.Float(1);

        b.Varint(2); // event frames
        b.Float(0.5f); b.Varint(0); b.Varint(-7, false); b.Float(1.5f); b.Bool(true); b.Str("evx");
        b.Float(1); b.Varint(0); b.Varint(3, false); b.Float(2.5f); b.Bool(false);
        return b.ToArray();
    }

    private sealed class Bin
    {
        private readonly List<byte> _bytes = new();

        public void Byte(byte value) => _bytes.Add(value);
        public void Bool(bool value) => _bytes.Add(value ? (byte)1 : (byte)0);
        public void Int(int value)
        {
            Span<byte> span = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(span, value);
            _bytes.AddRange(span.ToArray());
        }
        public void Int(uint value) => Int(unchecked((int)value));
        public void Short(int value)
        {
            _bytes.Add((byte)(value >> 8));
            _bytes.Add((byte)value);
        }
        public void Float(float value)
        {
            Span<byte> span = stackalloc byte[4];
            BinaryPrimitives.WriteSingleBigEndian(span, value);
            _bytes.AddRange(span.ToArray());
        }
        public void Str(string? value)
        {
            if (value == null) { Varint(0); return; }
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            Varint(value.Length + 1);
            _bytes.AddRange(bytes);
        }
        public void Varint(int value, bool optimizePositive = true)
        {
            if (!optimizePositive) value = (value << 1) ^ (value >> 31);
            uint remaining = unchecked((uint)value);
            while (remaining >= 0x80)
            {
                _bytes.Add((byte)((remaining & 0x7F) | 0x80));
                remaining >>= 7;
            }
            _bytes.Add((byte)remaining);
        }
        public byte[] ToArray() => _bytes.ToArray();
    }
}
