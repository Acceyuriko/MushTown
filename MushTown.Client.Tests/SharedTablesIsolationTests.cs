using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class SharedTablesIsolationTests
{
    [TestMethod]
    public void SharedTables_MatchFreshLoad_AndIsolateContainerAndObjectMutations()
    {
        const int sentinelItem = 9999991;
        const int sentinelSet = 99991;
        const int sentinelSkill = 9999991;

        string origItemName;
        bool origTeleportVSkill;
        int origItemsCount, origSetsCount, origSkillsCount, origPotionsCount, origEquipsCount, origVNodesCount;

        // First loaded game mutates every container and nested object.
        using (var first = TestGame.Loaded("shared-iso-1.png", new CharaSlot { Name = "one" }))
        {
            var items = TestGame.Get<Dictionary<int, ItemData>>(first, "_items");
            var sets = TestGame.Get<Dictionary<int, SetData>>(first, "_sets");
            var skills = TestGame.Get<Dictionary<int, WzSkillData>>(first, "_wzSkills");
            var potions = TestGame.Get<List<int>>(first, "_potions");
            var equips = TestGame.Get<List<int>>(first, "_equips");
            var manifest = TestGame.Get<ManifestData>(first, "_manifest");
            var passives = TestGame.Get<DefaultPassiveSkillData>(first, "_passives");
            var vmatrix = TestGame.Get<VMatrixData>(first, "_vmatrix");

            origItemsCount = items.Count;
            origSetsCount = sets.Count;
            origSkillsCount = skills.Count;
            origPotionsCount = potions.Count;
            origEquipsCount = equips.Count;
            origVNodesCount = vmatrix.Nodes.Count;
            origItemName = items[ItemData.RedPotion].Name;
            origTeleportVSkill = skills[WzSkillData.Teleport].VSkill;

            items[sentinelItem] = new ItemData { ItemId = sentinelItem, Name = "polluted" };
            items[ItemData.RedPotion].Name = "polluted-potion";
            sets[sentinelSet] = new SetData { Id = sentinelSet, Name = "polluted-set" };
            skills[sentinelSkill] = new WzSkillData { SkillId = sentinelSkill };
            skills[WzSkillData.Teleport].VSkill = !origTeleportVSkill;
            potions.Clear();
            equips.Clear();
            manifest.Potions.Clear();
            passives.Rows.Clear();
            vmatrix.Nodes.Clear();
        }

        // Second loaded game must see the pristine snapshot.
        using (var second = TestGame.Loaded("shared-iso-2.png", new CharaSlot { Name = "two" }))
        {
            var items = TestGame.Get<Dictionary<int, ItemData>>(second, "_items");
            var sets = TestGame.Get<Dictionary<int, SetData>>(second, "_sets");
            var skills = TestGame.Get<Dictionary<int, WzSkillData>>(second, "_wzSkills");
            var potions = TestGame.Get<List<int>>(second, "_potions");
            var equips = TestGame.Get<List<int>>(second, "_equips");
            var manifest = TestGame.Get<ManifestData>(second, "_manifest");
            var passives = TestGame.Get<DefaultPassiveSkillData>(second, "_passives");
            var vmatrix = TestGame.Get<VMatrixData>(second, "_vmatrix");

            Assert.AreEqual(origItemsCount, items.Count);
            Assert.IsFalse(items.ContainsKey(sentinelItem));
            Assert.AreEqual(origItemName, items[ItemData.RedPotion].Name);
            Assert.AreEqual(origSetsCount, sets.Count);
            Assert.IsFalse(sets.ContainsKey(sentinelSet));
            Assert.AreEqual(origSkillsCount, skills.Count);
            Assert.IsFalse(skills.ContainsKey(sentinelSkill));
            Assert.AreEqual(origTeleportVSkill, skills[WzSkillData.Teleport].VSkill);
            Assert.AreEqual(origPotionsCount, potions.Count);
            Assert.AreEqual(origEquipsCount, equips.Count);
            Assert.IsTrue(manifest.Potions.Count > 0);
            Assert.AreEqual(DefaultPassiveSkills.All.Count, passives.Rows.Count);
            Assert.AreEqual(origVNodesCount, vmatrix.Nodes.Count);
        }

        // Compare counts and key fields against a fresh disk load (production path).
        UiWindow.List.Clear();
        using var fresh = new MushTownGame(new ShotOptions { Path = "shared-iso-fresh.png" }, false, null);
        TestGame.Call(fresh, "LoadManifest");
        TestGame.Call(fresh, "LoadItemDefs");
        TestGame.Call(fresh, "LoadSkillDefs");
        TestGame.Call(fresh, "LoadVMatrix");

        Assert.AreEqual(TestGame.Get<Dictionary<int, ItemData>>(fresh, "_items").Count, origItemsCount);
        Assert.AreEqual(TestGame.Get<Dictionary<int, SetData>>(fresh, "_sets").Count, origSetsCount);
        Assert.AreEqual(TestGame.Get<Dictionary<int, WzSkillData>>(fresh, "_wzSkills").Count, origSkillsCount);
        Assert.AreEqual(TestGame.Get<List<int>>(fresh, "_potions").Count, origPotionsCount);
        Assert.AreEqual(TestGame.Get<List<int>>(fresh, "_equips").Count, origEquipsCount);
        Assert.AreEqual(TestGame.Get<VMatrixData>(fresh, "_vmatrix").Nodes.Count, origVNodesCount);
        Assert.AreEqual(TestGame.Get<Dictionary<int, ItemData>>(fresh, "_items")[ItemData.RedPotion].Name, origItemName);
    }
}
