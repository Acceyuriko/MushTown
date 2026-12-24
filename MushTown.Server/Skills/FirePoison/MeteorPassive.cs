using System.Globalization;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Skills;

// Meteor Shower's passive (212.img 2120013), the server side. The skill's main class, its export and its shot notes are in MushTown.Shared/Skills/FirePoison/MeteorPassive.cs.
// Rules (the code below is where each one lives):
//   A hit may drop a meteor: a Resolved hit listener (Order 20, after Ignite's 10: the order the code has always had), so every WZ hit of the pipeline rolls it (a cast, a Mist Eruption blast, the first
//   hit of a Poison Mist); a DoT tick and Ignite's wall never do. Each mob the skill hit and left alive rolls its own chance (Build passive MeteorPassive.Prop) for one
//   meteor. Meteor Shower itself and the passive's own meteor do not roll (no chain), and a skill with NoHitTriggers (Ifrit) rolls none (the user's call, 2026-11-29).
//   The fall is picked at random (WZ randomHit) and everyone is told at once (MeteorDropEvent); the one hit (WZ damage % at the caster's effective level, 224 at 31) lands on the mob when the fall has run its delayShowDamage
//   (MeteorFall.Due, from the Meteors container). It is one fire hit through MobWorld.ResolveWz, so Ignite may start its wall, and nothing when the mob is gone by now (the others already saw the fall).
//   Needs: the passive's node, loaded in the cast when the Build has the passive (a hit that rolls it may land in the tick loop).
[ServerSkill(WzSkillData.MeteorPassive)]
internal sealed class MeteorPassiveServer : SkillBehavior, IHitListener
{
    public HitStage Stage => HitStage.Resolved;

    public int Order => 20;

    public override IEnumerable<int> Needs(Build build, int castSkill)
    {
        if (build.Passive(MeteorPassive.Prop) > 0) yield return WzSkillData.MeteorPassive;
    }

    public void OnHit(HitContext h)
    {
        if (h.Build.Passive(MeteorPassive.Prop) <= 0 || h.Wz.SkillId == WzSkillData.MeteorShower || h.Wz.SkillId == WzSkillData.MeteorPassive || h.NoHitTriggers) return;
        foreach (var m in h.Targets)
            if (m.Hp > 0 && h.Rng.NextDouble() * 100 < h.Build.Passive(MeteorPassive.Prop)) StartFall(h.World, m, h.Rng, h.Build, h.Attacker, h.CasterX, h.CasterY, h.OnItsOwn);
    }

    private static void StartFall(MobWorld w, Mob m, Random rng, Build build, int attacker, float casterX, float casterY, bool onItsOwn)
    {
        var passive = w.Wz(WzSkillData.MeteorPassive); // loaded in the cast (Needs)
        int variant = rng.Next(WzSkillData.MeteorDrops);
        var (dropX, dropY) = m.AimBounds is { } b ? ((b.Left + b.Right) / 2, b.Bottom) : (m.X, m.Y); // under the middle of its box, at the box's bottom (as MeteorLayout); without a box at its feet
        w.Events.Raise(new MeteorDropEvent(m.Map, dropX, dropY, variant, attacker));
        w.Tree.Meteors.Add(new MeteorFall
        {
            Map = m.Map,
            Uid = m.Uid,
            MsLeft = int.Parse(passive.Info[$"delayShowDamage{variant}"], CultureInfo.InvariantCulture),
            Rng = rng,
            Build = build,
            Pct = (int)passive.Value("damage", passive.LevelIn(build)),
            Attacker = attacker,
            CasterX = casterX,
            CasterY = casterY,
            OnItsOwn = onItsOwn,
            Due = d => Lands(w, d),
        });
    }

    private static void Lands(MobWorld w, MeteorFall d)
    {
        var mob = w.Lives.FirstOrDefault(m => m.Uid == d.Uid && m.Map == d.Map);
        if (mob == null) return;
        foreach (var h in w.ResolveWz(new List<Mob> { mob }, d.Map, d.Rng, d.Build, w.Wz(WzSkillData.MeteorPassive), AttackElement.Fire, 1, d.Pct, d.Attacker, null, d.CasterX, d.CasterY, onItsOwn: d.OnItsOwn))
            w.Strikes.Add((h, d.Attacker));
    }
}
