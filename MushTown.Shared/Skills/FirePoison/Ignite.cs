using MushTown.Shared;

namespace MushTown.Skills;

// Ignite (210.img 2101010).
// Export:
//   Ignite (2101010, skill window page II) and Teleport Mastery (2111007, page III) were added (assets/skill/wz/2101010.json and 2111007.json, their icons and
//   their art: Ignite has tile0..tile2 (the three flame loops of its fire wall, WZ node 2100010) and hit under assets/skill/wz/2101010/; Teleport Mastery has
//   effect, effect0, hit and mob under assets/skill/wz/2111007/). An old export makes the client stop at start (no wz def for the page II / III ids, or no wall
//   or stun art: GameAssets.cs refuses it): run `export`.
//   Ignite (210.img, a passive) has no art of its own: its fire wall is the node 2100010 (WZ has no link between them, WzSkillData.IgniteWall), whose tile/0..2 (16 looping pictures each)
//   go to Art["tile0"]..Art["tile2"] and hit/0 (the spark on each mob the wall hits) to HitFrames and Art["hit"], all under 2101010/ (see GroundZoneFx.StartWall).
//   The text of both ends with "Can be toggled On/Off": they are always on here (the user's rule for always-on Buffs), so that line is left out (the exporter drops it from the text of every passive: Kind passive).
// Shot:
//   --ignite (with --skill, a fire skill, and --job 210) gives the demo Ignite's chance 100% for the cast, so the fire wall starts at the first mob it hits (with the real
//   chance, 50%, the fixed seed decides); --flyms <ms> then runs the world: the wall stands up after one tick and its DoT hits come every 1.5 s.
[Skill(WzSkillData.Ignite, StatTables.FirePoisonMage, Page = 1, Slot = 8)]
public sealed class Ignite : SkillDef
{
    // The chance, in percent, that a fire skill we cast starts a wall of fire (WZ prop at max level). The wall's other numbers are read by the server from the same node.
    public static readonly PassiveKey Prop = new(WzSkillData.Ignite, "prop");

    public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (Prop, (int)wz.Value("prop", wz.MaxLevel)) };

    // The wall's art is on its own WZ node (WzSkillData.IgniteWall), kept by its exporter class, MushTown.Exporter/Skills/Ignite.cs.
    public override ExportSpec Export { get; } = Build();

    private static ExportSpec Build()
    {
        var spec = new ExportSpec().CastNever();
        for (int i = 0; i < WzSkillData.WallTiles; i++) spec.Require(WzSkillData.GroundTile(i));
        return spec;
    }

    public override void Validate(WzSkillData wz)
    {
        if (wz.HitFrames.Count == 0 || !wz.Art.TryGetValue("hit", out var hit) || hit.Origins.Length != wz.HitFrames.Count || hit.Delays.Length != wz.HitFrames.Count)
            throw new InvalidDataException($"skill {wz.SkillId} has no fire wall hit art: run the exporter (export)");
    }
}
