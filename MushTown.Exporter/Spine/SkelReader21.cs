using System.Buffers.Binary;
using System.Text;
using MushTown.Shared;

namespace MushTown.Exporter;

// Reader for Spine 2.1 binary skeletons (the 137 Spine mobs are all 2.1.27;
// Zakum 8800102 among them). 2.1 uses big-endian packed ints/shorts for
// colours, triangles and floats (big-endian). It keeps the full setup
// pose and every timeline so the client can sample the rig at runtime.
public sealed class SkelReader21
{
    private readonly byte[] _data;
    private int _pos;

    private SkelReader21(byte[] data) { _data = data; }

    public sealed record Result(SpineRigData Data, string Version, string Hash);

    public static Result Read(byte[] data, Atlas atlas)
    {
        var reader = new SkelReader21(data);
        return reader.ReadAll(atlas);
    }

    private Result ReadAll(Atlas atlas)
    {
        string hash = ReadString() ?? "";
        string version = ReadString() ?? throw new InvalidDataException("spine 2.1 skeleton has no version");
        if (!version.StartsWith("2.1.", StringComparison.Ordinal))
            throw new InvalidDataException($"spine version '{version}' is not 2.1");
        float width = ReadFloat(), height = ReadFloat();
        bool nonessential = ReadBoolean();
        if (nonessential) _ = ReadString(); // images path

        var bones = new List<SpineRigBone>();
        int boneCount = ReadVarint(true);
        for (int i = 0; i < boneCount; i++)
        {
            string name = ReadString() ?? throw new InvalidDataException($"bone {i} has no name");
            int parent = ReadVarint(true) - 1;
            if (parent < -1 || parent >= bones.Count)
                throw new InvalidDataException($"bone {name} has parent {parent}");
            var bone = new SpineRigBone
            {
                Name = name,
                Parent = parent,
                X = ReadFloat(),
                Y = ReadFloat(),
                ScaleX = ReadFloat(),
                ScaleY = ReadFloat(),
                Rotation = ReadFloat(),
                Length = ReadFloat(),
                FlipX = ReadBoolean(),
                FlipY = ReadBoolean(),
                InheritScale = ReadBoolean(),
                InheritRotation = ReadBoolean(),
            };
            if (nonessential) _ = ReadInt32(); // bone colour
            bones.Add(bone);
        }
        if (bones.Count == 0) throw new InvalidDataException("spine rig has no bones");

        var ik = new List<SpineRigIk>();
        int ikCount = ReadVarint(true);
        for (int i = 0; i < ikCount; i++)
        {
            string name = ReadString() ?? $"ik{i}";
            int linked = ReadVarint(true);
            var ikBones = new int[linked];
            for (int k = 0; k < linked; k++) ikBones[k] = ReadVarint(true);
            int target = ReadVarint(true);
            float mix = ReadFloat();
            int bend = (sbyte)ReadByte();
            ik.Add(new SpineRigIk { Name = name, Bones = ikBones, Target = target, Mix = mix, BendDirection = bend });
        }

        var slots = new List<SpineRigSlot>();
        int slotCount = ReadVarint(true);
        for (int i = 0; i < slotCount; i++)
        {
            string name = ReadString() ?? throw new InvalidDataException($"slot {i} has no name");
            int bone = ReadVarint(true);
            if (bone < 0 || bone >= bones.Count) throw new InvalidDataException($"slot {name} has bone {bone}");
            int color = ReadInt32();
            slots.Add(new SpineRigSlot
            {
                Name = name,
                Bone = bone,
                Color = Rgba(color),
                Attachment = ReadString(),
                Blend = ReadBoolean() ? 1 : 0,
            });
        }
        if (slots.Count == 0) throw new InvalidDataException("spine rig has no slots");

        var skinList = new List<SkinData>();
        var defaultSkin = ReadSkin("default", slots.Count, bones.Count, atlas, nonessential);
        if (defaultSkin != null) skinList.Add(defaultSkin);
        int skinCount = ReadVarint(true);
        for (int i = 0; i < skinCount; i++)
        {
            string skinName = ReadString() ?? $"skin{i}";
            skinList.Add(ReadSkin(skinName, slots.Count, bones.Count, atlas, nonessential) ?? new SkinData(skinName));
        }

        var events = new List<SpineRigEvent>();
        int eventCount = ReadVarint(true);
        for (int i = 0; i < eventCount; i++)
        {
            events.Add(new SpineRigEvent
            {
                Name = ReadString() ?? $"event{i}",
                Int = ReadVarint(false),
                Float = ReadFloat(),
                String = ReadString(),
            });
        }

        var animations = new Dictionary<string, SpineRigAnimation>();
        int animationCount = ReadVarint(true);
        for (int i = 0; i < animationCount; i++)
        {
            string name = ReadString() ?? $"animation{i}";
            if (!animations.TryAdd(name, ReadAnimation(skinList, slots.Count, events)))
                throw new InvalidDataException($"duplicate animation '{name}'");
        }
        if (_pos != _data.Length)
            throw new InvalidDataException($"spine 2.1 read stopped at {_pos}, file is {_data.Length}");

        var data = new SpineRigData
        {
            Width = width,
            Height = height,
            Pages = atlas.Pages.Select(p => new SpineRigPage { Name = p.Name, Pma = p.Pma }).ToList(),
            Bones = bones,
            Slots = slots,
            Events = events,
            Ik = ik,
            Animations = animations,
        };
        foreach (var skin in skinList)
        {
            var bySlot = new Dictionary<string, Dictionary<string, SpineRigAttachment>>();
            foreach (var (slotIndex, attachments) in skin.BySlot)
                bySlot[slots[slotIndex].Name] = attachments;
            data.Skins[skin.Name] = bySlot;
        }
        return new Result(data, version, hash);
    }

    private sealed class SkinData
    {
        public string Name { get; }
        public Dictionary<int, Dictionary<string, SpineRigAttachment>> BySlot { get; } = new();
        public SkinData(string name) { Name = name; }
    }

    private SkinData? ReadSkin(string name, int slotCount, int boneCount, Atlas atlas, bool nonessential)
    {
        int skinSlotCount = ReadVarint(true);
        if (skinSlotCount == 0) return null;
        var skin = new SkinData(name);
        for (int i = 0; i < skinSlotCount; i++)
        {
            int slotIndex = ReadVarint(true);
            if (slotIndex < 0 || slotIndex >= slotCount)
                throw new InvalidDataException($"skin {name} has slot {slotIndex}");
            int attachmentCount = ReadVarint(true);
            var attachments = new Dictionary<string, SpineRigAttachment>();
            for (int k = 0; k < attachmentCount; k++)
            {
                string key = ReadString() ?? throw new InvalidDataException($"skin {name} slot {slotIndex} has an unnamed attachment");
                attachments[key] = ReadAttachment(key, boneCount, atlas, nonessential);
            }
            skin.BySlot[slotIndex] = attachments;
        }
        return skin;
    }

    private SpineRigAttachment ReadAttachment(string attachmentName, int boneCount, Atlas atlas, bool nonessential)
    {
        string name = ReadString() ?? attachmentName;
        int type = ReadByte();
        switch (type)
        {
            case 0: // region
                {
                    string path = ReadString() ?? name;
                    float x = ReadFloat(), y = ReadFloat();
                    float scaleX = ReadFloat(), scaleY = ReadFloat();
                    float rotation = ReadFloat();
                    float width = ReadFloat(), height = ReadFloat();
                    float[] color = Rgba(ReadInt32());
                    var region = RegionOf(atlas, path);
                    float rsx = scaleX * width / region.OrigW;
                    float rsy = scaleY * height / region.OrigH;
                    float left = -width / 2 * scaleX + region.Ox * rsx;
                    float bottom = -height / 2 * scaleY + region.Oy * rsy;
                    float right = left + region.W * rsx, top = bottom + region.H * rsy;
                    double cos = Math.Cos(rotation * Math.PI / 180), sin = Math.Sin(rotation * Math.PI / 180);
                    float[] vertices =
                    {
                    (float)(cos * left - sin * bottom) + x, (float)(sin * left + cos * bottom) + y,
                    (float)(cos * left - sin * top) + x, (float)(sin * left + cos * top) + y,
                    (float)(cos * right - sin * top) + x, (float)(sin * right + cos * top) + y,
                    (float)(cos * right - sin * bottom) + x, (float)(sin * right + cos * bottom) + y,
                };
                    return new SpineRigAttachment
                    {
                        Type = 0,
                        Page = region.Page,
                        Path = path,
                        Vertices = vertices,
                        Uvs = PageUvs(RegionCanvasUvs(region), atlas, region),
                        Triangles = new[] { 0, 1, 2, 0, 2, 3 },
                        Color = color,
                    };
                }
            case 1: // bounding box (never draws)
                {
                    float[] verts = ReadFloats();
                    return new SpineRigAttachment { Type = 1, Vertices = verts };
                }
            case 2: // mesh
                {
                    string path = ReadString() ?? name;
                    var region = RegionOf(atlas, path);
                    float[] uvs = ReadFloats();
                    int[] triangles = ReadShorts();
                    float[] vertices = ReadFloats();
                    float[] color = Rgba(ReadInt32());
                    _ = ReadVarint(true); // hull length
                    if (nonessential) SkipMeshExtras();
                    return new SpineRigAttachment
                    {
                        Type = 2,
                        Page = region.Page,
                        Path = path,
                        Vertices = vertices,
                        Uvs = PageUvs(uvs, atlas, region),
                        Triangles = triangles,
                        Color = color,
                    };
                }
            case 3: // skinned mesh
                {
                    string path = ReadString() ?? name;
                    var region = RegionOf(atlas, path);
                    float[] uvs = ReadFloats();
                    int[] triangles = ReadShorts();
                    // 2.1 stores the total float count of the influence stream
                    // (1 count + 4 values per influence), not the vertex count.
                    int weightedLength = ReadVarint(true);
                    var vertices = new List<float>();
                    int read = 0;
                    while (read < weightedLength)
                    {
                        int influenceCount = (int)ReadFloat();
                        read++;
                        vertices.Add(influenceCount);
                        for (int k = 0; k < influenceCount; k++)
                        {
                            int bone = (int)ReadFloat();
                            if (bone < 0 || bone >= boneCount)
                                throw new InvalidDataException($"skinned mesh {name} has bone {bone}");
                            vertices.Add(bone);
                            vertices.Add(ReadFloat());
                            vertices.Add(ReadFloat());
                            vertices.Add(ReadFloat());
                            read += 4;
                        }
                    }
                    if (read != weightedLength || vertices.Count == 0)
                        throw new InvalidDataException($"skinned mesh {name} has a bad influence length");
                    float[] color = Rgba(ReadInt32());
                    _ = ReadVarint(true); // hull length
                    if (nonessential) SkipMeshExtras();
                    return new SpineRigAttachment
                    {
                        Type = 3,
                        Page = region.Page,
                        Path = path,
                        Vertices = vertices.ToArray(),
                        Uvs = PageUvs(uvs, atlas, region),
                        Triangles = triangles,
                        Color = color,
                    };
                }
            default:
                throw new InvalidDataException($"attachment {attachmentName} has unknown type {type}");
        }
    }

    // Mesh attachments carry edges, width and height only when the file marks
    // them nonessential.
    private void SkipMeshExtras()
    {
        int count = ReadVarint(true);
        for (int i = 0; i < count; i++) _ = ReadVarint(true);
        _ = ReadFloat();
        _ = ReadFloat();
    }

    private SpineRigAnimation ReadAnimation(List<SkinData> skins, int slotCount, List<SpineRigEvent> events)
    {
        var slotTimelines = new Dictionary<int, SpineRigSlotTimeline>();
        int slotTimelineCount = ReadVarint(true);
        for (int i = 0; i < slotTimelineCount; i++)
        {
            int slotIndex = ReadVarint(true);
            if (slotIndex < 0 || slotIndex >= slotCount)
                throw new InvalidDataException($"slot timeline has slot {slotIndex}");
            if (!slotTimelines.TryGetValue(slotIndex, out var timeline))
                slotTimelines[slotIndex] = timeline = new SpineRigSlotTimeline { Slot = slotIndex };
            int timelineCount = ReadVarint(true);
            for (int ii = 0; ii < timelineCount; ii++)
            {
                int type = ReadByte();
                int frameCount = ReadVarint(true);
                if (type == 3) // attachment
                {
                    var frames = new List<SpineRigAttachmentKey>(frameCount);
                    for (int f = 0; f < frameCount; f++)
                        frames.Add(new SpineRigAttachmentKey { T = ReadFloat(), Name = ReadString() });
                    timeline.Attachment = frames;
                }
                else if (type == 4) // colour
                {
                    var frames = new List<SpineRigColorKey>(frameCount);
                    for (int f = 0; f < frameCount; f++)
                    {
                        float time = ReadFloat();
                        float[] color = Rgba(ReadInt32());
                        var frame = new SpineRigColorKey
                        {
                            T = time,
                            R = color[0],
                            G = color[1],
                            B = color[2],
                            A = color[3],
                            C = f < frameCount - 1 ? ReadCurve() : null,
                        };
                        frames.Add(frame);
                    }
                    timeline.Color = frames;
                }
                else throw new InvalidDataException($"slot timeline type {type} is not 2.1");
            }
        }

        var boneTimelines = new Dictionary<int, SpineRigBoneTimeline>();
        int boneTimelineCount = ReadVarint(true);
        for (int i = 0; i < boneTimelineCount; i++)
        {
            int boneIndex = ReadVarint(true);
            if (!boneTimelines.TryGetValue(boneIndex, out var timeline))
                boneTimelines[boneIndex] = timeline = new SpineRigBoneTimeline { Bone = boneIndex };
            int timelineCount = ReadVarint(true);
            for (int ii = 0; ii < timelineCount; ii++)
            {
                int type = ReadByte();
                int frameCount = ReadVarint(true);
                if (type == 1) // rotate
                {
                    var frames = new List<SpineRigKey1>(frameCount);
                    for (int f = 0; f < frameCount; f++)
                    {
                        float time = ReadFloat(), value = ReadFloat();
                        frames.Add(new SpineRigKey1 { T = time, V = value, C = f < frameCount - 1 ? ReadCurve() : null });
                    }
                    timeline.Rotate = frames;
                }
                else if (type is 0 or 2) // scale / translate
                {
                    var frames = new List<SpineRigKey2>(frameCount);
                    for (int f = 0; f < frameCount; f++)
                    {
                        float time = ReadFloat(), x = ReadFloat(), y = ReadFloat();
                        frames.Add(new SpineRigKey2 { T = time, X = x, Y = y, C = f < frameCount - 1 ? ReadCurve() : null });
                    }
                    if (type == 0) timeline.Scale = frames;
                    else timeline.Translate = frames;
                }
                else if (type is 5 or 6) // flip X / Y
                {
                    var frames = new List<SpineRigKeyFlip>(frameCount);
                    for (int f = 0; f < frameCount; f++)
                        frames.Add(new SpineRigKeyFlip { T = ReadFloat(), V = ReadBoolean() });
                    if (type == 5) timeline.FlipX = frames;
                    else timeline.FlipY = frames;
                }
                else throw new InvalidDataException($"bone timeline type {type} is not 2.1");
            }
        }

        var ikTimelines = new List<SpineRigIkTimeline>();
        int ikCount = ReadVarint(true);
        for (int i = 0; i < ikCount; i++)
        {
            int ikIndex = ReadVarint(true);
            int frameCount = ReadVarint(true);
            var frames = new List<SpineRigIkKey>(frameCount);
            for (int f = 0; f < frameCount; f++)
            {
                float time = ReadFloat(), mix = ReadFloat();
                int bend = (sbyte)ReadByte();
                frames.Add(new SpineRigIkKey
                {
                    T = time,
                    Mix = mix,
                    Bend = bend,
                    C = f < frameCount - 1 ? ReadCurve() : null,
                });
            }
            ikTimelines.Add(new SpineRigIkTimeline { Ik = ikIndex, Frames = frames });
        }

        var ffdTimelines = new List<SpineRigFfdTimeline>();
        int ffdCount = ReadVarint(true);
        for (int i = 0; i < ffdCount; i++)
        {
            int skinIndex = ReadVarint(true);
            if (skinIndex < 0 || skinIndex >= skins.Count)
                throw new InvalidDataException($"FFD timeline has skin {skinIndex}");
            var skin = skins[skinIndex];
            int slotCountInSkin = ReadVarint(true);
            for (int ii = 0; ii < slotCountInSkin; ii++)
            {
                int slotIndex = ReadVarint(true);
                int attachmentCount = ReadVarint(true);
                for (int iii = 0; iii < attachmentCount; iii++)
                {
                    string attachmentName = ReadString() ?? throw new InvalidDataException("FFD timeline has no attachment name");
                    if (!skin.BySlot.TryGetValue(slotIndex, out var attachments) ||
                        !attachments.TryGetValue(attachmentName, out var attachment))
                        throw new InvalidDataException($"FFD timeline attachment '{attachmentName}' is missing");
                    int frameCount = ReadVarint(true);
                    var frames = new List<SpineRigFfdKey>(frameCount);
                    for (int f = 0; f < frameCount; f++)
                    {
                        float time = ReadFloat();
                        float[] values = ReadFfdValues(attachment);
                        frames.Add(new SpineRigFfdKey
                        {
                            T = time,
                            V = values,
                            C = f < frameCount - 1 ? ReadCurve() : null,
                        });
                    }
                    ffdTimelines.Add(new SpineRigFfdTimeline
                    {
                        Skin = skin.Name,
                        Slot = slotIndex,
                        Attachment = attachmentName,
                        Frames = frames,
                    });
                }
            }
        }

        var drawOrders = new List<SpineRigDrawOrder>();
        int drawOrderCount = ReadVarint(true);
        for (int i = 0; i < drawOrderCount; i++)
        {
            int offsetCount = ReadVarint(true);
            var offsets = new List<SpineRigDrawOrderOffset>(offsetCount);
            for (int ii = 0; ii < offsetCount; ii++)
                offsets.Add(new SpineRigDrawOrderOffset { Slot = ReadVarint(true), Offset = ReadVarint(true) });
            drawOrders.Add(new SpineRigDrawOrder { T = ReadFloat(), Offsets = offsets });
        }

        var eventFrames = new List<SpineRigEventFrame>();
        int eventFrameCount = ReadVarint(true);
        for (int i = 0; i < eventFrameCount; i++)
        {
            float time = ReadFloat();
            int eventIndex = ReadVarint(true);
            if (eventIndex < 0 || eventIndex >= events.Count)
                throw new InvalidDataException($"event timeline has event {eventIndex}");
            int intValue = ReadVarint(false);
            float floatValue = ReadFloat();
            string? stringValue = ReadBoolean() ? ReadString() : events[eventIndex].String;
            eventFrames.Add(new SpineRigEventFrame { T = time, Event = eventIndex, Int = intValue, Float = floatValue, String = stringValue });
        }

        return new SpineRigAnimation
        {
            Duration = DurationOf(slotTimelines.Values, boneTimelines.Values, ikTimelines, ffdTimelines, drawOrders, eventFrames),
            Slots = slotTimelines.Count == 0 ? null : slotTimelines.Values.OrderBy(s => s.Slot).ToList(),
            Bones = boneTimelines.Count == 0 ? null : boneTimelines.Values.OrderBy(b => b.Bone).ToList(),
            Ik = ikTimelines.Count == 0 ? null : ikTimelines,
            Ffd = ffdTimelines.Count == 0 ? null : ffdTimelines,
            DrawOrder = drawOrders.Count == 0 ? null : drawOrders,
            Events = eventFrames.Count == 0 ? null : eventFrames,
        };
    }

    // FFD keys store full values: absolute local positions for a mesh (the
    // binary writes the setup positions plus the changed slice), or per-
    // influence offsets for a skinned mesh.
    private float[] ReadFfdValues(SpineRigAttachment attachment)
    {
        int length = attachment.Type == 2 ? attachment.Vertices.Length : SkinnedInfluenceCount(attachment) * 2;
        var values = new float[length];
        if (attachment.Type == 2) Array.Copy(attachment.Vertices, values, length);
        int end = ReadVarint(true);
        if (end == 0) return values;
        int start = ReadVarint(true);
        end += start;
        if (start < 0 || end > length)
            throw new InvalidDataException($"FFD range [{start}..{end}) overflows {length} values");
        for (int i = start; i < end; i++)
        {
            float value = ReadFloat();
            values[i] = attachment.Type == 2 ? values[i] + value : value;
        }
        return values;
    }

    private static int SkinnedInfluenceCount(SpineRigAttachment attachment)
    {
        int p = 0, count = 0, vertices = attachment.Uvs.Length / 2;
        for (int i = 0; i < vertices; i++)
        {
            int n = (int)attachment.Vertices[p++];
            count += n;
            p += n * 4;
        }
        return count;
    }

    private static float DurationOf(IEnumerable<SpineRigSlotTimeline> slots, IEnumerable<SpineRigBoneTimeline> bones,
        IEnumerable<SpineRigIkTimeline> ik, IEnumerable<SpineRigFfdTimeline> ffd,
        IEnumerable<SpineRigDrawOrder> drawOrder, IEnumerable<SpineRigEventFrame> events)
    {
        float max = 0;
        void Take(float t) { if (t > max) max = t; }
        foreach (var s in slots)
        {
            if (s.Attachment != null) foreach (var f in s.Attachment) Take(f.T);
            if (s.Color != null) foreach (var f in s.Color) Take(f.T);
        }
        foreach (var b in bones)
        {
            if (b.Rotate != null) foreach (var f in b.Rotate) Take(f.T);
            if (b.Translate != null) foreach (var f in b.Translate) Take(f.T);
            if (b.Scale != null) foreach (var f in b.Scale) Take(f.T);
            if (b.FlipX != null) foreach (var f in b.FlipX) Take(f.T);
            if (b.FlipY != null) foreach (var f in b.FlipY) Take(f.T);
        }
        foreach (var i in ik) foreach (var f in i.Frames) Take(f.T);
        foreach (var d in ffd) foreach (var f in d.Frames) Take(f.T);
        foreach (var d in drawOrder) Take(d.T);
        foreach (var e in events) Take(e.T);
        return max;
    }

    private float[] ReadFloats()
    {
        int n = ReadVarint(true);
        var values = new float[n];
        for (int i = 0; i < n; i++) values[i] = ReadFloat();
        return values;
    }

    private int[] ReadShorts()
    {
        int n = ReadVarint(true);
        var values = new int[n];
        for (int i = 0; i < n; i++) values[i] = (ReadByte() << 8) | ReadByte();
        return values;
    }

    private float[]? ReadCurve()
    {
        return ReadByte() switch
        {
            0 => null,
            1 => Array.Empty<float>(),
            2 => new[] { ReadFloat(), ReadFloat(), ReadFloat(), ReadFloat() },
            var type => throw new InvalidDataException($"unknown spine curve type {type}"),
        };
    }

    private int ReadByte()
    {
        if (_pos >= _data.Length) throw new EndOfStreamException();
        return _data[_pos++];
    }

    private bool ReadBoolean() => ReadByte() != 0;

    private int ReadVarint(bool optimizePositive)
    {
        int b = ReadByte(), value = b & 0x7F;
        if ((b & 0x80) != 0)
        {
            b = ReadByte(); value |= (b & 0x7F) << 7;
            if ((b & 0x80) != 0)
            {
                b = ReadByte(); value |= (b & 0x7F) << 14;
                if ((b & 0x80) != 0)
                {
                    b = ReadByte(); value |= (b & 0x7F) << 21;
                    if ((b & 0x80) != 0) value |= (ReadByte() & 0x7F) << 28;
                }
            }
        }
        return optimizePositive ? value : (value >> 1) ^ -(value & 1);
    }

    private float ReadFloat()
    {
        if (_pos + 4 > _data.Length) throw new EndOfStreamException();
        float value = BinaryPrimitives.ReadSingleBigEndian(_data.AsSpan(_pos));
        _pos += 4;
        return value;
    }

    private int ReadInt32()
    {
        if (_pos + 4 > _data.Length) throw new EndOfStreamException();
        int value = BinaryPrimitives.ReadInt32BigEndian(_data.AsSpan(_pos));
        _pos += 4;
        return value;
    }

    private string? ReadString()
    {
        int length = ReadVarint(true);
        if (length == 0) return null;
        if (length == 1) return "";
        int charCount = length - 1;
        var chars = new char[charCount];
        for (int i = 0; i < charCount; i++)
        {
            int b = ReadByte();
            if (b <= 0x7F)
                chars[i] = (char)b;
            else if ((b >> 4) is 12 or 13)
                chars[i] = (char)(((b & 0x1F) << 6) | (ReadByte() & 0x3F));
            else if ((b >> 4) == 14)
                chars[i] = (char)(((b & 0x0F) << 12) | ((ReadByte() & 0x3F) << 6) | (ReadByte() & 0x3F));
            else
                throw new InvalidDataException($"unsupported UTF-8 leading byte 0x{b:X2}");
        }
        return new string(chars);
    }

    private static float[] Rgba(int color) => new[]
    {
        ((color >> 24) & 0xFF) / 255f,
        ((color >> 16) & 0xFF) / 255f,
        ((color >> 8) & 0xFF) / 255f,
        (color & 0xFF) / 255f,
    };

    internal static Atlas.Region RegionOf(Atlas atlas, string path) =>
        atlas.Regions.TryGetValue(path, out var region)
            ? region
            : throw new InvalidDataException($"atlas has no region '{path}'");

    internal static float[] RegionCanvasUvs(Atlas.Region r)
    {
        float u0 = (float)r.Ox / r.OrigW, u1 = (float)(r.Ox + r.W) / r.OrigW;
        float v0 = (float)(r.OrigH - r.Oy - r.H) / r.OrigH, v1 = (float)(r.OrigH - r.Oy) / r.OrigH;
        return new[] { u0, v1, u0, v0, u1, v0, u1, v1 }; // BL, TL, TR, BR
    }

    // Canvas-space (y up) UVs to atlas-page pixels divided by the page size,
    // with the atlas region's rotation applied.
    internal static float[] PageUvs(float[] file, Atlas atlas, Atlas.Region r)
    {
        var page = atlas.Pages[r.Page];
        float[] uv = new float[file.Length];
        for (int i = 0; i < file.Length; i += 2)
        {
            float cx = file[i] * r.OrigW, cy = file[i + 1] * r.OrigH;
            float tx = cx - r.Ox, tyU = cy - (r.OrigH - r.Oy - r.H);
            float tyD = (r.OrigH - r.Oy) - cy, txR = r.W - tx;
            float px = r.Rot switch
            {
                90 => r.X + tyU,
                180 => r.X + txR,
                270 => r.X + tyD,
                _ => r.X + tx,
            };
            float py = r.Rot switch
            {
                90 => r.Y + txR,
                180 => r.Y + tyD,
                270 => r.Y + tx,
                _ => r.Y + tyU,
            };
            uv[i] = px / page.W;
            uv[i + 1] = py / page.H;
        }
        return uv;
    }
}
