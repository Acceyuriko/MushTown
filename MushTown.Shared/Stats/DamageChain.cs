namespace MushTown.Shared;

// The element carried by an attack. Mob ElemAttr uses the same letters:
// P physical, F fire, I ice, L lightning, S poison, H holy, D dark.
public enum AttackElement
{
    Physical = 0,
    Fire = 1,
    Ice = 2,
    Lightning = 3,
    Poison = 4,
    Holy = 5,
    Dark = 6,
}

// The result of every step, kept separate so tests can pin each multiplier.
public readonly record struct DamageResult(
    long StatValue,
    long MinActual,
    long MaxActual,
    long MinPanel,
    long MaxPanel,
    double MinSkill,
    double MaxSkill,
    double CritMultiplier,
    double DefenseMultiplier,
    double ElementMultiplier,
    double LevelMultiplier,
    double MapMultiplier,
    long TotalDamage);

// The mob touch numbers (a mob hits the player), all in one place.
// Source: StrategyWiki MapleStory/Formulas, section Defense, checked against BWIKI "game non-damage formulas"
// 1.10.1 (research/mob-touch-damage.md section 7). The numbers in the tables are a paraphrase; there is no verbatim
// text. alpha = player level - mob level.
//   min = A x (0.85 x mobAtk - min(B x DEF, 0.68 x mobAtk))
//   max = A x (mobAtk - min(B x DEF, 0.80 x mobAtk))
// The map modifier (Arcane Force) multiplies A. Two assumptions the page does not state: the damage is spread uniformly
// between the min and the max, and a touch is hit against the physical DEF (one DEF value).
public static class MobTouch
{
    public const double MinAtkShare = 0.85;
    public const double MinDefCap = 0.68; // B x DEF cuts at most 68% of the mob attack in the min
    public const double MaxDefCap = 0.80; // and 80% in the max

    // A: the overall level-gap factor.
    public static double A(int alpha) => alpha switch
    {
        >= 10 => 0.775,
        >= 0 => 0.85 - 0.0075 * alpha,
        >= -15 => 0.85,
        >= -20 => 0.8575,
        >= -25 => 0.865,
        >= -30 => 0.8725,
        _ => 0.88,
    };

    // B: how much of the DEF counts (it falls only when the player is the lower level).
    public static double B(int alpha) => alpha switch
    {
        >= 0 => 1.0,
        >= -10 => 1.0 + 0.01 * alpha,
        >= -29 => 1.1 + 0.02 * alpha,
        _ => 0.5,
    };

    // Arcane Force map modifier by the force met (ArcanePower.Tier): this is the damage a touch deals to the player.
    // DamageChain.MapMultiplier is the same tier for the damage the player deals to the mobs.
    private static readonly double[] ForceByTier = { 2.8, 2.4, 1.8, 1.6, 1.4, 1.0, 0.8, 0.4, 0.0 }; // 0-9% .. 150%

    public static double ArcaneForce(int barrierArc, int playerArc) => ForceByTier[ArcanePower.Tier(barrierArc, playerArc)];

    public const double MaxDodgePct = 90.0;

    // The chance, in percent, that a touch is dodged. Source: StrategyWiki MapleStory/Formulas, Dodge Rate (not
    // verified: the page text came through a fetch tool, research/acc-eva-mdd.md section 2.2):
    //   [sqrt(DEX + 2 x LUK) - sqrt(mob accuracy) - 2 x (mob level - player level)] x (1 + Evasion%), at most 90%.
    // The page's Evasion% has no source in this game yet, so it counts as 0. Below 0 counts as 0 (our reading).
    // The 2%p the page says a lower-level player loses is not applied. The formula's result is the
    // result: a much lower mob is dodged 90% of the time, a same-level mob with a high accuracy 0%.
    public static double DodgeChance(long dex, long luk, int mobAcc, int mobLevel, int playerLevel) =>
        Math.Clamp(Math.Sqrt(dex + 2.0 * luk) - Math.Sqrt(mobAcc) - 2.0 * (mobLevel - playerLevel), 0.0, MaxDodgePct);

    // One touch before the damage-taken zone: roll01 (0..1) picks the spot between the min and the max.
    // At least 1 (the 150% force and a weak mob land on 1).
    public static long Damage(long mobAtk, int mobLevel, int playerLevel, double def, int barrierArc, int playerArc, double roll01)
    {
        int alpha = playerLevel - mobLevel;
        double a = A(alpha) * ArcaneForce(barrierArc, playerArc);
        double b = B(alpha);
        double min = a * (MinAtkShare * mobAtk - Math.Min(b * def, MinDefCap * mobAtk));
        double max = a * (mobAtk - Math.Min(b * def, MaxDefCap * mobAtk));
        return Math.Max(1L, (long)Math.Floor(min + (max - min) * roll01 + 1e-9)); // 1e-9: 0.85 x 12720 must not land on 10811.999...
    }
}

// The Arcane Power tier of one map and one player, the one place the nine bands are written. Two tables read it: the damage a
// touch deals to the player (MobTouch.ArcaneForce) and the damage the player deals to the mobs (DamageChain.MapMultiplier).
// The share met is floor(player ARC x 100 / map barrierArc) whole percent (the formula is our reading, not the page's).
// A map with no barrier has no force: tier 5, the x1 row of both tables.
public static class ArcanePower
{
    public static int Tier(int barrierArc, int playerArc)
    {
        if (barrierArc <= 0) return 5;
        long pct = (long)playerArc * 100 / barrierArc;
        return pct switch
        {
            < 10 => 0,  // 0%..9%
            < 30 => 1,  // 10%..29%
            < 50 => 2,  // 30%..49%
            < 70 => 3,  // 50%..69%
            < 100 => 4, // 70%..99%
            < 110 => 5, // 100%..109%
            < 130 => 6, // 110%..129%
            < 150 => 7, // 130%..149%
            _ => 8,     // 150% and more
        };
    }
}

// Pure 8-step damage chain. PanelRange reads the stat snapshot directly;
// the production chain reads Build and shares Panel() with the panel.
public static class DamageChain
{
    // Steps 1, 3 and 4 live here so the panel and the Build chain cannot drift.
    private static long StatValue(long main, long sub) => 4L * main + sub;

    // Step 2: floor(base attack * (1 + attack% / 100)) + final attack. flatAdjust is added to the base attack before the percent
    // (the Combat Power's reference weapon correction; the damage never passes one).
    public static long TotalAttack(StatSnapshot stats, bool magic = false, double flatAdjust = 0)
    {
        StatKey key = magic ? StatKey.MATT : StatKey.ATT;
        StatKey pctKey = magic ? StatKey.MATT_PCT : StatKey.ATT_PCT;
        double pct = stats.Percent(key) + stats.Percent(pctKey);
        return (long)Math.Floor((stats.Flat(key) + flatAdjust) * (100.0 + pct) / 100.0)
            + (long)Math.Floor(stats.FinalFlat(key));
    }

    // Final damage: one multiplier per source, all multiplied (1.0 = none).
    // The panel shows this minus 100%.
    public static double FinalDamageMultiplier(StatSnapshot stats) =>
        stats.Multiplier(StatKey.FINAL_DAMAGE_PCT);

    // Damage, boss/normal damage and extra status damage are summed points
    // (0 = none). The damage zone is 100% plus their sum; the panel shows the
    // sum, which is that zone minus 100%. Damage counts for both kinds of mob.
    public static double DamageMultiplier(StatSnapshot stats, bool boss, bool statusAfflicted = false) =>
        1.0 + (stats.Value(StatKey.DAMAGE_PCT)
            + stats.Value(boss ? StatKey.BOSS_PCT : StatKey.NORMAL_PCT)
            + (statusAfflicted ? stats.Value(StatKey.STATUS_DAMAGE_PCT) : 0.0)) / 100.0;

    // Damage taken: the product of the sources, an element attack is cut by
    // half of the element resistance, and a hit always does at least 1.
    public static long TakenDamage(StatSnapshot stats, long damage, bool elemental = false)
    {
        double ratio = stats.Multiplier(StatKey.DAMAGE_TAKEN);
        if (elemental)
            ratio *= 1.0 - stats.Value(StatKey.ELEMENT_RESISTANCE) / 200.0;
        return Math.Max(1L, (long)Math.Floor(damage * ratio));
    }

    // The mastery is the weapon's own plus what the skills add (WzSkillStats gives the highest one of the mastery skills, not their sum), at most MasteryCap
    // (wiki Mastery: capped at 99%). The panel (PanelRange) and the real hit (Prepare) both go through Panel, so they share this cap.
    public const double MasteryCap = 99.0;

    // Step 3 truncates instead of rounding, matching the old panel.
    private static (long MinActual, long MaxActual, long MinPanel, long MaxPanel) Panel(
        long statValue, long attack, int dmgPct, double finalMultiplier, WeaponProfile weapon, double skillMastery = 0)
    {
        double damage = dmgPct / 100.0;
        long maxActual = (long)(weapon.Coefficient * statValue * attack / 100.0);
        long minActual = (long)(maxActual * Math.Min(MasteryCap, weapon.MasteryPct + skillMastery) / 100.0);
        long maxPanel = (long)Math.Floor(maxActual * (1.0 + damage) * finalMultiplier);
        long minPanel = (long)Math.Floor(1.0 + minActual * (1.0 + damage) * finalMultiplier);
        return (minActual, maxActual, minPanel, maxPanel);
    }

    // Step 4: panel range, including damage% and final damage%.
    public static (long min, long max) PanelRange(StatSnapshot stats, JobProfile job)
    {
        var panel = Panel(
            StatValue(stats.IntValue(job.Main), stats.IntValue(job.Sub)),
            TotalAttack(stats, job.Main == StatKey.INT), // a mage hits with magic attack
            (int)stats.IntValue(StatKey.DAMAGE_PCT),
            FinalDamageMultiplier(stats),
            StatTables.Weapon(job.Weapon),
            stats.Value(StatKey.MASTERY));
        return (panel.MinPanel, panel.MaxPanel);
    }

    // Step 7 multipliers.
    public static double CritMultiplier(bool crit, double critDamagePct) =>
        crit ? 1.0 + (50.0 + critDamagePct) / 100.0 : 1.0;

    public static double DefenseMultiplier(double mobDefPct, double iedMultiplier) =>
        1.0 - mobDefPct / 100.0 * iedMultiplier;

    // The share of the defense that is left: one multiplier (1 - source) per
    // source, multiplied. Ignore defense is 1 minus this, so it cannot pass 100%.
    public static double IedMultiplier(StatSnapshot stats) =>
        stats.Multiplier(StatKey.IED_PCT);

    public static double LevelMultiplier(int attackerLevel, int mobLevel)
    {
        int d = attackerLevel - mobLevel;
        if (d >= 5) return 1.20;
        if (d == 4) return 1.18;
        if (d == 3) return 1.16;
        if (d == 2) return 1.14;
        if (d == 1) return 1.12;
        if (d == 0) return 1.10;
        if (d == -1) return 1.0584;
        if (d == -2) return 1.007;
        if (d == -3) return 0.9672;
        if (d == -4) return 0.918;
        if (d == -5) return 0.88;
        if (d == -6) return 0.85;
        if (d >= -10) return 0.85 - 0.025 * (-6 - d); // -7..-10: 0.825 -> 0.75
        if (d >= -20) return 0.75 - 0.025 * (-10 - d); // -11..-20: 0.725 -> 0.50
        if (d <= -40) return 0.0;
        return 0.50 - 0.025 * (-20 - d); // -21..-39: 0.475 -> 0.025
    }

    // The Arcane Power map multiplier (research/character-stats.md 3.13): the same tier as MobTouch.ArcaneForce, the other
    // table. That one is what a touch of the map's mobs deals to the player; this one scales the damage the player deals.
    private static readonly double[] MultiplierByTier = { 0.1, 0.3, 0.6, 0.7, 0.8, 1.0, 1.1, 1.3, 1.5 }; // -90% .. +50%

    public static double MapMultiplier(int barrierArc, int playerArc) => MultiplierByTier[ArcanePower.Tier(barrierArc, playerArc)];

    // Everything of one hit that the two dice (the damage roll and the crit roll) do not change: the result of step 2 of the hit pipeline for
    // one target and one attack. It is worked out once (Prepare); each segment then only multiplies it by its own dice (Roll).
    public readonly record struct HitBase(
        long StatValue,
        long MinActual,
        long MaxActual,
        long MinPanel,
        long MaxPanel,
        double MinSkill,
        double MaxSkill,
        double CritPct, // the crit chance, 0..100
        double CritDamage,
        double DefenseMultiplier,
        double ElementMultiplier,
        double LevelMultiplier,
        double MapMultiplier);

    // Enemy DEF ignored from independent sources (the user's rule, 2026-12-04: every DEF ignored is its own factor): each leaves (1 - x%) of the DEF, so the rest is the product and the total is 1 - that
    // product (30% and 20% make 44%, not 50%). The sources of one hit (the mark's, the skill's, the hyper passive's, the boost node's) go through this and come out as one extraIedPct.
    public static double CombineIedPct(params double[] pcts) => (1.0 - pcts.Aggregate(1.0, (rest, pct) => rest * (1.0 - pct / 100.0))) * 100.0;

    // The production chain. Build carries the snapshot values; the target's
    // level and ElemAttr are passed separately because they are not attacker
    // stats. Step 8 keeps one hit per call; TotalDamage is the production
    // return value used by Damage. extraDmgPct is what the mob's own statuses add to the damage
    // percent (Elemental Weakness on a magic hit: 20; 0 = none): it goes into the same additive sum as
    // damage % and normal/boss %, not on top of the final damage. extraFinalPct is final damage the target gives this hit
    // (Elemental Drain: a share for each DoT on it): it multiplies with the build's own final damage, like another source.
    // extraIedPct is enemy DEF ignored that only this hit gets (Empirical Knowledge stacks): it joins the build's own IED as
    // one more source (1 - ied) x (1 - extraIed), never changing the global IED. The enemy's elemental resistance is cut by the build's IgnoreElemPct.
    // Calculate is Prepare then Roll: the formulas live there, once.
    public static DamageResult Calculate(Build build, double roll01, double crit01, double mobDef,
        int mobLevel, string mobElemAttr = "", AttackElement element = AttackElement.Physical,
        int skillPct = 100, bool boss = false, double extraDmgPct = 0, double extraFinalPct = 0,
        double extraIedPct = 0, int barrierArc = 0, int playerArc = 0) =>
        Roll(Prepare(build, mobDef, mobLevel, mobElemAttr, element, skillPct, boss, extraDmgPct, extraFinalPct, extraIedPct,
            barrierArc: barrierArc, playerArc: playerArc), roll01, crit01);

    // The part of the chain that does not depend on the dice (the panel range, the damage and final zones, the skill percent, DEF, element, level).
    // barrierArc/playerArc are the map's Arcane Power requirement and the attacker's ARC (MapMultiplier; 0 barrier = no map force).
    public static HitBase Prepare(Build build, double mobDef, int mobLevel, string mobElemAttr = "",
        AttackElement element = AttackElement.Physical, int skillPct = 100, bool boss = false, double extraDmgPct = 0,
        double extraFinalPct = 0, double extraIedPct = 0, double extraCritPct = 0, int barrierArc = 0, int playerArc = 0)
    {
        var weapon = StatTables.Weapon((WeaponType)build.WeaponType);
        long statValue = StatValue(build.Str, build.Dex);
        var panel = Panel(statValue, build.WeaponAtk, build.DmgPct,
            (1.0 + build.FinalDamagePct / 100.0) * (1.0 + extraFinalPct / 100.0), weapon, build.SkillMasteryPct);
        var (minActual, maxActual, minPanel, maxPanel) = panel;
        double damage = build.DmgPct;
        double target = 1.0 + (damage + extraDmgPct + (boss ? build.BossPct : build.NormalPct)) / 100.0;
        double minSkill = minPanel / (1.0 + damage / 100.0) * skillPct / 100.0 * target;
        double maxSkill = maxPanel / (1.0 + damage / 100.0) * skillPct / 100.0 * target;
        double defense = DefenseMultiplier(mobDef * 100.0, (1.0 - build.IedPct / 100.0) * (1.0 - extraIedPct / 100.0));
        double level = mobLevel <= 0 ? 1.0 : LevelMultiplier(build.Level, mobLevel);
        double elemMult = string.IsNullOrEmpty(mobElemAttr) ? 1.0 : MobElemAttr.Multiplier(mobElemAttr, element, build.IgnoreElemPct);
        return new HitBase(statValue, minActual, maxActual, minPanel, maxPanel, minSkill, maxSkill,
            Math.Clamp(build.CritPct + extraCritPct, 0.0, 100.0), build.CritDamage, defense, elemMult, level, MapMultiplier(barrierArc, playerArc));
    }

    // One segment: only the two dice are used (roll01 picks the point between min and max, crit01 decides the crit).
    public static DamageResult Roll(in HitBase b, double roll01, double crit01)
    {
        double actual = b.MinSkill + (b.MaxSkill - b.MinSkill) * Math.Clamp(roll01, 0.0, 1.0);
        bool crit = crit01 * 100.0 < b.CritPct;
        double critMult = CritMultiplier(crit, b.CritDamage);
        double after = actual * critMult * b.DefenseMultiplier * b.ElementMultiplier * b.LevelMultiplier * b.MapMultiplier;
        long perHit = Math.Max(1L, (long)Math.Floor(after));
        return new DamageResult(b.StatValue, b.MinActual, b.MaxActual,
            b.MinPanel, b.MaxPanel, b.MinSkill, b.MaxSkill, critMult, b.DefenseMultiplier, b.ElementMultiplier, b.LevelMultiplier,
            b.MapMultiplier, perHit);
    }
}
