using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// Matrix boost nodes (T-20261201161942, B5): the six boost nodes (60 levels) give 14 2nd to 4th job skills final damage, DEF ignored, crit rate and more targets through the Build's passive block
// (BoostSkill, SkillBoost.Node: no skill id branch in the boosted skills). Shares the helpers of FirePoisonCombatTests.
public partial class FirePoisonCombatTests
{
    // The six nodes and the 14 boost skills as WZ writes them (Skill/40000.img 400004177 to 400004190 and VCore.img): node, boost skill, k of damR_5th (k*x), whether it has targetPlus_5th (else cr), its psdSkill.
    private static readonly (int Node, int Boost, int K, bool Targets, int[] Psd)[] Boosts =
    {
        (20020005, WzSkillData.FlameOrbBoost, 5, true, new[] { 2101004 }),
        (20020005, WzSkillData.PoisonBreathBoost, 5, true, new[] { 2101005 }),
        (20020002, WzSkillData.IgniteBoost, 4, false, new[] { 2101010, 2100010, 2141007, 2140008 }),
        (20020004, WzSkillData.ExplosionBoost, 3, true, new[] { 2111002 }),
        (20020004, WzSkillData.PoisonMistBoost, 3, false, new[] { 2111003, 2141004 }),
        (20020004, WzSkillData.TeleportMasteryBoost, 3, true, new[] { 2111007 }),
        (20020003, WzSkillData.CreepingToxinBoost, 3, true, new[] { 2111013, 2111014, 2141014, 2141015 }),
        (20020001, WzSkillData.FlameHazeBoost, 2, false, new[] { 2121011, 2141003 }),
        (20020001, WzSkillData.MistEruptionBoost, 2, true, new[] { 2121003, 2141005 }),
        (20020002, WzSkillData.IfritBoost, 2, false, new[] { 2121005, 2141009 }),
        (20020000, WzSkillData.FlameSweepBoost, 2, true, new[] { 2121006, 2141000, 2141001, 2141002 }),
        (20020003, WzSkillData.MeteorShowerBoost, 2, false, new[] { 2121007, 2120013, 2141012, 2140013 }),
        (20020002, WzSkillData.InfernoAuraBoost, 2, false, new[] { 2141006, 2121054 }),
        (20020003, WzSkillData.MegiddoFlameBoost, 2, false, new[] { 2121052, 2141010, 2141011, 2141016 }),
    };

    private static Dictionary<int, WzSkillData> BoostTable() => Boosts.ToDictionary(b => b.Boost, b =>
    {
        var data = new WzSkillData { SkillId = b.Boost, MaxLevel = 60, Kind = WzSkillData.KindPassive, Boost = true, PsdSkills = b.Psd.ToList() };
        data.Common["damR_5th"] = SkillFormula.Levels($"{b.K}*x", 60);
        data.Common[b.Targets ? "targetPlus_5th" : "cr"] = SkillFormula.Levels(b.Targets ? "log20(x)" : "log20(x)*5", 60);
        data.Common["ignoreMobpdpR"] = SkillFormula.Levels("log40(x)*20", 60);
        data.Common["bdR"] = SkillFormula.Levels("log70(x)*20", 60);
        return data;
    });

    // The six boost nodes in WZ order (the skills of a node are its connectSkill).
    private static VMatrixData BoostMatrix()
    {
        var data = new VMatrixData();
        foreach (var node in Boosts.Select(b => b.Node).Distinct().OrderBy(n => n))
            data.Nodes.Add(new VNode { Id = node, Kind = NodeKind.Boost, MaxLevel = 60, Skills = Boosts.Where(b => b.Node == node).Select(b => b.Boost).ToList() });
        return data;
    }

    // The numbers of the 14 boost skills at one level (the levels of the Build go through BoostSkill.Expand, the same function the judge calls).
    private static PassiveValues NodeNumbers(int level)
    {
        var chara = new CharaSlot();
        foreach (var node in BoostMatrix().Nodes) chara.NodeLevels[node.Id] = level;
        var table = BoostTable();
        var expanded = BoostSkill.Expand(Mage with { Passives = PassiveValues.From(BoostMatrix().BoostLevels(chara)) }, id => table[id]);
        return PassiveValues.From(expanded.Passives.Items.Where(i => i.Key.Name.StartsWith("node.")));
    }

    // A skill the game has (WZ psdSkill also names 6th job skills, 2141xxx, that no registry has: they get no number).
    private static bool InGame(int skill) => SkillRegistry.Default.Find(skill) != null;

    private static Build Noded(int skill, string field, int value, Build? build = null) => (build ?? Mage).WithPassive(SkillBoost.Node(skill, field), value);

    // Every boost node at 0, 19, 20, 39, 40 and 60: each skill of every psdSkill gets damR_5th = k*level (a final damage, and the same for its DoT ticks, but Flame Haze's: its WZ text says "Excluding Damage Over Time"),
    // the Lv. 20 row (one more target, or 5 crit rate points) from level 20 and the Lv. 40 row (20 DEF ignored) from level 40, and nothing else. Level 0 gives nothing.
    [TestMethod]
    public void BoostNodes_GiveEachSkillItsNumbers_AtLevels0_20_40_60()
    {
        foreach (int level in new[] { 0, 19, 20, 39, 40, 60 })
        {
            var expected = new List<(PassiveKey, int)>();
            foreach (var (_, boost, k, targets, psd) in Boosts)
                foreach (int skill in psd.Where(InGame))
                {
                    if (level == 0) continue;
                    expected.Add((SkillBoost.Node(skill, SkillBoost.DamRFinal), k * level));
                    if (boost != WzSkillData.FlameHazeBoost) expected.Add((SkillBoost.Node(skill, SkillBoost.DamRFinalDot), k * level));
                    if (level >= 20) expected.Add((SkillBoost.Node(skill, targets ? SkillBoost.TargetPlus : SkillBoost.Cr), targets ? 1 : 5));
                    if (level >= 40) expected.Add((SkillBoost.Node(skill, SkillBoost.IgnoreMobpdpR), 20));
                }
            var got = NodeNumbers(level);
            CollectionAssert.AreEqual(PassiveValues.From(expected).Items.ToArray(), got.Items.ToArray(), $"level {level}");
        }
    }

    // A psdSkill id that no registry has (a 6th job skill) gets no number at any level, and every node still has a skill of the game to boost.
    [TestMethod]
    public void BoostNodes_GiveNothingToASkillTheGameDoesNotHave()
    {
        var all = Boosts.SelectMany(b => b.Psd).ToList();
        Assert.IsTrue(all.Any(skill => !InGame(skill)), "the WZ names skills the game does not have");
        var got = NodeNumbers(60);
        foreach (int skill in all.Where(skill => !InGame(skill)))
            Assert.IsFalse(got.Items.Any(i => i.Key.Skill == skill), skill.ToString());
        foreach (var node in Boosts.Select(b => b.Node).Distinct())
            Assert.IsTrue(Boosts.Where(b => b.Node == node).SelectMany(b => b.Psd).Any(InGame), $"node {node}");
    }

    // The worst Build of a Fire/Poison mage is one frame of the net, at most two thirds of NetReader.MaxFrame, and the NetReader takes it: all 23 V skills (4 job nodes and 19 common nodes) at max level, taken
    // from VMatrixData.SkillLevels, the 14 boost skills at 60 (BoostLevels), the On switch of the two toggle skills (Mana Overload and Inferno Aura), and the job's own passive numbers. The unit test cannot read the exported skill files (assets are not in git), so the 20 own numbers
    // are 20 of 19 letters, more than a real export has: a real export (SkillPassives.For on all the WZ skills, measured again 2026-12-04 after the A5 skills) gives 969 bytes for the same Build, this test 1185 (the two On switches are 22 of them).
    [TestMethod]
    public void BoostNodes_WorstCaseBuild_FitsOneNetFrame()
    {
        var matrix = BoostMatrix();
        for (int i = 0; i < 23; i++)
            matrix.Nodes.Add(new VNode { Id = 30000 + i, Kind = i < 4 ? NodeKind.Job : NodeKind.Common, MaxLevel = 30, Skills = { 400001000 + i } });
        var chara = new CharaSlot();
        foreach (var node in matrix.Nodes) chara.NodeLevels[node.Id] = node.MaxLevel;
        var own = Enumerable.Range(0, 20).Select(i => (new PassiveKey(2100000 + i, "nineteen.letters.xx"), 1));
        var switches = new[] { (WzSkillData.OnKey(WzSkillData.ManaOverload), 1), (WzSkillData.OnKey(WzSkillData.InfernoAura), 1) }; // the two toggle skills are on
        var build = Mage with { Passives = PassiveValues.From(own.Concat(matrix.SkillLevels(chara)).Concat(matrix.BoostLevels(chara)).Concat(switches)) };
        Assert.AreEqual(23 + 14, build.Passives.Items.Count(i => i.Key.Name == "Level"));
        Assert.AreEqual(2, build.Passives.Items.Count(i => i.Key.Name == "On"));
        Assert.AreEqual(0, build.Passives.Items.Count(i => i.Key.Name.StartsWith("node.")), "the numbers of the nodes are not in the Build that is sent");
        var frame = Net.Encode(Net.Build, w => Net.WriteBuild(w, build));
        Assert.AreEqual(2048, NetReader.MaxFrame);
        Assert.IsTrue((frame.Length - 4) * 3 <= NetReader.MaxFrame * 2, $"{frame.Length - 4} bytes of {NetReader.MaxFrame}");
        var payload = new NetReader().Feed(frame, frame.Length).Single();
        Assert.AreEqual(build, Net.ReadBuild(new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1))));
    }

    // The Build of a character carries the level of each boost skill (the level of its node, under the key of a V skill's level) and a node at level 0 carries none: the numbers come from BoostSkill.Expand.
    [TestMethod]
    public void BoostLevels_AreTheNodeLevels_AndExpandMakesTheNumbers()
    {
        var chara = new CharaSlot();
        chara.NodeLevels[20020000] = 60;
        chara.NodeLevels[20020005] = 30;
        var build = Mage with { Passives = PassiveValues.From(BoostMatrix().BoostLevels(chara)) };
        Assert.AreEqual(60, build.Passive(WzSkillData.LevelKey(WzSkillData.FlameSweepBoost)));
        Assert.AreEqual(30, build.Passive(WzSkillData.LevelKey(WzSkillData.FlameOrbBoost)));
        Assert.AreEqual(30, build.Passive(WzSkillData.LevelKey(WzSkillData.PoisonBreathBoost)));
        Assert.AreEqual(0, build.Passive(WzSkillData.LevelKey(WzSkillData.IgniteBoost)));
        var table = BoostTable();
        var read = new List<int>();
        var expanded = BoostSkill.Expand(build, id => { read.Add(id); return table[id]; });
        CollectionAssert.AreEquivalent(new[] { WzSkillData.FlameSweepBoost, WzSkillData.FlameOrbBoost, WzSkillData.PoisonBreathBoost }, read, "the WZ of a boost skill with no level is not read");
        Assert.AreEqual(120, SkillBoost.GetNode(expanded, Sweep, SkillBoost.DamRFinal));
        Assert.AreEqual(150, SkillBoost.GetNode(expanded, Orb, SkillBoost.DamRFinal));
        Assert.AreEqual(1, SkillBoost.GetNode(expanded, Orb, SkillBoost.TargetPlus));
        Assert.AreEqual(0, SkillBoost.GetNode(expanded, Orb, SkillBoost.IgnoreMobpdpR), "level 30: the DEF step is at 40");
    }

    // The judge makes the numbers from the levels of the Build it is given: a cast of Flame Sweep with the level of its boost skill (60) is the cast with the numbers put in by hand (final damage 120), and
    // the WZ of the boost skill is read in the cast.
    [TestMethod]
    public void BoostLevel_InTheBuild_IsExpandedByTheJudge()
    {
        var level = Mage.WithPassive(WzSkillData.LevelKey(WzSkillData.FlameSweepBoost), 60);
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        assets.AddWzSkill(BoostTable()[WzSkillData.FlameSweepBoost]);
        var world = World(assets, Enumerable.Range(0, 12).Select(i => (100 + i, 100)).ToArray());
        var hits = world.SkillStrike(7, 0, 100, true, new Random(1), level, Sweep, 200);
        hits.AddRange(Ticks(world, 500));
        var cast = hits.Where(h => !h.Dot).ToList();
        Assert.AreEqual(9, cast.Select(h => h.Uid).Distinct().Count(), "mobCount 8 and the boost's one more target (level 60)");
        var plain = SweepRun(Mage);
        var byHand = SweepRun(Noded(Sweep, SkillBoost.IgnoreMobpdpR, 20, Noded(Sweep, SkillBoost.DamRFinal, 120, Noded(Sweep, SkillBoost.DamRFinalDot, 120)))); // level 60: final damage 120 and the DEF step of level 40
        long first = cast.Where(h => h.Uid == cast[0].Uid).Sum(h => h.Damage);
        Assert.AreEqual(byHand.cast, first, "the same hits as with the numbers put in by hand");
        Assert.IsTrue(Ratio(first, plain.cast) > 2.20, "final damage 2.20 and the DEF ignored");
    }

    // The levels are steps, not curves: 59 is the same as 40 for DEF (WZ writes log40(x)*20, 22.5 at 60 if read as a curve) and 60 gives the same one target as 20 (log20(60) = 1.37).
    [TestMethod]
    public void BoostNodes_TheMilestoneRowsAreSteps()
    {
        foreach (var (_, _, _, targets, psd) in Boosts)
            foreach (int skill in psd.Where(InGame))
            {
                string row = targets ? SkillBoost.TargetPlus : SkillBoost.Cr;
                Assert.AreEqual(0, NodeNumbers(19).Get(SkillBoost.Node(skill, row)));
                Assert.AreEqual(targets ? 1 : 5, NodeNumbers(60).Get(SkillBoost.Node(skill, row)));
                Assert.AreEqual(0, NodeNumbers(39).Get(SkillBoost.Node(skill, SkillBoost.IgnoreMobpdpR)));
                Assert.AreEqual(20, NodeNumbers(60).Get(SkillBoost.Node(skill, SkillBoost.IgnoreMobpdpR)));
            }
    }

    // A node at level 0 changes nothing: the six nodes at level 0 give no number at all, so the Build is the Build of a character without the nodes, and every number the 14 skills' psdSkill ids could read
    // (final damage of the hit and of the ticks, DEF ignored, crit rate, one more target) is 0. This is all it says: the code that reads the numbers adds 0 for a missing number (the other tests run it).
    [TestMethod]
    public void BoostNodesAtLevel0_ChangeNothing_ForTheFourteenSkills()
    {
        var table = BoostTable();
        Assert.AreEqual(0, Boosts.Sum(b => ((BoostSkill)SkillRegistry.Default.Find(b.Boost)!).NodeNumbers(table[b.Boost], 0).Count()), "a boost skill at level 0 gives no number");
        Assert.AreEqual(0, NodeNumbers(0).Items.Count);
        var build = Mage with { Passives = NodeNumbers(0) };
        foreach (var (_, _, _, _, psd) in Boosts)
            foreach (int skill in psd)
                foreach (string field in new[] { SkillBoost.DamRFinal, SkillBoost.DamRFinalDot, SkillBoost.IgnoreMobpdpR, SkillBoost.Cr, SkillBoost.TargetPlus })
                    Assert.AreEqual(0, SkillBoost.GetNode(build, skill, field), $"{skill} {field}");
    }

    // (damage, crit) of each hit.
    private static List<(long, bool)> Hits(List<MobWorld.Hit> hits) => hits.Select(h => (h.Damage, h.Crit)).ToList();

    // One cast of Flame Orb (2 segments, 6 mobs) on 8 mobs in a row; of Poison Breath (6 segments) on one mob.
    private static List<MobWorld.Hit> OrbHits(Build build, int mobs = 8)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(OrbData());
        var world = World(assets, Enumerable.Range(1, mobs).Select(i => (-10 * i, 100)).ToArray());
        return Cast(world, 7, 0, 100, false, new Random(1), build, Orb, 301);
    }

    private static List<MobWorld.Hit> BreathHits(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(BreathData());
        var world = World(assets, (100, 100));
        return Cast(world, 7, 0, 100, true, new Random(1), build, Breath, 180);
    }

    // The first hit of Ignite's wall (a direct hit of Ignite, flagged Dot: the client skips the flinch).
    private static MobWorld.Hit IgniteWallFirst(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(IgniteData());
        assets.AddWzSkill(BoltData(false, "f", attackDelayMs: 0));
        var world = World(assets, (50, 100));
        world.SkillStrike(7, 60, 100, true, new Random(1), build.WithPassive(MushTown.Skills.Ignite.Prop, 100), Bolt, 78);
        for (int ms = 100; ms <= 3000; ms += 100)
            foreach (var s in world.Tick(100, new()).Strikes.Where(s => s.hit.Dot && s.hit.Skill == Ignite))
                return s.hit;
        throw new AssertFailedException("no wall hit");
    }

    // The 14 skills of the six nodes are the 14 skills of the registry: each is a BoostSkill, hidden (no page), and the page V of the window ends with the ones whose node has a level, in id order.
    [TestMethod]
    public void BoostSkills_AreHidden_AndListedAtTheEndOfPageV_WhenTheirNodeHasALevel()
    {
        var table = BoostTable();
        foreach (var (_, boost, _, _, _) in Boosts)
        {
            Assert.IsTrue(SkillRegistry.Default.Find(boost) is BoostSkill { Info.Hidden: true }, boost.ToString());
            Assert.IsFalse(JobSkills.Pages(StatTables.FirePoisonMage).Any(page => page.Contains(boost)));
        }
        var vTable = new Dictionary<int, WzSkillData>(table);
        var matrix = BoostMatrix();
        var chara = new CharaSlot();
        int Level(WzSkillData wz) => matrix.BoostLevel(chara, wz.SkillId);
        Assert.AreEqual(0, JobSkills.Listed(StatTables.FirePoisonMage, 4, vTable, Level).Count(id => table.ContainsKey(id)), "no node has a level: no boost skill is listed");
        chara.NodeLevels[20020005] = 1;
        CollectionAssert.AreEqual(new[] { WzSkillData.FlameOrbBoost, WzSkillData.PoisonBreathBoost }, JobSkills.Listed(StatTables.FirePoisonMage, 4, vTable, Level).Where(id => table.ContainsKey(id)).ToArray());
        chara.NodeLevels[20020000] = 60;
        CollectionAssert.AreEqual(new[] { WzSkillData.FlameOrbBoost, WzSkillData.PoisonBreathBoost, WzSkillData.FlameSweepBoost }, JobSkills.Listed(StatTables.FirePoisonMage, 4, vTable, Level).Where(id => table.ContainsKey(id)).ToArray());
        Assert.AreEqual(60, matrix.BoostLevel(chara, WzSkillData.FlameSweepBoost));
        Assert.AreEqual(0, matrix.BoostLevel(chara, WzSkillData.IgniteBoost));
    }

    // The text of a boost skill is the template filled at the level of its node (the skill window and the node tip read the same function): level 0 has no effect row.
    [TestMethod]
    public void BoostText_IsFilledAtTheLevelOfTheNode()
    {
        var wz = BoostTable()[WzSkillData.FlameSweepBoost];
        wz.EffectTemplate = "Flame Sweep Final Damage: +#damR_5th%";
        CollectionAssert.AreEqual(new[] { "Flame Sweep Final Damage: +60%" }, SkillText.EffectAt(wz, 30));
        CollectionAssert.AreEqual(new[] { "Flame Sweep Final Damage: +120%" }, SkillText.EffectAt(wz, 60));
        Assert.AreEqual(0, SkillText.EffectAt(wz, 0).Count);
    }

    // damR_5th is a FINAL damage: its own factor. With 100% damage on the panel (a damage bucket of 2.00) 120 final damage makes the hit 2.20 times (the same number as a damage % would make 1.60 times);
    // without the panel damage % it is 2.20 too. The ticks of the DoT take it too.
    [TestMethod]
    public void BoostDamR_IsAFinalDamage_NotInTheDamageBucket()
    {
        var panel = Mage with { DmgPct = 100 };
        var plain = SweepRun(panel);
        var final = SweepRun(Noded(Sweep, SkillBoost.DamRFinal, 120, Noded(Sweep, SkillBoost.DamRFinalDot, 120, panel)));
        var inBucket = SweepRun(Boosted(Sweep, SkillBoost.DamR, 120, panel));
        Assert.AreEqual(2.20, Ratio(final.cast, plain.cast), 0.001);
        Assert.AreEqual(2.20, Ratio(final.tick, plain.tick), 0.001);
        Assert.AreEqual(1.60, Ratio(inBucket.cast, plain.cast), 0.001);
        Assert.AreEqual(2.20, Ratio(SweepRun(Noded(Sweep, SkillBoost.DamRFinal, 120)).cast, SweepRun(Mage).cast), 0.001);
    }

    // It stacks with the other final damage as a product, not a sum: Burning Magic's 20% final damage on the burn tick (DotFinalPct) times the boost's 100.
    [TestMethod]
    public void BoostDamR_IsMultipliedWithTheOtherFinalDamage()
    {
        var burning = Mage with { DotFinalPct = 20 };
        var plain = SweepRun(burning);
        var boosted = SweepRun(Noded(Sweep, SkillBoost.DamRFinalDot, 100, burning));
        Assert.AreEqual(2.0, Ratio(boosted.tick, plain.tick), 0.001);
    }

    // The number for the hit and the number for the ticks are two numbers: a boost that has only the first (Flame Haze's: "Excluding Damage Over Time") leaves the ticks as they were.
    [TestMethod]
    public void BoostDamR_OnlyForTheHit_LeavesTheTicksAlone()
    {
        var plain = SweepRun(Mage);
        var boosted = SweepRun(Noded(Sweep, SkillBoost.DamRFinal, 120));
        Assert.AreEqual(2.20, Ratio(boosted.cast, plain.cast), 0.001);
        Assert.AreEqual(plain.tick, boosted.tick);
    }

    // Poison Mist: the cast hit and the poison tick both take the final damage of its node (Poison Mist Boost: a DoT skill); another skill's number changes nothing.
    [TestMethod]
    public void BoostDamR_PoisonMist_HitAndTick()
    {
        var plain = MistRun(Mage);
        var boosted = MistRun(Noded(Mist, SkillBoost.DamRFinal, 60, Noded(Mist, SkillBoost.DamRFinalDot, 60)));
        Assert.AreEqual(1.60, Ratio(boosted.cast, plain.cast), 0.001);
        Assert.AreEqual(1.60, Ratio(boosted.tick, plain.tick), 0.001);
        Assert.AreEqual(plain, MistRun(Noded(Sweep, SkillBoost.DamRFinal, 60, Noded(Sweep, SkillBoost.DamRFinalDot, 60))));
    }

    // The node's DEF ignored is its own factor beside the skill's own ignoreMobpdpR, the hyper passives' and the build's (the user's rule, 2026-12-04: every DEF ignored multiplies): 20 and 20 make 36, not 40.
    [TestMethod]
    public void BoostIgnoreDefense_IsItsOwnFactor_BesideTheSkillsOwn_AndTheHyperPassives()
    {
        double Defense(double extra) => DamageChain.Prepare(Mage, 0.1, 200, extraIedPct: extra).DefenseMultiplier;
        var plain = SweepRun(Mage);
        Assert.AreEqual(Defense(20) / Defense(0), Ratio(SweepRun(Noded(Sweep, SkillBoost.IgnoreMobpdpR, 20)).cast, plain.cast), 0.001);
        Assert.AreEqual(Defense(20) / Defense(0), Ratio(SweepRun(Noded(Sweep, SkillBoost.IgnoreMobpdpR, 20)).tick, plain.tick), 0.001);
        var both = Noded(Sweep, SkillBoost.IgnoreMobpdpR, 20, Boosted(Sweep, SkillBoost.IgnoreMobpdpR, 20)); // 36 together (1 - 0.8 x 0.8): the two numbers do not share a key
        Assert.AreEqual(Defense(36) / Defense(0), Ratio(SweepRun(both).cast, plain.cast), 0.001);
        Assert.AreNotEqual(Defense(40) / Defense(0), Ratio(SweepRun(both).cast, plain.cast), 0.001, "not the sum");
        Assert.AreEqual(plain, SweepRun(Noded(Mist, SkillBoost.IgnoreMobpdpR, 20)));
    }

    // The crit rate points join the build's rate for this skill's hits only (a tick never crits): with 96% on the panel and 5 more every hit of the skill crits, and the skill without the node still misses sometimes.
    [TestMethod]
    public void BoostCr_AddsPointsToTheCritRate_OfThatSkillOnly()
    {
        Assert.AreEqual(5.0, DamageChain.Prepare(Mage with { CritPct = 0 }, 0.1, 200, extraCritPct: 5).CritPct);
        Assert.AreEqual(100.0, DamageChain.Prepare(Mage with { CritPct = 98 }, 0.1, 200, extraCritPct: 5).CritPct, "never over 100");
        var panel = Mage with { CritPct = 96 };
        Assert.IsTrue(SweepCrits(panel).Contains(false), "96%: some of 200 hits do not crit");
        Assert.IsFalse(SweepCrits(Noded(Sweep, SkillBoost.Cr, 5, panel)).Contains(false), "101% is 100%");
        Assert.IsTrue(SweepCrits(Noded(Mist, SkillBoost.Cr, 5, panel)).Contains(false), "another skill's crit rate changes nothing");
    }

    // The crit flag of each of 200 segments of one cast of a Flame Sweep with that many segments.
    private static List<bool> SweepCrits(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData(segments: 200));
        var world = World(assets, (100, 100));
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Sweep, 200);
        return Ticks(world, 500).Where(h => !h.Dot).Select(h => h.Crit).ToList();
    }

    // The mobs the generic cast hits (Flame Sweep: 8) and the one more of the node (targetPlus_5th 1): 12 mobs in the box, 8 are hit and with the node 9.
    [TestMethod]
    public void BoostTargetPlus_GenericCast_HitsOneMoreMob()
    {
        Assert.AreEqual(8, SweepHitMobs(Mage));
        Assert.AreEqual(9, SweepHitMobs(Noded(Sweep, SkillBoost.TargetPlus, 1)));
        Assert.AreEqual(8, SweepHitMobs(Noded(Mist, SkillBoost.TargetPlus, 1)));
    }

    private static int SweepHitMobs(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(FlameSweepData());
        var world = World(assets, Enumerable.Range(0, 12).Select(i => (100 + i, 100)).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Sweep, 200);
        return Ticks(world, 500).Where(h => !h.Dot).Select(h => h.Uid).Distinct().Count();
    }

    // Mist Eruption reads its own mob cap (12): 13 mobs in the mist, 12 are hit and with the node 13.
    [TestMethod]
    public void BoostTargetPlus_MistEruption_HitsOneMoreMob()
    {
        Assert.AreEqual(12, EruptionHitMobs(Mage));
        Assert.AreEqual(13, EruptionHitMobs(Noded(Eruption, SkillBoost.TargetPlus, 1)));
    }

    private static int EruptionHitMobs(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(MistData());
        assets.AddWzSkill(MistEruptionData());
        var world = World(assets, Enumerable.Range(0, 13).Select(_ => (100, 100)).ToArray());
        world.SkillStrike(7, 0, 100, true, new Random(1), build, Mist, 270);
        ZoneRun(world, 800);
        world.SkillStrike(7, 0, 100, true, new Random(2), build, Eruption, 125);
        return Ticks(world, 520).Where(h => h.Skill == Eruption && !h.Dot).Select(h => h.Uid).Distinct().Count();
    }

    // Creeping Toxin's blast reads its child's cap (10), the number is the one of the Build of the cast of the totem: 11 mobs at the middle pool, 10 are hit by the blast and with the node 11.
    [TestMethod]
    public void BoostTargetPlus_CreepingToxinBlast_HitsOneMoreMob()
    {
        Assert.AreEqual(10, ToxinHitMobs(Mage));
        Assert.AreEqual(11, ToxinHitMobs(Noded(Toxin, SkillBoost.TargetPlus, 1)));
    }

    private static int ToxinHitMobs(Build build)
    {
        using var assets = new TempAssets();
        assets.AddWzSkill(ToxinData());
        assets.AddWzSkill(FireData());
        var world = ToxinWorld(assets, Floor, Enumerable.Range(-5, 11).Select(i => (i, 100)).ToArray());
        world.SkillStrike(7, 0 - WzSkillData.ToxinFrontPx, 100, true, new MiddleRandom(), build with { CritPct = 0 }, Toxin, 200);
        world.TakeSummons();
        world.TakeZones();
        ZoneRun(world, 6500);
        var hits = world.SkillStrike(7, 0, 100, true, new MiddleRandom(), Mage with { CritPct = 0 }, Bolt, 78).Where(h => h.Skill == Toxin && !h.Dot).ToList();
        return hits.Select(h => h.Uid).Distinct().Count();
    }

    // Node 20020005 (Flame Orb and Poison Breath boost) through the pipeline: Flame Orb's two segments take the final damage (and the extra target when 7 mobs stand in the box and the cap is 6), Poison Breath's
    // hits take the final damage and its DEF ignored. Another skill's numbers change nothing.
    [TestMethod]
    public void BoostNode20020005_FlameOrbAndPoisonBreath_ThroughThePipeline()
    {
        var plain = OrbHits(Mage);
        Assert.AreEqual(12, plain.Count);
        var boosted = OrbHits(Noded(Orb, SkillBoost.DamRFinal, 120));
        Assert.AreEqual(2.20, Ratio(boosted.Sum(h => h.Damage), plain.Sum(h => h.Damage)), 0.001);
        Assert.AreEqual(14, OrbHits(Noded(Orb, SkillBoost.TargetPlus, 1)).Count, "7 mobs, 2 segments each");
        CollectionAssert.AreEqual(Hits(plain), Hits(OrbHits(Noded(Breath, SkillBoost.DamRFinal, 120))));
        var breath = BreathHits(Mage);
        Assert.AreEqual(2.20, Ratio(BreathHits(Noded(Breath, SkillBoost.DamRFinal, 120)).Where(h => !h.Dot).Sum(h => h.Damage), breath.Where(h => !h.Dot).Sum(h => h.Damage)), 0.001);
        Assert.IsTrue(BreathHits(Noded(Breath, SkillBoost.IgnoreMobpdpR, 20)).Where(h => !h.Dot).Sum(h => h.Damage) > breath.Where(h => !h.Dot).Sum(h => h.Damage));
        CollectionAssert.AreEqual(Hits(breath), Hits(BreathHits(Noded(Orb, SkillBoost.DamRFinal, 120))));
    }

    // Node 20020002 (Ignite, Ifrit and Inferno Aura boost) through the pipeline, for Ignite. Ignite's wall hits are direct hits (the user's rule, 2026-12-04): each takes the node's final damage of a hit (not the
    // number of a tick), the build's crit rate and the node's crit rate points, and can crit. The number of the ticks and the numbers of another skill change nothing.
    [TestMethod]
    public void BoostNode20020002_IgniteWall_IsADirectHit()
    {
        long plain = IgniteWallFirst(Mage).Damage;
        Assert.AreEqual(1.60, (double)IgniteWallFirst(Noded(Ignite, SkillBoost.DamRFinal, 60)).Damage / plain, 0.001);
        Assert.AreEqual(plain, IgniteWallFirst(Noded(Ignite, SkillBoost.DamRFinalDot, 60)).Damage, "the number of a tick does not reach a direct hit");
        Assert.AreEqual(plain, IgniteWallFirst(Noded(Sweep, SkillBoost.DamRFinal, 60)).Damage);
        Assert.IsFalse(IgniteWallFirst(Mage).Crit, "crit rate 0");
        Assert.IsTrue(IgniteWallFirst(Mage with { CritPct = 100 }).Crit, "the build's crit rate reaches the wall");
        Assert.IsTrue(IgniteWallFirst(Noded(Ignite, SkillBoost.Cr, 100)).Crit, "the node's crit rate points reach the wall");
        Assert.IsFalse(IgniteWallFirst(Noded(Sweep, SkillBoost.Cr, 100)).Crit, "the crit rate of another skill does not");
        Assert.IsTrue(IgniteWallFirst(Noded(Ignite, SkillBoost.Cr, 100)).Dot, "still flagged as a Dot hit");
    }

    // The DEF ignored of independent sources is the product of what each leaves: 30 and 20 make 1 - 0.7 x 0.8 = 44 (not 50), three sources 1 - 0.7 x 0.8 x 0.9 = 49.6, one source is itself, none is 0.
    [TestMethod]
    public void CombineIedPct_MultipliesTheSources()
    {
        Assert.AreEqual(44.0, DamageChain.CombineIedPct(30, 20), 1e-9);
        Assert.AreEqual(49.6, DamageChain.CombineIedPct(30, 20, 10), 1e-9);
        Assert.AreEqual(30.0, DamageChain.CombineIedPct(0, 30, 0, 0), 1e-9);
        Assert.AreEqual(0.0, DamageChain.CombineIedPct(0, 0), 1e-9);
    }

    // Through the pipeline: Mist Eruption's own 40 and the node's 20 are the hit of a skill that ignores 52 (1 - 0.6 x 0.8), never the sum 60.
    [TestMethod]
    public void BoostIgnoreDefense_WithTheSkillsOwnAndAHyperPassive_IsTheProduct()
    {
        long Total(WzSkillData? data, Build build) => EruptionRun(build, data).Sum(h => h.Damage);
        WzSkillData Own(string ied) { var d = MistEruptionData(); d.Common["ignoreMobpdpR"] = SkillFormula.Levels(ied, 30); return d; }
        Assert.AreEqual(Total(Own("52"), Mage), Total(null, Noded(Eruption, SkillBoost.IgnoreMobpdpR, 20)));
        Assert.AreNotEqual(Total(Own("60"), Mage), Total(null, Noded(Eruption, SkillBoost.IgnoreMobpdpR, 20)));
    }
}
