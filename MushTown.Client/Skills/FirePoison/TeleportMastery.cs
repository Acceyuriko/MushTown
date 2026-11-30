using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client;

// Teleport Mastery (211.img 2111007), the client side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/TeleportMastery.cs.
// Rules:
//   A passive that strikes at the Teleport landing, always on: a cast of it (the local one and a peer's echo) draws no effect/effect0 (ShowsCastFx).
public partial class MushTownGame
{
    [ClientSkill(WzSkillData.TeleportMastery)]
    private sealed class TeleportMasteryView : MushTown.Skills.SkillView
    {
        public override bool ShowsCastFx => false;
    }
}
