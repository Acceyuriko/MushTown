using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

// R5 (T-20261129214137): the ExportSpec of a skill and the checks of SkillValidator (the start check of the client, which used to be 18 ifs in Menu.cs), and the consistency of the exporter classes.
// assets/ is not in git, so the exported json here is built from the spec itself (Complete): the checks are the same ones the client runs on the real files.
[TestClass]
public class SkillValidatorTests
{
    private static WzArt Art(int frames = WzSkillData.MeteorImpactFrame + 1) => new()
    {
        Frames = Enumerable.Range(0, frames).Select(i => $"f{i}.png").ToList(),
        Origins = Enumerable.Range(0, frames).Select(_ => new[] { 0, 0 }).ToArray(),
        Delays = Enumerable.Repeat(100, frames).ToArray(),
    };

    // The art keys a spec names (Art[key]) and what else its json must have.
    private static IEnumerable<string> ArtKeys(ExportSpec spec) => spec.Early.Concat(spec.Late).SelectMany(p => p switch
    {
        LayerPart l => new[] { l.Key },
        ListPart l => new[] { l.Key },
        ListGroupPart g => Enumerable.Range(0, g.Count).Select(i => g.Name + i),
        _ => Array.Empty<string>(),
    }).Concat(spec.RequiredArt);

    private static void Fill(WzSkillData wz, ExportSpec spec)
    {
        foreach (string key in ArtKeys(spec)) wz.Art[key] = Art();
        foreach (var p in spec.Early.Concat(spec.Late))
        {
            if (p is VectorPart v) wz.Vectors[v.Key] = new[] { 0, 0 };
            if (p is InfoPart i) wz.Info[i.Key] = "1";
        }
        foreach (string key in spec.RequiredInfo) wz.Info[key] = "1";
        foreach (string key in spec.RequiredVectors) wz.Vectors[key] = new[] { 0, 0 };
    }

    // A json that has everything the skill's spec and Validate ask for (no damage line: a skill whose cast art depends on the WZ damage is tested apart).
    private static void Script(WzSkillData wz, int steps)
    {
        for (int i = 0; i < steps; i++) wz.Script.Add(new ActionStep { Action = Net.Actions[0], DelayMs = 100 });
    }

    private static WzSkillData Complete(SkillDef def)
    {
        var spec = def.Export;
        var wz = new WzSkillData { SkillId = def.Info.Id, Kind = spec.RequiredKind ?? WzSkillData.KindPassive };
        if (spec.Cast == CastArt.Always || spec.RequiredKind == WzSkillData.KindBuff)
        {
            wz.CastFrames.Add("cast.png");
            wz.Art["effect"] = Art(1);
        }
        if (spec.RequiresBall || spec.SpecialGroups > 0) wz.BallFrames.Add("ball.png");
        if (spec.RequiresBall) wz.SpecialFrames.Add("special.png");
        if (spec.HasActionScript) Script(wz, def.Info.Id == WzSkillData.RopeLift ? 3 : 1); // Rope Lift's Validate asks for its three steps
        wz.HitFrames.AddRange(Art().Frames);
        wz.Art["hit"] = Art(); // Ignite's Validate asks for it
        Fill(wz, spec);
        foreach (var (childId, childSpec) in spec.Children)
        {
            var child = new WzSkillData { SkillId = childId };
            if (childSpec.HasActionScript) Script(child, 1);
            Fill(child, childSpec);
            wz.Children.Add(child);
        }
        return wz;
    }

    private static string Fails(Action check) => Assert.ThrowsException<InvalidDataException>(check).Message;

    [TestMethod]
    public void EverySkillOfTheRegistry_CompleteJson_Passes()
    {
        foreach (var def in SkillRegistry.Default.All)
            SkillValidator.Check(Complete(def), def);
    }

    // Taking away any art the spec names fails with a message that names the skill and tells to rerun the export.
    [TestMethod]
    public void EverySkillOfTheRegistry_MissingNamedArt_Fails()
    {
        int checkedKeys = 0;
        foreach (var def in SkillRegistry.Default.All)
            foreach (string key in ArtKeys(def.Export).Distinct())
            {
                var wz = Complete(def);
                wz.Art.Remove(key);
                string message = Fails(() => SkillValidator.Check(wz, def));
                StringAssert.Contains(message, def.Info.Id.ToString(), $"{def.GetType().Name} without {key}");
                StringAssert.Contains(message, "run the exporter (export)");
                checkedKeys++;
            }
        Assert.IsTrue(checkedKeys > 50, $"{checkedKeys} art keys checked");
    }

    // An art with an origin or a delay missing for a frame is as bad as none.
    [TestMethod]
    public void EverySkillOfTheRegistry_IncompleteNamedArt_Fails()
    {
        foreach (var def in SkillRegistry.Default.All)
            foreach (string key in ArtKeys(def.Export).Distinct())
            {
                var short1 = Complete(def);
                short1.Art[key].Origins = short1.Art[key].Origins[1..];
                Fails(() => SkillValidator.Check(short1, def));
                var short2 = Complete(def);
                short2.Art[key].Delays = short2.Art[key].Delays[1..];
                Fails(() => SkillValidator.Check(short2, def));
                var empty = Complete(def);
                empty.Art[key] = new WzArt();
                Fails(() => SkillValidator.Check(empty, def));
            }
    }

    [TestMethod]
    public void EverySkillOfTheRegistry_MissingVectorInfoOrChild_Fails()
    {
        foreach (var def in SkillRegistry.Default.All)
        {
            var spec = def.Export;
            foreach (var p in spec.Early.Concat(spec.Late))
            {
                var wz = Complete(def);
                if (p is VectorPart v) wz.Vectors.Remove(v.Key);
                else if (p is InfoPart i) wz.Info.Remove(i.Key);
                else continue;
                Fails(() => SkillValidator.Check(wz, def));
            }
            foreach (string key in spec.RequiredInfo)
            {
                var wz = Complete(def);
                wz.Info.Remove(key);
                Fails(() => SkillValidator.Check(wz, def));
            }
            foreach (string key in spec.RequiredVectors)
            {
                var wz = Complete(def);
                wz.Vectors.Remove(key);
                Fails(() => SkillValidator.Check(wz, def));
            }
            foreach (var (childId, childSpec) in spec.Children)
            {
                var noChild = Complete(def);
                noChild.Children.Clear();
                StringAssert.Contains(Fails(() => SkillValidator.Check(noChild, def)), $"child {childId}");
                foreach (string key in ArtKeys(childSpec).Distinct())
                {
                    var noArt = Complete(def);
                    noArt.Children.Single(c => c.SkillId == childId).Art.Remove(key); // a skill may have two children (Poison Chain)
                    Fails(() => SkillValidator.Check(noArt, def));
                }
            }
        }
    }

    // The two children the main files declare (they had no main file before).
    [TestMethod]
    public void Children_ManaWaveHasTheSlowFall_CreepingToxinHasTheBlast()
    {
        var reg = SkillRegistry.Default;
        CollectionAssert.AreEqual(new[] { WzSkillData.ManaWaveFloat }, reg.Find(WzSkillData.ManaWave)!.Export.Children.Select(c => c.Id).ToArray());
        CollectionAssert.AreEqual(new[] { WzSkillData.CreepingToxinBlast }, reg.Find(WzSkillData.CreepingToxin)!.Export.Children.Select(c => c.Id).ToArray());
        Assert.AreEqual(6, ArtKeys(reg.Find(WzSkillData.ManaWave)!.Export.Children[0].Spec).Count()); // special0..2, specialAffected0..2
    }

    // Meteor Shower: Validate asks for the frames up to the big explosion in every meteor.
    [TestMethod]
    public void MeteorShower_MeteorWithTooFewFrames_Fails()
    {
        var def = SkillRegistry.Default.Find(WzSkillData.MeteorShower)!;
        var wz = Complete(def);
        wz.Art["tile3"] = Art(WzSkillData.MeteorImpactFrame);
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, def)), "tile3");
    }

    [TestMethod]
    public void Ignite_WithoutTheHitArt_Fails()
    {
        var def = SkillRegistry.Default.Find(WzSkillData.Ignite)!;
        var wz = Complete(def);
        wz.Art["hit"].Origins = Array.Empty<int[]>();
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, def)), "fire wall hit art");
        wz = Complete(def);
        wz.HitFrames.Clear();
        Fails(() => SkillValidator.Check(wz, def));
    }

    // The default spec: a damage skill has its cast and its hit art, and the origins of its cast effect; a skill with no damage line needs none.
    [TestMethod]
    public void DamageSkill_NeedsCastHitAndEffectOrigins_UnlessItsSpecSaysNo()
    {
        var wz = new WzSkillData { SkillId = 1, Kind = WzSkillData.KindActive };
        wz.Common["damage"] = new[] { 100.0 };
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, null)), "no effect or hit art");
        wz.CastFrames.Add("c.png");
        Fails(() => SkillValidator.Check(wz, null));
        wz.HitFrames.Add("h.png");
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, null)), "effect origins");
        wz.Art["effect"] = Art(1);
        SkillValidator.Check(wz, null);
        wz.Art["effect"] = Art(2);
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, null)), "effect origins"); // one origin for each cast frame
        var passive = new WzSkillData { SkillId = 2, Kind = WzSkillData.KindPassive };
        SkillValidator.Check(passive, null);
        var noCast = SkillRegistry.Default.Find(WzSkillData.Ignite)!; // CastNever: a damage line, no cast art
        var ignite = Complete(noCast);
        ignite.Common["damage"] = new[] { 100.0 };
        SkillValidator.Check(ignite, noCast);
    }

    // A skill with cast art although it has no damage line (Teleport, Mana Wave, Elemental Adaptation) needs the effect art, with one origin for each cast frame.
    [TestMethod]
    public void CastAlwaysSkills_EffectOriginsMustMatchCastFrames()
    {
        foreach (int id in new[] { WzSkillData.Teleport, WzSkillData.ManaWave, WzSkillData.ElementalAdaptation })
        {
            var def = SkillRegistry.Default.Find(id)!;
            Assert.AreEqual(CastArt.Always, def.Export.Cast);
            var ok = Complete(def);
            SkillValidator.Check(ok, def);
            var moreFrames = Complete(def);
            moreFrames.CastFrames.Add("more.png");
            StringAssert.Contains(Fails(() => SkillValidator.Check(moreFrames, def)), "effect origins");
            var moreOrigins = Complete(def);
            moreOrigins.Art["effect"] = Art(2);
            StringAssert.Contains(Fails(() => SkillValidator.Check(moreOrigins, def)), "effect origins");
            var noEffect = Complete(def);
            noEffect.Art.Remove("effect");
            StringAssert.Contains(Fails(() => SkillValidator.Check(noEffect, def)), "effect origins");
        }
    }

    [TestMethod]
    public void BallSkill_HasBothBallAndSpecial_AndASkillWithNoBallHasNeither()
    {
        var wz = new WzSkillData { SkillId = 1, Kind = WzSkillData.KindPassive };
        SkillValidator.Check(wz, null);
        wz.BallFrames.Add("b.png");
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, null)), "ball but has no ball or special art");
        wz.SpecialFrames.Add("s.png");
        SkillValidator.Check(wz, null);
        var energyBolt = SkillRegistry.Default.Find(WzSkillData.EnergyBolt)!;
        var bolt = Complete(energyBolt);
        bolt.SpecialFrames.Clear();
        StringAssert.Contains(Fails(() => SkillValidator.Check(bolt, energyBolt)), "no ball or special art");
    }

    [TestMethod]
    public void Check_ActionScriptAndKindRules()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.Meditation, Kind = WzSkillData.KindBuff };
        StringAssert.Contains(Fails(() => SkillValidator.Check(wz, null)), "is not a passive");
        var script = new WzSkillData { SkillId = WzSkillData.PoisonBreath, Kind = WzSkillData.KindActive };
        StringAssert.Contains(Fails(() => SkillValidator.Check(script, null)), "no action script");
        script.Script.Add(new ActionStep { Action = "no such action", DelayMs = 100 });
        StringAssert.Contains(Fails(() => SkillValidator.Check(script, null)), "unknown action");
        var adaptation = SkillRegistry.Default.Find(WzSkillData.ElementalAdaptation)!;
        var buff = Complete(adaptation);
        buff.Kind = WzSkillData.KindActive;
        StringAssert.Contains(Fails(() => SkillValidator.Check(buff, adaptation)), "is not of kind");
    }

    // The registry decides which json must exist: a page skill or a hidden one with no json fails, and so does a json that fails its own check.
    [TestMethod]
    public void CheckAll_TheGameRegistry_EveryJsonMustExist()
    {
        var reg = SkillRegistry.Default;
        var all = reg.All.ToDictionary(d => d.Info.Id, Complete);
        SkillValidator.CheckAll(reg, all);
        foreach (var def in reg.All)
        {
            var without = new Dictionary<int, WzSkillData>(all);
            without.Remove(def.Info.Id);
            string message = Fails(() => SkillValidator.CheckAll(reg, without));
            StringAssert.Contains(message, $"skill {def.Info.Id} has no exported wz def");
        }
        var broken = new Dictionary<int, WzSkillData>(all);
        broken[WzSkillData.PoisonMist].Art.Remove("tile4");
        StringAssert.Contains(Fails(() => SkillValidator.CheckAll(reg, broken)), "tile4");
    }

    // A json no skill class owns (an old export left it) is checked by the default spec.
    [TestMethod]
    public void CheckAll_AJsonWithNoSkillClass_IsCheckedByTheDefaultSpec()
    {
        var reg = SkillRegistry.Default;
        var all = reg.All.ToDictionary(d => d.Info.Id, Complete);
        var stray = new WzSkillData { SkillId = 7, Kind = WzSkillData.KindActive };
        stray.Common["damage"] = new[] { 1.0 };
        all[7] = stray;
        Fails(() => SkillValidator.CheckAll(reg, all));
    }

    // The exporter classes: each must belong to a skill (a skill id that changed in a main file but not here is caught).
    [TestMethod]
    public void ExportSkillClasses_EachHasASkillClass()
    {
        var reg = SkillRegistry.Default;
        var ids = SkillExporters.Ids.ToList();
        Assert.IsTrue(ids.Count > 0);
        foreach (int id in ids)
            Assert.IsNotNull(reg.Find(id), $"[ExportSkill({id})] has no [Skill] class");
    }
}
