namespace MushTown.Shared;

// What a skill's export keeps from its WZ node. It is declared once, in the skill's main class (SkillDef.Export): the exporter saves what it says and SkillValidator checks the exported json
// against the same declaration.
// The default (new ExportSpec()) is a plain damage skill: a damage line in WZ common makes the exporter keep the cast effect (effect), the hit spark (hit/0) and, when the node is there, the ball,
// the special and the DoT head icon (mob). A skill that differs says how with the methods below; a node the declaration names must be in WZ.

// One more art the export keeps, saved after the cast art (Early: with it, before the hit spark) or after the hit spark (Late). Key is the name in the json (Art[key]).
public abstract record ExportPart;

// A canvas lists node (WZ path under the skill node, like "effect0" or "tile/3"): the pictures come from the Skill canvas, the origins and delays from the Base node of the same path.
public sealed record LayerPart(string Path, string Key) : ExportPart;

// A list of frames in the Base node that follows every frame's _outlink to its picture. SkillId: the node of another skill (the blast of Creeping Toxin lives in its child 2111014).
public sealed record ListPart(string Path, string Key, int? SkillId = null) : ExportPart;

// Every int-named list under a Base node (the slow fall's special and specialAffected: lists 0, 1, 2), kept as Art[Name + list number], Count of them.
public sealed record ListGroupPart(string Name, int Count) : ExportPart;

// A vector of the Base node (the attack box of Ifrit), kept in Vectors[Key]. SkillId: the node of another skill (Elemental Fury keeps the storm box of Ifrit's node).
public sealed record VectorPart(string Path, string Key, int? SkillId = null) : ExportPart;

// A value of the Base node, kept in Info[Key]. SkillId: the node of another skill.
public sealed record InfoPart(string Path, string Key, int? SkillId = null) : ExportPart;

public enum CastArt
{
    Auto, // a skill with a damage line has cast art
    None, // no cast art even with a damage line (Ignite, the Meteor Shower passive: their art is elsewhere)
    Always, // cast art although there is no damage line (Teleport, Mana Wave, Elemental Adaptation)
}

public sealed class ExportSpec
{
    // The spec of a skill that does not override SkillDef.Export. It must not be modified (the methods below are for a spec a skill builds for itself).
    public static readonly ExportSpec Default = new();

    public CastArt Cast { get; private set; }
    public string EffectPath { get; private set; } = "effect";
    public bool HitOptional { get; private set; }
    public bool NoMobIcon { get; private set; }
    public bool NoSpecial { get; private set; }
    public bool NoBall { get; private set; }
    public int SpecialGroups { get; private set; }
    public bool RequiresBall { get; private set; }
    public int? FrameDelayMs { get; private set; }
    public int? RequiredKind { get; private set; }
    public bool HasActionScript { get; private set; }
    public bool SkipAttackDelay { get; private set; }
    public List<ExportPart> Early { get; } = new();
    public List<ExportPart> Late { get; } = new();
    public List<(int Id, ExportSpec Spec)> Children { get; } = new();
    public List<string> RequiredArt { get; } = new();
    public List<string> RequiredInfo { get; } = new();
    public List<string> RequiredVectors { get; } = new();

    public ExportSpec CastNever() { Cast = CastArt.None; return this; }

    public ExportSpec CastAlways() { Cast = CastArt.Always; return this; }

    // The cast effect is the child node of effect (Teleport keeps effect/0).
    public ExportSpec Effect(string path) { EffectPath = path; return this; }

    // The skill may have no hit/0 in WZ (a cast effect only).
    public ExportSpec NoHit() { HitOptional = true; return this; }

    // The mob node is not the DoT head icon (Flame Haze: a 1x1 empty picture), so it is not kept.
    public ExportSpec NoMob() { NoMobIcon = true; return this; }

    // WZ has a ball node but the skill shows no flying ball (Rope Lift: its ball is grouped lists, and the cast effect is the whole picture), so it is not kept.
    public ExportSpec NoFlightBall() { NoBall = true; return this; }

    // The special node is not the generic special art (Elemental Adaptation: it is the block art, kept as a layer).
    public ExportSpec NoGenericSpecial() { NoSpecial = true; return this; }

    // The special is groups of frames special/0..count-1, kept as Art["special0"].. (Flame Haze), and the skill has a ball.
    public ExportSpec SpecialGroup(int count)
    {
        SpecialGroups = count;
        for (int g = 0; g < count; g++) Late.Add(new ListPart($"special/{g}", $"special{g}"));
        return this;
    }

    // The skill must have a ball and a special (Energy Bolt): the check fails when the export has none.
    public ExportSpec Ball() { RequiresBall = true; return this; }

    // The frames that have no delay in WZ get this many ms (Ifrit's hit and summon lists).
    public ExportSpec DefaultDelay(int ms) { FrameDelayMs = ms; return this; }

    // The skill has to be of this kind (WzSkillData.KindBuff...).
    public ExportSpec Kind(int kind) { RequiredKind = kind; return this; }

    // Read the body action as timed steps instead of a plain swing.
    public ExportSpec ActionScript() { HasActionScript = true; return this; }

    // The WZ action has no attack frame.
    public ExportSpec NoAttackDelay() { SkipAttackDelay = true; return this; }

    public ExportSpec Layer(string path, string key) { Early.Add(new LayerPart(path, key)); return this; }

    public ExportSpec List(string path, string key) { Early.Add(new ListPart(path, key)); return this; }

    public ExportSpec LateList(string path, string key, int? skillId = null) { Late.Add(new ListPart(path, key, skillId)); return this; }

    public ExportSpec LateListGroup(string name, int count) { Late.Add(new ListGroupPart(name, count)); return this; }

    public ExportSpec LateVector(string path, string key, int? skillId = null) { Late.Add(new VectorPart(path, key, skillId)); return this; }

    public ExportSpec LateInfo(string path, string key, int? skillId = null) { Late.Add(new InfoPart(path, key, skillId)); return this; }

    // A child skill node the skill owns (WZ has no link between them): it is read into the skill's Children and keeps the art its own spec says. A child has no cast art.
    public ExportSpec Child(int id, ExportSpec? spec = null) { Children.Add((id, spec ?? new ExportSpec())); return this; }

    // Art the skill must have in its json although no part above saves it (a skill whose own exporter saves it: SkillExporter).
    public ExportSpec Require(params string[] artKeys) { RequiredArt.AddRange(artKeys); return this; }

    public ExportSpec RequireInfo(params string[] infoKeys) { RequiredInfo.AddRange(infoKeys); return this; }

    // The same for vectors (Megiddo Flame's flame starts and atom box, which come from Etc.wz).
    public ExportSpec RequireVector(params string[] vectorKeys) { RequiredVectors.AddRange(vectorKeys); return this; }
}
