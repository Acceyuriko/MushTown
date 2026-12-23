using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Skills;

// Names the client view of the skill with this id: a class in MushTown.Client/Skills/<job>/<skill>.cs, beside the skill's main class in MushTown.Shared (a skill that needs no view of its own has none:
// its WZ art is drawn the plain way). The view gets the game's SkillEffects, which has what an effect needs (the pools, the skills, the mobs, the textures, the dice).
// ClientSkills finds the classes by reflection; every id must have a [Skill] class (ClientSkillTests).
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
internal sealed class ClientSkillAttribute : Attribute
{
    public ClientSkillAttribute(int id) => Id = id;

    public int Id { get; }
}

// What one skill shows differently from the plain way. One instance serves every game: it holds no state (what a view makes lives in the nodes of the world). The plain view is what a skill with no
// class of its own gets. (Not the SkillView record of the skill window: that one is MushTown.Client.SkillView, this one is MushTown.Skills.SkillView.)
internal class SkillView
{
    public static readonly SkillView Plain = new();

    // False: a cast of this skill plays no cast effect (Teleport Mastery: it is always on).
    public virtual bool ShowsCastFx => true;

    // What a cast shows after its cast effect (and before its other layers): the effect nodes the skill adds (Meteor Shower's meteors), for `actor` (SkillFx.Actor: the nodes carry it). Only call this outside the tree step (it adds nodes).
    public virtual void AfterCastFx(SkillEffects fx, WzSkillData wz, float x, float y, bool facingRight, int actor) { }

    // A ball of this skill arrived at (x, y). True: the skill shows its own landing, and the plain landing special is not played (Flame Haze's bursts). Only call this outside the tree step.
    public virtual bool Landed(SkillEffects fx, float x, float y, int actor) => false;
}
