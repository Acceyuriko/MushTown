using System.Globalization;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Fire/Poison skills, read straight from the WZ skill nodes (Shared WzSkillData): every common
// formula worked out for every level (SkillFormula), the lt/rb rectangles, info and action, and the
// tooltip text of String.wz with the max-level numbers filled in. Writes assets/skill/wz/<id>.json
// plus the icon and the disabled icon. The ids come from the job pages (JobSkills, which reads the skill registry: one file per skill in MushTown.Shared/Skills/FirePoison/)
// and the hidden skills of the registry; the formula reader is general.
// What a skill's export keeps is declared once, in its main file (SkillDef.Export, an ExportSpec): SkillValidator checks the json against the same declaration. A skill with a damage line gets
// its cast effect (effect/) and hit spark (hit/) frames, and CastFrames and HitFrames in the json; the effect, hit, ball and special art also keep their WZ origin and delay in Art. A skill
// with a ball node (Energy Bolt) also gets the flying bolt (ball/) and BallFrames, and one with a special node the art for every mob it hits (special/) and SpecialFrames. A skill with an action also
// gets AttackDelayMs: the body action's attack frame from Character.wz/00002000.img/<action> (the Journey rule, see WzSkillData.AttackDelayFrom). The rest (the layers, lists, children) is what the
// spec names; a skill with a text of its own or art outside its node has an exporter class, MushTown.Exporter/Skills/<Skill>.cs ([ExportSkill]).
// What each skill's export keeps (its cast, hit, ball, special, mob, tile and summon art, its scripts and children) is also written in that skill's file header,
// MushTown.Shared/Skills/FirePoison/<Skill>.cs.
// A skill with a dot and a flat mob node (a loop of pictures with origins; Poison Mist has one, Poison Breath none) also keeps it as Art["mob"] (png under <id>/mob/): the icon that
// shows over a mob that has the skill's DoT. (Empirical Knowledge's mob node is three loops, named in its spec; Elemental Weakness and Paralyze have mob
// nodes too but are not DoTs; Flame Haze's mob icon is not drawn this ticket, see FlameHaze.cs.) The node also has pos = 2 and repeat = 1: neither is used (pos 未核实).
// After pulling a change to this export run `export` again (dotnet run --project MushTown.Exporter -- export): an old
// json with no frames makes the client fail at start (GameAssets.cs), and a missing png makes it fail too.
public static partial class Export
{
    // The skills to export: the ones on the job pages in page order, then the hidden ones (Elemental Weakness is invisible in WZ) by id. Meteor Shower's passive needs the active's pngs: it comes after it.
    private static IEnumerable<SkillDef> WzSkillDefs()
    {
        var registry = SkillRegistry.Default;
        return JobSkills.Pages(StatTables.FirePoisonMage).SelectMany(p => p).Select(id => registry.Find(id)!)
            .Concat(registry.All.Where(d => d.Info.Hidden).OrderBy(d => d.Info.Id));
    }

    // baseRoot must carry the Packs (the skill nodes live there), chara is the Character category (the action
    // frames), skill is the Skill category (the icon pngs), str the String category.
    public static bool ExportWzSkills(WzRoot baseRoot, WzRoot chara, WzRoot skill, WzRoot str, string outDir)
    {
        var ctx = new ExportContext(baseRoot, skill, outDir, new HashSet<string>());
        foreach (var def in WzSkillDefs())
        {
            int id = def.Info.Id;
            var exporter = SkillExporters.Find(id);
            var data = ReadWzSkill(baseRoot, chara, id);
            var strNode = str.Find($"Skill.img/{id:D7}");
            if (strNode == null)
            {
                Console.WriteLine($"skill {id} has no String entry");
                return false;
            }
            data.Name = Text(strNode.Nodes["name"]);
            var values = WzSkillValues(baseRoot, id);
            string descText = Text(strNode.Nodes["desc"]);
            int coloured = data.Boost ? descText.IndexOf("#c", StringComparison.Ordinal) : -1; // a boost skill's desc ends with the coloured rows "Lv. 20 - ..." (#c ... #): they are the Milestones, the rest is the Desc
            if (coloured >= 0) data.Milestones = SkillText.Lines(Fill(descText[coloured..], values, data.MaxLevel));
            data.Desc = SkillText.WithoutNotInGame(SkillText.Lines(Fill(coloured >= 0 ? descText[..coloured] : descText, values, data.MaxLevel))); // the lines of a feature the game does not have are left out
            string effectText = exporter?.EffectText ?? Text(strNode.Nodes["h"]);
            bool atNodeLevel = data.VSkill || data.Boost; // a V skill's or a boost skill's text is filled again at the level of its node: it keeps the template
            if (atNodeLevel || data.CombatOrders) data.EffectTemplate = effectText; // a CombatOrders skill keeps it too: the skill window fills it at the effective level (31) under Decent Combat Orders
            data.Effect = atNodeLevel ? SkillText.EffectAt(data, data.MaxLevel) : SkillText.Lines(Fill(effectText, values, data.MaxLevel)); // filled the way the client does
            if (data.Kind == WzSkillData.KindPassive) data.Desc = data.Desc.Where(l => !l.StartsWith("Can be toggled")).ToList(); // a passive is always on here (the user's rule for always-on skills): no switch line (WZ has it for Ignite and Teleport Mastery)
            exporter?.AdjustText(data);
            data.Icon = $"skill/wz/{id}/icon.png";
            data.Disabled = $"skill/wz/{id}/dis.png";
            if (!SavePassiveIcon(baseRoot, skill, id, Path.Combine(outDir, data.Icon))
                || !SavePassiveIcon(baseRoot, skill, id, Path.Combine(outDir, data.Disabled), "iconDisabled"))
                return false;
            if (!SaveSkillArt(ctx, def.Export, data) || exporter != null && !exporter.ExportExtra(ctx, data)) return false;
            foreach (var (childId, childSpec) in def.Export.Children) // a skill node that another skill owns (WZ has no link between them)
            {
                var child = ReadWzSkill(baseRoot, chara, childId);
                if (!SaveParts(ctx, childSpec, childSpec.Early.Concat(childSpec.Late), child)) return false;
                data.Children.Add(child);
            }
            WriteJson(Path.Combine(outDir, "skill", "wz", $"{id}.json"), data);
            string kind = data.Kind == WzSkillData.KindPassive ? "passive" : data.Kind == WzSkillData.KindBuff ? "buff" : "active";
            Console.WriteLine($"wz skill {id} {data.Name}: {kind}, max {data.MaxLevel}, common {string.Join(",", data.Common.Keys)}"
                + $"{(data.Vectors.Count > 0 ? ", vec " + string.Join(",", data.Vectors.Keys) : "")}"
                + $"{(data.Children.Count > 0 ? ", child " + string.Join(",", data.Children.Select(c => c.SkillId)) : "")}");
            Console.WriteLine($"    {string.Join(" / ", data.Effect)}");
        }
        return true;
    }

    // The art a spec names. A damage skill (or one whose spec says so) draws its cast effect (effect) and its hit spark (hit/0), and its ball (the flying bolt) and
    // its special (the art on each mob hit) when it has them. The effect, hit, ball and special also keep their WZ origins and delays (the node in Base has them; the png
    // node of the canvas does not). The cast effect uses both its origin and its delay. The order of the Art keys is the order of this method (the json is the same file after a rerun).
    private static bool SaveSkillArt(ExportContext ctx, ExportSpec spec, WzSkillData data)
    {
        int id = data.SkillId;
        bool cast = spec.Cast == CastArt.Always || spec.Cast == CastArt.Auto && data.Common.ContainsKey("damage");
        var node = ctx.Skill.Find($@"_Canvas\{id / 10000}.img\skill\{id}");
        var meta = WzSkillNode(ctx.BaseRoot, id);
        if (cast)
        {
            var effect = Walk(node, spec.EffectPath);
            if (effect == null || node?.Nodes["hit"]?.Nodes["0"] == null && !spec.HitOptional)
            {
                Console.WriteLine($"skill {id} has no effect or no hit 0");
                return false;
            }
            data.Art["effect"] = ReadWzArt(Walk(meta, spec.EffectPath)!);
            if (!SaveSkillFrames(ctx, effect, $"skill/wz/{id}/effect", data.CastFrames, id)) return false;
        }
        if (!SaveParts(ctx, spec, spec.Early, data)) return false;
        if (cast)
        {
            if (!spec.NoMobIcon && data.Common.ContainsKey("dot") && meta.Nodes["mob"]?.Nodes["0"]?.Nodes["origin"] != null && !SaveLayer(ctx, node, meta, data, "mob", "mob")) return false; // a flat mob node: the head icon of the DoT
            if (node!.Nodes["hit"]?.Nodes["0"] is { } hit)
            {
                data.Art["hit"] = ReadWzArt(meta.Nodes["hit"]!.Nodes["0"]!, spec.FrameDelayMs);
                if (!SaveSkillFrames(ctx, hit, $"skill/wz/{id}/hit", data.HitFrames, id)) return false;
            }
            foreach ((string name, List<string> into) in new[] { ("ball", data.BallFrames), ("special", data.SpecialFrames) })
            {
                if (name == "ball" && spec.NoBall) continue; // the WZ ball is grouped lists, not a thrown ball (Rope Lift: the cast effect is the whole picture)
                if (name == "special" && (spec.NoSpecial || spec.SpecialGroups > 0)) continue; // the special is the block art, or groups of lists the spec names
                if (node.Nodes[name] is not { } frames)
                {
                    if (name == "ball" && spec.SpecialGroups > 0)
                    {
                        Console.WriteLine($"skill {id} has no ball art");
                        return false;
                    }
                    continue;
                }
                if (!SaveSkillFrames(ctx, frames, $"skill/wz/{id}/{name}", into, id)) return false;
                data.Art[name] = ReadWzArt(meta.Nodes[name]!);
            }
        }
        return SaveParts(ctx, spec, spec.Late, data);
    }

    // The parts of a spec, in order. A node a part names must be in WZ.
    private static bool SaveParts(ExportContext ctx, ExportSpec spec, IEnumerable<ExportPart> parts, WzSkillData data)
    {
        int id = data.SkillId;
        var node = ctx.Skill.Find($@"_Canvas\{id / 10000}.img\skill\{id}");
        var meta = WzSkillNode(ctx.BaseRoot, id);
        foreach (var part in parts)
        {
            bool ok = part switch
            {
                LayerPart p => SaveLayer(ctx, node, meta, data, p.Path, p.Key),
                ListPart p => Walk(WzSkillNode(ctx.BaseRoot, p.SkillId ?? id), p.Path) is { } list && SaveLinkedList(ctx, list, id, p.Key, data, spec.FrameDelayMs),
                ListGroupPart p => Enumerable.Range(0, p.Count).All(i => Walk(meta, $"{p.Name}/{i}") is { } list && SaveLinkedList(ctx, list, id, p.Name + i, data, spec.FrameDelayMs)),
                VectorPart p => Walk(p.SkillId is { } vs ? WzSkillNode(ctx.BaseRoot, vs) : meta, p.Path)?.Value is Wz_Vector v && SetVector(data, p.Key, v),
                InfoPart p => Walk(p.SkillId is { } ns ? WzSkillNode(ctx.BaseRoot, ns) : meta, p.Path) is { } info && SetInfo(data, p.Key, info),
                _ => throw new InvalidDataException($"unknown export part {part}"),
            };
            if (!ok)
            {
                Console.WriteLine($"skill {id} export part {part} failed");
                return false;
            }
        }
        return true;
    }

    private static bool SetVector(WzSkillData data, string key, Wz_Vector v)
    {
        data.Vectors[key] = new[] { v.X, v.Y };
        return true;
    }

    private static bool SetInfo(WzSkillData data, string key, Wz_Node info)
    {
        data.Info[key] = Text(info);
        return true;
    }

    private static Wz_Node? Walk(Wz_Node? node, string path)
    {
        foreach (string name in path.Split('/')) node = node?.Nodes[name];
        return node;
    }

    // One more art layer: the canvas lists node at path (under the skill node) kept in Art[key] with its png paths in Frames, so the three lists have the
    // same count: effect0 (the cast's back layer, z -2 in WZ: it plays together with effect, behind the character), Elemental Adaptation's special (the block art, saved as block;
    // special0, the faint back column with the floor ring, is not used: one layer is played per block), the tiles. The origins and delays come from the Base node of the same path.
    internal static bool SaveLayer(ExportContext ctx, Wz_Node? canvas, Wz_Node meta, WzSkillData data, string path, string key)
    {
        if (Walk(canvas, path) is not { } canvasList || Walk(meta, path) is not { } metaList)
        {
            Console.WriteLine($"skill {data.SkillId} has no {path}");
            return false;
        }
        var art = ReadWzArt(metaList);
        if (!SaveSkillFrames(ctx, canvasList, $"skill/wz/{data.SkillId}/{key}", art.Frames, data.SkillId)) return false;
        art.Origins = art.Origins[..art.Frames.Count]; // special has a last frame in Base (frame 14) with no picture in the canvas: left out
        art.Delays = art.Delays[..art.Frames.Count];
        data.Art[key] = art;
        return true;
    }

    // One list of frames (WZ nodes 0, 1, 2...) kept as Art[key]: the frames that have an origin, each followed through its _outlink to its picture (png under <id>/<key>/).
    // A frame is an _outlink to a picture in _Canvas, and several lists share pictures, so each frame follows its link.
    internal static bool SaveLinkedList(ExportContext ctx, Wz_Node list, int id, string key, WzSkillData data, int? defaultDelay = null)
    {
        var art = ReadWzArt(list, defaultDelay);
        foreach (Wz_Node f in list.Nodes.Where(f => int.TryParse(f.Text, out _) && f.Nodes["origin"] != null).OrderBy(f => int.Parse(f.Text, CultureInfo.InvariantCulture)))
        {
            if (WzNodeUtil.ReadCanvas(ctx.BaseRoot, f).png is not { } png)
            {
                Console.WriteLine($"skill {id} {key} frame {f.Text}: no picture");
                return false;
            }
            string path = $"skill/wz/{id}/{key}/{art.Frames.Count}.png";
            SaveOnce(png, Path.Combine(ctx.OutDir, path), ctx.Saved);
            art.Frames.Add(path);
        }
        if (art.Frames.Count == 0)
        {
            Console.WriteLine($"skill {id} {key}: no frames");
            return false;
        }
        data.Art[key] = art;
        return true;
    }

    // The layers of an atom (the layer node of Etc SecondAtom.img/atom/<n>, or Effect CharacterEff.img/forceAtom/<n>/atom/<m> itself), each kept as Art[key]; the key ball (the layer parentAtom) and special (endEff) also fill BallFrames and SpecialFrames.
    // Megiddo Flame and DoT Punisher save their art this way.
    internal static bool SaveAtomLayers(ExportContext ctx, Wz_Node layer, WzSkillData data, params (string Layer, string Key)[] layers)
    {
        foreach (var (name, key) in layers)
        {
            if (!SaveLinkedList(ctx, layer.Nodes[name]!, data.SkillId, key, data)) return false;
            (key switch { "ball" => data.BallFrames, "special" => data.SpecialFrames, _ => null })?.AddRange(data.Art[key].Frames);
        }
        return true;
    }

    // The origin and delay of each int-named frame, in frame order (the order SaveSkillFrames numbers the pngs).
    internal static WzArt ReadWzArt(Wz_Node list, int? defaultDelay = null)
    {
        // A frame with no origin is a blank lead-in (Mana Wave's effect, Mana Overload's special): not a picture, left out; the delays of the ones before the first picture are kept as LeadMs for every art (a looping aura starts at its first picture, see WzArt.LeadMs). z is the art node's own layer (Mana Overload's special0 is -2: behind the avatar).
        var all = list.Nodes.Where(f => int.TryParse(f.Text, out _)).OrderBy(f => int.Parse(f.Text, CultureInfo.InvariantCulture)).ToList();
        var frames = all.Where(f => f.Nodes["origin"] != null).ToList();
        return new WzArt
        {
            LeadMs = all.TakeWhile(f => f.Nodes["origin"] == null).Sum(f => f.Nodes["delay"] is { } d ? int.Parse(Text(d), CultureInfo.InvariantCulture) : 0),
            Z = list.Nodes["z"] is { } z ? int.Parse(Text(z), CultureInfo.InvariantCulture) : 0,
            Origins = frames.Select(f => f.Nodes["origin"]!.Value is Wz_Vector v ? new[] { v.X, v.Y } : throw new InvalidDataException($"frame {f.Text} has no origin")).ToArray(),
            Delays = frames.Select(f => f.Nodes["delay"] is { } d ? int.Parse(Text(d), CultureInfo.InvariantCulture) : defaultDelay ?? throw new InvalidDataException($"frame {f.Text} has no delay")).ToArray(), // no delay: only a caller that gives a default may go on (Ifrit's summon frames)
        };
    }

    // The img of the Skill category that holds a skill: the Link skills (80000000 to 99999999) are in the img of their id / 100 (80002762: 800027.img), every other skill in id / 10000 (400021001: 40002.img).
    internal static string SkillImg(int id) => $"{(id is >= 80000000 and < 100000000 ? id / 100 : id / 10000):D3}.img";

    internal static Wz_Node WzSkillNode(WzRoot baseRoot, int id) =>
        baseRoot.Find($"Skill/{SkillImg(id)}/skill/{id:D7}") ?? throw new InvalidDataException($"skill {id} not found");

    // A common V skill can give one row of numbers for each job line (common/attackInfo/<job>). The game plays only Fire/Poison
    // Arch Mage (212): the row named 212 is the skill's numbers here (Erda Shower: damage, attackCount).
    private static IEnumerable<Wz_Node> JobAttackInfo(WzRoot baseRoot, int id) =>
        WzSkillNode(baseRoot, id).Nodes["common"]!.Nodes["attackInfo"]?.Nodes["212"]?.Nodes ?? Enumerable.Empty<Wz_Node>();

    // The raw formula text of every number field of common (the String text takes its #names from here).
    private static Dictionary<string, string> WzSkillValues(WzRoot baseRoot, int id)
    {
        var values = new Dictionary<string, string>();
        foreach (Wz_Node v in WzSkillNode(baseRoot, id).Nodes["common"]!.Nodes.Concat(JobAttackInfo(baseRoot, id)).Where(v => v.Value is not Wz_Vector && v.Nodes.Count == 0))
            values[v.Text] = Text(v);
        return values;
    }

    // One node as the table: no name, icon or text (the caller adds them to a skill of the window).
    private static WzSkillData ReadWzSkill(WzRoot baseRoot, WzRoot chara, int id)
    {
        var node = WzSkillNode(baseRoot, id);
        var common = node.Nodes["common"]!;
        var data = new WzSkillData { SkillId = id, MaxLevel = int.Parse(Text(common.Nodes["maxLevel"]), CultureInfo.InvariantCulture) };
        data.CombatOrders = node.Nodes["combatOrders"] is { } orders && orders.GetValueEx<int>(0) != 0;
        // A CombatOrders skill may stand at max level + 1 under Decent Combat Orders: keep the formula's numbers up to MaxLevel + 2 so level 31 (and a real Combat Orders' 32) can be read.
        int levels = data.CombatOrders ? data.MaxLevel + 2 : data.MaxLevel;
        foreach (Wz_Node v in common.Nodes.Concat(JobAttackInfo(baseRoot, id)))
        {
            if (v.Text == "maxLevel" || v.Nodes.Count > 0) continue;
            if (v.Value is Wz_Vector vec) data.Vectors[v.Text] = new[] { vec.X, vec.Y };
            else data.Common[v.Text] = SkillFormula.Levels(Text(v), levels);
        }
        if (node.Nodes["psdWT"] is { } byWeapon)
            foreach (Wz_Node weapon in byWeapon.Nodes)
                data.WeaponBonus[int.Parse(weapon.Text, CultureInfo.InvariantCulture)] =
                    weapon.Nodes.ToDictionary(v => v.Text, v => SkillFormula.Levels(Text(v), data.MaxLevel));
        // Agile Magic: psdWeaponBooster/actionSpeed -2 (attack speed +2 stages). It goes into Common as boosterActionSpeed.
        if (node.Nodes["psdWeaponBooster"]?.Nodes["actionSpeed"] is { } booster)
            data.Common["boosterActionSpeed"] = SkillFormula.Levels(Text(booster), data.MaxLevel);
        foreach (Wz_Node v in node.Nodes["info"]?.Nodes ?? Enumerable.Empty<Wz_Node>()) data.Info[v.Text] = Text(v); // Mana Overload has no info node
        if (node.Nodes["action"] is { } action)
            foreach (Wz_Node v in action.Nodes) data.Actions.Add(Text(v));
        if (data.Actions.Count > 0 && id is not (WzSkillData.TeleportMastery or WzSkillData.Ifrit or WzSkillData.RopeLift)) data.AttackDelayMs = ReadAttackDelay(chara, data.Actions[0]); // Teleport Mastery strikes at once, Ifrit does not strike by its cast and Rope Lift plays no body action: their actions have no attack frame
        if (WzSkillData.ActionScripts.Contains(id)) data.Script = ReadActionScript(chara, data.Actions[0]); // the other skills still play a plain swing
        data.ElemAttr = Text(node.Nodes["elemAttr"]);
        data.Invisible = node.Nodes["invisible"] != null;
        data.VSkill = Text(node.Nodes["vSkill"]) == "1"; // WZ vSkill 1 is a V skill that has levels; 2 is a boost skill (BoostSkill: a boost node adds to other skills): it has the level of its node but none in the Build
        data.Boost = Text(node.Nodes["vSkill"]) == "2";
        if (data.Boost) data.PsdSkills = node.Nodes["psdSkill"]!.Nodes.Select(n => int.Parse(n.Text, CultureInfo.InvariantCulture)).ToList();
        if (node.Nodes["skillList"] is { } linked) data.SkillList = linked.Nodes.Select(n => int.Parse(Text(n), CultureInfo.InvariantCulture)).ToList(); // the skills it is linked to (Mana Overload is named by the skills it gives final damage to)
        data.NotIncBuffDuration = node.Nodes["notIncBuffDuration"] != null;
        // No mpCon: always on (passive). info.type 10: a timed self effect (buff). Else cast for an effect.
        // Meditation is the exception: WZ has it as a buff, the user made it a passive (always-on magic attack, no cast). A spec that names a kind (ExportSpec.Kind) wins, below.
        data.Kind = !data.Common.ContainsKey("mpCon") || WzSkillData.UserPassives.Contains(id) ? WzSkillData.KindPassive
            : data.Info.GetValueOrDefault("type") == "10" ? WzSkillData.KindBuff
            : WzSkillData.KindActive;
        if (SkillRegistry.Default.Find(id)?.Export.RequiredKind is { } kind) data.Kind = kind; // the skill's spec says its kind when WZ's info type does not (Epic Adventure: a party buff, type 50)
        return data;
    }

    // A body action written as steps: Character.wz/00002000.img/<action>/<n> holds the action name, the frame and the delay of each step.
    // The time of a step is the absolute delay (the sign marks the attack frame, see ReadAttackDelay); missing or zero counts as 100 ms.
    // Poison Breath is alert 2 -180, swingO2 0 -240, swingO2 2 360 (780 ms); Energy Bolt alert 2 -60, swingO3 0 -330, swingO3 1 270 (660 ms);
    // Flame Orb is alert 2 -90, swingO2 0 -210, stabO2 1 420 (720 ms, attack frame at 300 ms); Explosion alert 2 -30, swingO2 1 -60, swingO2 0 -270, stabO2 1 -30, stabO2 1 480 (870 ms, attack frame at 390 ms);
    // Poison Mist alert 2 -60, alert 1 -60, alert 0 -360, swingO1 2 180 (660 ms); Elemental Adaptation alert 2 -120, 1 -120, 0 -300, swingO1 2 360, alert 2 90 (990 ms). The WZ move (a shift of a pixel or so) is not used.
    private static List<ActionStep> ReadActionScript(WzRoot chara, string action)
    {
        var node = chara.Find($@"00002000.img\{action}")
            ?? throw new InvalidDataException($"character action {action} not found");
        return node.Nodes
            .Where(f => int.TryParse(f.Text, out _))
            .OrderBy(f => int.Parse(f.Text, CultureInfo.InvariantCulture))
            .Select(f => new ActionStep
            {
                Action = Text(f.Nodes["action"]),
                Frame = f.Nodes["frame"]!.GetValueEx<int>(0),
                DelayMs = Math.Abs(f.Nodes["delay"]?.GetValueEx<int?>(null) is { } d && d != 0 ? d : 100),
            }).ToList();
    }

    // Journey client's rule: in Character.wz/00002000.img/<action>, a frame whose delay is positive is the
    // attack frame; its time is the sum of the absolute delays before it. Missing or zero delays count as 100 ms.
    // Energy Bolt is -60, -330, +270, so the attack frame is at 390 ms.
    private static int ReadAttackDelay(WzRoot chara, string action)
    {
        var node = chara.Find($@"00002000.img\{action}")
            ?? throw new InvalidDataException($"character action {action} not found");
        var delays = node.Nodes
            .Where(f => int.TryParse(f.Text, out _))
            .OrderBy(f => int.Parse(f.Text, CultureInfo.InvariantCulture))
            .Select(f => f.Nodes["delay"]?.GetValueEx<int?>(null))
            .ToList();
        return WzSkillData.AttackDelayFrom(delays);
    }

    // Saves one flat frame list (int-named png children) as dir/{i}.png.
    internal static bool SaveSkillFrames(ExportContext ctx, Wz_Node list, string dir, List<string> into, int id)
    {
        var frames = new List<(int key, Wz_Node node)>();
        foreach (Wz_Node f in list.Nodes)
        {
            if (!int.TryParse(f.Text, out int key))
            {
                Console.WriteLine($"skill {id} {dir}: non-frame child {f.Text}");
                return false;
            }
            frames.Add((key, f));
        }
        int i = 0;
        foreach ((int _, Wz_Node f) in frames.OrderBy(t => t.key))
        {
            if (f.Value is not Wz_Png png)
            {
                Console.WriteLine($"skill {id} {dir} frame {f.Text}: not a png");
                return false;
            }
            string path = $"{dir}/{i}.png";
            SaveOnce(png, Path.Combine(ctx.OutDir, path), ctx.Saved);
            into.Add(path);
            i++;
        }
        if (into.Count == 0)
        {
            Console.WriteLine($"skill {id} {dir}: no frames");
            return false;
        }
        return true;
    }
}
