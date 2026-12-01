using System.Text.Json;
using System.Text.Json.Serialization;

namespace MushTown.Shared;

// The V Matrix (5th job nodes): the node table of one job group, the V point costs and the rules on them. Pure data and rules, no UI (the window is B3/B4).
// The data is assets/vmatrix.json, exported from Etc.wz VCore.img by `vcore` (and by `export`): see MushTown.Exporter/Export/ExportVCore.cs. A hero's state is CharaSlot.VPoints and CharaSlot.NodeLevels.

// Where a node sits in the window: the job nodes (WZ coreGroup .../skill), the boost nodes (.../enforce) and the common nodes (.../common).
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NodeKind { Job, Boost, Common }

// What this game does with a node (a project decision, not WZ): Done = it works, Later = comes with a boss that is not made yet, Skip = never. Only Done nodes can be raised.
public enum NodeScope { Done, Later, Skip }

// One node of the group (WZ vSkill/CoreData/<id>). Skills are the skills it raises (connectSkill; a boost node raises 1 to 3 skill items).
public sealed class VNode
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Desc { get; set; } = "";
    public NodeKind Kind { get; set; }
    public int MaxLevel { get; set; }
    public List<int> Skills { get; set; } = new();
}

// One row of the WZ vPoint table: every level up to Upto costs Cost points (the key is the top level of the span, the value is the price of each level in it).
public sealed class VCostStep
{
    public int Upto { get; set; }
    public int Cost { get; set; }
}

public sealed class VMatrixData
{
    public int Group { get; set; } // WZ coreGroup id (212: Fire/Poison)
    public int ResetMeso { get; set; } // WZ VCore.img/info/resetMeso
    public List<VCostStep> SkillCost { get; set; } = new(); // WZ vPoint/skill: the job nodes and the common nodes
    public List<VCostStep> BoostCost { get; set; } = new(); // WZ vPoint/enforce: the boost nodes
    public List<VNode> Nodes { get; set; } = new(); // the group's nodes in WZ order: job, boost, common

    // The nodes this game does not make the usual way (the user's call, 2026-12-02): the rest of the table is Done: of the 19 common nodes 14 are Done (Will of Erda is one: the user, 2026-12-01), 2 are Later and 3 are Skip.
    private static readonly Dictionary<int, NodeScope> Scopes = new()
    {
        [10000024] = NodeScope.Later, // True Arachnid Reflection: with the Will boss
        [10000031] = NodeScope.Later, // Solar Crest: with the Seren boss
        [10000010] = NodeScope.Skip, // Decent Holy Symbol
        [10000001] = NodeScope.Skip, // Decent Mystic Door
        [10000036] = NodeScope.Skip, // Decent Holy Fountain
    };

    public static NodeScope Scope(VNode node) => Scopes.GetValueOrDefault(node.Id, NodeScope.Done);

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

    public static int Level(CharaSlot hero, VNode node) => hero.NodeLevels.GetValueOrDefault(node.Id, FreeLevel(node));

    // Raises a node to a level and pays for it. False, and nothing changes, when the node is not Done, the level is not above the node's level or over its max, or the V points are short.
    public bool TryUpgrade(CharaSlot hero, VNode node, int to)
    {
        int from = Level(hero, node);
        if (Scope(node) != NodeScope.Done || to <= from || to > node.MaxLevel) return false;
        int cost = Cost(node, from, to);
        if (hero.VPoints < cost) return false;
        hero.VPoints -= cost;
        hero.NodeLevels[node.Id] = to;
        return true;
    }

    // The V points the hero has put into nodes: what a reset gives back.
    public int Refundable(CharaSlot hero) => Nodes.Sum(n => Spent(n, Level(hero, n)));

    // All the V points the hero has: the ones in hand and the ones in nodes (a raise or a reset moves points between the two and does not change this).
    public int Total(CharaSlot hero) => hero.VPoints + Refundable(hero);

    // What it takes to raise every node of these (a kind, or the nodes this game makes) to its max.
    public int TotalToMax(IEnumerable<VNode> nodes) => nodes.Sum(n => Spent(n, n.MaxLevel));

    // The reset: every node goes back to its free level, the V points come back, and the hero pays ResetMeso. False, and nothing changes, when there is nothing to give back or the mesos are short.
    public bool TryReset(CharaSlot hero)
    {
        int refund = Refundable(hero);
        if (refund == 0 || hero.Mesos < ResetMeso) return false;
        hero.Mesos -= ResetMeso;
        hero.VPoints += refund;
        hero.NodeLevels.Clear();
        return true;
    }
}
