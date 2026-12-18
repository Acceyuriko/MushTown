using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// Ticket T-20261210111042: the Inner Ability words Cooldown Skip (StatKey.COOLDOWN_SKIP_PCT) and Abnormal Status Damage (StatKey.STATUS_DAMAGE_PCT) work in a fight.
[TestClass]
public class CooldownSkipTests
{
    private static WzSkillData Active(int id, int kind = WzSkillData.KindActive, bool v = false)
    {
        var skill = new WzSkillData { SkillId = id, Name = "Test", MaxLevel = 20, Kind = kind, VSkill = v };
        skill.Common["mpCon"] = SkillFormula.Levels("0", 20);
        skill.Common["cooltime"] = SkillFormula.Levels("10", 20);
        return skill;
    }

    private static float PayOnce(WzSkillData skill, int pct, Random rng)
    {
        var cd = new Dictionary<int, float>();
        Assert.IsTrue(new SkillCost().Pay(new CharaSlot { Level = 5, Mp = 10 }, skill, 1, cd, skip: new CooldownSkip(pct, rng)));
        return cd[skill.SkillId];
    }

    // The hyper skills are marked by hand: every Fire/Poison skill of page IV from slot 19 on (the hyper actives) that has a cooldown in its exported file must carry NoCooldownSkip,
    // so a new hyper skill that forgets it fails here. Needs the exported assets.
    [TestMethod]
    public void HyperActives_WithACooldown_AreNotSkipped()
    {
        int checkedCount = 0;
        foreach (var def in SkillRegistry.Default.All.Where(d => d.Info.Job == StatTables.FirePoisonMage && d.Info.Page == 3 && d.Info.Slot >= 19))
        {
            string file = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets", "skill", "wz", def.Info.Id + ".json"));
            if (!File.Exists(file)) { Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- export)"); return; }
            var wz = System.Text.Json.JsonSerializer.Deserialize<WzSkillData>(File.ReadAllText(file))!;
            if (!wz.Common.ContainsKey("cooltime")) continue;
            checkedCount++;
            Assert.IsTrue(def.Traits.HasFlag(SkillTraits.NoCooldownSkip), $"{def.Info.Id} has a cooldown and is a hyper skill");
        }
        Assert.IsTrue(checkedCount >= 2, "Epic Adventure and Megiddo Flame have a cooldown");
    }

    // 100% always skips (the cooldown is 0, so the skill is ready again), 0% never does and rolls no dice, no skip passed is the old behavior.
    [TestMethod]
    public void Pay_SkipHundred_AlwaysZero_SkipZero_Never()
    {
        var skill = Active(9000001);
        var rng = new Random(1);
        for (int i = 0; i < 100; i++) Assert.AreEqual(0f, PayOnce(skill, 100, rng));
        var same = new Random(1);
        for (int i = 0; i < 100; i++) same.NextDouble();
        Assert.AreEqual(same.NextDouble(), rng.NextDouble()); // one roll for each cast, no more
        var untouched = new Random(1);
        for (int i = 0; i < 100; i++) Assert.AreEqual(10_000f, PayOnce(skill, 0, untouched));
        Assert.AreEqual(new Random(1).NextDouble(), untouched.NextDouble()); // 0% rolls nothing
        var cd = new Dictionary<int, float>();
        Assert.IsTrue(new SkillCost().Pay(new CharaSlot { Level = 5, Mp = 10 }, skill, 1, cd));
        Assert.AreEqual(10_000f, cd[9000001]);
    }

    // A fixed seed: 30% skips about 3000 of 10000 casts (the dice are uniform; no cap on the percent).
    [TestMethod]
    public void Pay_SkipRatio_FollowsThePercent()
    {
        var skill = Active(9000001);
        foreach (int pct in new[] { 30, 50, 95 })
        {
            var rng = new Random(7);
            int skipped = Enumerable.Range(0, 10_000).Count(_ => PayOnce(skill, pct, rng) == 0f);
            Assert.IsTrue(Math.Abs(skipped - pct * 100) <= 200, $"{pct}%: {skipped}");
        }
    }

    // A skipped cast leaves Fighter.Cooldowns at 0: the next cast goes at once. A cast that is not skipped is refused until the cooldown runs.
    [TestMethod]
    public void Pay_Skipped_LeavesTheSkillReady()
    {
        var skill = Active(9000001);
        var cost = new SkillCost();
        var fighter = new Fighter();
        var chara = new CharaSlot { Level = 5, Mp = 10 };
        Assert.IsTrue(cost.Pay(chara, skill, 1, fighter.Cooldowns, skip: new CooldownSkip(100, new Random(1))));
        Assert.IsTrue(cost.Pay(chara, skill, 1, fighter.Cooldowns, skip: new CooldownSkip(100, new Random(1)))); // ready again
        Assert.IsTrue(cost.Pay(chara, skill, 1, fighter.Cooldowns));
        Assert.IsFalse(cost.Pay(chara, skill, 1, fighter.Cooldowns)); // not skipped: cooling
    }

    // Not skipped at all, whatever the chance: a V skill (5th job), the three hyper skills with a cooldown; a skill with no cooldown (a passive has none) spends no dice.
    [TestMethod]
    public void Pay_ExcludedSkills_AreNeverSkipped()
    {
        var rng = new Random(1);
        Assert.AreEqual(10_000f, PayOnce(Active(400021001, v: true), 100, rng));
        Assert.AreEqual(10_000f, PayOnce(Active(WzSkillData.MegiddoFlame), 100, rng));
        Assert.AreEqual(10_000f, PayOnce(Active(WzSkillData.EpicAdventure, WzSkillData.KindBuff), 100, rng));
        Assert.AreEqual(0f, SkillCost.Cooldown(Active(2100000, WzSkillData.KindPassive), 0, new CooldownSkip(100, rng)));
        Assert.AreEqual(new Random(1).NextDouble(), rng.NextDouble()); // none of them rolled
    }

    // Inferno Aura (a toggle, hyper) is not skipped; a 4th job toggle is. Elemental Adaptation's last layer starts its cooldown through the same function.
    [TestMethod]
    public void ToggleAndShield_UseTheSameJudge()
    {
        var chara = new CharaSlot { Level = 5, Mp = 1000 };
        var aura = new Fighter();
        Assert.IsTrue(aura.Toggle(chara, Active(WzSkillData.InfernoAura), 1, skip: new CooldownSkip(100, new Random(1))));
        Assert.AreEqual(10_000f, aura.Cooldowns[WzSkillData.InfernoAura]);
        var overload = new Fighter();
        Assert.IsTrue(overload.Toggle(chara, Active(9000002), 1, skip: new CooldownSkip(100, new Random(1))));
        Assert.AreEqual(0f, overload.Cooldowns[9000002]);

        var wz = Active(WzSkillData.ElementalAdaptation, WzSkillData.KindBuff);
        wz.Common["x"] = SkillFormula.Levels("10", 20);
        var shield = new Fighter { StatusShield = 2 };
        Assert.IsTrue(shield.TryBlockStatus(chara, wz, 1, 100, skip: new CooldownSkip(100, new Random(1))));
        Assert.IsFalse(shield.Cooldowns.ContainsKey(WzSkillData.ElementalAdaptation)); // a layer is left: no cooldown yet
        Assert.IsTrue(shield.TryBlockStatus(chara, wz, 1, 100, skip: new CooldownSkip(100, new Random(1))));
        Assert.AreEqual(0f, shield.Cooldowns[WzSkillData.ElementalAdaptation]); // the last layer: skipped
    }

    // Abnormal Status Damage is a damage % (the additive bucket), added only against a mob with a status; the number comes in the Build's passives and
    // survives the Net round trip (the byte layout is unchanged). A mob without a status, and a build without the number, get nothing.
    [TestMethod]
    public void StatusDamage_AddsToTheDamageBucket_OnlyOnAMobWithAStatus()
    {
        var build = (new Build(1000, 100, 200, 0, 0, Level: 200, WeaponType: (int)WeaponType.ShortStaff) with { DmgPct = 100 }).WithPassive(StatusDamage.Pct, 20);
        var frame = Net.Encode(Net.Build, w => Net.WriteBuild(w, build));
        var payload = new NetReader().Feed(frame, frame.Length).Single();
        var sent = Net.ReadBuild(new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1))); // what the server reads
        Assert.AreEqual(build, sent);
        Assert.AreEqual(20, sent.Passive(StatusDamage.Pct));

        var mob = new Mob { Uid = 1, Map = 7, Level = 200, Def = 0.1, Hp = 1_000_000_000_000, MaxHp = 1_000_000_000_000 };
        var pipeline = new HitPipeline(_ => throw new InvalidOperationException("no file"), new List<Mob> { mob }, (_, _, _, _) => { }, _ => { }, _ => 0);
        long Hit(Build b, int seed) => pipeline.Resolve(new[] { mob }, new HitPipeline.Attack { Build = b, Rng = new Random(seed), Pct = 78, Magic = true, Element = AttackElement.Poison })[0].Damage;
        long Expected(Build b, int seed, double extra, bool asFinal = false)
        {
            var rng = new Random(seed);
            double roll = rng.NextDouble(), crit = rng.NextDouble();
            return asFinal
                ? Damage.SkillCalc(roll, crit, 0.1, b, 78, 200, "", AttackElement.Poison, extraFinalPct: extra)
                : Damage.SkillCalc(roll, crit, 0.1, b, 78, 200, "", AttackElement.Poison, extraDmgPct: extra);
        }
        var none = build.WithPassive(StatusDamage.Pct, 0);
        Assert.AreEqual(Expected(none, 3, 0), Hit(sent, 3)); // a mob with no status: the same as without the number
        foreach (var kind in new[] { MobStatusKind.Stun, MobStatusKind.Freeze, MobStatusKind.Darkness, MobStatusKind.Paralysis })
        {
            mob.Statuses.Add(kind, 0, 600_000);
            Assert.AreEqual(Expected(none, 3, 20), Hit(sent, 3), kind.ToString()); // + 20 in the damage bucket, exactly
            Assert.AreNotEqual(Expected(none, 3, 20), Expected(none, 3, 20, asFinal: true));
            Assert.AreEqual(Expected(none, 3, 0), Hit(none, 3), kind.ToString()); // a build without the number: nothing
            mob = ResetStatuses(mob);
        }
        mob.Statuses.AddDot(new Dot { Skill = 1, Attacker = 0, IntervalMs = 1000, MsLeft = 10_000 });
        Assert.AreEqual(Expected(none, 3, 20), Hit(sent, 3)); // a DoT counts
    }

    private static Mob ResetStatuses(Mob mob) => new() { Uid = mob.Uid, Map = mob.Map, Level = mob.Level, Def = mob.Def, Hp = mob.Hp, MaxHp = mob.MaxHp };
}
