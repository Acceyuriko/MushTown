namespace MushTown.Shared;

// The damage % against a mob that has an abnormal status (the Inner Ability word "Abnormal Status Damage": StatKey.STATUS_DAMAGE_PCT, the wiki's
// "% Damage to monsters inflicted with Abnormal Status"). It is a damage % (it adds to the damage bucket with the other damage %: nothing here says
// "final damage"), and the judge adds it for the mobs MobStatuses.HasBurningTarget counts (damage over time, stun, freeze, darkness, paralysis; a
// DoT or stun that lands with this very hit counts too, and so does a DoT tick): the same test as Burning Magic's (HitPipeline Frame.Burning). The
// default of this ticket, not asked of the user (未核实): the Fire/Poison mage keeps its own DoT on the mobs, so for it the word nearly always works.
// The number travels in the Build's passive numbers under Pct (it belongs to no skill, so skill 0, like SummonLife.SummonDurationPct): the Build's byte layout does not change.
public static class StatusDamage
{
    public static readonly PassiveKey Pct = new(0, "StatusDamagePct");
}
