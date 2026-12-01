namespace MushTown.Shared;

// The stay time of a summon or a placed object (Creeping Toxin's totem, Ifrit): the WZ `time` at max level, longer by the summon duration % of the character (StatKey.SUMMON_DURATION_PCT: the Union sources).
// The number travels in the Build's passive numbers under SummonDurationPct (it belongs to no skill, so skill 0). Only this life reads it: the DoT time (Build.DotTimePct) and the buff time
// (StatKey.BUFF_DURATION_PCT, read by Fighter.TryCastTimedBuff) are other numbers and never mix with it.
public static class SummonLife
{
    public static readonly PassiveKey SummonDurationPct = new(0, "SummonDurationPct");

    public static int Ms(WzSkillData wz, Build build) => (int)(wz.Value("time", wz.MaxLevel) * 1000 * (100 + build.Passive(SummonDurationPct)) / 100);
}
