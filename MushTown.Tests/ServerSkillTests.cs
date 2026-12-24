using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// R6 (T-20261129214139): the server skill table (ServerSkills), the fixed order of the hit listeners, and the Traits of the skills against the art their spec exports.
[TestClass]
public class ServerSkillTests
{
    [ServerSkill(9990001)]
    private sealed class FakeLate : SkillBehavior, IHitListener
    {
        public HitStage Stage => HitStage.Resolved;
        public int Order => 20;
        public void OnHit(HitContext h) { }
    }

    [ServerSkill(9990002)]
    private sealed class FakeEarly : SkillBehavior, IHitListener
    {
        public HitStage Stage => HitStage.Resolved;
        public int Order => 5;
        public void OnHit(HitContext h) { }
    }

    [ServerSkill(9990003)]
    private sealed class FakeJudged : SkillBehavior, IHitListener
    {
        public HitStage Stage => HitStage.Judged;
        public int Order => 1;
        public void OnHit(HitContext h) { }
    }

    [ServerSkill(9990004)]
    private sealed class FakeSameOrderAsLate : SkillBehavior, IHitListener
    {
        public HitStage Stage => HitStage.Resolved;
        public int Order => 20;
        public void OnHit(HitContext h) { }
    }

    [ServerSkill(9990001)]
    private sealed class FakeSameId : SkillBehavior
    {
    }

    // Every [ServerSkill] has a [Skill] with the same id (the rule of the registry's consistency tests).
    [TestMethod]
    public void ServerSkills_EveryServerSkillHasASkillClass()
    {
        CollectionAssert.AreEqual(Array.Empty<int>(), ServerSkills.Default.Ids.Where(id => SkillRegistry.Default.Find(id) == null).ToArray());
    }

    // The listeners run by stage, then by Order, whatever order the classes are found in.
    [TestMethod]
    public void ServerSkills_ListenersAreSortedByOrder_AndKeptApartByStage()
    {
        var table = ServerSkills.From(new[] { typeof(FakeLate), typeof(FakeJudged), typeof(FakeEarly) });
        CollectionAssert.AreEqual(new[] { typeof(FakeEarly), typeof(FakeLate) }, table.Listeners(HitStage.Resolved).Select(l => l.GetType()).ToArray());
        CollectionAssert.AreEqual(new[] { typeof(FakeJudged) }, table.Listeners(HitStage.Judged).Select(l => l.GetType()).ToArray());
    }

    // The order the code has always had: Ignite's roll, then Meteor Shower's passive (Resolved, in every WZ hit), then Creeping Toxin's pool blast (Judged, after the box was judged).
    [TestMethod]
    public void ServerSkills_TheGameListeners_AreIgniteMeteorThenToxin()
    {
        CollectionAssert.AreEqual(new[] { typeof(IgniteServer), typeof(MeteorPassiveServer) }, ServerSkills.Default.Listeners(HitStage.Resolved).Select(l => l.GetType()).ToArray());
        CollectionAssert.AreEqual(new[] { typeof(CreepingToxinServer) }, ServerSkills.Default.Listeners(HitStage.Judged).Select(l => l.GetType()).ToArray());
    }

    [TestMethod]
    public void ServerSkills_TwoListenersWithOneOrderInOneStage_FailAtBuild()
    {
        var e = Assert.ThrowsException<InvalidDataException>(() => ServerSkills.From(new[] { typeof(FakeLate), typeof(FakeSameOrderAsLate) }));
        StringAssert.Contains(e.Message, "same order 20");
    }

    [TestMethod]
    public void ServerSkills_TwoClassesWithOneId_FailAtBuild()
    {
        var e = Assert.ThrowsException<InvalidDataException>(() => ServerSkills.From(new[] { typeof(FakeLate), typeof(FakeSameId) }));
        StringAssert.Contains(e.Message, "9990001");
    }

    // What the traits of the four skills are (the old id sets: GroundZones { Poison Mist }, Summons { Creeping Toxin }, IsIfrit, and the three !IsIfrit as NoHitTriggers).
    [TestMethod]
    public void Traits_OfTheFourSkills()
    {
        var reg = SkillRegistry.Default;
        Assert.AreEqual(SkillTraits.GroundZone | SkillTraits.Detonable, reg.Find(WzSkillData.PoisonMist)!.Traits); // Detonable: Mist Eruption may blow it up (A2)
        Assert.AreEqual(SkillTraits.PoolTotem | SkillTraits.SummonDamage, reg.Find(WzSkillData.CreepingToxin)!.Traits);
        Assert.AreEqual(SkillTraits.AttackSummon | SkillTraits.NoHitTriggers | SkillTraits.SummonDamage, reg.Find(WzSkillData.Ifrit)!.Traits);
        Assert.AreEqual(SkillTraits.None, reg.Find(WzSkillData.Ignite)!.Traits);
    }

    // R7: Meteor Shower judges the whole map (it was an id check in WzHits), Teleport Mastery is a passive judged like an active (it was an id check in IsWzDamage).
    [TestMethod]
    public void Traits_OfMeteorShowerAndTeleportMastery()
    {
        var reg = SkillRegistry.Default;
        Assert.AreEqual(SkillTraits.WholeMap, reg.Find(WzSkillData.MeteorShower)!.Traits);
        Assert.AreEqual(SkillTraits.JudgedLikeActive, reg.Find(WzSkillData.TeleportMastery)!.Traits);
    }

    // R7: the nodes a cast loads for the tick loop come from the skills (they were three lines in SkillStrike): Ignite's and the meteor's when the Build has them, Poison Mist's for Flame Haze only.
    [TestMethod]
    public void Needs_AreTheSkillsOwn()
    {
        var none = new Build();
        CollectionAssert.AreEquivalent(Array.Empty<int>(), ServerSkills.Default.Needs(none, WzSkillData.PoisonBreath).ToArray());
        CollectionAssert.AreEquivalent(new[] { WzSkillData.PoisonMist }, ServerSkills.Default.Needs(none, WzSkillData.FlameHaze).ToArray());
        CollectionAssert.AreEquivalent(new[] { WzSkillData.Ignite, WzSkillData.MeteorPassive }, ServerSkills.Default.Needs(none.WithPassive(MushTown.Skills.Ignite.Prop, 50).WithPassive(MeteorPassive.Prop, 60), WzSkillData.PoisonBreath).ToArray());
        CollectionAssert.AreEquivalent(new[] { WzSkillData.Ignite, WzSkillData.PoisonMist }, ServerSkills.Default.Needs(none.WithPassive(MushTown.Skills.Ignite.Prop, 50), WzSkillData.FlameHaze).ToArray());
    }

    // R7 Modifies: Mist Eruption is the one skill that changes Poison Mist's cast, and MakeDot takes its percent when the caster learned it (WZ 300 against Poison Mist's own 240); another skill's DoT is not changed.
    [TestMethod]
    public void Modifies_MistEruptionChangesPoisonMistsDotPercent_AndNothingElse()
    {
        CollectionAssert.AreEqual(new[] { typeof(MistEruptionServer) }, ServerSkills.Default.Modifiers(WzSkillData.PoisonMist).Select(m => m.GetType()).ToArray());
        Assert.AreEqual(0, ServerSkills.Default.Modifiers(WzSkillData.PoisonBreath).Count());
        var learned = new Build().WithPassive(MistEruption.PoisonMistDot, 300);
        Assert.AreEqual(240, MobWorld.MakeDot(DotSkill(WzSkillData.PoisonMist), AttackElement.Poison, new Build(), new Random(1), 7, 0, 0, 0)!.Pct);
        Assert.AreEqual(300, MobWorld.MakeDot(DotSkill(WzSkillData.PoisonMist), AttackElement.Poison, learned, new Random(1), 7, 0, 0, 0)!.Pct);
        Assert.AreEqual(240, MobWorld.MakeDot(DotSkill(WzSkillData.PoisonBreath), AttackElement.Poison, learned, new Random(1), 7, 0, 0, 0)!.Pct);
    }

    private static WzSkillData DotSkill(int id)
    {
        var wz = new WzSkillData { SkillId = id, MaxLevel = 20 };
        wz.Common["dot"] = SkillFormula.Levels("240", 20);
        wz.Common["dotInterval"] = SkillFormula.Levels("1", 20);
        wz.Common["dotTime"] = SkillFormula.Levels("6", 20);
        return wz;
    }

    // The art the code reads without a check (an indexer: a missing key is a KeyNotFoundException at run time, not at the start). A skill of the trait must have its spec export all of it.
    // GroundZone: GroundZoneFx lays the puffs tile0..tile8. PoolTotem: SummonFx reads summoned, stand and die, GroundZoneFx the pool tiles, the pool blast the blast art. AttackSummon: SummonFx reads
    // summoned, stand and die, the server reads attack1 (and the attack box lt, rb and the info attackAfter, createDelay); move is what makes a summon follow its owner (WzSkillData.Follows).
    private static (string[] Art, string[] Vectors, string[] Info) RuntimeReads(SkillTraits trait) => trait switch
    {
        SkillTraits.GroundZone => (Enumerable.Range(0, WzSkillData.ZoneTiles).Select(WzSkillData.GroundTile).ToArray(), Array.Empty<string>(), Array.Empty<string>()),
        SkillTraits.PoolTotem => (new[] { "summoned", "stand", "die", "blast" }.Concat(
            from k in Enumerable.Range(0, WzSkillData.ToxinTileKinds)
            from phase in WzSkillData.ToxinPhases
            from layer in Enumerable.Range(0, WzSkillData.ToxinLayers)
            select WzSkillData.ToxinTile(k, phase, layer)).ToArray(), Array.Empty<string>(), Array.Empty<string>()),
        SkillTraits.AttackSummon => (new[] { "summoned", "stand", "move", "attack1", "die" }, new[] { "lt", "rb" }, new[] { "attackAfter", "createDelay" }),
        _ => throw new ArgumentException(trait.ToString()),
    };

    // What the spec of a skill saves, by kind: the art keys, the vectors and the info keys.
    private static (HashSet<string> Art, HashSet<string> Vectors, HashSet<string> Info) Saved(ExportSpec spec)
    {
        var art = new HashSet<string>(spec.RequiredArt);
        var vectors = new HashSet<string>(spec.RequiredVectors);
        var info = new HashSet<string>(spec.RequiredInfo);
        foreach (var part in spec.Early.Concat(spec.Late))
            switch (part)
            {
                case LayerPart l: art.Add(l.Key); break;
                case ListPart l: art.Add(l.Key); break;
                case ListGroupPart g: for (int i = 0; i < g.Count; i++) art.Add(g.Name + i); break;
                case VectorPart v: vectors.Add(v.Key); break;
                case InfoPart n: info.Add(n.Key); break;
            }
        return (art, vectors, info);
    }

    // The problems of one skill: every trait it has must be backed by the art, vectors and info that the code of the trait reads.
    private static List<string> TraitProblems(SkillDef def)
    {
        var problems = new List<string>();
        var saved = Saved(def.Export);
        foreach (var trait in new[] { SkillTraits.GroundZone, SkillTraits.PoolTotem, SkillTraits.AttackSummon }.Where(t => def.Traits.HasFlag(t)))
        {
            var (art, vectors, info) = RuntimeReads(trait);
            problems.AddRange(art.Where(k => !saved.Art.Contains(k)).Select(k => $"{def.GetType().Name} ({trait}): art {k} is not in its spec"));
            problems.AddRange(vectors.Where(k => !saved.Vectors.Contains(k)).Select(k => $"{def.GetType().Name} ({trait}): vector {k} is not in its spec"));
            problems.AddRange(info.Where(k => !saved.Info.Contains(k)).Select(k => $"{def.GetType().Name} ({trait}): info {k} is not in its spec"));
        }
        return problems;
    }

    private sealed class FakeZoneMissingATile : SkillDef
    {
        public override SkillTraits Traits => SkillTraits.GroundZone;
        public override ExportSpec Export { get; } = new ExportSpec().Layer("tile/0", "tile0").Layer("tile/1", "tile1");
    }

    private sealed class FakeSummonMissingTheBox : SkillDef
    {
        public override SkillTraits Traits => SkillTraits.AttackSummon;
        public override ExportSpec Export { get; } = new ExportSpec().LateList("summon/summoned", "summoned").LateList("summon/stand", "stand").LateList("summon/move", "move")
            .LateList("summon/attack1", "attack1").LateList("summon/die", "die");
    }

    // Every skill of the registry that has a trait exports what the runtime reads for it: a start check that passes cannot be followed by a KeyNotFoundException in play.
    [TestMethod]
    public void Traits_EverySkillOfATrait_HasTheArtItsCodeReads()
    {
        var problems = SkillRegistry.Default.All.SelectMany(TraitProblems).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), problems);
    }

    // The check itself fails when a key is missing: a zone with two of nine tiles, a summon with no attack box and no times.
    [TestMethod]
    public void Traits_TheCheck_FindsMissingKeys()
    {
        var zone = TraitProblems(new FakeZoneMissingATile());
        Assert.AreEqual(WzSkillData.ZoneTiles - 2, zone.Count);
        Assert.IsTrue(zone.Contains("FakeZoneMissingATile (GroundZone): art tile8 is not in its spec"));
        var summon = TraitProblems(new FakeSummonMissingTheBox());
        CollectionAssert.AreEquivalent(new[]
        {
            "FakeSummonMissingTheBox (AttackSummon): vector lt is not in its spec",
            "FakeSummonMissingTheBox (AttackSummon): vector rb is not in its spec",
            "FakeSummonMissingTheBox (AttackSummon): info attackAfter is not in its spec",
            "FakeSummonMissingTheBox (AttackSummon): info createDelay is not in its spec",
        }, summon);
    }
}
