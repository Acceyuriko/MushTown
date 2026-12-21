using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Exporter;

// Reader for Spine 2.1 JSON skeletons into the boss rig JSON shape.
// Unlike JsonSkelReader (the character baker) this keeps the setup pose,
// slots, skins, IK and every timeline. Unsupported 2.1 features fail loudly
// instead of being dropped, so the 137-rig scan can name them.
public sealed class JsonSkelReader21
{
    public sealed record Result(SpineRigData Data, string Version, string Hash);

    private sealed record LinkedMesh(string Skin, string Slot, string Name, string Parent, string? ParentSkin,
        string Path, float[] Color, bool InheritDeform);

    private sealed record DeformLink(string Skin, string ParentSkin, string Slot, string Child, string Parent, bool Inherit);

    private readonly Atlas _atlas;
    private readonly Dictionary<(string Skin, string Slot, string Name), float[]> _meshUvs = new();
    private readonly List<DeformLink> _deformLinks = new();

    private JsonSkelReader21(Atlas atlas)
    {
        _atlas = atlas;
    }

    public static Result Read(string json, Atlas atlas)
    {
        using var doc = JsonDocument.Parse(json);
        return new JsonSkelReader21(atlas).ReadAll(doc.RootElement);
    }

    private Result ReadAll(JsonElement root)
    {
        if (!root.TryGetProperty("skeleton", out var skeleton) || skeleton.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("spine json has no skeleton object");
        string version = Str(skeleton, "spine", "");
        if (!version.StartsWith("2.1.", StringComparison.Ordinal))
            throw new InvalidDataException($"spine version '{version}' is not 2.1");
        var data = new SpineRigData
        {
            Width = Num(skeleton, "width", 0),
            Height = Num(skeleton, "height", 0),
            Pages = _atlas.Pages.Select(p => new SpineRigPage { Name = p.Name, Pma = p.Pma }).ToList(),
        };
        string hash = Str(skeleton, "hash", "");
        RejectConstraints(root, "transform");
        RejectConstraints(root, "path");

        var boneAt = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!root.TryGetProperty("bones", out var bones) || bones.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("spine json has no bones");
        foreach (var b in bones.EnumerateArray())
        {
            string name = Str(b, "name", "");
            if (name == "") throw new InvalidDataException("spine json bone has no name");
            string parentName = Str(b, "parent", "");
            int parent = parentName == "" ? -1 : Find(boneAt, parentName, "parent bone");
            if (b.TryGetProperty("shearX", out var sx) && sx.GetSingle() != 0 ||
                b.TryGetProperty("shearY", out var sy) && sy.GetSingle() != 0)
                throw new InvalidDataException($"bone {name} uses shear, which is not supported");
            if (b.TryGetProperty("transform", out var tr) && tr.ValueKind == JsonValueKind.String &&
                tr.GetString() != "normal")
                throw new InvalidDataException($"bone {name} uses transform mode '{tr.GetString()}', which is not supported");
            data.Bones.Add(new SpineRigBone
            {
                Name = name,
                Parent = parent,
                X = Num(b, "x", 0),
                Y = Num(b, "y", 0),
                Rotation = Num(b, "rotation", 0),
                ScaleX = Num(b, "scaleX", 1),
                ScaleY = Num(b, "scaleY", 1),
                Length = Num(b, "length", 0),
                FlipX = Bool(b, "flipX", false),
                FlipY = Bool(b, "flipY", false),
                InheritScale = Bool(b, "inheritScale", true),
                InheritRotation = Bool(b, "inheritRotation", true),
            });
            boneAt[name] = data.Bones.Count - 1;
        }
        if (data.Bones.Count == 0) throw new InvalidDataException("spine json rig has no bones");

        if (root.TryGetProperty("ik", out var ik) && ik.ValueKind == JsonValueKind.Array)
            foreach (var c in ik.EnumerateArray())
            {
                string name = Str(c, "name", "");
                if (name == "") throw new InvalidDataException("spine json ik has no name");
                var ikBones = new int[c.GetProperty("bones").GetArrayLength()];
                int n = 0;
                foreach (var bn in c.GetProperty("bones").EnumerateArray())
                    ikBones[n++] = Find(boneAt, bn.GetString() ?? "", $"ik {name} bone");
                int target = Find(boneAt, Str(c, "target", ""), $"ik {name} target");
                if (ikBones.Length is not (1 or 2))
                    throw new InvalidDataException($"ik {name} has {ikBones.Length} bones, only 1 or 2 are supported");
                data.Ik.Add(new SpineRigIk
                {
                    Name = name,
                    Bones = ikBones,
                    Target = target,
                    Mix = Num(c, "mix", 1),
                    BendDirection = Bool(c, "bendPositive", true) ? 1 : -1,
                });
            }

        var slotAt = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!root.TryGetProperty("slots", out var slots) || slots.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("spine json has no slots");
        foreach (var s in slots.EnumerateArray())
        {
            string name = Str(s, "name", "");
            if (name == "") throw new InvalidDataException("spine json slot has no name");
            int bone = Find(boneAt, Str(s, "bone", ""), $"slot {name} bone");
            string blend = Str(s, "blend", "normal").ToLowerInvariant();
            int blendMode = blend switch
            {
                "normal" => 0,
                "additive" => 1,
                _ => throw new InvalidDataException($"slot {name} uses blend mode '{blend}', only normal/additive are supported"),
            };
            if (s.TryGetProperty("additive", out var additive) && additive.ValueKind == JsonValueKind.True) blendMode = 1;
            if (s.TryGetProperty("dark", out var dark) && dark.ValueKind == JsonValueKind.String)
                throw new InvalidDataException($"slot {name} has a dark color (two-color), which is not supported");
            data.Slots.Add(new SpineRigSlot
            {
                Name = name,
                Bone = bone,
                Attachment = s.TryGetProperty("attachment", out var a) && a.ValueKind == JsonValueKind.String
                    ? a.GetString()
                    : null,
                Color = Color(Str(s, "color", "ffffffff")),
                Blend = blendMode,
            });
            slotAt[name] = data.Slots.Count - 1;
        }
        if (data.Slots.Count == 0) throw new InvalidDataException("spine json rig has no slots");

        var linked = new List<LinkedMesh>();
        if (!root.TryGetProperty("skins", out var skins) || skins.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("spine json has no skins object");
        foreach (var skinProp in skins.EnumerateObject())
        {
            var bySlot = new Dictionary<string, Dictionary<string, SpineRigAttachment>>(StringComparer.Ordinal);
            foreach (var slotProp in skinProp.Value.EnumerateObject())
            {
                if (!slotAt.ContainsKey(slotProp.Name))
                    throw new InvalidDataException($"skin {skinProp.Name} refers to missing slot '{slotProp.Name}'");
                var attachments = new Dictionary<string, SpineRigAttachment>(StringComparer.Ordinal);
                foreach (var attProp in slotProp.Value.EnumerateObject())
                {
                    string type = Str(attProp.Value, "type", "region");
                    if (type == "linkedmesh")
                    {
                        string parent = Str(attProp.Value, "parent", "");
                        if (parent == "")
                            throw new InvalidDataException($"linked mesh {attProp.Name} has no parent");
                        string? parentSkin = attProp.Value.TryGetProperty("skin", out var ps) &&
                                             ps.ValueKind == JsonValueKind.String
                            ? ps.GetString()
                            : null;
                        linked.Add(new LinkedMesh(skinProp.Name, slotProp.Name, attProp.Name, parent, parentSkin,
                            Str(attProp.Value, "path", attProp.Name),
                            Color(Str(attProp.Value, "color", "ffffffff")),
                            Bool(attProp.Value, "deform", true)));
                        continue;
                    }
                    var attachment = ReadAttachment(attProp.Name, type, attProp.Value, out var regionUvs);
                    attachments[attProp.Name] = attachment;
                    if (regionUvs != null)
                        _meshUvs[(skinProp.Name, slotProp.Name, attProp.Name)] = regionUvs;
                }
                bySlot[slotProp.Name] = attachments;
            }
            data.Skins[skinProp.Name] = bySlot;
        }
        ResolveLinked(linked, data);
        data.LinkedMeshes = linked.Count;

        if (root.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Object)
            foreach (var ev in events.EnumerateObject())
                data.Events.Add(new SpineRigEvent
                {
                    Name = ev.Name,
                    Int = (int)Num(ev.Value, "int", 0),
                    Float = Num(ev.Value, "float", 0),
                    String = ev.Value.TryGetProperty("string", out var es) && es.ValueKind == JsonValueKind.String
                        ? es.GetString()
                        : null,
                });

        if (root.TryGetProperty("animations", out var animations) && animations.ValueKind == JsonValueKind.Object)
            foreach (var anim in animations.EnumerateObject())
                data.Animations[anim.Name] = ReadAnimation(anim.Name, anim.Value, data);

        return new Result(data, version, hash);
    }

    private SpineRigAttachment ReadAttachment(string name, string type, JsonElement map, out float[]? regionUvs)
    {
        regionUvs = null;
        string path = Str(map, "path", name);
        float[] color = Color(Str(map, "color", "ffffffff"));
        switch (type)
        {
            case "region":
                {
                    var region = SkelReader21.RegionOf(_atlas, path);
                    float x = Num(map, "x", 0), y = Num(map, "y", 0);
                    float scaleX = Num(map, "scaleX", 1), scaleY = Num(map, "scaleY", 1);
                    float rotation = Num(map, "rotation", 0);
                    float width = Num(map, "width", 0), height = Num(map, "height", 0);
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
                        Uvs = SkelReader21.PageUvs(SkelReader21.RegionCanvasUvs(region), _atlas, region),
                        Triangles = new[] { 0, 1, 2, 0, 2, 3 },
                        Color = color,
                    };
                }
            case "boundingbox":
                return new SpineRigAttachment
                {
                    Type = 1,
                    Vertices = Floats(Require(map, "vertices", name)),
                    Color = color,
                };
            case "mesh":
            case "skinnedmesh":
            case "weightedmesh":
                {
                    if (map.TryGetProperty("bones", out _))
                        throw new InvalidDataException($"mesh {name} uses the 4.x vertex layout, which is not supported");
                    if (map.TryGetProperty("sequence", out _))
                        throw new InvalidDataException($"attachment {name} uses a sequence, which is not supported");
                    var region = SkelReader21.RegionOf(_atlas, path);
                    float[] uvs = Floats(Require(map, "uvs", name));
                    float[] vertices = Floats(Require(map, "vertices", name));
                    int[] triangles = Ints(Require(map, "triangles", name));
                    int attachmentType = type == "mesh" && vertices.Length == uvs.Length ? 2 : 3;
                    if (attachmentType == 3 && !Weighted(vertices, uvs.Length / 2))
                        throw new InvalidDataException($"mesh {name} has a vertex layout that is not supported");
                    regionUvs = uvs;
                    return new SpineRigAttachment
                    {
                        Type = attachmentType,
                        Page = region.Page,
                        Path = path,
                        Vertices = vertices,
                        Uvs = SkelReader21.PageUvs(uvs, _atlas, region),
                        Triangles = triangles,
                        Color = color,
                    };
                }
            default:
                throw new InvalidDataException($"attachment {name} has type '{type}', which is not supported");
        }
    }

    private static bool Weighted(float[] vertices, int vertexCount)
    {
        int i = 0;
        for (int v = 0; v < vertexCount; v++)
        {
            if (i >= vertices.Length) return false;
            int count = (int)vertices[i++];
            if (count <= 0 || i + count * 4 > vertices.Length) return false;
            i += count * 4;
        }
        return i == vertices.Length;
    }

    private void ResolveLinked(List<LinkedMesh> linked, SpineRigData data)
    {
        var byKey = new Dictionary<(string Skin, string Slot, string Name), LinkedMesh>();
        foreach (var l in linked)
            byKey[(l.Skin, l.Slot, l.Name)] = l;

        SpineRigAttachment Resolve(LinkedMesh l)
        {
            string parentSkin = l.ParentSkin ?? l.Skin;
            if (!data.Skins.TryGetValue(parentSkin, out var parentSlots) ||
                !parentSlots.TryGetValue(l.Slot, out var parentAttachments) ||
                !parentAttachments.TryGetValue(l.Parent, out var parent))
            {
                var parentKey = (parentSkin, l.Slot, l.Parent);
                if (byKey.TryGetValue(parentKey, out var parentLinked))
                {
                    parent = Resolve(parentLinked);
                }
                else
                {
                    throw new InvalidDataException($"linked mesh {l.Name} has missing parent {l.Parent}");
                }
            }
            if (parent.Type is not (2 or 3))
                throw new InvalidDataException($"linked mesh {l.Name} parent {l.Parent} is not a mesh");
            if (!_meshUvs.TryGetValue((parentSkin, l.Slot, l.Parent), out var parentUvs))
                throw new InvalidDataException($"linked mesh {l.Name} parent {l.Parent} has no uvs");
            var region = SkelReader21.RegionOf(_atlas, l.Path);
            _meshUvs[(l.Skin, l.Slot, l.Name)] = parentUvs;
            _deformLinks.Add(new DeformLink(l.Skin, parentSkin, l.Slot, l.Name, l.Parent, l.InheritDeform));
            return new SpineRigAttachment
            {
                Type = parent.Type,
                Page = region.Page,
                Path = l.Path,
                Vertices = parent.Vertices,
                Uvs = SkelReader21.PageUvs(parentUvs, _atlas, region),
                Triangles = parent.Triangles,
                Color = l.Color,
            };
        }

        foreach (var l in linked)
        {
            var attachment = Resolve(l);
            data.Skins[l.Skin][l.Slot][l.Name] = attachment;
        }
    }

    private SpineRigAnimation ReadAnimation(string name, JsonElement map, SpineRigData data)
    {
        var animation = new SpineRigAnimation();
        float duration = 0;
        var slotAt = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < data.Slots.Count; i++) slotAt[data.Slots[i].Name] = i;
        var boneAt = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < data.Bones.Count; i++) boneAt[data.Bones[i].Name] = i;
        var eventAt = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < data.Events.Count; i++) eventAt[data.Events[i].Name] = i;

        if (map.TryGetProperty("slots", out var slots) && slots.ValueKind == JsonValueKind.Object)
            foreach (var slotProp in slots.EnumerateObject())
            {
                int slot = Find(slotAt, slotProp.Name, $"animation {name} slot");
                var timeline = new SpineRigSlotTimeline { Slot = slot };
                foreach (var t in slotProp.Value.EnumerateObject())
                {
                    switch (t.Name)
                    {
                        case "attachment":
                            timeline.Attachment = new List<SpineRigAttachmentKey>();
                            foreach (var key in t.Value.EnumerateArray())
                            {
                                float time = Num(key, "time", 0);
                                duration = Math.Max(duration, time);
                                timeline.Attachment.Add(new SpineRigAttachmentKey
                                {
                                    T = time,
                                    Name = key.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                                        ? n.GetString()
                                        : null,
                                });
                            }
                            break;
                        case "color":
                            timeline.Color = new List<SpineRigColorKey>();
                            foreach (var key in t.Value.EnumerateArray())
                            {
                                float time = Num(key, "time", 0);
                                duration = Math.Max(duration, time);
                                float[] c = Color(Str(key, "color", "ffffffff"));
                                timeline.Color.Add(new SpineRigColorKey
                                {
                                    T = time,
                                    R = c[0],
                                    G = c[1],
                                    B = c[2],
                                    A = c[3],
                                    C = ReadCurve(key),
                                });
                            }
                            break;
                        case "twoColor":
                            throw new InvalidDataException($"animation {name} slot {slotProp.Name} uses twoColor, which is not supported");
                        default:
                            throw new InvalidDataException($"animation {name} slot {slotProp.Name} has timeline '{t.Name}', which is not supported");
                    }
                }
                if (timeline.Attachment != null || timeline.Color != null) (animation.Slots ??= new()).Add(timeline);
            }

        if (map.TryGetProperty("bones", out var bones) && bones.ValueKind == JsonValueKind.Object)
            foreach (var boneProp in bones.EnumerateObject())
            {
                int bone = Find(boneAt, boneProp.Name, $"animation {name} bone");
                var timeline = new SpineRigBoneTimeline { Bone = bone };
                foreach (var t in boneProp.Value.EnumerateObject())
                {
                    switch (t.Name)
                    {
                        case "rotate":
                            timeline.Rotate = new List<SpineRigKey1>();
                            foreach (var key in t.Value.EnumerateArray())
                            {
                                float time = Num(key, "time", 0);
                                duration = Math.Max(duration, time);
                                timeline.Rotate.Add(new SpineRigKey1
                                {
                                    T = time,
                                    V = Num(key, "angle", 0),
                                    C = ReadCurve(key),
                                });
                            }
                            break;
                        case "translate":
                        case "scale":
                            {
                                float fallback = t.Name == "scale" ? 1 : 0;
                                var keys = new List<SpineRigKey2>();
                                foreach (var key in t.Value.EnumerateArray())
                                {
                                    float time = Num(key, "time", 0);
                                    duration = Math.Max(duration, time);
                                    keys.Add(new SpineRigKey2
                                    {
                                        T = time,
                                        X = Num(key, "x", fallback),
                                        Y = Num(key, "y", fallback),
                                        C = ReadCurve(key),
                                    });
                                }
                                if (t.Name == "scale") timeline.Scale = keys;
                                else timeline.Translate = keys;
                                break;
                            }
                        case "flipX":
                        case "flipY":
                            {
                                string field = t.Name == "flipX" ? "x" : "y";
                                var keys = new List<SpineRigKeyFlip>();
                                foreach (var key in t.Value.EnumerateArray())
                                {
                                    float time = Num(key, "time", 0);
                                    duration = Math.Max(duration, time);
                                    keys.Add(new SpineRigKeyFlip { T = time, V = Bool(key, field, false) });
                                }
                                if (t.Name == "flipX") timeline.FlipX = keys;
                                else timeline.FlipY = keys;
                                break;
                            }
                        case "shear":
                            throw new InvalidDataException($"animation {name} bone {boneProp.Name} uses shear, which is not supported");
                        default:
                            throw new InvalidDataException($"animation {name} bone {boneProp.Name} has timeline '{t.Name}', which is not supported");
                    }
                }
                if (timeline.Rotate != null || timeline.Translate != null || timeline.Scale != null ||
                    timeline.FlipX != null || timeline.FlipY != null)
                    (animation.Bones ??= new()).Add(timeline);
            }

        if (map.TryGetProperty("ik", out var iks) && iks.ValueKind == JsonValueKind.Object)
            foreach (var ikProp in iks.EnumerateObject())
            {
                int index = data.Ik.FindIndex(c => c.Name == ikProp.Name);
                if (index < 0) throw new InvalidDataException($"animation {name} ik {ikProp.Name} not found");
                var timeline = new SpineRigIkTimeline { Ik = index };
                foreach (var key in ikProp.Value.EnumerateArray())
                {
                    if (key.TryGetProperty("softness", out var soft) && soft.GetSingle() != 0 ||
                        key.TryGetProperty("compress", out var compress) && compress.ValueKind == JsonValueKind.True ||
                        key.TryGetProperty("stretch", out var stretch) && stretch.ValueKind == JsonValueKind.True)
                        throw new InvalidDataException($"animation {name} ik {ikProp.Name} uses softness/compress/stretch, which is not supported");
                    float time = Num(key, "time", 0);
                    duration = Math.Max(duration, time);
                    timeline.Frames.Add(new SpineRigIkKey
                    {
                        T = time,
                        Mix = Num(key, "mix", 1),
                        Bend = Bool(key, "bendPositive", true) ? 1 : -1,
                        C = ReadCurve(key),
                    });
                }
                (animation.Ik ??= new()).Add(timeline);
            }

        if (map.TryGetProperty("ffd", out var ffd) || map.TryGetProperty("deform", out ffd))
        {
            if (ffd.ValueKind == JsonValueKind.Object)
                foreach (var skinProp in ffd.EnumerateObject())
                {
                    if (!data.Skins.TryGetValue(skinProp.Name, out var skin))
                        throw new InvalidDataException($"animation {name} ffd skin '{skinProp.Name}' not found");
                    foreach (var slotProp in skinProp.Value.EnumerateObject())
                    {
                        int slot = Find(slotAt, slotProp.Name, $"animation {name} ffd slot");
                        if (!skin.TryGetValue(slotProp.Name, out var attachments))
                            throw new InvalidDataException($"animation {name} ffd slot {slotProp.Name} has no attachments");
                        foreach (var attProp in slotProp.Value.EnumerateObject())
                        {
                            if (!attachments.TryGetValue(attProp.Name, out var attachment))
                                throw new InvalidDataException($"animation {name} ffd attachment {attProp.Name} not found");
                            if (attachment.Type is not (2 or 3))
                                throw new InvalidDataException($"animation {name} ffd attachment {attProp.Name} is not a mesh");
                            if (_deformLinks.Any(l => l.Skin == skinProp.Name && l.Slot == slotProp.Name && l.Child == attProp.Name && l.Inherit))
                                continue;
                            int ffdLength = FfdLength(attachment);
                            var frames = new List<SpineRigFfdKey>();
                            foreach (var key in attProp.Value.EnumerateArray())
                            {
                                float time = Num(key, "time", 0);
                                duration = Math.Max(duration, time);
                                float[] values = key.TryGetProperty("vertices", out var v)
                                    ? Floats(v)
                                    : Array.Empty<float>();
                                int offset = (int)Num(key, "offset", 0);
                                float[] frame = attachment.Type == 2
                                    ? (float[])attachment.Vertices.Clone()
                                    : new float[ffdLength];
                                if (offset < 0)
                                    throw new InvalidDataException($"animation {name} ffd slot {slotProp.Name} attachment {attProp.Name} has negative offset {offset}");
                                if (values.Length + offset > ffdLength)
                                    throw new InvalidDataException($"animation {name} ffd slot {slotProp.Name} attachment {attProp.Name} has too many vertices");
                                for (int i = 0; i < values.Length; i++)
                                {
                                    if (attachment.Type == 2) frame[offset + i] += values[i];
                                    else frame[offset + i] = values[i];
                                }
                                frames.Add(new SpineRigFfdKey { T = time, V = frame, C = ReadCurve(key) });
                            }
                            (animation.Ffd ??= new()).Add(new SpineRigFfdTimeline
                            {
                                Skin = skinProp.Name,
                                Slot = slot,
                                Attachment = attProp.Name,
                                Frames = frames,
                            });
                        }
                    }
                }
        }
        if (animation.Ffd != null)
        {
            bool grew;
            do
            {
                grew = false;
                foreach (var link in _deformLinks.Where(l => l.Inherit))
                {
                    int slot = slotAt[link.Slot];
                    var parent = animation.Ffd.FirstOrDefault(f => f.Skin == link.ParentSkin && f.Slot == slot && f.Attachment == link.Parent);
                    if (parent == null || animation.Ffd.Any(f => f.Skin == link.Skin && f.Slot == slot && f.Attachment == link.Child))
                        continue;
                    animation.Ffd.Add(new SpineRigFfdTimeline
                    {
                        Skin = link.Skin,
                        Slot = slot,
                        Attachment = link.Child,
                        Frames = parent.Frames,
                    });
                    grew = true;
                }
            } while (grew);
        }

        if (map.TryGetProperty("drawOrder", out var draw) || map.TryGetProperty("draworder", out draw))
        {
            if (draw.ValueKind == JsonValueKind.Array)
                foreach (var key in draw.EnumerateArray())
                {
                    float time = Num(key, "time", 0);
                    duration = Math.Max(duration, time);
                    var offsets = new List<SpineRigDrawOrderOffset>();
                    if (key.TryGetProperty("offsets", out var offs))
                        foreach (var off in offs.EnumerateArray())
                            offsets.Add(new SpineRigDrawOrderOffset
                            {
                                Slot = Find(slotAt, Str(off, "slot", ""), $"animation {name} draw order slot"),
                                Offset = (int)Num(off, "offset", 0),
                            });
                    (animation.DrawOrder ??= new()).Add(new SpineRigDrawOrder { T = time, Offsets = offsets });
                }
        }

        if (map.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Array)
            foreach (var key in events.EnumerateArray())
            {
                string eventName = Str(key, "name", "");
                int eventIndex = Find(eventAt, eventName, $"animation {name} event");
                var definition = data.Events[eventIndex];
                float time = Num(key, "time", 0);
                duration = Math.Max(duration, time);
                (animation.Events ??= new()).Add(new SpineRigEventFrame
                {
                    T = time,
                    Event = eventIndex,
                    Int = key.TryGetProperty("int", out var iv) ? (int)iv.GetSingle() : definition.Int,
                    Float = key.TryGetProperty("float", out var fv) ? fv.GetSingle() : definition.Float,
                    String = key.TryGetProperty("string", out var sv) && sv.ValueKind == JsonValueKind.String
                        ? sv.GetString()
                        : definition.String,
                });
            }

        foreach (var key in new[] { "transform", "path", "attachments" })
            if (map.TryGetProperty(key, out var unsupported) && unsupported.ValueKind == JsonValueKind.Object &&
                unsupported.EnumerateObject().Any())
                throw new InvalidDataException($"animation {name} uses {key} timelines, which are not supported");

        animation.Duration = duration;
        return animation;
    }

    private static int FfdLength(SpineRigAttachment attachment)
    {
        if (attachment.Type == 2) return attachment.Vertices.Length;
        int i = 0, influences = 0;
        while (i < attachment.Vertices.Length)
        {
            int count = (int)attachment.Vertices[i++];
            influences += count;
            i += count * 4;
        }
        return influences * 2;
    }

    private static void RejectConstraints(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array &&
            value.GetArrayLength() > 0)
            throw new InvalidDataException($"{name} constraints are not supported");
    }

    private static JsonElement Require(JsonElement map, string name, string attachment) =>
        map.TryGetProperty(name, out var value)
            ? value
            : throw new InvalidDataException($"attachment {attachment} has no {name}");

    private static int Find(Dictionary<string, int> map, string name, string what) =>
        map.TryGetValue(name, out int index)
            ? index
            : throw new InvalidDataException($"{what} '{name}' not found");

    private static float Num(JsonElement map, string name, float fallback) =>
        map.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetSingle()
            : fallback;

    private static bool Bool(JsonElement map, string name, bool fallback) =>
        map.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : fallback;

    private static string Str(JsonElement map, string name, string fallback) =>
        map.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : fallback;

    private static float[] Color(string hex)
    {
        if (hex.Length == 6) hex += "ff";
        if (hex.Length != 8)
            throw new InvalidDataException($"color '{hex}' is not 6 or 8 hex digits");
        return new[]
        {
            Convert.ToByte(hex[..2], 16) / 255f,
            Convert.ToByte(hex[2..4], 16) / 255f,
            Convert.ToByte(hex[4..6], 16) / 255f,
            Convert.ToByte(hex[6..8], 16) / 255f,
        };
    }

    private static float[] Floats(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"expected an array, got {array.ValueKind}");
        var list = new float[array.GetArrayLength()];
        for (int i = 0; i < list.Length; i++) list[i] = array[i].GetSingle();
        return list;
    }

    private static int[] Ints(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"expected an array, got {array.ValueKind}");
        var list = new int[array.GetArrayLength()];
        for (int i = 0; i < list.Length; i++) list[i] = array[i].GetInt32();
        return list;
    }

    private static float[]? ReadCurve(JsonElement frame)
    {
        if (!frame.TryGetProperty("curve", out var curve) || curve.ValueKind == JsonValueKind.Null) return null;
        if (curve.ValueKind == JsonValueKind.String)
            return curve.GetString() switch
            {
                "linear" => null,
                "stepped" => Array.Empty<float>(),
                var other => throw new InvalidDataException($"curve kind '{other}' is not supported"),
            };
        if (curve.ValueKind == JsonValueKind.Number)
            return new[] { curve.GetSingle(), Num(frame, "c2", 0), Num(frame, "c3", 1), Num(frame, "c4", 1) };
        if (curve.ValueKind == JsonValueKind.Array)
        {
            if (curve.GetArrayLength() == 0) return null;
            if (curve[0].ValueKind == JsonValueKind.Number)
            {
                if (curve.GetArrayLength() != 4)
                    throw new InvalidDataException($"bezier curve has {curve.GetArrayLength()} numbers, want 4");
                return Floats(curve);
            }
            throw new InvalidDataException("per-channel curves are not supported");
        }
        throw new InvalidDataException($"curve has type {curve.ValueKind}, which is not supported");
    }
}
