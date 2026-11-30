using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Poison Mist (211.img 2111003), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/PoisonMist.cs.
// Rules (the code below is where each one lives):
//   Cast: a ground zone cast at the caster's feet (x, y): the WZ box lt..rb (mirrored by facing, like every box) with its origin on the caster's feet (not on the ground below: a caster in the air has the box
//   around him), fixed there for `time` seconds at max level, starting at the body action's attack frame (the first tick after it, like a ball's landing). The cast makes no hit itself.
//   Zone (MobWorld.ZoneTick, for every zone of SkillTraits.GroundZone): every mob in the box is poisoned each tick: one that has no DoT of this skill from this caster gets the cast's DoT, one that has it only gets
//   it refreshed (its time starts again, the beat of its ticks stays). So a mob that walks in is poisoned in that very tick, and many zones of one caster give a mob one DoT between them; a DoT of another skill or
//   of another caster does not count. In the tick the zone starts, the cast also hits every mob in the box once (the cast's damage %, one segment, no mob cap: WZ has no mobCount); the mist itself does no damage,
//   only its poison does, through the pipeline in DotTick.
//   The DoT of the cast (MobWorld.MakeDot) is the Mist Eruption passive's when the caster learned it (Mist Eruption's Modifies and DotPct, MistEruption.cs: MistEruption.PoisonMistDot, WZ 2121003 x = 300 at max level:
//   the WZ table of Poison Mist itself still says 240).
//   Flame Haze's mist (FlameHaze.cs) is the same zone with the same numbers.
[ServerSkill(WzSkillData.PoisonMist)]
internal sealed class PoisonMistServer : SkillBehavior
{
    public override bool OnCast(CastContext c)
    {
        var wz = c.Wz;
        c.World.StartZone(c.Map, c.X, c.Y, c.FacingRight, c.Rng, c.Build, wz, c.Element, c.Pct, c.Attacker, c.Dot, (int)(wz.Value("time", wz.MaxLevel) * 1000), wz.AttackDelayMs + MobWorld.TickMs, 0);
        return true;
    }
}
