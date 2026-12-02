using MushTown.Shared;

namespace MushTown.Tests;

// The V Matrix rules (T-20261201161933, B1). The data is built here the way Etc.wz VCore.img has it for the Fire/Poison group (coreGroup 212): 4 job nodes, 6 boost nodes, 19 common nodes, vPoint/skill 1:7 10:4 20:6 30:9,
// vPoint/enforce 40:1 60:2, resetMeso 10000000. The numbers of the research tables (v-matrix-ui-and-nodes 3.8) are the expected values.
[TestClass]
public class VMatrixTests
{
    private static readonly int[] JobIds = { 10020001, 10020011, 10020024, 10020035 };
    private static readonly int[] BoostIds = { 20020000, 20020001, 20020002, 20020003, 20020004, 20020005 };
    // The 19 common nodes in WZ order.
    private static readonly int[] CommonIds =
    {
        10000025, 10000012, 10020000, 10020021, 10000008, 10000009, 10000007, 10000022, 10000000, 10000010,
        10000036, 10000006, 10000005, 10000004, 10000003, 10000002, 10000001, 10000024, 10000031,
    };

    private static VMatrixData Data()
    {
        var data = new VMatrixData
        {
            Group = 212,
            ResetMeso = 10_000_000,
            SkillCost = new() { new() { Upto = 1, Cost = 7 }, new() { Upto = 10, Cost = 4 }, new() { Upto = 20, Cost = 6 }, new() { Upto = 30, Cost = 9 } },
            BoostCost = new() { new() { Upto = 40, Cost = 1 }, new() { Upto = 60, Cost = 2 } },
        };
        data.Nodes.AddRange(JobIds.Select(id => new VNode { Id = id, Name = $"job {id}", Kind = NodeKind.Job, MaxLevel = 30, Skills = { 400000000 + id % 1000 } }));
        data.Nodes.AddRange(BoostIds.Select(id => new VNode { Id = id, Name = $"boost {id}", Kind = NodeKind.Boost, MaxLevel = 60 }));
        data.Nodes.AddRange(CommonIds.Select(id => new VNode { Id = id, Name = $"common {id}", Kind = NodeKind.Common, MaxLevel = 30 }));
        return data;
    }

    private static readonly int[] Levels = { 1, 5, 10, 15, 20, 25, 30 };

    // A common node: the first level 7, then 4 up to level 10, 6 up to 20, 9 up to 30. 1 -> 7, 5 -> 23, 10 -> 43, 15 -> 73, 20 -> 103, 25 -> 148, 30 -> 193.
    [TestMethod]
    public void CommonNode_CostPerLevel_AndTotalsUpToMax()
    {
        var data = Data();
        var node = data.Node(10000008);
        CollectionAssert.AreEqual(new[] { 7, 4, 4, 4, 6, 6, 9, 9 }, new[] { 1, 2, 10, 5, 11, 20, 21, 30 }.Select(l => data.LevelCost(node, l)).ToArray());
        CollectionAssert.AreEqual(new[] { 7, 23, 43, 73, 103, 148, 193 }, Levels.Select(l => data.Spent(node, l)).ToArray());
    }

    // A job node has level 1 for free: 2 -> 4 points; 5 -> 16, 10 -> 36, 15 -> 66, 20 -> 96, 25 -> 141, 30 -> 186. Spans: 1->10 4 each (9 levels, 36), 10->20 6 each (60), 20->30 9 each (90).
    [TestMethod]
    public void JobNode_FirstLevelIsFree_TotalsUpToMax()
    {
        var data = Data();
        var node = data.Node(10020001);
        Assert.AreEqual(1, VMatrixData.FreeLevel(node));
        Assert.AreEqual(0, data.Spent(node, 1));
        Assert.AreEqual(4, data.Cost(node, 1, 2));
        CollectionAssert.AreEqual(new[] { 0, 16, 36, 66, 96, 141, 186 }, Levels.Select(l => data.Spent(node, l)).ToArray());
    }

    // A boost node: 1 point a level up to level 40, then 2 (the last 20 levels cost 40): 1 -> 1, 20 -> 20, 40 -> 40, 50 -> 60, 60 -> 80.
    [TestMethod]
    public void BoostNode_OnePointALevel_ThenTwoAfter40()
    {
        var data = Data();
        var node = data.Node(20020000);
        Assert.AreEqual(0, VMatrixData.FreeLevel(node));
        CollectionAssert.AreEqual(new[] { 1, 20, 40, 60, 80 }, new[] { 1, 20, 40, 50, 60 }.Select(l => data.Spent(node, l)).ToArray());
        Assert.AreEqual((1, 1, 2, 2), (data.LevelCost(node, 1), data.LevelCost(node, 40), data.LevelCost(node, 41), data.LevelCost(node, 60)));
    }

    // The whole table: 4 x 186 + 6 x 80 + 19 x 193 = 4891 V points.
    [TestMethod]
    public void TotalToMax_WholeTable()
    {
        var data = Data();
        Assert.AreEqual(744, data.TotalToMax(data.Nodes.Where(n => n.Kind == NodeKind.Job)));
        Assert.AreEqual(480, data.TotalToMax(data.Nodes.Where(n => n.Kind == NodeKind.Boost)));
        Assert.AreEqual(3667, data.TotalToMax(data.Nodes.Where(n => n.Kind == NodeKind.Common)));
        Assert.AreEqual(4891, data.TotalToMax(data.Nodes));
    }

    // A new character: no V point, every job node at level 1, the others at 0.
    [TestMethod]
    public void Level_NewChara_JobNodesAtOne_OthersAtZero()
    {
        var data = Data();
        var chara = new CharaSlot();
        Assert.AreEqual(0, chara.VPoints);
        Assert.AreEqual((1, 0, 0), (VMatrixData.Level(chara, data.Node(10020001)), VMatrixData.Level(chara, data.Node(20020000)), VMatrixData.Level(chara, data.Node(10000008))));
        Assert.AreEqual(0, data.Refundable(chara));
    }

    [TestMethod]
    public void TryUpgrade_PaysFromTheFreeLevel_AndLeavesTheRestWhenItFails()
    {
        var data = Data();
        var chara = new CharaSlot { VPoints = 10 };
        var job = data.Node(10020001);
        Assert.IsTrue(data.TryUpgrade(chara, job, 3)); // 1 -> 3: 4 + 4
        Assert.AreEqual((2, 3), (chara.VPoints, VMatrixData.Level(chara, job)));
        Assert.IsFalse(data.TryUpgrade(chara, job, 4), "4 points are needed, 2 are in hand");
        Assert.IsFalse(data.TryUpgrade(chara, job, 3), "not above the level");
        Assert.IsFalse(data.TryUpgrade(chara, job, 31), "over the max");
        Assert.AreEqual((2, 3), (chara.VPoints, VMatrixData.Level(chara, job)));
        var common = data.Node(10000008);
        Assert.IsFalse(data.TryUpgrade(chara, common, 1), "the first level of a common node is 7");
        chara.VPoints = 7;
        Assert.IsTrue(data.TryUpgrade(chara, common, 1));
        Assert.AreEqual((0, 1), (chara.VPoints, VMatrixData.Level(chara, common)));
    }

    // Every one of the 29 nodes can be raised under the same rule.
    [TestMethod]
    public void TryUpgrade_AllNodesUpgradeTheSameWay()
    {
        var data = Data();
        Assert.AreEqual(29, data.Nodes.Count);
        foreach (var node in data.Nodes)
        {
            var chara = new CharaSlot { VPoints = 5000 };
            int to = VMatrixData.FreeLevel(node) + 1;
            Assert.IsTrue(data.TryUpgrade(chara, node, to), $"node {node.Id}");
            Assert.AreEqual(5000 - data.Cost(node, VMatrixData.FreeLevel(node), to), chara.VPoints);
            Assert.AreEqual(to, VMatrixData.Level(chara, node));
        }
    }

    // Raising every node to its max takes 4891 points, and a raise never changes the character's total.
    [TestMethod]
    public void Total_StaysTheSame_WhenPointsMoveIntoNodes()
    {
        var data = Data();
        var chara = new CharaSlot { VPoints = 5000 };
        Assert.AreEqual(5000, data.Total(chara));
        foreach (var node in data.Nodes) data.TryUpgrade(chara, node, node.MaxLevel);
        Assert.AreEqual(5000 - 4891, chara.VPoints);
        Assert.AreEqual(4891, data.Refundable(chara));
        Assert.AreEqual(5000, data.Total(chara));
    }

    // The reset gives every point back and sets the nodes to their free levels (job nodes stay at 1), and costs ResetMeso.
    [TestMethod]
    public void Reset_RefundsEverything_NodesBackToTheirFreeLevel_PaysMesos()
    {
        var data = Data();
        var chara = new CharaSlot { VPoints = 400, Mesos = 25_000_000 };
        data.TryUpgrade(chara, data.Node(10020001), 30); // 186
        data.TryUpgrade(chara, data.Node(20020000), 60); // 80
        data.TryUpgrade(chara, data.Node(10000008), 10); // 43
        Assert.AreEqual(400 - 186 - 80 - 43, chara.VPoints);
        Assert.AreEqual(309, data.Refundable(chara));
        Assert.IsTrue(data.TryReset(chara));
        Assert.AreEqual((400, 15_000_000L, 0), (chara.VPoints, chara.Mesos, chara.NodeLevels.Count));
        Assert.AreEqual((1, 0, 0), (VMatrixData.Level(chara, data.Node(10020001)), VMatrixData.Level(chara, data.Node(20020000)), VMatrixData.Level(chara, data.Node(10000008))));
    }

    // Nothing to give back, or too few mesos: false and nothing changes.
    [TestMethod]
    public void Reset_RefusedWithNothingToRefund_OrTooFewMesos()
    {
        var data = Data();
        var chara = new CharaSlot { VPoints = 100, Mesos = 50_000_000 };
        Assert.IsFalse(data.TryReset(chara), "no point is in a node");
        Assert.AreEqual(50_000_000L, chara.Mesos);
        data.TryUpgrade(chara, data.Node(20020000), 10);
        chara.Mesos = 9_999_999;
        Assert.IsFalse(data.TryReset(chara));
        Assert.AreEqual((90, 9_999_999L, 10), (chara.VPoints, chara.Mesos, VMatrixData.Level(chara, data.Node(20020000))));
    }

    // The save: V points and node levels go through SaveStore.Save and Load unchanged.
    [TestMethod]
    public void Save_VPointsAndNodeLevels_RoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.VPoints = 1234;
            chara.NodeLevels[10020001] = 12;
            chara.NodeLevels[20020003] = 60;
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(1234, loaded.VPoints);
            CollectionAssert.AreEquivalent(new Dictionary<int, int> { [10020001] = 12, [20020003] = 60 }, loaded.NodeLevels);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A character that never touched the matrix has no field to lose: it comes back with 0 V points and an empty level table.
    [TestMethod]
    public void Save_NewChara_HasNoVPointsAndNoNodeLevels()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", 210);
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual((0, 0), (loaded.VPoints, loaded.NodeLevels.Count));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The exported file (assets/vmatrix.json) reads back into the same table: the node kinds as words, the skills, the cost steps.
    [TestMethod]
    public void Json_RoundTrip_KeepsTheTable()
    {
        string path = Path.Combine(Path.GetTempPath(), $"vmatrix-{Guid.NewGuid():N}.json");
        try
        {
            var data = Data();
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(data));
            Assert.IsTrue(File.ReadAllText(path).Contains("\"Kind\":\"Boost\""), "the kind is written as a word");
            var back = VMatrixData.Load(path);
            Assert.AreEqual((212, 10_000_000, 29), (back.Group, back.ResetMeso, back.Nodes.Count));
            Assert.AreEqual(data.TotalToMax(data.Nodes), back.TotalToMax(back.Nodes));
            CollectionAssert.AreEqual(data.Node(10020001).Skills, back.Node(10020001).Skills);
            Assert.AreEqual(NodeKind.Boost, back.Node(20020005).Kind);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The upgrade box (B4): the preview goes up one level at a time while the character can pay all the way from the node's level; Add Max goes as far as the points reach.
    [TestMethod]
    public void UpgradeBox_CanRaise_AndMaxAffordable()
    {
        var data = Data();
        var boost = data.Node(20020000);
        var chara = new CharaSlot { VPoints = 80 };
        Assert.IsTrue(data.CanRaise(chara, boost, 0));
        Assert.IsTrue(data.CanRaise(chara, boost, 59), "level 60 costs 80 in all");
        Assert.IsFalse(data.CanRaise(chara, boost, 60), "over the max");
        Assert.AreEqual(60, data.MaxAffordable(chara, boost));

        chara.VPoints = 30; // 40 levels at 1, so 30 levels cost 30
        Assert.AreEqual(30, data.MaxAffordable(chara, boost));
        Assert.IsFalse(data.CanRaise(chara, boost, 30));

        chara.VPoints = 6; // a job node at level 1: 4 a level up to 10
        var job = data.Node(10020001);
        Assert.AreEqual(2, data.MaxAffordable(chara, job));
        chara.VPoints = 3;
        Assert.AreEqual(1, data.MaxAffordable(chara, job), "cannot pay for one more: stays at its own level");
        Assert.AreEqual(0, data.MaxAffordable(new CharaSlot(), boost));
    }

    // The numbers of the box: "current / total" is what the node holds at the preview level over what it holds at the max (a job node counts its free first level at the price of a first level).
    [TestMethod]
    public void UpgradeBox_PointNumbers_MatchTheVideo()
    {
        var data = Data();
        Assert.AreEqual(80, data.Cost(data.Node(20020000), 0, 60)); // k08: 80 / 80
        Assert.AreEqual(30, data.Cost(data.Node(20020000), 0, 30)); // k07: 30 / 80
        Assert.AreEqual(193, data.Cost(data.Node(10020001), 0, 30)); // k19: 11 / 193
        Assert.AreEqual(11, data.Cost(data.Node(10020001), 0, 2));
    }

    // Pay, save, load: the new level and the points that are left come back, and so does a reset (levels back, points and mesos refunded and paid).
    [TestMethod]
    public void UpgradeThenReset_SurviveTheSave()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var data = Data();
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.VPoints = 100;
            chara.Mesos = 20_000_000;
            Assert.IsTrue(data.TryUpgrade(chara, data.Node(20020001), 40));
            store.Save(path);
            var second = SaveStore.Load(path);
            var loaded = second.Saves[0]!.Slots[0]!;
            Assert.AreEqual((60, 40), (loaded.VPoints, VMatrixData.Level(loaded, data.Node(20020001))));

            Assert.IsTrue(data.TryReset(loaded));
            second.Save(path);
            var again = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual((100, 0, 10_000_000L), (again.VPoints, VMatrixData.Level(again, data.Node(20020001)), again.Mesos));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
