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
}

// The base of a hyper passive (a 4th job passive (listed on page IV) that changes one number of one skill). The skill's own class names the boosted skill (Target) and the field; the number is the
// hyper passive's own WZ common field of the same name at max level (it has one level). SkillPassives gathers it like every passive number.
public abstract class HyperPassive : SkillDef
{
    protected abstract int Target { get; }

    protected abstract string Field { get; }

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (SkillBoost.Of(Target, Field), (int)wz.Value(Field, wz.MaxLevel)) };
}
