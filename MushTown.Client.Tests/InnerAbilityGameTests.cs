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
}
