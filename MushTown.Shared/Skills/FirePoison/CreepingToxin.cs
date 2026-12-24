using MushTown.Shared;

namespace MushTown.Skills;

// CreepingToxin (211.img 2111013).
// Export:
//   Creeping Toxin (2111013, skill window page III) was added (assets/skill/wz/2111013.json, its icons and its art under assets/skill/wz/2111013/: effect, effect0,
//   hit, the summon lists summoned, stand and die, the pool tiles tile<0..3>_<start|loop|end|end2>_<0|1>, and blast, the effect of its child skill 2111014, whose numbers
//   are in the json's Children). An old export makes the client stop at start (no wz def for the page III id, or no summon art: GameAssets.cs refuses it): run `export`.
//   Its action poisonRegion is read as a script (ExportSpec.ActionScript(): alert 0, 1, 2 of 240 ms each, 720 ms): an old json has no Script and the client stops at its start, so run `export`.
//   Creeping Toxin (211.img, a summon: a totem and a pool) keeps effect, effect0 (a back layer) and hit like the other damage skills, and its summon nodes summoned, stand and die and its
//   pool tiles tile/0..3/<start|loop|end|end2>/<0|1> (its ExportSpec; the client lays the pool out, see GroundZoneFx). It is the PoolTotem skill (SkillTraits; its totem and pools run in MushTown.Server/Skills/FirePoison/CreepingToxin.cs).
//   Its blast, the child node 2111014 (WzSkillData.CreepingToxinBlast), is kept as a child skill (the numbers and the box) and its effect as Art["blast"] of Creeping Toxin.
// Shot:
//   Creeping Toxin (2111013, a summon: a totem and a spreading pool, 60 s) makes no direct hit (its damage is the poison of the pool and the blasts); it judges at once; the totem stands 100 px in front of the character (it needs floor there: no floor, no cast, no MP) and
//   comes up after one tick. The first pool comes up 1.1 s later, then the pool grows 200 px to each side every 0.9 s, 4 times (--flyms 1500 shows the totem and the first pool, 2200 the first
//   steps, 5500 the whole pool of 9 pools; on map 450001010, with mobs standing on one platform, the pool stops at the platform edge); --flyms 61000 shows both gone. --recast <ms> with it casts a
//   Explosion (a fire hit, its own cast art not drawn) at the same place after the --flyms run (use --flyms 6500 so every pool is ripe): every pool its box touches blows up at once (the blast art plays, the MP is paid
//   once), the pools next to them follow 600 ms apart, and each one grows back 1200 ms after its blast. --recast is the time run after the cast (the Explosion judges at 390 ms and one tick): 700 shows the first blasts (about
//   300 ms after), 1900 the chain (about 1500 ms after).
//   A blast bursts in the air, WzSkillData.ToxinBlastRisePx (140 px, from the video BV1qv4y1v7tK at 3:50, 未核实 about 30 px) above the pool's floor: its art and its damage box (the WZ lt/rb of 2111014 are centred on the art's origin) both stand there.
[Skill(WzSkillData.CreepingToxin, StatTables.FirePoisonMage, Page = 2, Slot = 9)]
public sealed class CreepingToxin : SkillDef
{
    public override SkillTraits Traits => SkillTraits.PoolTotem | SkillTraits.SummonDamage;

    public override ExportSpec Export { get; } = Build();

    private static ExportSpec Build()
    {
        var spec = new ExportSpec().ActionScript().Layer("effect0", "effect0")
            .LateList("summon/summoned", "summoned").LateList("summon/stand", "stand").LateList("summon/die", "die");
        for (int k = 0; k < WzSkillData.ToxinTileKinds; k++)
            foreach (string phase in WzSkillData.ToxinPhases)
                for (int layer = 0; layer < WzSkillData.ToxinLayers; layer++)
                    spec.LateList($"tile/{k}/{phase}/{layer}", WzSkillData.ToxinTile(k, phase, layer));
        return spec.LateList("effect", "blast", WzSkillData.CreepingToxinBlast) // the blast child's effect is the pool's blast art
            .Child(WzSkillData.CreepingToxinBlast);
    }
}
