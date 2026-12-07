namespace MushTown.Shared;

// The Familiar card bonus (T-20261207161942): the user's fixed "full set" of Familiar cards as one permanent default passive ("Familiar" in the
// beginner page of the skill window). No cards, slots, ranks or summoning: the numbers below are always on. They are the only place the numbers are written
// (DefaultPassives.All appends Modifiers, DefaultPassiveSkills writes the same numbers into its text, the client pays the recovery).
// Basis: research/familiar-cards.md section 2.1, the Legendary and Epic tiers of the wiki potential tables, with the user's choices of 2026-12-07
// (Boss Damage at the 120% cap, both attacks, Damage, Ignore Defense, Critical Damage, and the periodic recovery of one's own HP and MP). The tables
// are the wiki's, not the game data (v264 and later do not keep them in the client): all values are 未核实 against the official client.
// 未核实: the 10 s recovery interval is our own (the wiki gives the percent of the best tier, 15%, and no interval); the official recovery is only
// the player's own (no party, no nearby) and stacks with other recovery.
// The Boss Damage 120% is the official cap of this source (the wiki: Familiar Boss Damage is capped at 120%).
public static class FamiliarBonus
{
    public const string Source = "Familiar";

    public const int BossDamagePct = 120; // BOSS_PCT, percentage points (the boss bucket)
    public const int IgnoreDefensePct = 50; // IED_PCT: ignores this percent of the defense (multiplied with every other source)
    public const int AttackPct = 18; // ATT_PCT and MATT_PCT, the percent bucket of both attacks
    public const int DamagePct = 9; // DAMAGE_PCT: it does not say "final damage", so it is the damage bucket (AGENTS.md rule)
    public const int CritDamagePct = 6; // CRIT_DAMAGE, percentage points

    public const float RegenIntervalMs = 10_000; // 未核实: our own interval
    public const int RegenPct = 15; // of the own Max HP and, alike, of the own Max MP, each time

    public static IReadOnlyList<StatModifier> Modifiers { get; } = new StatModifier[]
    {
        new(StatKey.BOSS_PCT, StatValueType.FLAT, BossDamagePct, StatSource.Skill, Source),
        new(StatKey.IED_PCT, StatValueType.MULTIPLIER, 1 - IgnoreDefensePct / 100.0, StatSource.Skill, Source),
        new(StatKey.ATT_PCT, StatValueType.PERCENT, AttackPct, StatSource.Skill, Source),
        new(StatKey.MATT_PCT, StatValueType.PERCENT, AttackPct, StatSource.Skill, Source),
        new(StatKey.DAMAGE_PCT, StatValueType.FLAT, DamagePct, StatSource.Skill, Source),
        new(StatKey.CRIT_DAMAGE, StatValueType.FLAT, CritDamagePct, StatSource.Skill, Source),
    };
}
