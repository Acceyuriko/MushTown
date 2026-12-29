using MushTown.Shared;

namespace MushTown.Server;

// A normal ground mob's one WZ type-0 attack (T-20261230002331): attack1's
// timing and lt/rb box, read from the mob JSON. The range is the WZ box, not
// the touch box; facing right mirrors it like MinionKit.Seen.
internal sealed record MobMeleeKit(
    string Action,
    int DurationMs,
    int AttackAfterMs,
    int CooltimeMs, // WZ cooltime, 0 = the normal-attack rule (animation + 1 s)
    int AttackRatio,
    int LtX,
    int LtY,
    int RbX,
    int RbY)
{
    public static MobMeleeKit? Read(MobData mob)
    {
        // Only a normal ground mob with exactly one type-0 slot is this ticket's
        // melee set: bosses, flyers, multi-slot mobs (type 2/7 and disease in X4/X5)
        // and mobs without a WZ range keep to their current behavior.
        if (mob.Boss || mob.Flies || mob.Touch <= 0) return null;
        if (mob.Attacks is not [var attack] || attack.Type != 0 || attack.AttackRatio <= 0 || attack.AttackAfter <= 0) return null;
        if (attack.Range is not { } range || range.LtX is not { } ltX || range.LtY is not { } ltY || range.RbX is not { } rbX || range.RbY is not { } rbY) return null;
        if (ltX == 0 && ltY == 0 && rbX == 0 && rbY == 0) return null; // WZ empty placeholder, not a hit area
        string action = $"attack{attack.Action}";
        var frames = mob.Actions.FirstOrDefault(a => a.Name == action)?.Frames;
        if (frames is not { Count: > 0 }) return null;
        int duration = frames.Sum(f => f.Delay);
        if (duration <= 0 || attack.AttackAfter >= duration) return null;
        return new(action, duration, attack.AttackAfter, attack.Cooltime, attack.AttackRatio, ltX, ltY, rbX, rbY);
    }
}

// The melee clocks, on the mob's object after Mob and LiveMob (it judges from
// where the mob stepped to). A player already inside the WZ range starts the
// attack at once; attackAfter ms in, every living player still inside that
// range takes PADamage x attackRatio / 100 (the client applies DEF and the
// 1 s hurt guard). Without a WZ cooldown the next attack starts 1 s after the
// animation has played (the normal-attack rule). A stun or bind cancels the
// blow not yet struck. The touch damage in MobWorld.MobRuns stays as it was.
internal sealed class MobMeleeBrain : SimComponent
{
    public MobWorld World = null!;
    public Mob Mob = null!;
    public MobMeleeKit Kit = null!;

    private int _cooldownMs; // from one start to the next: WZ cooltime, else the animation plus 1 s
    private int _actionMs;
    private bool _struck;

    public override void Step(int ms)
    {
        if (_cooldownMs > 0) _cooldownMs = Math.Max(0, _cooldownMs - ms);
        if (Mob.Statuses.Immobilized)
        {
            Mob.Acting = false; // the attack is over; a blow not yet struck with it is dropped
            _struck = false;
            return;
        }
        if (Mob.Acting)
        {
            _actionMs += ms;
            if (!_struck && _actionMs >= Kit.AttackAfterMs)
            {
                _struck = true;
                Strike();
            }
            if (_actionMs >= Kit.DurationMs) Mob.Acting = false;
            return;
        }
        if (_cooldownMs > 0 || !FindTarget(out bool faceRight)) return;
        _actionMs = 0;
        _struck = false;
        _cooldownMs = Kit.CooltimeMs > 0 ? Kit.CooltimeMs : Kit.DurationMs + MinionKit.AttackGapMs;
        Mob.Acting = true;
        Mob.FacingRight = faceRight;
        World.PlayMobAction(Mob.Uid, Kit.Action, (sbyte)(faceRight ? 1 : -1));
    }

    // The nearest living player on the map that the WZ range meets while the
    // mob faces him (facing left uses lt/rb as WZ wrote it).
    private bool FindTarget(out bool faceRight)
    {
        faceRight = Mob.FacingRight;
        bool found = false;
        float best = float.MaxValue;
        foreach (var p in World.TickPlayers)
        {
            if (p.map != Mob.Map || World.Players.IsDead(p.id)) continue;
            bool right = p.x > Mob.X ? true : p.x < Mob.X ? false : Mob.FacingRight;
            float d = Math.Abs(p.x - Mob.X);
            if (d >= best || !Reaches(p, right)) continue;
            best = d;
            faceRight = right;
            found = true;
        }
        return found;
    }

    private bool Reaches((int id, int map, float x, float y) p, bool faceRight) =>
        MinionKit.Seen(World.BoxOf(p.id, p.x, p.y), Mob.X, Mob.Y, faceRight).Meets(Kit.LtX, Kit.LtY, Kit.RbX, Kit.RbY);

    private void Strike()
    {
        long damage = Mob.Touch * Kit.AttackRatio / 100;
        foreach (var p in World.TickPlayers)
        {
            if (p.map != Mob.Map || World.Players.IsDead(p.id) || !Reaches(p, Mob.FacingRight)) continue;
            World.MobHurt(Mob, p.id, damage);
        }
    }
}
