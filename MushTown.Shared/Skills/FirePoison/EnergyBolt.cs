using MushTown.Shared;

namespace MushTown.Skills;

// EnergyBolt (200.img 2001008).
// Export: a 1st job skill (200.img): its json and icons are exported by the generic path (assets/skill/wz/<id>.json and icons; the numbers come from the WZ `common` formulas).
// Export:
//   Energy Bolt (2001008), Poison Mist (2111003) and Elemental Adaptation (2111011) got a body action script (ExportSpec.ActionScript(): the
//   json has Script, like Poison Breath's). An old json has none and GameAssets.cs refuses it: run `export`.
// Shot:
//   --flyms <ms> (with --skill, a WZ skill that throws a ball) lets the world run that long after the cast, in 16 ms
//   steps like the game: 0 (the default) shows the cast the moment it is thrown; a value before the body action's
//   attack frame (Energy Bolt: 390 ms) shows only the cast effect; from that frame it shows the ball at the caster,
//   the flight time (Projectile.FlightMs) shows the explosion, and the numbers come one server tick (100 ms) later.
//   The big blue shape in front of the caster in these shots is the cast effect (the WZ effect node), not a second ball.
[Skill(WzSkillData.EnergyBolt, StatTables.FirePoisonMage, Page = 0, Slot = 0)]
public sealed class EnergyBolt : SkillDef
{
    public override ExportSpec Export { get; } = new ExportSpec().ActionScript().Ball();
}
