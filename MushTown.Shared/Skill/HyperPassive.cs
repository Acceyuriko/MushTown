namespace MushTown.Shared;

// The numbers a hyper passive adds to another skill. A boost is a number of the Build's passive block (PassiveValues): the key is the skill that is boosted and the name is "boost." + the WZ field of
// that skill it changes. The code that reads a skill's numbers adds the boost of the skill it works on (Get): it never asks which hyper passive is learned, so the boosted skills have no id branch.
// The fields in use: damR (damage %, in the damage bucket: HitPipeline), dot (the DoT percent: MobWorld.MakeDot), dotTime (DoT seconds: MakeDot), attackCount (segments), ignoreMobpdpR (DEF ignored %: HitPipeline),
// coolTimeR (cooldown cut %: SkillCost.CooldownMs).
public static class SkillBoost
{
    public const string DamR = "damR";
    public const string Dot = "dot";
    public const string DotTime = "dotTime";
    public const string AttackCount = "attackCount";
    public const string IgnoreMobpdpR = "ignoreMobpdpR";
    public const string CoolTimeR = "coolTimeR";

    public static PassiveKey Of(int skill, string field) => new(skill, "boost." + field);

    // The boost the build has on this skill's field (0 when no hyper passive gives one).
    public static int Get(Build build, int skill, string field) => build.Passive(Of(skill, field));

    // The numbers a Matrix boost node gives a skill (BoostSkill): their own names ("node." + field), so they never meet the hyper passives' numbers of the same WZ field (ignoreMobpdpR is in both).
    // DamRFinal is the final damage % (HitPipeline: its own bucket, with the Final Damage sources) and DamRFinalDot the same number for the ticks of the skill's DoT (a boost that says "Excluding Damage Over Time" has only the first);
    // IgnoreMobpdpR is DEF ignored % (its own factor beside the skill's, the mark's and the build's: DamageChain.CombineIedPct), Cr crit rate points (a hit; a tick never crits, except a direct tick: Dot.Direct), TargetPlus more mobs the skill can hit.
    public const string DamRFinal = "damR_5th";
    public const string DamRFinalDot = "damR_5th.dot";
    public const string Cr = "cr";
    public const string TargetPlus = "targetPlus_5th";

    // The final damage % a toggle skill that is on gives the skills whose WZ skillList names it (Mana Overload), under the key of the toggle skill itself: HitPipeline reads it for each id of the hitting skill's skillList.
    public const string ToggleFinal = "toggle.final";

    public static PassiveKey Node(int skill, string field) => new(skill, "node." + field);

    public static int GetNode(Build build, int skill, string field) => build.Passive(Node(skill, field));

    // The Inner Ability's multi-target +1 (InnerAbility Total of AbilityKind.MultiTarget; it belongs to no skill, so skill 0): the client puts it in the Build's passives, TargetCount reads it.
    public static readonly PassiveKey AbilityTargets = new(0, "AbilityTargets");

    // How many mobs a skill's cast takes at most: its WZ mobCount (`baseCount`) + the boost node's targetPlus_5th + the Inner Ability's multi-target +1. Every read of a skill's mobCount goes through here.
    // The Inner Ability's +1 is only for a multi-target skill (baseCount above 1; the official wording "multi-target skill", 未核实): a single-target skill, and a zone with no cap (mobCount 0), do not get it.
    public static int TargetCount(Build build, int skill, int baseCount) => baseCount + GetNode(build, skill, TargetPlus) + (baseCount > 1 ? build.Passive(AbilityTargets) : 0);
}

// The base of a hyper passive (a 4th job passive (listed on page IV) that changes one number of one skill). The skill's own class names the boosted skill (Target) and the field; the number is the
// hyper passive's own WZ common field of the same name at max level (it has one level). SkillPassives gathers it like every passive number.
public abstract class HyperPassive : SkillDef
{
    protected abstract int Target { get; }

    protected abstract string Field { get; }

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (SkillBoost.Of(Target, Field), (int)wz.Value(Field, wz.MaxLevel)) };
}
