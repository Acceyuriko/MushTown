using MushTown.Shared;

namespace MushTown.Tests;

// The Familiar card bonus (FamiliarBonus.cs, T-20261207161942): a fixed full set, always on, as one default passive.
[TestClass]
public class FamiliarBonusTests
{
    private static StatSnapshot Familiar() => StatAggregator.Aggregate(FamiliarBonus.Modifiers);

    private static StatSnapshot Without() => StatAggregator.Aggregate(DefaultPassives.All.Where(m => m.Label != FamiliarBonus.Source));

    private static StatSnapshot With() => StatAggregator.Aggregate(DefaultPassives.All);

    [TestMethod]
    public void TheSetHoldsTheUsersNumbers()
    {
        var s = Familiar();
        Assert.AreEqual(120, s.IntValue(StatKey.BOSS_PCT));
        Assert.AreEqual(0.5, s.Multiplier(StatKey.IED_PCT), 1e-9, "ignores 50% of the defense");
        Assert.AreEqual(18, s.Percent(StatKey.ATT_PCT));
        Assert.AreEqual(18, s.Percent(StatKey.MATT_PCT), "both attacks");
        Assert.AreEqual(9, s.IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(6, s.IntValue(StatKey.CRIT_DAMAGE));
        Assert.IsTrue(FamiliarBonus.Modifiers.All(m => m.Label == "Familiar" && m.Source == StatSource.Skill));
        Assert.AreEqual(15, FamiliarBonus.RegenPct);
        Assert.AreEqual(10_000f, FamiliarBonus.RegenIntervalMs);
    }

    // The damage % is the damage bucket (FLAT percentage points on DAMAGE_PCT), not a final-damage multiplier.
    [TestMethod]
    public void TheDamagePercent_IsTheDamageBucket_NotFinalDamage()
    {
        Assert.AreEqual(Without().IntValue(StatKey.DAMAGE_PCT) + 9, With().IntValue(StatKey.DAMAGE_PCT));
        Assert.AreEqual(DamageChain.FinalDamageMultiplier(Without()), DamageChain.FinalDamageMultiplier(With()), 1e-12);
    }

    // The default passives of the panel carry it: every key moved by exactly the Familiar's number, the other sources stay.
    [TestMethod]
    public void TheDefaultPassives_CarryIt_OnTopOfTheOthers()
    {
        var a = Without();
        var b = With();
        Assert.AreEqual(a.IntValue(StatKey.BOSS_PCT) + 120, b.IntValue(StatKey.BOSS_PCT));
        Assert.AreEqual(a.Percent(StatKey.ATT_PCT) + 18, b.Percent(StatKey.ATT_PCT));
        Assert.AreEqual(a.Percent(StatKey.MATT_PCT) + 18, b.Percent(StatKey.MATT_PCT));
        Assert.AreEqual(a.IntValue(StatKey.CRIT_DAMAGE) + 6, b.IntValue(StatKey.CRIT_DAMAGE));
        Assert.AreEqual(DamageChain.IedMultiplier(a) * 0.5, DamageChain.IedMultiplier(b), 1e-12, "the IED multiplies with the other sources");
        Assert.AreEqual(a.Flat(StatKey.ATT), b.Flat(StatKey.ATT), "no flat attack came with it");
    }

    // The stat window names it: the ignore-defense row lists one line per source, and this one is "Familiar". The grouped rows list it inside the Skill group,
    // like the other passives.
    [TestMethod]
    public void TheStatWindow_ListsItsSource()
    {
        var ied = StatDisplay.Sources(With(), StatDisplay.IedRow);
        Assert.AreEqual(50.0, ied.Single(l => l.Label == "Familiar").Value, 1e-9);
        int boss = 9, critDamage = 15, damage = 7; // the rows of the panel
        double Skill(StatSnapshot s, int row) => StatDisplay.Sources(s, row).Single(l => l.Label == "Skill").Value;
        Assert.AreEqual(Skill(Without(), boss) + 120, Skill(With(), boss), 1e-9);
        Assert.AreEqual(Skill(Without(), critDamage) + 6, Skill(With(), critDamage), 1e-9);
        Assert.AreEqual(Skill(Without(), damage) + 9, Skill(With(), damage), 1e-9);
    }

    [TestMethod]
    public void TheSkillWindowRow_HasTheSameNumbersInItsText()
    {
        var row = DefaultPassiveSkills.All.Single(p => p.Label == FamiliarBonus.Source);
        Assert.IsTrue(DefaultPassives.All.Any(m => m.Label == row.Label), "the label is a stat source (the window and the panel name the same thing)");
        foreach (string part in new[] { "Boss Damage: +120%", "Ignore Defense: +50%", "Attack Power: +18%, Magic ATT: +18%", "Damage: +9%", "Critical Damage: +6%", "Every 10 sec: restores 15% of Max HP and Max MP" })
            Assert.IsTrue(row.Effect!.Contains(part), part);
    }

    // The clock: every 10 s, on its own (Infinity's 5 s clock does not touch it), the injected time is the Tick argument.
    [TestMethod]
    public void TheRecoveryClock_FiresEveryTenSeconds()
    {
        var f = new Fighter();
        f.Tick(9999f);
        Assert.IsFalse(f.FamiliarDue);
        f.Tick(1f);
        Assert.IsTrue(f.FamiliarDue);
        f.Tick(5000f);
        Assert.IsFalse(f.FamiliarDue, "Infinity's 5 s mark is not Familiar's");
        f.Tick(4999f);
        Assert.IsFalse(f.FamiliarDue);
        f.Tick(1f);
        Assert.IsTrue(f.FamiliarDue);
    }

    [TestMethod]
    public void TheRecovery_Restores15PercentOfEachMax_AndNeverPastIt()
    {
        var chara = new CharaSlot { Hp = 1000, Mp = 200 };
        Progression.RestorePercent(chara, 10_000, 4_000, FamiliarBonus.RegenPct);
        Assert.AreEqual(2500, chara.Hp, "1000 + 15% of 10,000");
        Assert.AreEqual(800, chara.Mp, "200 + 15% of 4,000");
        chara.Hp = 9_900;
        chara.Mp = 4_000;
        Progression.RestorePercent(chara, 10_000, 4_000, FamiliarBonus.RegenPct);
        Assert.AreEqual(10_000, chara.Hp, "capped at the max");
        Assert.AreEqual(4_000, chara.Mp, "a full pool stays full");
    }

    // With another recovery in the same tick (Infinity's 10%, the only other one in the game) both are paid.
    [TestMethod]
    public void TheRecovery_AddsToInfinitys()
    {
        var chara = new CharaSlot { Hp = 0, Mp = 0 };
        Progression.RestorePercent(chara, 10_000, 10_000, 10); // Infinity
        Progression.RestorePercent(chara, 10_000, 10_000, FamiliarBonus.RegenPct);
        Assert.AreEqual(2500, chara.Hp);
        Assert.AreEqual(2500, chara.Mp);
    }
}
