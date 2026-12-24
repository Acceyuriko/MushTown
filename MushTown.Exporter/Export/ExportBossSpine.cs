using System.Text.Json;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Boss Spine rigs (2.1 binary and 2.1 JSON): write our rig json plus
// content-hashed page pngs. Only the ids in BossSpineIds are exported in bulk;
// any other id can be exported by name, and "scan" parses every Spine mob
// without writing pages. The WZ pages and skeleton can be plain nodes or Uol.
// phaseAtlas pages are extra textures for an atlas page; each follows its
// outlink and records the page it replaces.
public static partial class Export
{
    public static readonly int[] BossSpineIds = { 8800102, 8800103, 8800104, 8800105, 8800106, 8800107, 8800108, 8800109, 8800110, 8240130, 8240131, 8240147, 9400075, 9402204, 8881000, 9402270, 9410866, 9410867, 9410868 };

    public static bool RunBossSpine(string id, string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        if (id == "scan") return ScanBossSpine(baseRoot);
        var ui = WzRoot.LoadCategory(ExporterPaths.DataDir, "UI");
        if (id == "all")
        {
            foreach (int mobId in BossSpineIds)
                if (!ExportBossSpine(baseRoot, str, mobId, outDir, ui)) return false;
            return true;
        }
        if (!int.TryParse(id, out int parsed) || parsed <= 0)
        {
            Console.WriteLine($"spineboss: unsupported id '{id}' (use a mob id, all, or scan)");
            return false;
        }
        return ExportBossSpine(baseRoot, str, parsed, outDir, ui);
    }

    // The 137-rig list: parse every Mob image that has info/skeleton=1 or a
    // top-level atlas. Nothing is written, and unsupported data names the id
    // and the feature instead of drawing a wrong rig later.
    private static bool ScanBossSpine(WzRoot baseRoot)
    {
        var mobRoot = baseRoot.Find("Mob");
        if (mobRoot == null)
        {
            Console.WriteLine("spineboss scan: Mob node missing");
            return false;
        }
        int scanned = 0, candidates = 0, ok = 0, failed = 0, skipped = 0;
        int hitBlends = 0, spineEffects = 0, fxOkTotal = 0, fxFailedTotal = 0;
        foreach (Wz_Node child in mobRoot.Nodes)
        {
            if (child.Value is not Wz_Image img) continue;
            scanned++;
            if (!img.TryExtract())
            {
                string failedId = Path.GetFileNameWithoutExtension(child.Text);
                Console.WriteLine($"spineboss scan {failedId}: image extract failed");
                skipped++;
                continue;
            }
            try
            {
                var mob = img.Node;
                bool spineFlag = mob.Nodes["info"]?.Nodes["skeleton"]?.GetValueEx<int>(0) == 1;
                bool hasAtlas = mob.Nodes.Any(n => n.Text.EndsWith(".atlas", StringComparison.OrdinalIgnoreCase));
                if (!spineFlag && !hasAtlas) continue;
                candidates++;
                string id = Path.GetFileNameWithoutExtension(child.Text);
                try
                {
                    string defaultSkin = mob.Nodes["info"]?.Nodes["default_skin"]?.GetValueEx<string>("default") ?? "default";
                    var rig = ReadRig(baseRoot, mob, id, defaultSkin);
                    int regions = 0, meshes = 0, skinned = 0, boxes = 0;
                    foreach (var bySlot in rig.Data.Skins.Values)
                        foreach (var attachments in bySlot.Values)
                            foreach (var attachment in attachments.Values)
                                switch (attachment.Type)
                                {
                                    case 0: regions++; break;
                                    case 1: boxes++; break;
                                    case 2: meshes++; break;
                                    case 3: skinned++; break;
                                }
                    int additive = rig.Data.Slots.Count(s => s.Blend == 1);
                    long pixels = rig.Atlas.Pages.Sum(p => (long)p.W * p.H);
                    string skinNames = string.Join(",", rig.Data.Skins.Keys);
                    var fxNode = WzNodeUtil.ResolveLink(baseRoot, mob.Nodes["spine_effect"]);
                    int effects = fxNode?.Nodes.Count ?? 0;
                    int fxOk = 0, fxFailed = 0;
                    if (effects > 0) spineEffects++;
                    if (fxNode != null)
                        foreach (var fxChildNode in fxNode.Nodes.Cast<Wz_Node>())
                        {
                            try
                            {
                                var fxChild = WzNodeUtil.ResolveLink(baseRoot, fxChildNode) ?? fxChildNode;
                                ReadRig(baseRoot, fxChild, $"spineboss scan {id} spine_effect/{fxChildNode.Text}");
                                fxOk++;
                            }
                            catch (Exception fxEx) when (fxEx is InvalidDataException or JsonException or EndOfStreamException or KeyNotFoundException or FormatException or InvalidOperationException)
                            {
                                Console.WriteLine($"spineboss scan {id}: UNSUPPORTED spine_effect/{fxChildNode.Text}: {fxEx.Message}");
                                fxFailed++;
                            }
                        }
                    var hitBlend = ReadHitBlend(mob, rig.Data, int.TryParse(id, out int hitId) ? hitId : 0);
                    if (hitBlend != null) hitBlends++;
                    fxOkTotal += fxOk;
                    fxFailedTotal += fxFailed;
                    string hitText = hitBlend == null
                        ? "none"
                        : $"{hitBlend.Groups} groups ({hitBlend.EmptyGroups} empty), {hitBlend.Slots.Count} slots, missing [{string.Join(",", hitBlend.MissingSlots)}]";
                    Console.WriteLine($"spineboss scan {id}: {rig.Format} {rig.Version} defaultSkin {rig.Data.DefaultSkin}, bones {rig.Data.Bones.Count}, slots {rig.Data.Slots.Count}, pages {rig.Atlas.Pages.Count}, pixels {pixels}, skins {rig.Data.Skins.Count} [{skinNames}], animations {rig.Data.Animations.Count}, events {rig.Data.Events.Count}, ik {rig.Data.Ik.Count}, additive {additive}, regions {regions}, meshes {meshes}, skinnedMeshes {skinned}, linked {rig.Data.LinkedMeshes}, boxes {boxes}, spineEffectChildren {effects}, spineEffectOk {fxOk}, spineEffectFailed {fxFailed}, hitBlend {hitText}, width {rig.Data.Width}, height {rig.Data.Height}");
                    ok++;
                }
                catch (Exception ex) when (ex is InvalidDataException or JsonException or EndOfStreamException or KeyNotFoundException or FormatException or InvalidOperationException)
                {
                    Console.WriteLine($"spineboss scan {id}: UNSUPPORTED {ex.Message}");
                    failed++;
                }
            }
            finally
            {
                img.Unextract();
            }
        }
        Console.WriteLine($"spineboss scan: scanned {scanned} mob images, {candidates} candidates, {ok} ok, {failed} failed, {skipped} images failed to extract, spine_effect mobs {spineEffects}, HitBlendEffect mobs {hitBlends}, spine_effect children {fxOkTotal + fxFailedTotal} ({fxOkTotal} ok, {fxFailedTotal} failed)");
        return failed == 0 && fxFailedTotal == 0;
    }

    private sealed record RigRead(Atlas Atlas, SpineRigData Data, string Version, string Hash,
        string Format, string AtlasText, Wz_Node SkeletonNode);

    // The atlas is the top-level *.atlas; its stem names the skeleton node
    // (<stem>.json, <stem>, or <stem>.skel). Uol is resolved before reading.
    private static RigRead ReadRig(WzRoot baseRoot, Wz_Node rigNode, string label, string? defaultSkin = null)
    {
        rigNode = WzNodeUtil.ResolveLink(baseRoot, rigNode) ?? rigNode;
        var atlasNode = rigNode.Nodes.Cast<Wz_Node>()
            .FirstOrDefault(n => n.Text.EndsWith(".atlas", StringComparison.OrdinalIgnoreCase));
        atlasNode = WzNodeUtil.ResolveLink(baseRoot, atlasNode);
        if (atlasNode?.Value is not string atlasText)
            throw new InvalidDataException("atlas missing");
        var atlas = Atlas.Parse(atlasText);
        string stem = Path.GetFileNameWithoutExtension(atlasNode!.Text);
        var skeletonNode = WzNodeUtil.ResolveLink(baseRoot, rigNode.Nodes[stem + ".json"] ?? rigNode.Nodes[stem] ?? rigNode.Nodes[stem + ".skel"]);
        if (skeletonNode == null)
        {
            // Some aliases only carry the atlas and page Uols (e.g. Mob/8800022
            // blue points at 8800102 puple pages). Follow a page Uol to its rig
            // and use that rig's skeleton. This is inferred from the Uol target.
            foreach (var page in atlas.Pages)
            {
                var pageNode = rigNode.Nodes[page.Name] ?? rigNode.Nodes[Path.GetFileName(page.Name)];
                var target = WzNodeUtil.ResolveLink(baseRoot, pageNode);
                var targetRig = target?.ParentNode;
                var candidate = targetRig == null
                    ? null
                    : WzNodeUtil.ResolveLink(baseRoot,
                        targetRig.Nodes[stem + ".json"] ?? targetRig.Nodes[stem] ?? targetRig.Nodes[stem + ".skel"]);
                candidate ??= SkeletonFromUolPage(baseRoot, pageNode, stem);
                if (candidate == null) continue;
                skeletonNode = candidate;
                Console.WriteLine($"{label}: skeleton '{stem}' resolved from page Uol target {target?.FullPath}");
                break;
            }
        }
        if (skeletonNode == null)
            throw new InvalidDataException($"skeleton '{stem}' missing");
        if (skeletonNode.Value is string json)
        {
            var result = JsonSkelReader21.Read(json, atlas);
            result.Data.Id = label;
            result.Data.DefaultSkin = defaultSkin ?? "default";
            if (!result.Data.Skins.ContainsKey(result.Data.DefaultSkin))
                throw new InvalidDataException($"default skin '{result.Data.DefaultSkin}' missing");
            return new RigRead(atlas, result.Data, result.Version, result.Hash, "json", atlasText, skeletonNode);
        }
        if (skeletonNode.Value is IMapleStoryBlob blob)
        {
            byte[] skel = new byte[blob.Length];
            blob.CopyTo(skel, 0);
            var result = SkelReader21.Read(skel, atlas);
            result.Data.Id = label;
            result.Data.DefaultSkin = defaultSkin ?? "default";
            if (!result.Data.Skins.ContainsKey(result.Data.DefaultSkin))
                throw new InvalidDataException($"default skin '{result.Data.DefaultSkin}' missing");
            return new RigRead(atlas, result.Data, result.Version, result.Hash, "binary", atlasText, skeletonNode);
        }
        throw new InvalidDataException($"{label}: skeleton '{stem}' is neither json nor binary");
    }

    // The Uol-resolved target can be a partially loaded image node. Read the
    // same rig from the Mob tree by the Uol's image id and directory instead.
    private static Wz_Node? SkeletonFromUolPage(WzRoot baseRoot, Wz_Node? pageNode, string stem)
    {
        if (pageNode?.Value is not Wz_Uol uol) return null;
        string[] parts = uol.Uol.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        int first = 0;
        while (first < parts.Length && parts[first] == "..") first++;
        if (first == 0 || first > parts.Length - 2) return null;
        string image = parts[first].EndsWith(".img", StringComparison.OrdinalIgnoreCase)
            ? parts[first] : parts[first] + ".img";
        string rigPath = string.Join('/', parts[(first + 1)..^1]);
        if (rigPath.Length == 0) return null;
        var rig = baseRoot.Find($"Mob/{image}/{rigPath}");
        if (rig == null) return null;
        return WzNodeUtil.ResolveLink(baseRoot, rig.Nodes[stem + ".json"] ?? rig.Nodes[stem] ?? rig.Nodes[stem + ".skel"]);
    }

    public static bool ExportBossSpine(WzRoot baseRoot, WzRoot str, int mobId, string outDir, WzRoot? ui = null)
    {
        var mob = baseRoot.Find($"Mob/{mobId}.img");
        if (mob == null)
        {
            Console.WriteLine($"spineboss {mobId}: mob image missing");
            return false;
        }
        var info = mob.Nodes["info"];
        if (info?.Nodes["skeleton"]?.GetValueEx<int>(0) != 1)
        {
            Console.WriteLine($"spineboss {mobId}: not a Spine mob (info/skeleton != 1)");
            return false;
        }
        RigRead rig;
        try
        {
            string defaultSkin = info.Nodes["default_skin"]?.GetValueEx<string>("default") ?? "default";
            rig = ReadRig(baseRoot, mob, $"spineboss {mobId}", defaultSkin);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or EndOfStreamException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            Console.WriteLine($"spineboss {mobId}: {ex.Message}");
            return false;
        }
        var data = rig.Data;
        var atlas = rig.Atlas;
        data.NoFlip = Flag(info, "noFlip");
        foreach (var action in mob.Nodes.Cast<Wz_Node>())
        {
            if (action.Nodes["aniName"]?.Value is not string aniName) continue;
            if (!data.Animations.ContainsKey(aniName))
            {
                Console.WriteLine($"spineboss {mobId}: action '{action.Text}' targets missing animation '{aniName}'");
                return false;
            }
            data.Actions[action.Text] = aniName;
        }
        // The Zakum body lands with 04_jump_end, which no WZ action names (T-20261222220533). "attackAfter7" is our own key for it, after the WZ's skillAfter7.
        if (mobId == ZakumBodyId) data.Actions["attackAfter7"] = "04_jump_end";
        // Nor the two ways an arm's grab goes on after the catch (attack1 / skill4 is the catch): holding, and coming back empty (T-20261224152013). Our own keys.
        if (mobId is > ZakumBodyId and <= ZakumBodyId + 8) (data.Actions["holdStand"], data.Actions["holdFail"]) = ("05_Arm_arm_hold_stand", "05_Arm_arm_hold_fail");

        string dir = Path.Combine(outDir, "spineboss", mobId.ToString());
        Directory.CreateDirectory(dir);
        var saved = new HashSet<string>();
        for (int i = 0; i < atlas.Pages.Count; i++)
        {
            var page = atlas.Pages[i];
            var pageNode = mob.Nodes[page.Name] ?? baseRoot.Find($"Mob/_Canvas/{mobId}.img/{page.Name}");
            if (pageNode == null)
            {
                Console.WriteLine($"spineboss {mobId}: page '{page.Name}' missing");
                return false;
            }
            var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, pageNode);
            if (png == null)
            {
                Console.WriteLine($"spineboss {mobId}: page '{page.Name}' has no image");
                return false;
            }
            data.Pages[i].Name = SaveHashedPage(png, dir, saved);
        }
        var phasePages = new List<string>();
        foreach (var group in mob.Nodes["phaseAtlas"]?.Nodes.Cast<Wz_Node>() ?? Enumerable.Empty<Wz_Node>())
        {
            int pageIndex = atlas.Pages.FindIndex(p => p.Name == group.Text);
            if (pageIndex < 0)
            {
                Console.WriteLine($"spineboss {mobId}: phaseAtlas/{group.Text} has no atlas page");
                return false;
            }
            foreach (var variant in group.Nodes.Cast<Wz_Node>())
            {
                var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, variant);
                if (png == null)
                {
                    Console.WriteLine($"spineboss {mobId}: phaseAtlas/{group.Text}/{variant.Text} has no image");
                    return false;
                }
                data.PhasePages.Add(new SpineRigPhasePage
                {
                    Key = variant.Text,
                    Page = pageIndex,
                    Name = SaveHashedPage(png, dir, saved),
                });
                phasePages.Add($"{group.Text}/{variant.Text}");
            }
        }
        WriteJson(Path.Combine(dir, "rig.json"), data);
        var spine = new MobSpine
        {
            Rig = $"spineboss/{mobId}/rig.json",
            Actions = new Dictionary<string, string>(data.Actions),
            Width = data.Width,
            Height = data.Height,
            NoFlip = data.NoFlip,
            Looks = new List<string> { "" }.Concat(data.PhasePages.Select(p => p.Key).Distinct()).ToList(),
        };
        spine.HitBlend = ReadHitBlend(mob, data, mobId);
        if (!ExportSpineEffects(baseRoot, mob, mobId, dir, outDir, spine)) return false;
        BuildEffectTriggers(data, spine);
        if (!data.Actions.ContainsKey("die1"))
        {
            // GameMobs.LoadMob needs die1; keep the rig for --spine preview and
            // JSON/mesh evidence, but do not write a mob json it cannot load.
            Console.WriteLine($"spineboss {mobId}: no die1 action; rig only");
            return true;
        }
        string mobName = str.Find($@"Mob.img\{mobId}\name")?.GetValueEx<string>("") ?? "";
        if (mobName == "")
        {
            Console.WriteLine($"spineboss {mobId}: has no String name");
            return false;
        }
        string idle = data.Actions.ContainsKey("stand") ? "stand" : data.Actions.ContainsKey("move") ? "move" : "";
        if (idle == "")
        {
            Console.WriteLine($"spineboss {mobId}: has neither stand nor move");
            return false;
        }
        spine.Idle = idle;
        List<MobAction>? areaWarnings = null;
        if (mobId == ZakumBodyId)
        {
            areaWarnings = new List<MobAction>();
            foreach (string name in new[] { "attack7", "attack8" }) // the green box and the falling rock (T-20261222220533)
            {
                var warning = new MobAction { Name = name };
                foreach (var node in mob.Nodes[name].Nodes["info"].Nodes["areaWarning"].Nodes.Cast<Wz_Node>().OrderBy(n => int.Parse(n.Text)))
                {
                    var frame = WzNodeUtil.ResolveUol(node)!; // some frames are a uol to an earlier one
                    var (png, origin) = WzNodeUtil.ReadCanvas(baseRoot, frame);
                    if (png == null || origin == null)
                    {
                        Console.WriteLine($"spineboss {mobId}: {name}/info/areaWarning/{node.Text} has no picture");
                        return false;
                    }
                    string path = $"mob/{mobId}/{name}Warning/{node.Text}.png";
                    SaveOnce(png, Path.Combine(outDir, path), saved);
                    warning.Frames.Add(new MobFrame { Image = path, Delay = frame.Nodes["delay"].GetValueEx<int>(0), OriginX = origin.X, OriginY = origin.Y });
                }
                areaWarnings.Add(warning);
            }
        }
        var mobData = new MobData
        {
            MobId = mobId,
            Name = mobName,
            Level = Int(info, "level", 0),
            ElemAttr = info.Nodes["elemAttr"]?.GetValueEx<string>("") ?? "",
            MaxHp = ResolveMaxHp(mobId, Long(info, "maxHP", 0)),
            MaxMp = Long(info, "maxMP", 0),
            Def = Int(info, "PDRate", 0) / 100.0,
            Exp = Long(info, "exp", 0),
            Acc = Int(info, "acc", 0),
            Touch = Long(info, "PADamage", 0),
            BodyAttack = Flag(info, "bodyAttack"),
            Speed = 100 + Int(info, "speed", 0),
            Aggro = 0, // bosses stand their ground; no chase range
            Boss = Int(info, "boss", 0) != 0,
            Spine = spine,
            AreaWarnings = areaWarnings,
        };
        FillMobMeta(mob, info, mobData);
        FillGage(ui, info, mobData);
        WriteJson(Path.Combine(outDir, "mob", $"{mobId}.json"), mobData);

        int regions = 0, meshes = 0, skinned = 0, boxes = 0;
        foreach (var bySlot in data.Skins.Values)
            foreach (var attachments in bySlot.Values)
                foreach (var attachment in attachments.Values)
                {
                    switch (attachment.Type)
                    {
                        case 0: regions++; break;
                        case 1: boxes++; break;
                        case 2: meshes++; break;
                        case 3: skinned++; break;
                    }
                }
        Console.WriteLine($"spineboss {mobId}: 2.1 {rig.Version} {rig.Format} hash {rig.Hash}, bones {data.Bones.Count}, slots {data.Slots.Count}, pages {data.Pages.Count}, phase pages {data.PhasePages.Count}, skins {data.Skins.Count}, animations {data.Animations.Count}, actions {data.Actions.Count}, events {data.Events.Count}, ik {data.Ik.Count}, regions {regions}, meshes {meshes}, skinnedMeshes {skinned}, boxes {boxes}, width {data.Width}, height {data.Height}, noFlip {(data.NoFlip ? 1 : 0)}");
        if (phasePages.Count > 0)
            Console.WriteLine($"spineboss {mobId}: phase pages " + string.Join(", ", phasePages));
        if (spine.HitBlend is { } hit)
            Console.WriteLine($"spineboss {mobId}: hitBlend alpha {hit.Alpha}, rgb {hit.Red}/{hit.Green}/{hit.Blue}, loop {hit.LoopCount}, delay {hit.DelayMs}, slots [{string.Join(", ", hit.Slots)}]");
        if (spine.Effects.Count > 0)
            Console.WriteLine($"spineboss {mobId}: spine_effect " + string.Join(", ", spine.Effects.Select(e => $"{e.Name}={e.Rig} [{string.Join("/", e.Animations)}]")));
        if (spine.EffectTriggers.Count > 0)
            Console.WriteLine($"spineboss {mobId}: effect triggers " + string.Join(", ", spine.EffectTriggers.Select(t => $"{t.Event}->{t.Effect}/{t.Animation}")));
        Console.WriteLine($"spineboss {mobId}: animations " + string.Join(", ", data.Animations.Select(a => $"{a.Key}={a.Value.Duration:0.###}")));
        Console.WriteLine($"spineboss {mobId}: actions " + string.Join(", ", data.Actions.Select(a => $"{a.Key}={a.Value}")));
        Console.WriteLine($"spineboss {mobId}: mob {mobName}: hp {mobData.MaxHp}, level {mobData.Level}, idle {idle}, size {data.Width}x{data.Height}, noFlip {(data.NoFlip ? 1 : 0)}, looks [{string.Join(", ", mobData.Spine.Looks.Select(k => k == "" ? "main" : k))}]");
        return true;
    }

    private static MobHitBlend? ReadHitBlend(Wz_Node mob, SpineRigData data, int mobId)
    {
        var effect = mob.Nodes["HitBlendEffect"];
        if (effect == null) return null;
        var info = effect.Nodes["info"];
        if (info == null) return null;
        var blend = new MobHitBlend
        {
            Alpha = Int(info, "alpha", 0),
            Red = Int(info, "red", 0),
            Green = Int(info, "green", 0),
            Blue = Int(info, "blue", 0),
            LoopCount = Int(info, "loopCount", 0),
            DelayMs = Int(info, "delay", 0),
        };
        var missing = new List<string>();
        foreach (var group in effect.Nodes["HitPartsToSlot"]?.Nodes.Cast<Wz_Node>() ?? Enumerable.Empty<Wz_Node>())
        {
            blend.Groups++;
            int groupSlots = 0;
            foreach (var slotNode in group.Nodes.Cast<Wz_Node>())
            {
                string slot = slotNode.GetValueEx<string>("");
                if (slot == "") continue;
                groupSlots++;
                var actual = data.Slots.FirstOrDefault(s => string.Equals(s.Name, slot, StringComparison.OrdinalIgnoreCase));
                if (actual == null)
                {
                    missing.Add(slot);
                }
                else
                {
                    blend.Slots.Add(actual.Name); // WZ names a slot in another case (8240147 body_back -> body_BACK)
                }
            }
            if (groupSlots == 0) blend.EmptyGroups++;
        }
        blend.Slots = blend.Slots.Distinct().ToList();
        blend.MissingSlots = missing.Distinct().ToList();
        if (blend.Slots.Count == 0)
            Console.WriteLine($"spineboss {mobId}: HitBlendEffect has no HitPartsToSlot slot");
        if (blend.MissingSlots.Count > 0)
            Console.WriteLine($"spineboss {mobId}: HitBlendEffect missing slots [{string.Join(", ", blend.MissingSlots)}]");
        return blend;
    }

    private static bool ExportSpineEffects(WzRoot baseRoot, Wz_Node mob, int mobId, string mobDir,
        string outDir, MobSpine spine)
    {
        var effects = mob.Nodes["spine_effect"];
        if (effects == null) return true;
        var seen = new Dictionary<string, (string Rig, List<string> Animations)>();
        int index = 0;
        foreach (var child in effects.Nodes.Cast<Wz_Node>())
        {
            string name = child.Text;
            var fxNode = WzNodeUtil.ResolveLink(baseRoot, child) ?? child;
            RigRead fx;
            try
            {
                fx = ReadRig(baseRoot, fxNode, $"spineboss {mobId} spine_effect/{name}");
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or EndOfStreamException or KeyNotFoundException or FormatException or InvalidOperationException)
            {
                Console.WriteLine($"spineboss {mobId}: spine_effect/{name}: {ex.Message}");
                return false;
            }
            string key = fx.SkeletonNode.FullPath + "\n" + fx.AtlasText;
            if (!seen.TryGetValue(key, out var entry))
            {
                string dir = Path.Combine(mobDir, "effects", EffectDirName(name, index));
                Directory.CreateDirectory(dir);
                var saved = new HashSet<string>();
                for (int i = 0; i < fx.Atlas.Pages.Count; i++)
                {
                    var page = fx.Atlas.Pages[i];
                    var pageNode = fxNode.Nodes[page.Name] ?? baseRoot.Find($"Mob/_Canvas/{mobId}.img/spine_effect/{name}/{page.Name}");
                    if (pageNode == null)
                    {
                        Console.WriteLine($"spineboss {mobId}: spine_effect/{name} page '{page.Name}' missing");
                        return false;
                    }
                    var (png, _) = WzNodeUtil.ReadCanvas(baseRoot, pageNode);
                    if (png == null)
                    {
                        Console.WriteLine($"spineboss {mobId}: spine_effect/{name} page '{page.Name}' has no image");
                        return false;
                    }
                    fx.Data.Pages[i].Name = SaveHashedPage(png, dir, saved);
                }
                WriteJson(Path.Combine(dir, "rig.json"), fx.Data);
                string rel = Path.GetRelativePath(outDir, Path.Combine(dir, "rig.json")).Replace('\\', '/');
                entry = (rel, fx.Data.Animations.Keys.ToList());
                seen[key] = entry;
            }
            spine.Effects.Add(new MobSpineEffect { Name = name, Rig = entry.Rig, Animations = entry.Animations });
            index++;
        }
        return true;
    }

    // The WZ has no event -> sub-rig field. Two relations name a sub-rig animation:
    // the event name equals it (Zakum bust_1..4), or the event frame's string does
    // (the Zakum arms: event "effect" / "buffeffect", string = the animation).
    private static void BuildEffectTriggers(SpineRigData data, MobSpine spine)
    {
        var frames = data.Animations.Values.SelectMany(a => a.Events ?? Enumerable.Empty<SpineRigEventFrame>()).ToList();
        var events = frames.Select(f => data.Events[f.Event].Name).ToHashSet();
        foreach (var effect in spine.Effects)
            foreach (string animation in effect.Animations)
                if (events.Contains(animation))
                    spine.EffectTriggers.Add(new MobSpineEffectTrigger
                    {
                        Event = animation,
                        Effect = effect.Name,
                        Animation = animation,
                        Source = "inferred: same name; WZ has no explicit field",
                    });
        foreach (var (name, text) in frames.Select(f => (data.Events[f.Event].Name, f.String ?? "")).Distinct())
        {
            // Sub rigs can share animation names (puple/blue/red are one rig): the effect named like the string wins.
            var effect = spine.Effects.Where(e => e.Animations.Contains(text)).OrderByDescending(e => e.Name == text).FirstOrDefault();
            if (effect != null)
                spine.EffectTriggers.Add(new MobSpineEffectTrigger
                {
                    Event = name,
                    EventString = text,
                    Effect = effect.Name,
                    Animation = text,
                    Source = "WZ: the event frame's string names the animation",
                });
        }
    }

    private static string EffectDirName(string name, int index) =>
        name.Length > 0 && name != "." && name != ".." && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            ? name
            : $"effect{index}";
}
