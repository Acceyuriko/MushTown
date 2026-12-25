using MushTown.Shared;

namespace MushTown.Server;

// The Zakum summons' own attacks (T-20261222220539, T-20261224201227; numbers: .dsh/research/zakum-minion-attacks-20261224.md). Punco, Cuzco and Opachu
// (8800113..8800115) play WZ attack1 and, attackAfter ms in, take fixDamR % of the max HP from every living player in the WZ range circle, with WZ disease/level on
// top (chance: the MobSkill's prop): Punco's Poison, Cuzco's Slow, Opachu's Reverse. It is a normal attack: the second after a hit blocks it, and it starts one
// (user 2026-12-24). Boogie (8800111) casts, as skill1 ends, its two WZ MobSkills, each when its own interval is over, in WZ list order: 110 (every summon in
// lt..rb, itself too, does x % of its body damage for time s; not the body or the arms: user 2026-12-25) and 123 (Stun on each player in lt..rb with its prop): skills, not normal attacks.
// An attack1 comes again 1 s after its animation has played (user 2026-12-24: WZ gives it no cooldown, so it is a normal attack). A summon acts when what it
// needs is there (a living player in range; the power-up always finds the caster) and that time is over, and stands while it plays the action; stunned or bound it
// starts nothing and the blow not yet struck is dropped. A player is in range when his hit box (CharaBox) meets it; facing right mirrors the range, like the body
// box [inferred].
// The Pachu (8800116) has no attack while it lives: at WZ selfDestruction.hp it dies (HitPipeline), and attack1 info attackAfter ms into its death (die1 is the
// attack1 frames) it takes fixDamR % from every living player in the WZ box and blinds him (disease 136). It is its attack1, so a normal attack like the others.
internal sealed record MinionMove(
    string Action, // the mob action it plays
    int DurationMs, // that action's time
    int JudgeMs, // from the start of the action to the blow
    int CooldownMs, // from one start to the next
    Func<CharaBox, bool>? Reaches, // a player's hit box, px from the mob's feet, as it faces left; null: it takes no player (the power-up)
    int Pct, // the share of the max HP it takes (0: none)
    int NormalMob, // a normal attack: the mob id, for the hit picture (0: a skill)
    PlayerStatus? Status,
    int Prop, // the chance, in percent, that the status lands
    MobPowerUp? Power = null);

// MobSkill 110: the summons in the box (px from the caster's feet) do Pct % of their body damage for Ms.
internal sealed record MobPowerUp(int LtX, int LtY, int RbX, int RbY, int Pct, int Ms);

// The Pachu's blow as it dies: at Hp or less it dies; JudgeMs into the death the blow lands.
internal sealed record SelfBlast(long Hp, int JudgeMs, Func<CharaBox, bool> Reaches, int Pct, int NormalMob, PlayerStatus Status, int Prop);

// What a summon does by itself: the moves it makes while it lives, and its blow as it dies (null: none).
internal sealed record MinionKit(IReadOnlyList<MinionMove> Moves, SelfBlast? Blast)
{
    public const int AttackGapMs = 1000; // from the end of an attack1 to the start of the next (user 2026-12-24)

    private const int PowerUpSkill = 110;
    private const int StunSkill = 123;
    private const int PoisonSkill = 125;
    private const int SlowSkill = 126;
    private const int ReverseSkill = 132;
    private const int BlindSkill = 136;

    private static PlayerStatus? StatusOf(int disease) => disease switch
    {
        PoisonSkill => PlayerStatus.Poison,
        SlowSkill => PlayerStatus.Slow,
        ReverseSkill => PlayerStatus.Reverse,
        BlindSkill => PlayerStatus.Blind,
        _ => null,
    };

    // What this mob does, from its exported data. table: assets/mobskill.json, read only for a mob that needs it.
    public static MinionKit Read(MobData mob, Func<MobSkillTable> table)
    {
        int Length(string action) => mob.Actions.First(a => a.Name == action).Frames.Sum(f => f.Delay);
        var moves = new List<MinionMove>();
        SelfBlast? blast = null;
        switch (mob.MobId)
        {
            case 8800113 or 8800114 or 8800115 when mob.Attacks is [var attack, ..]:
                {
                    string action = $"attack{attack.Action}";
                    var circle = attack.Range!;
                    int x = circle.SpX!.Value, y = circle.SpY!.Value, r = circle.R;
                    var status = StatusOf(attack.Disease);
                    int time = Length(action);
                    moves.Add(new(action, time, attack.AttackAfter, time + AttackGapMs, who => who.MeetsCircle(x, y, r),
                        attack.FixDamR, mob.MobId, status, status == null ? 0 : table().Find(attack.Disease, attack.Level)!.Prop));
                    break;
                }
            case 8800111 when mob.Skills != null:
                foreach (var cast in mob.Skills)
                {
                    if (cast.Skill is not (PowerUpSkill or StunSkill)) continue;
                    var skill = table().Find(cast.Skill, cast.Level)!;
                    string action = $"skill{cast.Action}";
                    int length = Length(action);
                    int ltX = skill.LtX!.Value, ltY = skill.LtY!.Value, rbX = skill.RbX!.Value, rbY = skill.RbY!.Value;
                    moves.Add(cast.Skill == StunSkill
                        ? new(action, length, length, skill.Interval * 1000, who => who.Meets(ltX, ltY, rbX, rbY), 0, 0, PlayerStatus.Stun, skill.Prop)
                        : new(action, length, length, skill.Interval * 1000, null, 0, 0, null, 0, new(ltX, ltY, rbX, rbY, skill.X, skill.Time * 1000)));
                }
                break;
            case 8800116 when mob.SelfDestruction is { } end && mob.Attacks is [var attack, ..]:
                {
                    var box = attack.Range!;
                    int left = box.LtX!.Value, top = box.LtY!.Value, right = box.RbX!.Value, bottom = box.RbY!.Value;
                    blast = new(end.Hp, attack.AttackAfter, who => who.Meets(left, top, right, bottom), attack.FixDamR, mob.MobId,
                        StatusOf(attack.Disease)!.Value, table().Find(attack.Disease, attack.Level)!.Prop);
                    break;
                }
        }
        return new(moves, blast);
    }

    // The player's hit box as a mob at (x, y) facing that way sees it: from its feet, turned to face left.
    public static CharaBox Seen(CharaBox who, float x, float y, bool facingRight) =>
        facingRight ? new(x - who.Right, who.Top - y, x - who.Left, who.Bottom - y) : new(who.Left - x, who.Top - y, who.Right - x, who.Bottom - y);
}

// A summon's attack clocks, on its mob's object after the mob and LiveMob (so it judges from where the mob stepped to).
internal sealed class MinionBrain : SimComponent
{
    public MobWorld World = null!;
    public Mob Mob = null!;
    public IReadOnlyList<MinionMove> Moves = null!;

    private int[]? _cooldownMs; // ready as it appears
    private MinionMove? _move; // the one that plays
    private int _actionMs; // ms into the action that plays
    private bool _struck;

    public override void Step(int ms)
    {
        _cooldownMs ??= new int[Moves.Count];
        for (int i = 0; i < _cooldownMs.Length; i++) _cooldownMs[i] -= ms;
        if (Mob.Statuses.Immobilized) // the action is over, a blow not yet struck with it
        {
            Mob.Acting = false;
            return;
        }
        if (Mob.Acting)
        {
            _actionMs += ms;
            if (!_struck && _actionMs >= _move!.JudgeMs)
            {
                _struck = true;
                Strike(_move);
            }
            if (_actionMs >= _move!.DurationMs) Mob.Acting = false;
            return;
        }
        for (int i = 0; i < Moves.Count; i++)
        {
            var move = Moves[i];
            if (_cooldownMs[i] > 0 || move.Reaches != null && InRange(move).Count == 0) continue;
            _cooldownMs[i] = move.CooldownMs;
            _move = move;
            _actionMs = 0;
            _struck = false;
            Mob.Acting = true;
            World.PlayMobAction(Mob.Uid, move.Action);
            return;
        }
    }

    // The living players of the map this move reaches now.
    private List<int> InRange(MinionMove move) => World.TickPlayers
        .Where(p => p.map == Mob.Map && !World.Players.IsDead(p.id) && move.Reaches!(MinionKit.Seen(World.BoxOf(p.id, p.x, p.y), Mob.X, Mob.Y, Mob.FacingRight)))
        .Select(p => p.id).ToList();

    private void Strike(MinionMove move)
    {
        if (move.Power is { } power)
        {
            World.PowerUp(Mob, power);
            return;
        }
        foreach (int id in InRange(move))
        {
            PlayerStatus? status = move.Status != null && Random.Shared.Next(100) < move.Prop ? move.Status : null;
            if (move.Pct > 0 || status != null)
                World.Events.Raise(new FixedHurtEvent(Mob.Map, move.Pct, id, Status: status, NormalMob: move.NormalMob));
        }
    }
}
