using System.Text.Json.Serialization;

namespace MushTown.Shared;

// A runtime Spine 2.1 rig exported as our own json plus atlas pages
// (assets/spineboss/<id>/rig.json). Unlike SpineData, nothing is baked per
// frame: bones and setup attachments keep the source values, and animation
// keys are stored as normalized 0..1 Bezier control points (null = linear,
// empty = stepped). Regions already carry their local quad, atlas UVs and
// triangles so the runtime only has to pose them. Phase pages replace one
// atlas page's texture without changing the rig.
public sealed class SpineRigData
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("width")] public float Width { get; set; }
    [JsonPropertyName("height")] public float Height { get; set; }
    [JsonPropertyName("noFlip")] public bool NoFlip { get; set; }
    [JsonPropertyName("defaultSkin")] public string DefaultSkin { get; set; } = "default";
    [JsonIgnore] public int LinkedMeshes { get; set; }
    [JsonPropertyName("pages")] public List<SpineRigPage> Pages { get; set; } = new();
    [JsonPropertyName("phasePages")] public List<SpineRigPhasePage> PhasePages { get; set; } = new();
    [JsonPropertyName("bones")] public List<SpineRigBone> Bones { get; set; } = new();
    [JsonPropertyName("slots")] public List<SpineRigSlot> Slots { get; set; } = new();
    [JsonPropertyName("skins")] public Dictionary<string, Dictionary<string, Dictionary<string, SpineRigAttachment>>> Skins { get; set; } = new();
    [JsonPropertyName("events")] public List<SpineRigEvent> Events { get; set; } = new();
    [JsonPropertyName("ik")] public List<SpineRigIk> Ik { get; set; } = new();
    [JsonPropertyName("animations")] public Dictionary<string, SpineRigAnimation> Animations { get; set; } = new();
    [JsonPropertyName("actions")] public Dictionary<string, string> Actions { get; set; } = new(); // WZ action name -> skeleton animation name
}

public sealed class SpineRigPage
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("pma")] public bool Pma { get; set; }
}

public sealed class SpineRigPhasePage
{
    [JsonPropertyName("key")] public string Key { get; set; } = ""; // phaseAtlas child key
    [JsonPropertyName("page")] public int Page { get; set; } // the atlas page whose texture it replaces
    [JsonPropertyName("name")] public string Name { get; set; } = "";
}

public sealed class SpineRigBone
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("parent")] public int Parent { get; set; } = -1;
    [JsonPropertyName("x")] public float X { get; set; }
    [JsonPropertyName("y")] public float Y { get; set; }
    [JsonPropertyName("rotation")] public float Rotation { get; set; }
    [JsonPropertyName("scaleX")] public float ScaleX { get; set; } = 1;
    [JsonPropertyName("scaleY")] public float ScaleY { get; set; } = 1;
    [JsonPropertyName("length")] public float Length { get; set; }
    [JsonPropertyName("flipX")] public bool FlipX { get; set; }
    [JsonPropertyName("flipY")] public bool FlipY { get; set; }
    [JsonPropertyName("inheritScale")] public bool InheritScale { get; set; } = true;
    [JsonPropertyName("inheritRotation")] public bool InheritRotation { get; set; } = true;
}

public sealed class SpineRigSlot
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("bone")] public int Bone { get; set; }
    [JsonPropertyName("attachment")] public string? Attachment { get; set; }
    [JsonPropertyName("color")] public float[] Color { get; set; } = new[] { 1f, 1f, 1f, 1f };
    [JsonPropertyName("blend")] public int Blend { get; set; } // 0 normal, 1 additive (Spine 2.1 has only these two)
}

// Attachment types: 0 region, 1 bounding box, 2 mesh, 3 skinned mesh.
// Region vertices are the finished local quad in bone space. Mesh vertices
// are local xy pairs, or for a skinned mesh one count per vertex followed by
// bone/x/y/weight quads (the 2.1 "vertices" layout). Uvs are page UVs.
public sealed class SpineRigAttachment
{
    [JsonPropertyName("type")] public int Type { get; set; }
    [JsonPropertyName("page")] public int Page { get; set; } = -1;
    [JsonPropertyName("path")] public string? Path { get; set; }
    [JsonPropertyName("vertices")] public float[] Vertices { get; set; } = Array.Empty<float>();
    [JsonPropertyName("uvs")] public float[] Uvs { get; set; } = Array.Empty<float>();
    [JsonPropertyName("triangles")] public int[] Triangles { get; set; } = Array.Empty<int>();
    [JsonPropertyName("color")] public float[] Color { get; set; } = new[] { 1f, 1f, 1f, 1f };
}

public sealed class SpineRigEvent
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("int")] public int Int { get; set; }
    [JsonPropertyName("float")] public float Float { get; set; }
    [JsonPropertyName("string")] public string? String { get; set; }
}

// One event crossed by BossSpineAnimator.Seek. Name and time are the
// generic output a trigger can map; the values are the WZ event values.
public sealed class SpineRigEventFire
{
    public string Name { get; set; } = "";
    public float Time { get; set; }
    public int Int { get; set; }
    public float Float { get; set; }
    public string? String { get; set; }
}

public sealed class SpineRigIk
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("bones")] public int[] Bones { get; set; } = Array.Empty<int>();
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("mix")] public float Mix { get; set; }
    [JsonPropertyName("bendDirection")] public int BendDirection { get; set; }
}

public sealed class SpineRigAnimation
{
    [JsonPropertyName("duration")] public float Duration { get; set; }
    [JsonPropertyName("bones")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigBoneTimeline>? Bones { get; set; }
    [JsonPropertyName("slots")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigSlotTimeline>? Slots { get; set; }
    [JsonPropertyName("ffd")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigFfdTimeline>? Ffd { get; set; }
    [JsonPropertyName("drawOrder")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigDrawOrder>? DrawOrder { get; set; }
    [JsonPropertyName("events")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigEventFrame>? Events { get; set; }
    [JsonPropertyName("ik")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigIkTimeline>? Ik { get; set; }
}

public sealed class SpineRigBoneTimeline
{
    [JsonPropertyName("bone")] public int Bone { get; set; }
    [JsonPropertyName("rotate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigKey1>? Rotate { get; set; }
    [JsonPropertyName("translate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigKey2>? Translate { get; set; }
    [JsonPropertyName("scale")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigKey2>? Scale { get; set; }
    [JsonPropertyName("flipX")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigKeyFlip>? FlipX { get; set; }
    [JsonPropertyName("flipY")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigKeyFlip>? FlipY { get; set; }
}

public sealed class SpineRigSlotTimeline
{
    [JsonPropertyName("slot")] public int Slot { get; set; }
    [JsonPropertyName("attachment")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigAttachmentKey>? Attachment { get; set; }
    [JsonPropertyName("color")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SpineRigColorKey>? Color { get; set; }
}

public sealed class SpineRigKey1
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("v")] public float V { get; set; }
    [JsonPropertyName("c")] public float[]? C { get; set; }
}

public sealed class SpineRigKey2
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("x")] public float X { get; set; }
    [JsonPropertyName("y")] public float Y { get; set; }
    [JsonPropertyName("c")] public float[]? C { get; set; }
}

public sealed class SpineRigKeyFlip
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("v")] public bool V { get; set; }
}

public sealed class SpineRigAttachmentKey
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
}

public sealed class SpineRigColorKey
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("r")] public float R { get; set; }
    [JsonPropertyName("g")] public float G { get; set; }
    [JsonPropertyName("b")] public float B { get; set; }
    [JsonPropertyName("a")] public float A { get; set; }
    [JsonPropertyName("c")] public float[]? C { get; set; }
}

public sealed class SpineRigFfdTimeline
{
    [JsonPropertyName("skin")] public string Skin { get; set; } = "default";
    [JsonPropertyName("slot")] public int Slot { get; set; }
    [JsonPropertyName("attachment")] public string Attachment { get; set; } = "";
    [JsonPropertyName("frames")] public List<SpineRigFfdKey> Frames { get; set; } = new();
}

// Mesh FFD values are absolute local vertex positions; skinned-mesh FFD
// values are offsets added to each influence's weighted x/y.
public sealed class SpineRigFfdKey
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("v")] public float[] V { get; set; } = Array.Empty<float>();
    [JsonPropertyName("c")] public float[]? C { get; set; }
}

public sealed class SpineRigDrawOrder
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("offsets")] public List<SpineRigDrawOrderOffset> Offsets { get; set; } = new();
}

public sealed class SpineRigDrawOrderOffset
{
    [JsonPropertyName("slot")] public int Slot { get; set; }
    [JsonPropertyName("offset")] public int Offset { get; set; }
}

public sealed class SpineRigEventFrame
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("event")] public int Event { get; set; }
    [JsonPropertyName("int")] public int Int { get; set; }
    [JsonPropertyName("float")] public float Float { get; set; }
    [JsonPropertyName("string")] public string? String { get; set; }
}

public sealed class SpineRigIkTimeline
{
    [JsonPropertyName("ik")] public int Ik { get; set; }
    [JsonPropertyName("frames")] public List<SpineRigIkKey> Frames { get; set; } = new();
}

public sealed class SpineRigIkKey
{
    [JsonPropertyName("t")] public float T { get; set; }
    [JsonPropertyName("mix")] public float Mix { get; set; }
    [JsonPropertyName("bend")] public int Bend { get; set; }
    [JsonPropertyName("c")] public float[]? C { get; set; }
}
