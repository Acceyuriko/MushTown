using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The V Matrix node table of the Fire/Poison group: Etc.wz VCore.img -> assets/vmatrix.json (VMatrixData).
//   info/resetMeso          -> ResetMeso
//   vPoint/skill, vPoint/enforce -> SkillCost, BoostCost (every WZ key is the top level of a span, the value the price of each level in it)
//   vSkill/coreGroup/212/{skill,enforce,common} -> the nodes in that order (job, boost, common); each node is read from vSkill/CoreData/<id> (name, desc, type, maxLevel, connectSkill, notAbleSelfOpen -> GemOnly, desc_disabled -> LockedDesc).
//   a common node's passive numbers -> VNode.Passives: the fields of VMatrixData.PassiveStats (strX, padX, ...) of the node's WZ skill common (Skill/40000.img or 40002.img), worked out for every level
//     (SkillFormula.Levels). They are always on at the node's level (node passive, C6); a field the node does not have is simply absent (VMatrixData.PassiveStats is the one list of fields).
// Only the node table is exported. The art (node icons, the window) is B3's; the special nodes (CoreData type 2) and the gemstones are not made; Etc/VMatrixOption.img is the old fragment
// matrix (slot counts equipSlotMin 12 .. equipSlotMax 30, slotExpansionMeso, the craft costs): the new window does not use it (research v-matrix-ui-and-nodes 2.3), so nothing of it is exported.
// Rerun `vcore` (or `export`) when the table changes. The Matrix window reads the file. `vcore` now also reads the skill WZ (the common nodes' passives), so it loads the skill packs and is slower than before.
public static partial class Export
{
    private const int VCoreGroup = 212; // coreGroup/212: the Fire/Poison Mage line

    public static bool RunVCore(string outDir) => ExportVCore(WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc"), WzRoot.LoadBase(ExporterPaths.DataDir, packs: true), outDir);

    private static bool ExportVCore(WzRoot etc, WzRoot baseRoot, string outDir)
    {
        var info = etc.Find("VCore.img/info");
        var group = etc.Find($"VCore.img/vSkill/coreGroup/{VCoreGroup}");
        if (info == null || group == null)
        {
            Console.WriteLine($"VCore.img has no info or no coreGroup/{VCoreGroup}");
            return false;
        }
        var data = new VMatrixData
        {
            Group = VCoreGroup,
            ResetMeso = Int(info, "resetMeso"),
            TransformValue = Int(info, "vPointTransformValue", 2), // the V points one Nodestone costs in the transform window (C2; WZ says 2, the user fixed the ratio 2 V points = 1 Nodestone)
            SkillCost = CostSteps(etc.Find("VCore.img/vPoint/skill")),
            BoostCost = CostSteps(etc.Find("VCore.img/vPoint/enforce")),
        };
        foreach (var (list, kind, wzType) in new[] { ("skill", NodeKind.Job, 0), ("enforce", NodeKind.Boost, 1), ("common", NodeKind.Common, 0) })
        {
            foreach (var entry in group.Nodes[list].Nodes.OrderBy(n => int.Parse(n.Text)))
            {
                int id = Convert.ToInt32(entry.Value);
                var core = etc.Find($"VCore.img/vSkill/CoreData/{id}");
                if (core == null || Int(core, "type", -1) != wzType)
                {
                    Console.WriteLine($"node {id} ({list}) is missing from CoreData or has type {Int(core, "type", -1)}, not {wzType}");
                    return false;
                }
                var node = new VNode
                {
                    Id = id,
                    Name = Str(core, "name"),
                    Desc = CleanDesc(Str(core, "desc"), ""), // the WZ text has a literal backslash-n for a line break (and may carry #c color marks): the item exporter's cleaner
                    Kind = kind,
                    GemOnly = Int(core, "notAbleSelfOpen") == 1,
                    LockedDesc = CleanDesc(Str(core, "desc_disabled").Replace("\\r", ""), ""), // the WZ text has a literal backslash-r backslash-n line break: the \r goes, CleanDesc turns the \n. The text itself is the WZ's, typos too (10000024 says "bycompleting")
                    MaxLevel = Int(core, "maxLevel"),
                    Skills = core.Nodes["connectSkill"].Nodes.OrderBy(n => int.Parse(n.Text)).Select(n => Convert.ToInt32(n.Value)).ToList(),
                };
                // A common node's always-on passive numbers: the fields VMatrixData.PassiveStats names, from its WZ skill common, for every level. A field the skill does not have stays absent.
                if (kind == NodeKind.Common)
                {
                    var common = WzSkillNode(baseRoot, node.Skills[0]).Nodes["common"];
                    foreach (var (field, _) in VMatrixData.PassiveStats)
                        if (common?.Nodes[field] is { } f)
                            node.Passives[field] = SkillFormula.Levels(Text(f), node.MaxLevel);
                }
                data.Nodes.Add(node);
            }
        }
        if (data.Nodes.FirstOrDefault(n => n.Name.Contains('\\') || n.Desc.Contains('\\') || n.LockedDesc.Contains('\\')) is { } bad) // a literal backslash would be drawn as two letters
        {
            Console.WriteLine($"node {bad.Id} has a backslash in its name or text");
            return false;
        }
        WriteJson(Path.Combine(outDir, "vmatrix.json"), data);
        Console.WriteLine($"vmatrix: group {VCoreGroup}, {data.Nodes.Count(n => n.Kind == NodeKind.Job)} job + {data.Nodes.Count(n => n.Kind == NodeKind.Boost)} boost + " +
            $"{data.Nodes.Count(n => n.Kind == NodeKind.Common)} common nodes, resetMeso {data.ResetMeso}, to max {data.TotalToMax(data.Nodes)} V points");
        return true;
    }

    private static List<VCostStep> CostSteps(Wz_Node? table) =>
        table!.Nodes.OrderBy(n => int.Parse(n.Text)).Select(n => new VCostStep { Upto = int.Parse(n.Text), Cost = Convert.ToInt32(n.Value) }).ToList();
}
