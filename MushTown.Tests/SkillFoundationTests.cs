using MushTown.Shared;

namespace MushTown.Tests;

// R1 (T-20261129214129): the new Shared base classes, with nothing moved onto them yet: SimComponent, the TreeUpdate rule for IOwnsChildStep, Phase and the skill registry.
[TestClass]
public class SkillFoundationTests
{
    private sealed class MsRecorder : SimComponent
    {
        public int Last = -1;
        public int Calls;
        public override void Step(int ms)
        {
            Last = ms;
            Calls++;
        }
    }

    // Records the order of the steps and can do something in its step (add a child, kill a child).
    private sealed class Probe : Component
    {
        public readonly List<string> Log;
        public readonly string Name;
        public Action? Do;
        public Probe(string name, List<string> log)
        {
            Name = name;
            Log = log;
        }
        public override void Update(float dt)
        {
            Log.Add(Name);
            Do?.Invoke();
        }
    }

    private static GameObject Node(string name, List<string> log, out Probe probe)
    {
        var go = new GameObject();
        probe = go.Add(new Probe(name, log));
        return go;
    }

    private static GameObject Node(string name, List<string> log) => Node(name, log, out _);

    private static (GameObject box, Phase phase) PhaseBox(bool reverse = false, bool visitAppended = false)
    {
        var box = new GameObject();
        var phase = box.Add(new Phase { Reverse = reverse, VisitAppended = visitAppended });
        return (box, phase);
    }

    // The server steps 100 ms as 100 / 1000f seconds: SimComponent must hand every whole ms back (an hour of ms is more than any step the server takes).
    [TestMethod]
    public void SimComponent_EveryWholeMillisecondComesBackUnchanged()
    {
        var go = new GameObject();
        var sim = go.Add(new MsRecorder());
        for (int ms = 0; ms <= 3_600_000; ms++)
        {
            sim.Update(ms / 1000f);
            if (sim.Last != ms) Assert.Fail($"{ms} ms came back as {sim.Last} ms");
        }
    }

    [TestMethod]
    public void SimComponent_RunsThroughTreeUpdate_InMilliseconds()
    {
        var go = new GameObject();
        var sim = go.Add(new MsRecorder());
        TreeUpdate.UpdateObject(go, 0.1f);
        Assert.AreEqual((100, 1), (sim.Last, sim.Calls));
    }

    // The old rule stays: a normal object steps its components, then its children (and a dead one, with its subtree, not at all).
    [TestMethod]
    public void TreeUpdate_NormalObject_StepsComponentsThenChildren()
    {
        var log = new List<string>();
        var root = Node("root", log);
        var child = Node("child", log);
        child.AddChild(Node("grandchild", log));
        root.AddChild(child);
        var dead = Node("dead", log);
        dead.Dead = true;
        root.AddChild(dead);
        TreeUpdate.UpdateObject(root, 0.1f);
        CollectionAssert.AreEqual(new[] { "root", "child", "grandchild" }, log);
    }

    // The new rule: an object with an IOwnsChildStep component is not walked into by TreeUpdate (its component steps the children), but its own components do step.
    private sealed class ChildOwner : Component, IOwnsChildStep
    {
        public int Calls;
        public override void Update(float dt) => Calls++;
    }

    [TestMethod]
    public void TreeUpdate_ObjectThatOwnsItsChildStep_IsNotWalkedIntoButItsComponentsStep()
    {
        var log = new List<string>();
        var box = Node("box", log);
        var owner = box.Add(new ChildOwner());
        box.AddChild(Node("child", log));
        TreeUpdate.UpdateObject(box, 0.1f);
        Assert.AreEqual(1, owner.Calls);
        CollectionAssert.AreEqual(new[] { "box" }, log); // the child was left to the owner
    }

    [TestMethod]
    public void Phase_ForwardWalk_StepsChildrenInTheOrderTheyWereAdded_OncePerTick()
    {
        var log = new List<string>();
        var (box, phase) = PhaseBox();
        foreach (var n in new[] { "a", "b", "c" }) phase.Add(Node(n, log));
        TreeUpdate.UpdateObject(box, 0.1f);
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, log); // not twice: TreeUpdate does not walk the phase's children again
    }

    [TestMethod]
    public void Phase_Reverse_StepsFromTheLastChild()
    {
        var log = new List<string>();
        var (box, phase) = PhaseBox(reverse: true);
        foreach (var n in new[] { "a", "b", "c" }) phase.Add(Node(n, log));
        TreeUpdate.UpdateObject(box, 0.1f);
        CollectionAssert.AreEqual(new[] { "c", "b", "a" }, log);
    }

    // A child added during the walk: stepped at the end of the same walk with VisitAppended (the list grew under the loop), only on the next tick without it. A reverse walk never sees it.
    [TestMethod]
    public void Phase_AppendedChild_IsVisitedOnlyWithVisitAppended()
    {
        foreach (var (visit, reverse, expectedFirstTick) in new[] { (true, false, "a,late"), (false, false, "a"), (false, true, "a") })
        {
            var log = new List<string>();
            var (box, phase) = PhaseBox(reverse, visit);
            var a = Node("a", log, out var probe);
            probe.Do = () =>
            {
                probe.Do = null;
                phase.Add(Node("late", log));
            };
            phase.Add(a);
            TreeUpdate.UpdateObject(box, 0.1f);
            Assert.AreEqual(expectedFirstTick, string.Join(",", log), $"visit {visit} reverse {reverse}");
            Assert.AreEqual(2, phase.Live().Count()); // it is in the phase at once, whether the walk stepped it or not
            log.Clear();
            TreeUpdate.UpdateObject(box, 0.1f);
            Assert.AreEqual(reverse ? "late,a" : "a,late", string.Join(",", log));
        }
    }

    // A child that dies is skipped at once (by the rest of the walk and by Live()) and leaves the phase when the walk ends.
    [TestMethod]
    public void Phase_DeadChild_IsSkippedAtOnce_AndRemovedAtTheEndOfTheWalk()
    {
        var log = new List<string>();
        var (box, phase) = PhaseBox();
        var a = Node("a", log, out var probeA);
        var b = Node("b", log);
        var c = Node("c", log);
        phase.Add(a);
        phase.Add(b);
        phase.Add(c);
        var seenByA = new List<string>();
        probeA.Do = () =>
        {
            b.Dead = true; // a kills b in its step
            seenByA.AddRange(phase.Live().Select(go => go.Get<Probe>()!.Name));
        };
        TreeUpdate.UpdateObject(box, 0.1f);
        CollectionAssert.AreEqual(new[] { "a", "c" }, log); // b is not stepped
        CollectionAssert.AreEqual(new[] { "a", "c" }, seenByA); // and a query in the same tick does not see it
        Assert.AreEqual(2, box.Children.Count); // physically gone after the walk
        Assert.IsNull(b.Parent);
    }

    // A query that walks Live() while the walk adds a child to the same phase must not throw (the add shows in the phase at once).
    [TestMethod]
    public void Phase_AddWhileWalkingLive_DoesNotThrow()
    {
        var log = new List<string>();
        var (_, phase) = PhaseBox();
        phase.Add(Node("a", log));
        phase.Add(Node("b", log));
        int seen = 0;
        foreach (var go in phase.Live())
        {
            seen++;
            if (seen == 1) phase.Add(Node("late", log));
        }
        Assert.AreEqual(3, seen); // the index walk also reaches the appended child
        Assert.AreEqual(3, phase.Live().Count());
    }

    // R2: Add(component) makes the child object, Live<T>() gives the components of the children that are not dead, in order.
    [TestMethod]
    public void Phase_LiveOfType_GivesTheComponentsOfTheLiveChildrenInOrder()
    {
        var log = new List<string>();
        var (_, phase) = PhaseBox();
        var a = phase.Add(new Probe("a", log));
        var b = phase.Add(new Probe("b", log));
        phase.Add(new MsRecorder());
        phase.Add(new Probe("c", log));
        b.Owner.Dead = true;
        CollectionAssert.AreEqual(new[] { "a", "c" }, phase.Live<Probe>().Select(p => p.Name).ToArray());
        Assert.AreEqual(1, phase.Live<MsRecorder>().Count());
        Assert.AreSame(a.Owner, phase.Owner.Children[0]);
    }

    // Remove outside a walk takes the child out at once (a list's Remove), and a query then does not see it.
    [TestMethod]
    public void Phase_Remove_OutsideAWalk_TakesTheChildOutAtOnce()
    {
        var log = new List<string>();
        var (box, phase) = PhaseBox();
        var a = phase.Add(new Probe("a", log));
        phase.Add(new Probe("b", log));
        phase.Remove(a);
        Assert.AreEqual(1, box.Children.Count);
        Assert.IsNull(a.Owner.Parent);
        Assert.IsTrue(a.Owner.Dead);
        CollectionAssert.AreEqual(new[] { "b" }, phase.Live<Probe>().Select(p => p.Name).ToArray());
    }

    // Remove during the walk only marks the child dead (the index walk must not shift): the rest of the walk skips it, and it leaves at the end.
    [TestMethod]
    public void Phase_Remove_DuringTheWalk_SkipsAtOnce_AndTakesTheChildOutAtTheEnd()
    {
        var log = new List<string>();
        var (box, phase) = PhaseBox();
        var a = phase.Add(new Probe("a", log));
        var b = phase.Add(new Probe("b", log));
        phase.Add(new Probe("c", log));
        int countInside = -1;
        a.Do = () =>
        {
            phase.Remove(b);
            countInside = box.Children.Count;
        };
        TreeUpdate.UpdateObject(box, 0.1f);
        CollectionAssert.AreEqual(new[] { "a", "c" }, log);
        Assert.AreEqual(3, countInside); // still there while the walk runs
        Assert.AreEqual(2, box.Children.Count);
        Assert.IsNull(b.Owner.Parent);
    }

    // Phases of one world are children of the root: they run in the order they were added, each walking its own children.
    [TestMethod]
    public void Phase_PhasesOfARoot_RunInTheOrderTheyWereAdded()
    {
        var log = new List<string>();
        var root = new GameObject();
        var (one, onePhase) = PhaseBox();
        var (two, twoPhase) = PhaseBox();
        root.AddChild(one);
        root.AddChild(two);
        onePhase.Add(Node("one-a", log));
        onePhase.Add(Node("one-b", log));
        twoPhase.Add(Node("two-a", log));
        TreeUpdate.UpdateObject(root, 0.1f);
        CollectionAssert.AreEqual(new[] { "one-a", "one-b", "two-a" }, log);
    }

    // The sub-children of a phase's child are still stepped (by UpdateObject on the child).
    [TestMethod]
    public void Phase_ChildWithChildren_StepsTheWholeSubtree()
    {
        var log = new List<string>();
        var (box, phase) = PhaseBox();
        var a = Node("a", log);
        a.AddChild(Node("a1", log));
        phase.Add(a);
        TreeUpdate.UpdateObject(box, 0.1f);
        CollectionAssert.AreEqual(new[] { "a", "a1" }, log);
    }

    [Skill(9_990_001, 210, Page = 3, Slot = 2)]
    public sealed class FakeSlot2 : SkillDef { }

    [Skill(9_990_002, 210, Page = 3, Slot = 1)]
    public sealed class FakeSlot1 : SkillDef { }

    [Skill(9_990_003, 210, Page = 3, Slot = 0, Hidden = true)]
    public sealed class FakeHidden : SkillDef { }

    [Skill(9_990_004, 999, Page = 0, Slot = 0)]
    public sealed class FakeOtherJob : SkillDef { }

    [Skill(9_990_001, 210, Page = 4, Slot = 0)]
    public sealed class FakeSameIdAsSlot2 : SkillDef { }

    [Skill(9_990_005, 210, Page = 3, Slot = 1)]
    public sealed class FakeSameSlotAsSlot1 : SkillDef { }

    public sealed class NoAttribute : SkillDef { }

    [TestMethod]
    public void SkillRegistry_From_BuildsTheTable_PagesInSlotOrder_HiddenOutOfPages()
    {
        var reg = SkillRegistry.From(new[] { typeof(FakeSlot2), typeof(FakeSlot1), typeof(FakeHidden), typeof(FakeOtherJob), typeof(NoAttribute) });
        Assert.AreEqual(4, reg.All.Count()); // the class with no [Skill] is not a skill
        CollectionAssert.AreEqual(new[] { 9_990_002, 9_990_001 }, reg.Page(210, 3)); // slot 1 then slot 2; the hidden slot 0 is not listed
        CollectionAssert.AreEqual(new[] { 9_990_004 }, reg.Page(999, 0));
        Assert.AreEqual(0, reg.Page(210, 0).Length);
        Assert.AreEqual(typeof(FakeHidden), reg.Find(9_990_003)!.GetType()); // a hidden skill is still in the table
        Assert.AreEqual(210, reg.Find(9_990_003)!.Info.Job);
        Assert.IsTrue(reg.Find(9_990_003)!.Info.Hidden);
        Assert.IsNull(reg.Find(1));
    }

    [TestMethod]
    public void SkillRegistry_From_TwoClassesWithOneId_Fails()
    {
        var ex = Assert.ThrowsException<InvalidDataException>(() => SkillRegistry.From(new[] { typeof(FakeSlot2), typeof(FakeSameIdAsSlot2) }));
        StringAssert.Contains(ex.Message, "9990001");
    }

    // The WZ skill ids the game knows: the WzSkillData constants. What the check on them proves is only that an id is one of these constants. It does not prove that the exported
    // assets/skill/wz/<id>.json exists (assets/ is not in git, the tests cannot read it); that is SkillValidator's job at the start of the client (GameAssets.cs), tested in SkillValidatorTests.
    private static readonly HashSet<int> WzIds = typeof(WzSkillData).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(int)).Select(f => (int)f.GetRawConstantValue()!).ToHashSet();

    // The checks the registry does not do itself, the start of the consistency tests that later tickets grow: the visible skills of one page have the slots 0, 1, 2, ... with no hole and no
    // repeat, a page is 0..4, and every id is one of the WzSkillData constants (see WzIds for what that proves). (An id twice fails when the registry is built.) The server, client and export attributes of later tickets add their own check here: each must have a [Skill] with the same id.
    private static List<string> Problems(SkillRegistry reg)
    {
        var problems = new List<string>();
        foreach (var g in reg.All.Where(d => !d.Info.Hidden).GroupBy(d => (d.Info.Job, d.Info.Page, d.Info.Slot)).Where(g => g.Count() > 1))
            problems.Add($"job {g.Key.Job} page {g.Key.Page} slot {g.Key.Slot} is used by {string.Join(", ", g.Select(d => d.GetType().Name))}");
        foreach (var g in reg.All.Where(d => !d.Info.Hidden).GroupBy(d => (d.Info.Job, d.Info.Page)))
        {
            var slots = g.Select(d => d.Info.Slot).OrderBy(x => x).ToList();
            if (!slots.SequenceEqual(Enumerable.Range(0, slots.Count)))
                problems.Add($"job {g.Key.Job} page {g.Key.Page}: the slots {string.Join(",", slots)} are not 0 to {slots.Count - 1}");
        }
        foreach (var d in reg.All.Where(d => !d.Info.Hidden && d.Info.Page is < 0 or > 4))
            problems.Add($"{d.GetType().Name} is on page {d.Info.Page}");
        foreach (var d in reg.All.Where(d => !WzIds.Contains(d.Info.Id)))
            problems.Add($"{d.GetType().Name} has id {d.Info.Id}, which is no WzSkillData constant");
        return problems;
    }

    [TestMethod]
    public void SkillConsistency_TheGameRegistry_HasNoProblems()
    {
        CollectionAssert.AreEqual(Array.Empty<string>(), Problems(SkillRegistry.Default));
    }

    // Elemental Weakness and Empirical Knowledge are in the table but on no page (the job does not list or own them).
    [TestMethod]
    public void SkillConsistency_TheGameRegistry_HiddenSkillsAreInTheTableButOnNoPage()
    {
        var reg = SkillRegistry.Default;
        foreach (int id in new[] { WzSkillData.ElementalWeakness, WzSkillData.EmpiricalKnowledge })
        {
            Assert.IsTrue(reg.Find(id)!.Info.Hidden);
            Assert.IsFalse(JobSkills.Has(StatTables.FirePoisonMage, id));
        }
    }

    // A page whose slots start at 1 (a hole at 0) is found; the real registry has none (the test above).
    [TestMethod]
    public void SkillConsistency_FindsAHoleInTheSlots()
    {
        var problems = Problems(SkillRegistry.From(new[] { typeof(FakeSlot1), typeof(FakeSlot2) }));
        Assert.AreEqual(1, problems.Count(p => p.Contains("the slots 1,2 are not 0 to 1")));
    }

    [TestMethod]
    public void SkillConsistency_FindsTwoSkillsInOneSlot_AndAnIdThatIsNoWzSkill()
    {
        var reg = SkillRegistry.From(new[] { typeof(FakeSlot1), typeof(FakeSameSlotAsSlot1), typeof(FakeSlot2) });
        var problems = Problems(reg);
        Assert.AreEqual(1, problems.Count(p => p.Contains("slot 1")));
        Assert.AreEqual(3, problems.Count(p => p.Contains("no WzSkillData constant"))); // the fake ids 9990001.. are none
    }
}
