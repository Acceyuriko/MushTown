using MushTown.Shared;

namespace MushTown.Server;

// A normal ground mob's WZ attacks (T-20261230002331/2332/2333): one type-0
// melee slot, one type-2 shot slot, one type-7 instant range slot, or a 0+0 /
// 0+2 pair. The lt/rb box, shot start (sp), range and bullet speed come from the
// mob JSON; facing right mirrors them like MinionKit.Seen. X5: type 7 is a
// project rule (WZ has no angle algorithm): the mirrored range box meets the
// player's box AND his box centre is at least rotateMinDistance from sp; its
// rotate angles only turn the client's effect. 8643007's second type-0 slot
// (disease 123 level 4 = Stun 3 s) is read through the MobSkill table.
internal enum MobAttackKind { Melee, Ball, Rotate }

internal sealed record MobAttackMove(
    MobAttackKind Kind,
    string Action,
    int DurationMs,
    int AttackAfterMs,
    int CooltimeMs,
    int AttackRatio,
    int LtX,
    int LtY,
    int RbX,
    int RbY,
    int SpX,
    int SpY,
    int Range,
    int BulletSpeed,
    int RotateMinDistance = 0,
    PlayerStatus? Status = null,
    int StatusMs = 0)
{
    // WZ gives a type-2 shot no hit box. The shot is a horizontal swept segment at
    // its start height with this band: the tallest normal sp (-118, 8641002) still
    // meets a standing 50 px CharaBox on the same ground; a player far above is missed.
    public const float BallHalfWidth = 24f;
    public const float BallHalfHeight = 80f;

    public bool Reaches(float mobX, float mobY, CharaBox who, bool facingRight)
    {
        if (Kind == MobAttackKind.Ball)
        {
            float spX = facingRight ? -SpX : SpX;
            float startX = mobX + spX;
            float endX = startX + (facingRight ? Range : -Range);
            float y = mobY + SpY;
            return who.Left <= Math.Max(startX, endX) + BallHalfWidth
                && who.Right >= Math.Min(startX, endX) - BallHalfWidth
                && who.Top <= y + BallHalfHeight && who.Bottom >= y - BallHalfHeight;
        }
        var seen = MinionKit.Seen(who, mobX, mobY, facingRight);
        if (!seen.Meets(LtX, LtY, RbX, RbY)) return false;
        if (Kind == MobAttackKind.Melee) return true;
        // Type 7: the dead zone around the WZ launch point sp (project rule).
        float dx = (seen.Left + seen.Right) / 2f - SpX, dy = (seen.Top + seen.Bottom) / 2f - SpY;
        return dx * dx + dy * dy >= (float)RotateMinDistance * RotateMinDistance;
    }
}

internal sealed record MobAttackKit(IReadOnlyList<MobAttackMove> Moves)
{
    public const int StunDisease = 123; // 8643007's second slot: MobSkill 123 level 4 (Stun, time 3 s, prop 100)
    public const int StunDiseaseLevel = 4;

    // table: assets/mobskill.json, read only when a slot carries the Stun disease.
    public static MobAttackKit? Read(MobData mob, Func<MobSkillTable>? table = null)
    {
        // Only a normal ground mob with one slot or the 0+0 / 0+2 pair is this
        // set: bosses, flyers, other multi-slot mobs and mobs without the WZ data
        // keep their current behavior. A type-7 slot only stands alone.
        if (mob.Boss || mob.Flies || mob.Touch <= 0) return null;
        if (mob.Attacks is not { Count: > 0 } attacks || attacks.Count > 2) return null;
        if (attacks.Count == 2 && (attacks[0].Type != 0 || attacks[1].Type is not (0 or 2))) return null;
        var moves = new List<MobAttackMove>(attacks.Count);
        foreach (var attack in attacks)
        {
            if (!string.IsNullOrEmpty(attack.ElemAttr)) return null; // a mob's attack element is not supported
            PlayerStatus? status = null;
            int statusMs = 0;
            if (attack.Disease != 0)
            {
                if (attack.Disease != StunDisease || attack.Level != StunDiseaseLevel) return null;
                var skill = table?.Invoke().Find(StunDisease, StunDiseaseLevel);
                if (skill is not { Time: > 0 }) return null; // no MobSkill 123/4 in the table: the kit is not read
                status = PlayerStatus.Stun;
                statusMs = skill.Time * 1000;
            }
            if (attack.AttackRatio <= 0 || attack.AttackAfter <= 0) return null;
            string action = $"attack{attack.Action}";
            var frames = mob.Actions.FirstOrDefault(a => a.Name == action)?.Frames;
            if (frames is not { Count: > 0 }) return null;
            int duration = frames.Sum(f => f.Delay);
            if (duration <= 0 || attack.AttackAfter >= duration) return null;
            if (attack.Type == 0)
            {
                if (attack.Range is not { } range || range.LtX is not { } ltX || range.LtY is not { } ltY || range.RbX is not { } rbX || range.RbY is not { } rbY) return null;
                if (ltX == 0 && ltY == 0 && rbX == 0 && rbY == 0) return null; // WZ empty placeholder, not a hit area
                moves.Add(new(MobAttackKind.Melee, action, duration, attack.AttackAfter, attack.Cooltime, attack.AttackRatio, ltX, ltY, rbX, rbY, 0, 0, 0, 0, 0, status, statusMs));
            }
            else if (attack.Type == 2)
            {
                if (attack.Range is not { } range || range.SpX is not { } spX || range.SpY is not { } spY || range.R <= 0 || attack.BulletSpeed <= 0) return null;
                var balls = mob.AttackBalls?.FirstOrDefault(b => b.Name == action)?.Frames;
                if (balls is not { Count: > 0 }) return null; // the client draws mobball/<mobId>/<action>; a missing ball would throw there
                moves.Add(new(MobAttackKind.Ball, action, duration, attack.AttackAfter, attack.Cooltime, attack.AttackRatio, 0, 0, 0, 0, spX, spY, range.R, attack.BulletSpeed, 0, status, statusMs));
            }
            else if (attack.Type == 7)
            {
                if (attack.Range is not { } range || range.LtX is not { } ltX || range.LtY is not { } ltY || range.RbX is not { } rbX || range.RbY is not { } rbY || range.SpX is not { } spX || range.SpY is not { } spY) return null;
                if (ltX == 0 && ltY == 0 && rbX == 0 && rbY == 0) return null; // WZ empty placeholder, not a hit area
                if (attack.RotateMinAngle <= 0 || attack.RotateMaxAngle < attack.RotateMinAngle || attack.RotateMinDistance < 0) return null;
                if (mob.AttackEffects?.FirstOrDefault(e => e.Name == action)?.Frames is not { Count: > 0 }) return null; // the client draws it
                moves.Add(new(MobAttackKind.Rotate, action, duration, attack.AttackAfter, attack.Cooltime, attack.AttackRatio, ltX, ltY, rbX, rbY, spX, spY, 0, 0, attack.RotateMinDistance, status, statusMs));
            }
            else return null;
        }
        return new(moves);
    }
}

// The attack clocks, on the mob's object after Mob and LiveMob (it judges from
// where the mob stepped to). Each ready slot has its own cooldown; the nearest
// living player in reach of one starts the first ready slot in WZ order that
// reaches him (0+2: melee inside its box, shot while he is farther inside r).
// attackAfter ms in, a melee slot takes PADamage x attackRatio / 100 from every
// player in its WZ box, a shot slot fires one ball. Without a WZ cooldown the
// next attack starts 1 s after the animation played. A stun or bind cancels the
// blow not yet struck. The touch damage in MobWorld.MobRuns stays as it was.
internal sealed class MobAttackBrain : SimComponent
{
    public MobWorld World = null!;
    public Mob Mob = null!;
    public MobAttackKit Kit = null!;

    private int[]? _cooldownMs; // from one start to the next: WZ cooltime, else the animation plus 1 s
    private int _move;
    private int _actionMs;
    private bool _struck;

    public override void Step(int ms)
    {
        _cooldownMs ??= new int[Kit.Moves.Count];
        for (int i = 0; i < _cooldownMs.Length; i++) _cooldownMs[i] = Math.Max(0, _cooldownMs[i] - ms);
        if (Mob.Statuses.Immobilized)
        {
            Mob.Acting = false; // the attack is over; a blow not yet struck with it is dropped
            _struck = false;
            return;
        }
        if (Mob.Acting)
        {
            _actionMs += ms;
            var move = Kit.Moves[_move];
            if (!_struck && _actionMs >= move.AttackAfterMs)
            {
                _struck = true;
                Strike(move);
            }
            if (_actionMs >= move.DurationMs) Mob.Acting = false;
            return;
        }
        if (!FindTarget(out bool faceRight, out int slot)) return;
        var chosen = Kit.Moves[slot];
        _cooldownMs[slot] = chosen.CooltimeMs > 0 ? chosen.CooltimeMs : chosen.DurationMs + MinionKit.AttackGapMs;
        _move = slot;
        _actionMs = 0;
        _struck = false;
        Mob.Acting = true;
        Mob.FacingRight = faceRight;
        World.PlayMobAction(Mob.Uid, chosen.Action, (sbyte)(faceRight ? 1 : -1));
    }

    private bool FindTarget(out bool faceRight, out int slot)
    {
        faceRight = Mob.FacingRight;
        slot = -1;
        bool found = false;
        float best = float.MaxValue;
        foreach (var p in World.TickPlayers)
        {
            if (p.map != Mob.Map || World.Players.IsDead(p.id)) continue;
            bool right = p.x > Mob.X ? true : p.x < Mob.X ? false : Mob.FacingRight;
            float d = Math.Abs(p.x - Mob.X);
            if (d >= best) continue;
            int s = UsableSlot(World.BoxOf(p.id, p.x, p.y), right);
            if (s < 0) continue;
            best = d;
            faceRight = right;
            slot = s;
            found = true;
        }
        return found;
    }

    private int UsableSlot(CharaBox who, bool faceRight)
    {
        for (int i = 0; i < Kit.Moves.Count; i++)
            if (_cooldownMs![i] <= 0 && Kit.Moves[i].Reaches(Mob.X, Mob.Y, who, faceRight)) return i;
        return -1;
    }

    private void Strike(MobAttackMove move)
    {
        if (move.Kind == MobAttackKind.Ball)
        {
            World.LaunchMobBall(Mob, move);
            return;
        }
        long damage = Mob.Touch * move.AttackRatio / 100;
        foreach (var p in World.TickPlayers)
        {
            if (p.map != Mob.Map || World.Players.IsDead(p.id)) continue;
            if (!move.Reaches(Mob.X, Mob.Y, World.BoxOf(p.id, p.x, p.y), Mob.FacingRight)) continue;
            World.MobHurt(Mob, p.id, damage, move.Status, move.StatusMs);
        }
    }
}
