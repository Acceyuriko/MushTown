using MushTown.Shared;

namespace MushTown.Skills;

// PoisonNova (40002.img 400021028, a V skill: "Poison Nova", the V page of the skill window (page V, slot 1), T-20261201161934). A V skill stands at the level of its V Matrix node (1 to 30; WzSkillData.LevelIn, Value(field, Build)).
// The server side is MushTown.Server/Skills/FirePoison/PoisonNova.cs (its rules, with every number and what is 未核实); Mist Eruption's blow-up of the clouds is asked of it (MistEruption.cs).
// Export:
//   Poison Nova (400021028, page V) keeps (assets/skill/wz/400021028.json, its icons and its art under assets/skill/wz/400021028/): the common numbers, the String text, the action 5thPoisonNova (read as a script,
//   ExportSpec.ActionScript()), effect (the cast art, 18 frames on the caster), hit (the spark on each struck mob), mob (the DoT head icon), and the art of the clouds, the shootobj layerList (7 of them, each kept as
//   Art["s1"]..Art["c3"]; what they are comes from the video, .dsh/research/poison-nova-visual.md): s1 and b1 are the teal cloud (s1 grows over 6 frames of 90 ms, b1 loops 11 frames of 120 ms), c1 and c2 the yellow
//   cloud that can be blown up (c1 grows, c2 loops), c3 the yellow cloud's blow-up (frames 0 to 6, 660 ms, the cloud, then frames 7 to 15, 1080 ms, the burst), s2 and b2 a green variant (not drawn: 未核实). The flight comes
//   from the shootobj node too: info/start (Vectors["start"], the chest, 0,-170), info/bodyWH (Vectors["bodyWH"], the box of a cloud, 120 x 120) and moveList p1..p15, each the end of one cloud (Vectors["p<n>"], from the
//   caster's feet) and its speed (Info["p<n>v"], 3, 4 or 5): see NovaFlight. The child 400021029 (the explosion of one cloud: damage, mobCount, attackCount, the box lt/rb, x) is kept in Children.
//   An old export makes the client stop at start (no art, no clouds): run `export` (the art of the page V ids also need `export`, A1).
// Rules (the server side has them in full):
//   A cast costs WZ mpCon (500) and starts the cooldown WZ cooltime (25 s). It sends out NovaFlight.Clouds (15) clouds that fly in a ring from the caster's chest at the body action's attack frame (540 ms: the video agrees),
//   at 30 px a second for each WZ v (NovaFlight.SpeedPerV: v 3, 4, 5 take 6.1, 4.6, 3.7 s for the 550 px), and each stands NovaFlight.LingerMs (0.7 s) where it ends and is gone (the video: the clouds go one after another).
//   A mob a cloud touches is struck once per cast: WZ attackCount (12) hits of WZ damage % (250+10*x at level x) and the DoT (WZ dot 300+12*x % every 1 s for 10 s). A cloud is teal and turns yellow when it is WZ w (1) s old
//   (the colour the video shows when the clouds can be blown up); Mist Eruption blows the clouds up from then: each cloud that is still there explodes (its own c3) on the mobs round it, the child's damage % (675+27*x)
//   attackCount (12) times, at most 12 mobs for each cloud and at most 3 explosions on one mob over all the clouds.
//   The traits say what it is (SkillTraits.Clouds: a zone that is a ring of flying clouds; Detonable: Mist Eruption may blow it up): no skill id is named in Mist Eruption's rule.
// Shot (every command is `--shot <png> --map 450001010 --job 210 --skill 400021028 ...`; the V node stands at level 1 in the demo, the free level; the times are the ones of logs/T-20261201161934/README.md):
//   --flyms 500 the clouds are gathered on the chest (s1 over the wait), --flyms 1300 the clouds begin to fly out (teal) and each struck mob shows its 12 numbers once, --flyms 3000 the clouds are yellow and still flying
//   (the slowest take 6.1 s), --flyms 5200 the fast clouds (v 5: 3.7 s and 0.7 s more) are gone, the others are not. The blow-up: `--flyms 100 --step cast:400021028 --step fly:1800 --step cast:2121003 --step fly:300`
//   casts Mist Eruption 1.9 s after the cast (the clouds can be blown up 1 s after they set off, at 640 ms): the shot step casts it without it being learned in the skill window; 300 ms later the clouds are blown up
//   and stopped on their places (only c3's yellow clouds, no cloud flies on); with `--step fly:900` each cloud has played its c3 (the burst), the clouds are gone, the mobs in the boxes show the explosion's numbers.
// Settled by the user (2026-12-03): the numbers of the WZ stand (w 1 s, the explosion 702% at level 1, at most 3 explosions on one mob: a hard cap), Mist Eruption picks the clouds by the bounding rectangle of the ring,
// the explosion takes nothing of Mist Eruption's (no final damage by the target's DoT layers, no hyper passive) and no hyper of Poison Nova's own: only Poison Nova's own damage counts, and the child's mobCount (12)
// is the most mobs one cloud's explosion takes (each cloud explodes on its own; the u cap is over all the clouds).
// 未核实 (the developer's readings; WZ and the user say nothing; the video, .dsh/research/poison-nova-visual.md, settles the speed, the time a cloud lives, the art and the 540 ms):
//   - the speed unit is read from the video to about +-10% (29 to 33 px a second for each v; 30 used); how long a cloud stands (0.7 s: about 0.4 s standing and 0.4 s fading in the video, taken as one number); that the
//     "created" the w of the WZ counts from is the set-off; that a mob's struck-once rule is per cast (WZ hitLimitEveryMob says per mob of the object); what makes a cloud green (s2, b2: the video has about 2 green clouds in 15; not drawn); that the child's own hit art (hit/0) is not used
//     (the hits are Poison Nova's, with its hit art). A blown cloud stops on the client at the blast event (GroundZoneFx.Blow: the flying cloud is not drawn from then on, its c3 plays on the place the server froze it at). A client that enters in
//     the 0.5 s between Mist Eruption's cast and the judge gets no blast events and draws the flying clouds until the Gone event (display only; the server has frozen them at the cast).
//   - the video is the Chinese client: its tooltip says w 2 s, an explosion of 234% and more than 3 explosions on a mob allowed with the excess at -50% final damage; the user kept the WZ's numbers.
//   Every cloud explodes on its own: a separate ResolveWz for each cloud (its own crit and damage rolls for every segment), and the u count is per explosion (a test fixes it).
[Skill(WzSkillData.PoisonNova, StatTables.FirePoisonMage, Page = 4, Slot = 1)]
public sealed class PoisonNova : SkillDef
{
    public override SkillTraits Traits => SkillTraits.Clouds | SkillTraits.Detonable;

    public override ExportSpec Export { get; } = Build();

    private static ExportSpec Build()
    {
        var spec = new ExportSpec().ActionScript();
        foreach (string layer in new[] { "s1", "s2", "b1", "b2", "c1", "c2", "c3" }) spec.List($"shootobj/layerList/{layer}", layer);
        spec.LateVector("shootobj/info/start", "start").LateVector("shootobj/info/bodyWH", "bodyWH");
        for (int n = 1; n <= NovaFlight.Clouds; n++) spec.LateVector($"shootobj/moveList/p{n}/1/pos", $"p{n}").LateInfo($"shootobj/moveList/p{n}/1/v", $"p{n}v");
        return spec.Child(WzSkillData.PoisonNovaBurst).Require("s1", "s2", "b1", "b2", "c1", "c2", "c3").RequireVector("start", "bodyWH").RequireInfo("p1v", "p15v");
    }
}
