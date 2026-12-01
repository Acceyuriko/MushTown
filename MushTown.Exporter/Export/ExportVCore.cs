using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The V Matrix node table of the Fire/Poison group: Etc.wz VCore.img -> assets/vmatrix.json (VMatrixData).
//   info/resetMeso          -> ResetMeso
//   vPoint/skill, vPoint/enforce -> SkillCost, BoostCost (every WZ key is the top level of a span, the value the price of each level in it)
//   vSkill/coreGroup/212/{skill,enforce,common} -> the nodes in that order (job, boost, common); each node is read from vSkill/CoreData/<id> (name, desc, type, maxLevel, connectSkill).
// Only the node table is exported. The art (node icons, the window) is B3's; the special nodes (CoreData type 2) and the gemstones are not made; Etc/VMatrixOption.img is the old fragment
// matrix (slot counts equipSlotMin 12 .. equipSlotMax 30, slotExpansionMeso, the craft costs): the new window does not use it (research v-matrix-ui-and-nodes 2.3), so nothing of it is exported.
// Rerun `vcore` (or `export`) when the table changes. The client does not read the file yet (the Matrix window will).
public static partial class Export
{
    private const int VCoreGroup = 212; // coreGroup/212: the Fire/Poison Mage line

    public static bool RunVCore(string outDir) => ExportVCore(WzRoot.LoadCategory(ExporterPaths.DataDir, "Etc"), outDir);

    private static bool ExportVCore(WzRoot etc, string outDir)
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
                data.Nodes.Add(new VNode
                {
                    Id = id,
                    Name = Str(core, "name"),
                    Desc = Str(core, "desc"),
                    Kind = kind,
                    MaxLevel = Int(core, "maxLevel"),
                    Skills = core.Nodes["connectSkill"].Nodes.OrderBy(n => int.Parse(n.Text)).Select(n => Convert.ToInt32(n.Value)).ToList(),
                });
            }
        }
        WriteJson(Path.Combine(outDir, "vmatrix.json"), data);
        Console.WriteLine($"vmatrix: group {VCoreGroup}, {data.Nodes.Count(n => n.Kind == NodeKind.Job)} job + {data.Nodes.Count(n => n.Kind == NodeKind.Boost)} boost + " +
            $"{data.Nodes.Count(n => n.Kind == NodeKind.Common)} common nodes, resetMeso {data.ResetMeso}, to max {data.TotalToMax(data.Nodes)} V points");
        return true;
    }

    private static List<VCostStep> CostSteps(Wz_Node? table) =>
        table!.Nodes.OrderBy(n => int.Parse(n.Text)).Select(n => new VCostStep { Upto = int.Parse(n.Text), Cost = Convert.ToInt32(n.Value) }).ToList();
}
