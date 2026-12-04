using MushTown.Shared;

namespace MushTown.Tests;

// The always-on passives of the V Matrix common nodes (T-20261201163910, C6): a common node with a level gives its stat numbers at that level (VMatrixData.NodePassives), data-driven by the WZ common field name
// (VMatrixData.PassiveStats), never by a skill id. Three different kinds are covered here: all stats (strX/dexX/intX/lukX), attack and magic attack (padX/madX), and abnormal status resistance (asrR), plus the
// constant defense and max HP/MP of Advanced Blessing. The data is built like vmatrix.json has it (the values are the WZ formulas at every level).
[TestClass]
public class VMatrixPassiveTests
{
    private static double[] Ceil5() => Enumerable.Range(1, 30).Select(l => Math.Ceiling(l / 5.0)).ToArray(); // u(x/5)
    private static double[] ByLevel() => Enumerable.Range(1, 30).Select(l => (double)l).ToArray(); // x
    private static double[] Constant(int value) => Enumerable.Repeat((double)value, 30).ToArray(); // a plain number

    // A group of four common nodes: Advanced Blessing (all stats + attack/def/HP/MP), Blink (attack and magic attack = level), Combat Orders (status resistance) and a node with no passives.
    private static VMatrixData Data()
    {
        var data = new VMatrixData { Group = 212 };
        data.Nodes.Add(new VNode
        {
            Id = 10000005,
            Name = "Advanced Blessing",
            Kind = NodeKind.Common,
            MaxLevel = 30,
            Passives = new()
            {
                ["strX"] = Ceil5(),
                ["dexX"] = Ceil5(),
                ["intX"] = Ceil5(),
                ["lukX"] = Ceil5(),
                ["padX"] = Constant(20),
                ["madX"] = Constant(20),
                ["pddX"] = Constant(425),
                ["mhpX"] = Constant(475),
                ["mmpX"] = Constant(475),
            }
        });
        data.Nodes.Add(new VNode { Id = 10000007, Name = "Blink", Kind = NodeKind.Common, MaxLevel = 30, Passives = new() { ["padX"] = ByLevel(), ["madX"] = ByLevel() } });
        data.Nodes.Add(new VNode { Id = 10000004, Name = "Combat Orders", Kind = NodeKind.Common, MaxLevel = 30, Passives = new() { ["asrR"] = Ceil5() } });
        data.Nodes.Add(new VNode { Id = 10000009, Name = "Will of Erda", Kind = NodeKind.Common, MaxLevel = 30 }); // no passive field
        return data;
    }

    private static CharaSlot Chara()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.NodeLevels[10000005] = 10; // u(10/5) = 2 all stats; the constants stay 20/425/475
        chara.NodeLevels[10000007] = 20; // padX = madX = 20
        chara.NodeLevels[10000004] = 15; // u(15/5) = 3 status resistance
        chara.NodeLevels[10000009] = 30; // no field, no record
        return chara;
    }

    // At level 10 Advanced Blessing gives +2 to each main stat, +20 attack / magic attack, +425 defense and +475 max HP / MP; Blink at 20 gives +20 attack / magic attack; Combat Orders at 15 gives +3 status resistance,
    // and the node with no passive field and the nodes at level 0 give nothing. Every record is the V Matrix source, named after the node.
    [TestMethod]
    public void CommonNodes_GiveTheirStatNumbers_AtTheirLevel()
    {
        var data = Data();
        var got = data.NodePassives(Chara()).ToArray();
        var expected = new[]
        {
            new StatModifier(StatKey.STR, StatValueType.FLAT, 2, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.DEX, StatValueType.FLAT, 2, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.INT, StatValueType.FLAT, 2, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.LUK, StatValueType.FLAT, 2, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.ATT, StatValueType.FLAT, 20, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.MATT, StatValueType.FLAT, 20, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.DEF, StatValueType.FLAT, 425, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.MAX_HP, StatValueType.FLAT, 475, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.MAX_MP, StatValueType.FLAT, 475, StatSource.VMatrix, "Advanced Blessing"),
            new StatModifier(StatKey.ATT, StatValueType.FLAT, 20, StatSource.VMatrix, "Blink"),
            new StatModifier(StatKey.MATT, StatValueType.FLAT, 20, StatSource.VMatrix, "Blink"),
            new StatModifier(StatKey.STATUS_RESISTANCE, StatValueType.FLAT, 3, StatSource.VMatrix, "Combat Orders"),
        };
        CollectionAssert.AreEquivalent(expected, got);
    }

    // The numbers follow the node level: at level 30 Advanced Blessing's all stats are 6, at level 1 they are 1; a node at level 0 gives nothing.
    [TestMethod]
    public void TheNumberChangesWithTheNodeLevel_AndLevelZeroGivesNone()
    {
        var data = Data();
        var chara = Chara();
        Assert.AreEqual(2.0, data.NodePassives(chara).First(m => m.Key == StatKey.INT && m.Label == "Advanced Blessing").Value);
        chara.NodeLevels[10000005] = 30;
        Assert.AreEqual(6.0, data.NodePassives(chara).First(m => m.Key == StatKey.INT && m.Label == "Advanced Blessing").Value);
        chara.NodeLevels[10000005] = 0;
        Assert.IsFalse(data.NodePassives(chara).Any(m => m.Label == "Advanced Blessing"));
        chara.NodeLevels.Remove(10000005); // no entry is FreeLevel 0 for a common node
        Assert.IsFalse(data.NodePassives(chara).Any(m => m.Label == "Advanced Blessing"));
    }

    // The passives reach the stat panel through StatAggregator, and the hover breaks them out as their own "V Matrix" source (not mixed into Skill).
    [TestMethod]
    public void ThePassivesEnterTheSnapshot_AsTheirOwnSource()
    {
        var data = Data();
        var snap = StatAggregator.Aggregate(new[] { new StatModifier(StatKey.INT, StatValueType.FLAT, 1000, StatSource.Base) }.Concat(data.NodePassives(Chara())));
        Assert.AreEqual(1002, snap.IntValue(StatKey.INT)); // base 1000 + Advanced Blessing's 2 (row 4 is INT)
        var lines = StatDisplay.Sources(snap, 4);
        Assert.IsTrue(lines.Any(l => l.Label == "V Matrix" && !l.Bucket && l.Value == 2));
    }
}
