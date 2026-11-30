using MushTown.Shared;

namespace MushTown.Skills;

// EmpiricalKnowledge (WZ 80002762, a Mage link skill with no job of its own). In the registry, but on no skill page. Job 0 = no job (a Mage link skill).
// Export:
//   Empirical Knowledge was added (assets/skill/wz/80002762.json: the common formulas x/time/prop/y plus the mark art
//   Art["mob0"], ["mob1"], ["mob2"] under assets/skill/wz/80002762/mob0..2/). The client fails on a missing mark art.
// Shot:
//   --mark <1|2|3> (with --job) stands a demo hero beside the first mob facing it and puts that many Empirical Knowledge stacks
//   on that mob, so the mob/0..2 mark art plays over its head (one picture per stack count).
[Skill(WzSkillData.EmpiricalKnowledge, 0, Hidden = true)]
public sealed class EmpiricalKnowledge : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec()
        .LateList("mob/0", "mob0").LateList("mob/1", "mob1").LateList("mob/2", "mob2"); // the mark loops of 1, 2 and 3 stacks
}
