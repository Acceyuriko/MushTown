using MushTown.Shared;

namespace MushTown.Skills;

// EpicAdventure (212.img 2121053, a hyper skill: "Epic Adventure", the 4th job page of the skill window (page IV)).
// Export:
//   Epic Adventure (2121053, page IV) was added (assets/skill/wz/2121053.json, its icons and its art under assets/skill/wz/2121053/: effect and effect0, the cast layers). WZ has it as info type 50
//   (a party buff) with no info type 10, so the exporter reads its Kind from the spec (Kind(KindBuff)), not from the WZ type. WZ has no action node: the cast has no body pose and no lock. Its `affected`
//   loop (the art on the character while the buff runs) is not saved or drawn. An old export makes the client stop at start (no wz def for the page IV id, GameAssets.cs refuses it): run `export`.
// Rules (SkillTraits.TimedBuff, Fighter.TryCastTimedBuff, GameStats):
//   A timed self buff: the cast pays WZ mpCon (100) and starts the cooldown at once (WZ cooltime 120 s, longer than its time 60 s: it cannot be recast while it runs); for WZ time (60) seconds the character has WZ
//   indieDamR (10) as damage %. WZ writes indieDamR and its text says "Damage: +10%", not "Final Damage", so it goes in the damage bucket (StatKey.DAMAGE_PCT, added with the other damage %), not in the final
//   damage. WZ makes it a party buff (lt/rb 800 x 600): the user's rule (2026-11-18) is that a party skill works on the caster only, so only the caster has it. The buff bar shows the icon with the time left.
//   The time is longer by the character's buff duration % (StatKey.BUFF_DURATION_PCT: Buff Mastery's bufftimeR 50 and the other sources): 60 s x (100 + %) / 100 (the user's call, 2026-12-01). Every TimedBuff skill takes it the same way (Fighter.TryCastTimedBuff).
// Shot:
//   --skill 2121053 --job 210 casts it: the cast layers play on the character (--flyms <ms> ages them) and the buff bar shows its icon with 1:00 left.
[Skill(WzSkillData.EpicAdventure, StatTables.FirePoisonMage, Page = 3, Slot = 19)]
public sealed class EpicAdventure : SkillDef
{
    public override SkillTraits Traits => SkillTraits.TimedBuff | SkillTraits.NoCooldownSkip;

    public override ExportSpec Export { get; } = new ExportSpec().CastAlways().NoHit().Kind(WzSkillData.KindBuff).Layer("effect0", "effect0");
}
