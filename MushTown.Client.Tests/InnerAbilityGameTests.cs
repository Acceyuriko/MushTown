using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Inner Ability lines through the game's own stat path (T-20261210094712): the snapshot the panel and the damage chain read carries
// their records, the panel rows show them, and the Build the judge keeps carries the main stat, the Boss and the Critical Rate.
[TestClass]
public class InnerAbilityGameTests
{
    private static MushTownGame Game(CharaSlot chara) => TestGame.Loaded("inner-ability.png", chara);

    private static StatSnapshot Snap(MushTownGame game)
    {
        TestGame.Call(game, "RefreshStats");
        return TestGame.Get<StatSnapshot>(game, "_stats");
    }

    private static CharaSlot Chara(params AbilityLine[] lines) => new()
    {
        Name = "hero",
        Level = 200,
        Job = StatTables.FirePoisonMage,
        AbilityGrade = PotentialGrade.Legendary,
        Honor = 1,
        AbilityLines = lines.ToList(),
    };

    private static AbilityLine L(AbilityKind kind, int value) => new() { Kind = kind, Value = value, Grade = PotentialGrade.Legendary };

    [TestMethod]
    public void TheSnapshot_CarriesTheLinesAndTheyReachThePanelAndTheBuild()
    {
        var chara = Chara();
        using var game = Game(chara);
        var before = Snap(game);
        var buildBefore = (Build)TestGame.Call(game, "CurrentBuild")!;
        double attackBefore = StatDisplay.Number(before, 14);

        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.Int, 40), L(AbilityKind.Matt, 29), L(AbilityKind.AllStats, 35) };
        var mid = Snap(game);
        Assert.AreEqual(1 + 1 + 4, mid.Modifiers.Count(m => m.Source == StatSource.InnerAbility), "INT, MATT and the four stats of All Stats");
        Assert.AreEqual(before.IntValue(StatKey.INT) + 75, mid.IntValue(StatKey.INT), "INT +40 and All Stats +35");
        Assert.AreEqual(before.IntValue(StatKey.STR) + 35, mid.IntValue(StatKey.STR), "All Stats reaches the other stats");
        Assert.AreEqual(before.FinalFlat(StatKey.MATT) + 29, mid.FinalFlat(StatKey.MATT));
        Assert.AreEqual(attackBefore + 29, StatDisplay.Number(mid, 14), "the panel's Magic ATT row");
        Assert.AreEqual(DamageChain.TotalAttack(before, magic: true) + 29, DamageChain.TotalAttack(mid, magic: true), "the damage chain's attack");
        Assert.AreEqual(before.IntValue(StatKey.INT) + 75, StatDisplay.Number(mid, 4), "the panel's INT row");

        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.Boss, 18), L(AbilityKind.CritRate, 27), L(AbilityKind.BuffDuration, 46) };
        var after = Snap(game);
        Assert.AreEqual(before.IntValue(StatKey.BOSS_PCT) + 18, after.IntValue(StatKey.BOSS_PCT));
        Assert.AreEqual(before.IntValue(StatKey.BUFF_DURATION_PCT) + 46, after.IntValue(StatKey.BUFF_DURATION_PCT));
        Assert.AreEqual(StatDisplay.Number(before, 9) + 18, StatDisplay.Number(after, 9), "the panel's Boss row");
        Assert.AreEqual(DamageChain.DamageMultiplier(before, boss: true) + 0.18, DamageChain.DamageMultiplier(after, boss: true), 1e-9, "the damage chain's boss damage");
        Assert.AreEqual(StatDisplay.Number(before, 17) + 46, StatDisplay.Number(after, 17), "the panel's Buff Duration row");

        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(buildBefore.BossPct + 18, build.BossPct, "the judge's Build");
    }

    [TestMethod]
    public void AbilityChanged_SendsTheNewNumbersInTheBuild()
    {
        var chara = Chara();
        using var game = Game(chara);
        Snap(game);
        var before = (Build)TestGame.Call(game, "CurrentBuild")!;
        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.Boss, 20) };
        TestGame.Call(game, "AbilityChanged"); // saves, refreshes the snapshot and sends the Build
        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(before.BossPct + 20, build.BossPct);
    }

    // The words of T-20261210111041 through the game's own stat path: the panel rows, and Attack Speed +1 makes the swing faster (a smaller
    // delay scale in the cast), a pair raises both its stats.
    [TestMethod]
    public void TheNewWords_ReachThePanel_AndAttackSpeedSpeedsUpTheSwing()
    {
        var chara = Chara();
        using var game = Game(chara);
        var before = Snap(game);
        float scaleBefore = (float)TestGame.Call(game, "AttackScale")!;
        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.AttackSpeed, 1), L(AbilityKind.StrLuk, 38), L(AbilityKind.NormalDamage, 10) };
        var after = Snap(game);
        Assert.AreEqual(StatDisplay.Number(before, 33) + 1, StatDisplay.Number(after, 33), "the Attack Speed row");
        Assert.IsTrue((float)TestGame.Call(game, "AttackScale")! < scaleBefore, "the swing is faster");
        Assert.AreEqual(StatDisplay.Number(before, 2) + 38, StatDisplay.Number(after, 2), "the pair's STR");
        Assert.AreEqual(StatDisplay.Number(before, 5) + 19, StatDisplay.Number(after, 5), "the pair's LUK");
        Assert.AreEqual(StatDisplay.Number(before, 11) + 10, StatDisplay.Number(after, 11), "the normal monster damage row");
        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.Att, 30), L(AbilityKind.StatusDamage, 9), L(AbilityKind.MaxHpPct, 20) };
        var last = Snap(game);
        Assert.AreEqual(StatDisplay.Number(before, 12) + 30, StatDisplay.Number(last, 12), "the ATT row");
        Assert.AreEqual(StatDisplay.Number(before, 20) + 9, StatDisplay.Number(last, 20), "the Abnormal Status damage row");
        Assert.IsTrue(StatDisplay.Number(last, 0) > StatDisplay.Number(before, 0), "Max HP +20% shows on the HP row");
    }

    // T-20261210111042: the two words reach a fight. The Abnormal Status damage goes to the server in the Build's passives; the Cooldown Skip is the chance
    // every cast passes with the client's dice (client side only, it is not in the Build).
    [TestMethod]
    public void StatusDamageAndCooldownSkip_ReachTheFight()
    {
        var chara = Chara();
        using var game = Game(chara);
        Snap(game);
        Assert.AreEqual(0, ((Build)TestGame.Call(game, "CurrentBuild")!).Passive(StatusDamage.Pct));
        Assert.AreEqual(0, ((CooldownSkip)TestGame.Call(game, "Skip")!).Pct);
        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.StatusDamage, 9), L(AbilityKind.CooldownSkip, 20) };
        Snap(game);
        Assert.AreEqual(9, ((Build)TestGame.Call(game, "CurrentBuild")!).Passive(StatusDamage.Pct));
        var skip = (CooldownSkip)TestGame.Call(game, "Skip")!;
        Assert.AreEqual(20, skip.Pct);
        Assert.IsNotNull(skip.Rng);
    }

    // Every cast the game makes passes the Cooldown Skip chance: with 100% each of the four paths (a paid cast, a timed buff, a toggle, the shield's last layer) leaves its cooldown at 0; with 0% each starts the
    // WZ 20 s. A path that forgets Skip() fails the 100% half. The skills are the exported ones with the cooldown set to 20 s and none of them V or hyper: the cast
    // of a mob-hitting skill itself (the swing and the server) is not run, TryPayWzSkill is the pay every damage cast goes through. Mana Wave and Rope Lift (the other two Pay callers) are not tested. The shield's last layer (the cooldown starts when it is spent) is spent by BlockStatus.
    [TestMethod]
    [DataRow(100, 0f)]
    [DataRow(0, 20_000f)]
    public void EveryCastPath_PassesTheCooldownSkip(int pct, float cooldown)
    {
        var chara = Chara(pct > 0 ? new[] { L(AbilityKind.CooldownSkip, pct) } : Array.Empty<AbilityLine>());
        chara.Mp = 1_000_000;
        using var game = Game(chara);
        var skills = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills");
        Snap(game);
        WzSkillData Test(int id, bool v) // the exported skill with a 20 s cooldown (and a V skill made a 4th job one: a V skill is never skipped)
        {
            var wz = skills[id];
            wz.VSkill = v;
            wz.Common["cooltime"] = SkillFormula.Levels("20", wz.MaxLevel);
            return wz;
        }
        var pay = Test(WzSkillData.EnergyBolt, false);
        var buff = Test(WzSkillData.ArcaneOverdrive, false);
        var toggle = Test(WzSkillData.ManaOverload, false);
        var shield = Test(WzSkillData.ElementalAdaptation, false);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000);
        TestGame.Call(game, "StartLocalWorld"); // a toggle is turned on only with a judge
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        fighter.Cooldowns.Clear();
        Assert.IsTrue((bool)typeof(MushTownGame).GetMethod("TryPayWzSkill", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, new[] { typeof(WzSkillData), typeof(int), typeof(int) })!.Invoke(game, new object[] { pay, pay.MaxLevel, pay.SkillId })!); // the overload with a level and a cooldown id
        TestGame.Call(game, "CastTimedBuff", buff);
        TestGame.Call(game, "ToggleSkill", toggle);
        fighter.StatusShield = 1;
        Assert.IsTrue((bool)TestGame.Call(game, "BlockStatus")!);
        foreach (var wz in new[] { pay, buff, toggle, shield })
            Assert.AreEqual(cooldown, fighter.Cooldowns.GetValueOrDefault(wz.SkillId, -1f), $"{wz.SkillId}");
    }
    // T-20261211095050: a worn piece with Cooldown -2 sec (a potential line) cuts the cooldown of every cast path by 2 seconds (SkillCost.CutMs) and the countdown's whole time (TimerOf) is the same number,
    // so the grey cover's share is right. The paths are the four of EveryCastPath_PassesTheCooldownSkip; each skill has a 60 s cooldown (and none is V or hyper).
    [TestMethod]
    public void CooldownReductionSeconds_CutEveryCastPath_AndTheCountdownTotal()
    {
        var chara = Chara();
        var hat = chara.NewPlainPiece(ItemData.StarterHat);
        hat.Enhance = new EquipEnhance { Grade = PotentialGrade.Legendary, Potential = new List<EnhanceLine> { new(StatKey.CDR_SECONDS, StatValueType.FLAT, 2, 4) } };
        chara.Gear = new List<EquipPiece> { hat };
        chara.Mp = 1_000_000;
        using var game = Game(chara);
        var skills = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills");
        var stats = Snap(game);
        Assert.AreEqual(2, stats.IntValue(StatKey.CDR_SECONDS), "the hat's line is on the panel");
        Assert.AreEqual(2, ((CooldownSkip)TestGame.Call(game, "Skip")!).CutSec);
        WzSkillData Test(int id)
        {
            var wz = skills[id];
            wz.VSkill = false;
            wz.Common["cooltime"] = SkillFormula.Levels("60", wz.MaxLevel);
            return wz;
        }
        var pay = Test(WzSkillData.EnergyBolt);
        var buff = Test(WzSkillData.ArcaneOverdrive);
        var toggle = Test(WzSkillData.ManaOverload);
        var shield = Test(WzSkillData.ElementalAdaptation);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000);
        TestGame.Call(game, "StartLocalWorld");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        fighter.Cooldowns.Clear();
        Assert.IsTrue((bool)typeof(MushTownGame).GetMethod("TryPayWzSkill", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, new[] { typeof(WzSkillData), typeof(int), typeof(int) })!.Invoke(game, new object[] { pay, pay.MaxLevel, pay.SkillId })!);
        TestGame.Call(game, "CastTimedBuff", buff);
        TestGame.Call(game, "ToggleSkill", toggle);
        fighter.StatusShield = 1;
        Assert.IsTrue((bool)TestGame.Call(game, "BlockStatus")!);
        foreach (var wz in new[] { pay, buff, toggle, shield })
        {
            Assert.AreEqual(58_000f, fighter.Cooldowns.GetValueOrDefault(wz.SkillId, -1f), $"{wz.SkillId}: the started cooldown");
            var timer = (SkillTimer)TestGame.Call(game, "TimerOf", wz.SkillId)!;
            Assert.AreEqual(58_000f, timer.TotalMs, $"{wz.SkillId}: the countdown's whole time is the started cooldown");
            Assert.AreEqual(58_000f, timer.LeftMs, $"{wz.SkillId}: nothing has run yet");
        }
    }

    // T-20261210111043: Passive Skills +Level raises a 4th job passive one level in the three places that read it: the stats (Buff Mastery's numbers), the cast level (WzLv) and the skill window's level, and
    // the Build carries the bonus (the server's LevelIn); an active 4th job skill (Mist Eruption) and a skill with no combatOrders flag (Magic Armor) stay. The multi-target +1 goes to the Build under SkillBoost.AbilityTargets.
    [TestMethod]
    public void PassiveLevelAndMultiTarget_ReachTheGame()
    {
        var chara = Chara();
        using var game = Game(chara);
        var skills = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills");
        var mastery = skills[WzSkillData.BuffMastery];
        var armor = skills[WzSkillData.MagicArmor];
        var eruption = skills[WzSkillData.MistEruption];
        int ViewLevel(WzSkillData wz) => (int)TestGame.Call(game, "SkillViewOf", wz.SkillId)!.GetType().GetProperty("Level")!.GetValue(TestGame.Call(game, "SkillViewOf", wz.SkillId))!;
        var before = Snap(game);
        var buildBefore = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(mastery.MaxLevel, ViewLevel(mastery));
        Assert.AreEqual(mastery.MaxLevel, (int)TestGame.Call(game, "WzLv", mastery)!);
        Assert.AreEqual(0, buildBefore.Passive(SkillBoost.AbilityTargets));

        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.PassiveLevel, 1), L(AbilityKind.MultiTarget, 1) };
        var after = Snap(game);
        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(mastery.MaxLevel + 1, ViewLevel(mastery), "the skill window");
        Assert.AreEqual(mastery.MaxLevel + 1, (int)TestGame.Call(game, "WzLv", mastery)!, "the cast level");
        Assert.AreEqual(mastery.MaxLevel + 1, mastery.LevelIn(build), "the Build, as the server reads it");
        Assert.AreEqual(armor.MaxLevel, ViewLevel(armor), "a skill with no combatOrders does not change");
        Assert.AreEqual((eruption.MaxLevel, eruption.MaxLevel, eruption.MaxLevel), (ViewLevel(eruption), (int)TestGame.Call(game, "WzLv", eruption)!, eruption.LevelIn(build)), "an active 4th job skill does not change");
        Assert.AreEqual(before.Value(StatKey.MATT) + mastery.Value("madX", mastery.MaxLevel + 1) - mastery.Value("madX", mastery.MaxLevel), after.Value(StatKey.MATT), 1e-9, "Buff Mastery's Magic ATT at the next level");
        Assert.AreEqual(1, build.Passive(SkillBoost.AbilityTargets));
    }
    // T-20261210111043: +1 Magic ATT every X levels goes through the game's stat path, and a level up changes it (the snapshot is made again from the character's level; nothing is cached).
    [TestMethod]
    public void EveryXLevels_FollowsALevelUp()
    {
        var chara = Chara(L(AbilityKind.MattLevel, 16));
        chara.Level = 159;
        using var game = Game(chara);
        double Matt() => Snap(game).FinalFlat(StatKey.MATT);
        double at159 = Matt();
        TestGame.Call(game, "GainExp", Progression.ExpNext(159)); // a real level up (the game's kill path), no refresh called by the test
        Assert.AreEqual(160, chara.Level);
        Assert.AreEqual(at159 + 1, TestGame.Get<StatSnapshot>(game, "_stats").FinalFlat(StatKey.MATT), "the level up refreshes the snapshot");
        chara.Level = 160;
        Assert.AreEqual(at159 + 1, Matt(), "159 / 16 = 9, 160 / 16 = 10");
        chara.AbilityLines = new List<AbilityLine> { L(AbilityKind.MattLevel, 10) };
        Assert.AreEqual(at159 + 16 - 9, Matt(), "X 10 at level 160 is 16");
    }
}
