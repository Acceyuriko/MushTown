using System.Text.Json;
using System.Text.Json.Serialization;

namespace MushTown.Shared;

// The V Matrix (5th job nodes): the node table of one job group, the V point costs and the rules on them. Pure data and rules, no UI (the window is B3/B4).
// The data is assets/vmatrix.json, exported from Etc.wz VCore.img by `vcore` (and by `export`): see MushTown.Exporter/Export/ExportVCore.cs. A character's state is CharaSlot.VPoints, CharaSlot.NodeLevels and CharaSlot.OpenedNodes (the GemOnly nodes a gem has unlocked).

// Where a node sits in the window: the job nodes (WZ coreGroup .../skill), the boost nodes (.../enforce) and the common nodes (.../common).
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NodeKind { Job, Boost, Common }

// One node of the group (WZ vSkill/CoreData/<id>). Skills are the skills it raises (connectSkill; a boost node raises 1 to 3 skill items).
public sealed class VNode
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Desc { get; set; } = "";
    public NodeKind Kind { get; set; }
    public bool GemOnly { get; set; } // WZ notAbleSelfOpen: V points cannot raise it, only the gem of its openCore unlocks it (character.OpenedNodes); it shows Locked until then
    public string LockedDesc { get; set; } = ""; // WZ desc_disabled: the text of the node while it is locked ("" = none, the node has only desc)
    public int MaxLevel { get; set; }
    public List<int> Skills { get; set; } = new();
    // The always-on stat numbers of a common node, read from its WZ skill common (e.g. strX = u(x/5)): field -> the value at every level (index 0 = level 1). Only the fields of VMatrixData.PassiveStats
    // are kept; a node with none, and every job or boost node, stays empty.
    public Dictionary<string, double[]> Passives { get; set; } = new();
}

// One row of the WZ vPoint table: every level up to Upto costs Cost points (the key is the top level of the span, the value is the price of each level in it).
public sealed class VCostStep
{
    public int Upto { get; set; }
    public int Cost { get; set; }
}

public sealed class VMatrixData
{
    // The burst of the Enhance click (assets/ui/vmatrix_fx_0..9.png): the exporter puts each of the 10 frames on one FxW x FxH canvas with the frame origin at (FxAnchorX, FxAnchorY); the client draws it by the same point.
    public const int FxFrames = 10, FxW = 408, FxH = 312, FxAnchorX = 220, FxAnchorY = 160;

    // The open animation of a gemstone in the Use Nodestones box (assets/ui/vgem_fx<anim>_0..24.png, anim 0..3 = WZ coreGemStoneOpen/open/ani, ani1, ani2, ani3): same canvas rule as the burst.
    public const int GemFxFrames = 25, GemFxAnims = 4, GemFxW = 721, GemFxH = 605, GemFxAnchorX = 215, GemFxAnchorY = 214;

    public int Group { get; set; } // WZ coreGroup id (212: Fire/Poison)
    public int ResetMeso { get; set; } // WZ VCore.img/info/resetMeso
    public int TransformValue { get; set; } = 2; // WZ VCore.img/info/vPointTransformValue: the V points one Nodestone costs in the Convert window (the user fixed 2 V points = 1 Nodestone)
    public List<VCostStep> SkillCost { get; set; } = new(); // WZ vPoint/skill: the job nodes and the common nodes
    public List<VCostStep> BoostCost { get; set; } = new(); // WZ vPoint/enforce: the boost nodes
    public List<VNode> Nodes { get; set; } = new(); // the group's nodes in WZ order: job, boost, common

    public static VMatrixData Load(string path) =>
        JsonSerializer.Deserialize<VMatrixData>(File.ReadAllText(path)) ?? throw new InvalidDataException($"corrupt {path}");

    public VNode Node(int id) => Nodes.First(n => n.Id == id);

    // A job node has its first level for free (it stays at 1 after a reset); the other nodes start at 0.
    public static int FreeLevel(VNode node) => node.Kind == NodeKind.Job ? 1 : 0;

    // V points to raise a node from level - 1 to level (a common node's first level costs 7, then 4, 6, 9 by span; a boost node 1, then 2).
    public int LevelCost(VNode node, int level) =>
        (node.Kind == NodeKind.Boost ? BoostCost : SkillCost).First(s => level <= s.Upto).Cost;

    // V points to raise a node from one level to a higher one.
    public int Cost(VNode node, int from, int to)
    {
        int sum = 0;
        for (int level = from + 1; level <= to; level++) sum += LevelCost(node, level);
        return sum;
    }

    // V points a node holds at a level (the free level costs nothing): the whole price to max is Spent(node, node.MaxLevel).
    public int Spent(VNode node, int level) => Cost(node, FreeLevel(node), level);

    // A GemOnly node that its gem has not opened yet: it stays at level 0 and V points cannot raise it.
    public static bool IsLocked(CharaSlot chara, VNode node) => node.GemOnly && !chara.OpenedNodes.Contains(node.Id);

    // Does the first use of this gem unlock a node now (its openCore is a locked GemOnly node of the group)? Then that one use gives no V points.
    public bool Unlocks(CharaSlot chara, ItemData item) =>
        item.OpenCore != 0 && IsLocked(chara, Node(item.OpenCore));

    public static int Level(CharaSlot chara, VNode node) => chara.NodeLevels.GetValueOrDefault(node.Id, FreeLevel(node));

    // The level each skill stands at: the level of the node that raises it (a boost node does not raise its skills, it adds to them). The Build carries these to the server (WzSkillData.LevelKey);
    // the skills of a node at level 0 are left out (a number that is not in the Build is 0).
    public IEnumerable<(PassiveKey Key, int Value)> SkillLevels(CharaSlot chara) =>
        Nodes.Where(n => n.Kind != NodeKind.Boost).SelectMany(n => n.Skills.Select(skill => (WzSkillData.LevelKey(skill), Level(chara, n))));

    // The level of the boost node that holds this boost skill (0: no node, or the node is at level 0).
    public int BoostLevel(CharaSlot chara, int skill) =>
        Nodes.Where(n => n.Kind == NodeKind.Boost && n.Skills.Contains(skill)).Select(n => Level(chara, n)).FirstOrDefault();

    // The level of each boost skill: the level of its node, under the same key as a V skill's level (WzSkillData.LevelKey). The Build carries these and nothing more of the boost nodes: the numbers they give are worked
    // out from the levels where a hit is judged (BoostSkill.Expand), by the server and by the local world alike.
    public IEnumerable<(PassiveKey Key, int Value)> BoostLevels(CharaSlot chara) =>
        Nodes.Where(n => n.Kind == NodeKind.Boost).SelectMany(n => n.Skills.Select(skill => (WzSkillData.LevelKey(skill), Level(chara, n))));

    // The level of one skill (0: no node raises it, or its node is at level 0).
    public int SkillLevel(CharaSlot chara, int skill) => SkillLevels(chara).Where(l => l.Key == WzSkillData.LevelKey(skill)).Select(l => l.Value).FirstOrDefault();

    // Raises a node to a level and pays for it. False, and nothing changes, when the node is locked, the level is not above the node's level or over its max, or the V points are short.
    public bool TryUpgrade(CharaSlot chara, VNode node, int to)
    {
        int from = Level(chara, node);
        if (IsLocked(chara, node) || to <= from || to > node.MaxLevel) return false;
        int cost = Cost(node, from, to);
        if (chara.VPoints < cost) return false;
        chara.VPoints -= cost;
        chara.NodeLevels[node.Id] = to;
        return true;
    }

    // Can the upgrade box (a preview of a node going to level `to`) raise the preview one more level: not over the max, and the character can pay all the way from the node's level.
    public bool CanRaise(CharaSlot chara, VNode node, int to) =>
        !IsLocked(chara, node) && to < node.MaxLevel && Cost(node, Level(chara, node), to + 1) <= chara.VPoints;

    // The highest level the character's V points reach for a node (its own level when it cannot pay for one more).
    public int MaxAffordable(CharaSlot chara, VNode node)
    {
        int to = Level(chara, node);
        while (CanRaise(chara, node, to)) to++;
        return to;
    }

    // The V points the character has put into nodes: what a reset gives back.
    public int Refundable(CharaSlot chara) => Nodes.Sum(n => Spent(n, Level(chara, n)));

    // All the V points the character has: the ones in hand and the ones in nodes (a raise or a reset moves points between the two and does not change this).
    public int Total(CharaSlot chara) => chara.VPoints + Refundable(chara);

    // What it takes to raise every node of these (a kind, or the nodes this game makes) to its max.
    public int TotalToMax(IEnumerable<VNode> nodes) => nodes.Sum(n => Spent(n, n.MaxLevel));

    // The most Nodestones a character's V points can be turned into at once (the Convert window's cap).
    public int MaxTransform(CharaSlot chara) => TransformValue <= 0 ? 0 : chara.VPoints / TransformValue;

    // The Convert window's Confirm: `count` Nodestones go to the USE bag and TransformValue x count V points are paid. False, and nothing changes, when the count is under 1,
    // the V points are short, or the bag has no room.
    public bool TryTransform(CharaSlot chara, int count)
    {
        int cost = count * TransformValue;
        if (count < 1 || chara.VPoints < cost) return false;
        if (!Inventory.Add(chara, "use", ItemData.Nodestone, count)) return false;
        chara.VPoints -= cost;
        return true;
    }

    // The WZ common fields that an always-on node passive turns into a stat, by field name (never by skill id, so a new common node needs no code). strX/dexX/intX/lukX are the four main stats: padX/madX
    // attack and magic attack (ATT/MATT), pddX defense, mhpX/mmpX max HP/MP, asrR abnormal status resistance. Every one is a FLAT add at the node's level.
    // (One table for the whole game: the field names are the WZ's, not one skill's.)
    public static readonly (string Field, StatKey Key)[] PassiveStats =
    {
        ("strX", StatKey.STR), ("dexX", StatKey.DEX), ("intX", StatKey.INT), ("lukX", StatKey.LUK),
        ("padX", StatKey.ATT), ("madX", StatKey.MATT), ("pddX", StatKey.DEF),
        ("mhpX", StatKey.MAX_HP), ("mmpX", StatKey.MAX_MP), ("asrR", StatKey.STATUS_RESISTANCE),
    };

    // The always-on stat records of the character's common nodes that have a level (level 0 gives none): each node's WZ common fields (PassiveStats) at its level. The one place they are read, so the stat panel
    // adds them under StatSource.VMatrix and the Build carries the numbers to the server; no skill id is checked here. The record keeps the node's name as its label, but since every entry is FLAT the stat panel
    // hover does not split by label: it merges them into one "V Matrix" source line.
    public IEnumerable<StatModifier> NodePassives(CharaSlot chara)
    {
        foreach (var node in Nodes)
        {
            if (node.Kind != NodeKind.Common) continue;
            int level = Level(chara, node);
            if (level <= 0) continue;
            foreach (var (field, key) in PassiveStats)
                if (node.Passives.TryGetValue(field, out var values) && level <= values.Length)
                    yield return new StatModifier(key, StatValueType.FLAT, values[level - 1], StatSource.VMatrix, node.Name);
        }
    }

    // The reset: every node goes back to its free level, the V points come back, and the character pays ResetMeso. False, and nothing changes, when there is nothing to give back or the mesos are short.
    public bool TryReset(CharaSlot chara)
    {
        int refund = Refundable(chara);
        if (refund == 0 || chara.Mesos < ResetMeso) return false;
        chara.Mesos -= ResetMeso;
        chara.VPoints += refund;
        chara.NodeLevels.Clear();
        return true;
    }
}
