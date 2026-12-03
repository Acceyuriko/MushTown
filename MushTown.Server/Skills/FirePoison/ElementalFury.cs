using System.Globalization;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Elemental Fury (40002.img 400021066, a V skill), the server side. The skill's main class, its rules, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/ElementalFury.cs.
// The cast only starts the storm of the caster's Ifrit (IfritBrain.StartFury in Ifrit.cs, which makes the volleys); with no Ifrit up (or hidden: the caster is dead) it does nothing.
[ServerSkill(WzSkillData.ElementalFury)]
internal sealed class ElementalFuryServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        if (c.World.SummonOf(c.Attacker, WzSkillData.Ifrit) is { } ifrit && !ifrit.Unit.Hidden)
            ifrit.Owner.Components.OfType<IfritBrain>().Single().StartFury(c);
        return true;
    }
}
