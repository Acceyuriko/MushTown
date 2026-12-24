using MushTown.Shared;

namespace MushTown.Skills;

// Erda Fountain (Skill/40000.img 400001064), the hidden child of Erda Shower: a fixed summon that attacks by itself.
// It is not a skill window cell (WZ invisible=1) and has no V Matrix node: the Erda Shower key with Down places it. Its numbers are read
// at the level of the Erda Shower node (the fountain has no node level of its own).
// Export:
//   The cast art is effect; its hit spark is Erda Shower's hit/0 (the WZ node links every frame there, no own canvas hit), kept by its
//   exporter class, MushTown.Exporter/Skills/ErdaFountain.cs. The summon art and its attack box are the lists and info under
//   summon/attack1: summoned/stand/attack1/die, range lt(-290,-350) rb(290,120), mobCount 10, attackCount 4, attackAfter 630.
//   WZ common gives damage 507+16*x (987% at 30), attackDelay 2900, time 60, cooltime 60 and hpCon 100. WZ has no mpCon.
//   String/Skill.img/400001064 has name and desc but no h, so Effect stays empty (the fountain is hidden; its text is in 400001036/h).
//   Run `export` (the full run) after pulling this: the json is missing otherwise and GameAssets.cs refuses to start.
// Rules (MushTown.Server/Skills/FirePoison/ErdaFountain.cs):
//   A cast takes the old fountain away and puts a new one ToxinFrontPx in front of the caster on the floor under that point. It stays
//   fixed for WZ time 60 s (WZ notIncBuffDuration=1: the summon duration % does not lengthen it), attacks every WZ attackDelay 2900 ms
//   with WZ damage 507+16*x, 4 segments, at most 10 mobs, and its hits set nothing off (SkillTraits.NoHitTriggers, the user's call).
// Unverified (WZ has no data): the place in front (borrowed from Creeping Toxin's totem), needing a floor, and the first attack at
// 2900 ms after it comes up (the ticket's call, 2026-12-05). WZ has no elemAttr: the hits are physical.
// Shot:
//   --skill 400001036 --down --job 210 --clevel 30 --map 450001010 --flyms <ms> casts it through the real Down + skill key path.
//   --flyms 1600: the fountain stands after its summoned art; --flyms 4000: its first attack and the damage numbers.
[Skill(WzSkillData.ErdaFountain, StatTables.FirePoisonMage, Hidden = true)]
public sealed class ErdaFountain : SkillDef
{
    public override SkillTraits Traits => SkillTraits.NoHitTriggers | SkillTraits.SummonDamage;

    public override ExportSpec Export { get; } = new ExportSpec().Kind(WzSkillData.KindActive).NoHit()
        .LateList("summon/summoned", "summoned")
        .LateList("summon/stand", "stand")
        .LateList("summon/attack1", "attack1")
        .LateList("summon/die", "die")
        .LateInfo("summon/attack1/info/mobCount", "mobCount")
        .LateInfo("summon/attack1/info/attackCount", "attackCount")
        .LateInfo("summon/attack1/info/rangeAttack", "rangeAttack")
        .LateInfo("summon/attack1/info/attackAfter", "attackAfter")
        .LateVector("summon/attack1/info/range/lt", "lt")
        .LateVector("summon/attack1/info/range/rb", "rb");
}
