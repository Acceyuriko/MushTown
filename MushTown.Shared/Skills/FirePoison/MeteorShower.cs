using MushTown.Shared;

namespace MushTown.Skills;

// MeteorShower (212.img 2121007).
// Export:
//   Meteor Shower (2121007, skill window page IV) was added (assets/skill/wz/2121007.json, its icons and its art under
//   assets/skill/wz/2121007/: effect, effect0 (the back layer), hit and tile0..tile8 (the nine meteors); Script is the WZ action meteorNew).
//   An old export makes the client stop at start (no wz def for the page IV id, or no meteor art): run `export`.
//   Meteor Shower (212.img, page IV) is a fire damage skill with no ball: effect (the cast, 14 pictures) and effect0 (a back layer behind the character, 21 pictures) are the cast, hit/0 the
//   spark on each mob, and tile/0..8 (nine meteors of 27-31 pictures of 60 ms each: the fall and the explosion) are kept as Art["tile0"]..Art["tile8"] (png under 2121007/tile<i>/); the client lays
//   them out (see MeteorLayout). Its action meteorNew is read as a script (WzSkillData.ActionScripts). Re-run `export` after pulling this: an old export has no 2121007 json or art and GameAssets.cs refuses the page IV id.
// Shot:
//   Meteor Shower (2121007, a fire cast on the whole screen, 12 segments) judges at the action's attack frame (780 ms + one tick): nine meteors (WZ tile/0..8) fall at the cast and land on the mobs in the box
//   round the character (random places when there are fewer than nine), exploding from about 780 ms on, so --flyms 1000 shows the explosions with the segment numbers; the 15 nearest mobs of the map take the
//   segments, near or far (--standoff <px> puts the character that far from the first mob: mobs out of the old box still get numbers); 45 s cooldown.
[Skill(WzSkillData.MeteorShower, StatTables.FirePoisonMage, Page = 3, Slot = 7)]
public sealed class MeteorShower : SkillDef
{
    public override SkillTraits Traits => SkillTraits.WholeMap;

    public override ExportSpec Export { get; } = Build();

    private static ExportSpec Build()
    {
        var spec = new ExportSpec().Layer("effect0", "effect0");
        for (int i = 0; i < WzSkillData.MeteorTiles; i++) spec.List($"tile/{i}", $"tile{i}"); // each frame follows its _outlink: a later meteor reuses the pictures of an earlier one
        return spec;
    }

    // Every meteor has the frames up to the big explosion (MeteorLayout puts that frame on the target).
    public override void Validate(WzSkillData wz)
    {
        for (int i = 0; i < WzSkillData.MeteorTiles; i++)
            if (wz.Art[$"tile{i}"].Frames.Count <= WzSkillData.MeteorImpactFrame)
                throw new InvalidDataException($"skill {wz.SkillId} has no meteor art tile{i} up to frame {WzSkillData.MeteorImpactFrame}: run the exporter (export)");
    }
}
