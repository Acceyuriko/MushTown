namespace MushTown.Shared;

// The start check of the exported skills (the client runs it for every assets/skill/wz/<id>.json). It reads the same ExportSpec the exporter saves by, so a skill's export is declared in one place: the
// json of every skill in the registry must exist, a damage skill has its cast and hit art, and every art a spec names is complete (frames, origins and delays of one count). A failure throws
// InvalidDataException with "run the exporter (export)": the json is old or missing. The pictures themselves are checked when the client loads them (a missing png fails there).
public static class SkillValidator
{
    private const string Rerun = ": run the exporter (export)";

    // Every skill of the registry has its exported json, and each json passes Check.
    public static void CheckAll(SkillRegistry registry, IReadOnlyDictionary<int, WzSkillData> loaded)
    {
        foreach (var def in registry.All)
            if (!loaded.ContainsKey(def.Info.Id))
                throw new InvalidDataException($"skill {def.Info.Id} has no exported wz def{Rerun}");
        foreach (var wz in loaded.Values)
            Check(wz, registry.Find(wz.SkillId));
    }

    // One exported skill against its spec (def null: a json no skill class owns: the default spec).
    public static void Check(WzSkillData wz, SkillDef? def)
    {
        var spec = def?.Export ?? ExportSpec.Default;
        int id = wz.SkillId;
        // Direct callers may omit the definition. The kind check for user
        // passives and the script check have always applied to those calls too.
        var declared = def == null ? SkillRegistry.Default.Find(id)?.Export : spec;
        bool damage = wz.Common.ContainsKey("damage");
        if (declared?.RequiredKind == WzSkillData.KindPassive && wz.Kind != WzSkillData.KindPassive)
            throw new InvalidDataException($"skill {id} is not a passive{Rerun}");
        if (spec.RequiredKind is { } kind && wz.Kind != kind)
            throw new InvalidDataException($"skill {id} is not of kind {kind}{Rerun}");
        if (damage && spec.Cast != CastArt.None && (wz.CastFrames.Count == 0 || wz.HitFrames.Count == 0))
            throw new InvalidDataException($"skill {id} has no effect or hit art{Rerun}");
        if ((damage && spec.Cast != CastArt.None || wz.Kind == WzSkillData.KindBuff || spec.Cast == CastArt.Always) && (!wz.Art.TryGetValue("effect", out var effect) || effect.Origins.Length != wz.CastFrames.Count))
            throw new InvalidDataException($"skill {id} has no effect origins{Rerun}");
        if (spec.RequiresBall && (wz.BallFrames.Count == 0 || wz.SpecialFrames.Count == 0))
            throw new InvalidDataException($"skill {id} has no ball or special art{Rerun}");
        if (spec.SpecialGroups > 0 && wz.BallFrames.Count == 0)
            throw new InvalidDataException($"skill {id} has no ball art{Rerun}");
        if (spec.SpecialGroups == 0 && (wz.BallFrames.Count > 0 || wz.SpecialFrames.Count > 0) && (wz.BallFrames.Count == 0 || wz.SpecialFrames.Count == 0)) // a ball skill has both its ball and its special (a target box with no ball, Poison Breath, has neither)
            throw new InvalidDataException($"skill {id} throws a ball but has no ball or special art{Rerun}");
        if (declared?.HasActionScript == true && wz.Script.Count == 0)
            throw new InvalidDataException($"skill {id} has no action script{Rerun}");
        if (wz.Script.Any(step => !Net.Actions.Contains(step.Action)))
            throw new InvalidDataException($"skill {id} has an action script step with an unknown action");
        foreach (var part in spec.Early.Concat(spec.Late))
            CheckPart(wz, part);
        foreach (string key in spec.RequiredArt)
            RequireArt(wz, key);
        foreach (string key in spec.RequiredInfo)
            if (!wz.Info.ContainsKey(key))
                throw new InvalidDataException($"skill {id} has no {key} in its info{Rerun}");
        foreach (string key in spec.RequiredVectors)
            if (!wz.Vectors.ContainsKey(key))
                throw new InvalidDataException($"skill {id} has no {key} vector{Rerun}");
        var missing = spec.Children.Where(c => wz.Children.All(k => k.SkillId != c.Id)).Select(c => $"child {c.Id}").ToList(); // every child at once (Poison Chain has two)
        if (missing.Count > 0)
            throw new InvalidDataException($"skill {id} has no {string.Join(", ", missing)}{Rerun}");
        foreach (var (childId, childSpec) in spec.Children)
        {
            var child = wz.Children.First(c => c.SkillId == childId);
            if (childSpec.HasActionScript && child.Script.Count == 0)
                throw new InvalidDataException($"skill {childId} has no action script{Rerun}");
            foreach (var part in childSpec.Early.Concat(childSpec.Late))
                CheckPart(child, part);
        }
        def?.Validate(wz);
    }

    // Art[key] is a picture list with an origin and a delay for each.
    private static bool ArtComplete(WzArt a) => a.Frames.Count > 0 && a.Frames.Count == a.Origins.Length && a.Frames.Count == a.Delays.Length;

    private static void RequireArt(WzSkillData wz, string key)
    {
        if (!wz.Art.TryGetValue(key, out var art) || !ArtComplete(art))
            throw new InvalidDataException($"skill {wz.SkillId} has no {key} art{Rerun}");
    }

    private static void CheckPart(WzSkillData wz, ExportPart part)
    {
        switch (part)
        {
            case LayerPart layer: RequireArt(wz, layer.Key); break;
            case ListPart list: RequireArt(wz, list.Key); break;
            case ListGroupPart group:
                for (int i = 0; i < group.Count; i++) RequireArt(wz, group.Name + i);
                break;
            case VectorPart vector:
                if (!wz.Vectors.ContainsKey(vector.Key)) throw new InvalidDataException($"skill {wz.SkillId} has no {vector.Key} vector{Rerun}");
                break;
            case InfoPart info:
                if (!wz.Info.ContainsKey(info.Key)) throw new InvalidDataException($"skill {wz.SkillId} has no {info.Key} in its info{Rerun}");
                break;
            default:
                throw new InvalidDataException($"unknown export part {part}");
        }
    }
}
