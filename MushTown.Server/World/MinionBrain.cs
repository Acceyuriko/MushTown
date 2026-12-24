using MushTown.Shared;

namespace MushTown.Server;

// The Zakum summons' own attacks (T-20261222220539; numbers: .dsh/research/zakum-minion-attacks-20261224.md). Punco, Cuzco and Opachu (8800113..8800115)
// play WZ attack1 and, attackAfter ms in, take fixDamR % of the max HP from every living player in the WZ range circle, with WZ disease/level on top (chance: the
// MobSkill's prop). It is a normal attack: the second after a hit blocks it, and it starts one (user 2026-12-24). Cuzco's is Slow, Opachu's Reverse; Punco's poison is
// not made. Boogie (8800111) casts WZ MobSkill 123 (Stun, on each player in lt..rb with its prop) as skill1 ends: a skill, not a normal attack. Its 110 is not made.
// An attack1 comes again 1 s after its animation has played (user 2026-12-24: WZ gives it no cooldown, so it is a normal attack); the Boogie's cast after WZ
// interval (60 s). A summon attacks when a living player is in range and that time is over, and stands while it plays the action; stunned or bound it starts
// nothing and the blow not yet struck is dropped. A player is in range when his feet are; facing right mirrors the range, like the body box [inferred].
internal sealed record MinionMove(
    string Action, // the mob action it plays
    int DurationMs, // that action's time
    int JudgeMs, // from the start of the action to the blow
    int CooldownMs, // from one start to the next
    Func<float, float, bool> Reaches, // a player at (dx, dy) from the mob's feet, as it faces left
    int Pct, // the share of the max HP it takes (0: none)
    int NormalMob, // a normal attack: the mob id, for the hit picture (0: a skill)
    PlayerStatus? Status,
    int Prop) // the chance, in percent, that the status lands
{
    public const int AttackGapMs = 1000; // from the end of an attack1 to the start of the next (user 2026-12-24)

    private const int StunSkill = 123;
    private const int SlowSkill = 126;
    private const int ReverseSkill = 132;

    // The attack of this mob, from its exported data (null: it has none). table: assets/mobskill.json, read only for a mob that attacks.
    public static MinionMove? Read(MobData mob, Func<MobSkillTable> table)
    {
        int Length(string action) => mob.Actions.First(a => a.Name == action).Frames.Sum(f => f.Delay);
        switch (mob.MobId)
        {
            case 8800113 or 8800114 or 8800115 when mob.Attacks is [var attack, ..]:
                {
                    string action = $"attack{attack.Action}";
                    var circle = attack.Range!;
                    int x = circle.SpX!.Value, y = circle.SpY!.Value, r = circle.R;
                    PlayerStatus? status = attack.Disease switch { SlowSkill => PlayerStatus.Slow, ReverseSkill => PlayerStatus.Reverse, _ => null };
                    int time = Length(action);
                    return new(action, time, attack.AttackAfter, time + AttackGapMs, (dx, dy) => (dx - x) * (dx - x) + (dy - y) * (dy - y) <= r * r,
                        attack.FixDamR, mob.MobId, status, status == null ? 0 : table().Find(attack.Disease, attack.Level)!.Prop);
                }
            case 8800111 when mob.Skills?.FirstOrDefault(s => s.Skill == StunSkill) is { } cast:
                {
                    var stun = table().Find(StunSkill, cast.Level)!;
                    string action = $"skill{cast.Action}";
                    int length = Length(action);
                    return new(action, length, length, stun.Interval * 1000,
                        (dx, dy) => dx >= stun.LtX && dx <= stun.RbX && dy >= stun.LtY && dy <= stun.RbY, 0, 0, PlayerStatus.Stun, stun.Prop);
                }
            default:
                return null;
        }
    }
}

// A summon's attack clock, on its mob's object after the mob and LiveMob (so it judges from where the mob stepped to).
internal sealed class MinionBrain : SimComponent
{
    public MobWorld World = null!;
    public Mob Mob = null!;
    public MinionMove Move = null!;

    private int _cooldownMs; // ready as it appears
    private int _actionMs; // ms into the action that plays
    private bool _struck;

    public override void Step(int ms)
    {
        _cooldownMs -= ms;
        if (Mob.Statuses.Immobilized) // the action is over, a blow not yet struck with it
        {
            Mob.Acting = false;
            return;
        }
        if (Mob.Acting)
        {
            _actionMs += ms;
            if (!_struck && _actionMs >= Move.JudgeMs)
            {
                _struck = true;
                Strike();
            }
            if (_actionMs >= Move.DurationMs) Mob.Acting = false;
            return;
        }
        if (_cooldownMs > 0 || InRange().Count == 0) return;
        _cooldownMs = Move.CooldownMs;
        _actionMs = 0;
        _struck = false;
        Mob.Acting = true;
        World.PlayMobAction(Mob.Uid, Move.Action);
    }

    // The living players of the map its attack reaches now.
    private List<int> InRange() => World.TickPlayers
        .Where(p => p.map == Mob.Map && !World.Players.IsDead(p.id) && Move.Reaches(Mob.FacingRight ? Mob.X - p.x : p.x - Mob.X, p.y - Mob.Y))
        .Select(p => p.id).ToList();

    private void Strike()
    {
        foreach (int id in InRange())
        {
            PlayerStatus? status = Move.Status != null && Random.Shared.Next(100) < Move.Prop ? Move.Status : null;
            if (Move.Pct > 0 || status != null)
                World.Events.Raise(new FixedHurtEvent(Mob.Map, Move.Pct, id, Status: status, NormalMob: Move.NormalMob));
        }
    }
}
