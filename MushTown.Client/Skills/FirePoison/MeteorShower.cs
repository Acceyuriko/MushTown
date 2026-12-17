using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// Meteor Shower (212.img 2121007), the client side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/MeteorShower.cs.
// Rules (the code below is where each one lives):
//   The cast effect is followed by the nine meteors (WZ tile/0..8) that land round the mobs the client shows (AfterCastFx, SpawnMeteors).
public partial class MushTownGame
{
    [ClientSkill(WzSkillData.MeteorShower)]
    private sealed class MeteorShowerView : MushTown.Skills.SkillView
    {
        public override void AfterCastFx(MushTownGame game, WzSkillData wz, float x, float y, bool facingRight) => game.SpawnMeteors(wz, x, y, facingRight);
    }

    // Meteor Shower's nine meteors (WZ tile/0..8): they fall at the cast and land round the mobs the box holds (MeteorLayout; our own cast and a peer's echo both come here, and each client
    // lays them out from its own mobs, so the places may differ a little between peers). The explosion of a meteor is at its frame 13..17 (780 ms on), when the server judges
    // the segments (the body action's attack frame, 780 ms). Only call this outside the tree step (it adds nodes).
    private void SpawnMeteors(WzSkillData wz, float x, float y, bool facingRight)
    {
        var mobs = _mobs.Values.Where(m => m.Hp > 0).Select(m => new MeteorLayout.Target(m.X, m.Y, m.Frames[0].OriginY));
        var targets = MeteorLayout.Targets(wz, x, y, facingRight, mobs, WzSkillData.MeteorTiles, _rng);
        for (int i = 0; i < targets.Count; i++)
        {
            var art = wz.Art[$"tile{i}"];
            var tex = _textures[art.Frames[WzSkillData.MeteorImpactFrame]];
            var (ax, ay) = MeteorLayout.Anchor(art.Origins[WzSkillData.MeteorImpactFrame], tex.Width, tex.Height, targets[i].X, targets[i].Y, facingRight);
            var meteor = _effects.TakeFx();
            meteor.Frames = art.Frames;
            meteor.Origins = art.Origins;
            meteor.Delays = art.Delays;
            meteor.X = ax; meteor.Y = ay; meteor.FacingRight = facingRight;
        }
    }
}
