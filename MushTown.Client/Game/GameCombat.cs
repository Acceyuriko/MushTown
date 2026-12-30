using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Combat: what happens to the character (a mob's touch, the hurt pose and tint) and what a kill gives (EXP), plus the pushes of our state to the server.
public partial class MushTownGame
{
    private static readonly Color HurtPurple = new(200, 130, 255);

    // Drawn see-through (Ethereal Form runs), here and, through the State flag, on the other screens. The dead are drawn as ghosts: no see-through (the buff itself runs on, like every timed buff).
    private bool OwnFaded => _combat.Fighter.BuffInvincible && !_combat.Death.Dead;

    // The player id the world knows this player by: the server's, or 0 in the local world.
    private int MyId => _network.Client != null && _network.Client.Connected ? _network.Client.PlayerId : 0;

    // The player's Arcane Force: the stat snapshot's ARCANE_POWER (the equipped symbols' ARC and the worn gear's: the totems, T-20261114000523, T-20261211095050).
    // A map with a barrierArc then scales the touch damage by it (MobTouch.ArcaneForce).
    private int PlayerArc => (int)_stats.IntValue(StatKey.ARCANE_POWER);

    // One touch that landed on us: the mob's attack goes through DEF (MobTouch) and the damage-taken
    // zone, the number shows what got through, death respawns at the map spawn with full pools (buffs
    // stay). Returns true on death: the caller drops the rest of the frame's touches (judged at the
    // corpse, not the spawn). A Touch-0 mob is harmless.
    // The touch rolls the dodge first (MobTouch.DodgeChance): a dodged touch does no damage, no knockback and
    // no hit pose, but it starts the same invincible window as a hit; the word Miss rises. dodgeRoll (0..1) is the roll; the shots pass one.
    // The Zakum ground fire (T-20261222220528) comes this way too, but takes a share of the max HP: no dodge, no DEF, no Magic Guard.
    // status: the disease of a normal mob's slot (8643007 attack2: Stun 3 s, T-20261230002333); it lands only when the blow did
    // (a dodge, an invincible player and a death take none).
    private bool ApplyHurt(long mobAtk, int mobUid, int mobId, double? dodgeRoll = null, PlayerStatus? status = null, int statusMs = 0)
    {
        var chara = _save?.Slots[_slot];
        if (chara == null || !_combat.Hurt.CanBeHit(_combat.Death.Dead, _combat.Fighter.Invincible)) return false; // CLI sessions have no one to hurt, a tombstone cannot be hit, and an invincible player (the second after a hit, Ethereal Form, just revived in a boss room) is not hit (so no dodge either)
        var mob = _mobData[mobId];
        bool fire = mobId == BossFight.FlameMobId;
        if (!fire && mobAtk > 0 && (dodgeRoll ?? _rng.NextDouble()) * 100.0
            < MobTouch.DodgeChance(_stats.IntValue(StatKey.DEX), _stats.IntValue(StatKey.LUK), mob.Acc, mob.Level, chara.Level))
        {
            var miss = TakeNumber();
            miss.Text = "Miss"; miss.Skin = FloatingNumber.HurtSkin;
            miss.X = _mover.X; miss.Y = _mover.Y - 90;
            _combat.Hurt.Dodge(); // the invincible time of a hit, without its pose
            return false;
        }
        long damage = fire ? MaxHpNow() * BossFight.FlameDamagePct / 100 : mobAtk <= 0 ? 0 : DamageChain.TakenDamage(_stats,
            MobTouch.Damage(mobAtk, mob.Level, chara.Level, OwnDef(), _mapSession.Map.Info.BarrierArc, PlayerArc, _rng.NextDouble()));
        long dealt = _combat.Hurt.Apply(chara, damage, fire ? 0 : MagicGuardPct(chara)); // Magic Guard: MP pays its share, HP the rest
        if (dealt == 0) return false; // invincible or harmless touch: no number, no death
        var num = TakeNumber();
        num.Text = dealt.ToString(); num.Skin = FloatingNumber.HurtSkin;
        num.X = _mover.X; num.Y = _mover.Y - 90;
        if (chara.Hp == 0)
        {
            Die();
            return true;
        }
        CancelRopeLift(); // a hit drops the rise (the knock below takes over the feet)
        if (_mobs.TryGetValue(mobUid, out var source)
            && HurtGuard.KnocksBack(100 - OwnKnockbackResistance(), _rng.Next(100)))
            _mover.Knock(HurtGuard.KnockDir(_mover.X, source.X));
        if (status is { } st) ApplyPlayerStatus(st, overrideMs: statusMs);
        return false;
    }

    // An attack that takes a share of the max HP (FixedHurtEvent): no DEF, no dodge, no shove, and Magic Guard pays none of it. The active invincibility (an invincible
    // buff, or just revived in a boss room) blocks all of them, damage and status. A boss attack or skill (the Zakum arms' slam and clap, the body's explosion, the
    // Boogie's stun) goes through the passive one (the second after a touch) and starts none (HurtGuard). A summon's attack1 (NormalMob) is a normal attack: the
    // passive second blocks it, damage and status, and a hit starts one (user 2026-12-24).
    private float _pullLeftMs;
    private float _pullToX;
    private bool _pullCounterable; // Value=1 wind suction (Vellum/Queen): walk-resistible, bidirectional, no CannotAct/facing lock.

    internal bool Pulling => _pullLeftMs > 0f;
    internal void ClearPull() { _pullLeftMs = 0f; _pullCounterable = false; }

    internal void StartPull(float toX, float ms, bool counterable = false)
    {
        _pullToX = toX;
        _pullLeftMs = ms;
        _pullCounterable = counterable;
    }

    internal void StepPull(float dtMs)
    {
        if (_pullLeftMs <= 0f) return;
        if (_combat.Death.Dead || _combat.Fighter.Invincible) { ClearPull(); return; }
        _pullLeftMs = Math.Max(0f, _pullLeftMs - dtMs);
        float speed = _pullCounterable
            ? CraData.VellumDeepBreathPullSpeedPxPerSec
            : GolluxData.SeducePullSpeedPxPerSec;
        float step = speed * (dtMs / 1000f);
        float dx = _pullToX - _mover.X;
        float nextX = Math.Abs(dx) <= step ? _pullToX : _mover.X + Math.Sign(dx) * step;
        // Clamp across the full map X span and advance Ground along consecutive foothold segments
        // (fixes 90px segment stalls in Vellum Deep Breath, Queen Inhale, and Queen Black Hole).
        var map = _mapSession.Map;
        if (map is { Info: { } info } && info.VrRight > info.VrLeft)
            nextX = Math.Clamp(nextX, info.VrLeft, info.VrRight);
        if (_mover.Ground != null)
        {
            var nextFh = map?.Footholds != null
                ? SceneMath.GroundBelow(map.Footholds, (int)Math.Round(nextX), (int)Math.Ceiling(_mover.Y) - 2)
                : null;
            float nextGroundY = nextFh != null ? SceneMath.FootholdY(nextFh, (int)Math.Round(nextX)) : float.NaN;
            if (nextFh != null && Math.Abs(nextGroundY - _mover.Y) <= 12f)
            {
                _mover.Ground = nextFh;
                _mover.Y = nextGroundY;
            }
            else
            {
                float lo = Math.Min(_mover.Ground.X1, _mover.Ground.X2), hi = Math.Max(_mover.Ground.X1, _mover.Ground.X2);
                nextX = Math.Clamp(nextX, lo, hi);
            }
        }
        _mover.X = nextX;
        // Counterable wind suction keeps active across its full duration so crossing the source pulls from both sides.
        if (!_pullCounterable && Math.Abs(_pullToX - _mover.X) <= 0.01f) ClearPull();
        if (!_pullCounterable) _mover.FacingRight = dx > 0f;
        if (_pullLeftMs <= 0f) _pullCounterable = false;
    }

    private void ApplyFixedHurt(FixedHurtEvent e)
    {
        var chara = _save?.Slots[_slot];
        if (chara == null || e.Map != _mapSession.Id || _combat.Death.Dead || (_combat.Fighter.Invincible && !e.IgnoreInvincible)) return;
        bool normal = e.NormalMob != 0;
        if (normal && _combat.Hurt.Invincible && !e.IgnoreInvincible) return;
        if (e.ShakeForce > 0) _shake.Trigger();
        if (e.Pct > 0)
        {
            long damage = MaxHpNow() * e.Pct / 100;
            long dealt = normal ? _combat.Hurt.Apply(chara, damage) : Progression.ApplyHurt(chara, damage);
            var num = TakeNumber();
            num.Text = dealt.ToString(); num.Skin = FloatingNumber.HurtSkin;
            num.X = _mover.X; num.Y = _mover.Y - 90;
        }
        else if (e.FlatDamage > 0)
        {
            long dealt = normal ? _combat.Hurt.Apply(chara, Math.Max(1, e.FlatDamage)) : Progression.ApplyHurt(chara, Math.Max(1, e.FlatDamage));
            var num = TakeNumber();
            num.Text = dealt.ToString(); num.Skin = FloatingNumber.HurtSkin;
            num.X = _mover.X; num.Y = _mover.Y - 90;
        }
        if (e.MpBurn > 0) chara.Mp = Math.Max(0, chara.Mp - e.MpBurn);
        if (chara.Hp > 0)
        {
            if (e.KnockDir != 0) _mover.Knock(e.KnockDir);
            if (e.PullToX != int.MinValue && e.PullMs > 0)
            {
                _pullToX = e.PullToX;
                _pullLeftMs = e.PullMs;
            }
        }
        if (normal) (_ownMinionHit, _ownMinionHitMob) = (ShowMinionHit(e.NormalMob, () => (_mover.X, _mover.Y)), e.NormalMob);
        // The body's explosion (it alone stuns) and its falling rock (the only Slow that is not a summon's) play their hit on him.
        if (e.Stun && e.MpBurn == 0 || e.Status == PlayerStatus.Slow && !normal) _ownBlast = ShowExplosionHit(() => (_mover.X, _mover.Y - BodyCentreUp));
        if (chara.Hp == 0) { ClearPull(); _golluxBombLeftMs = 0f; Die(); }
        if (e.Stun) ApplyPlayerStatus(PlayerStatus.Stun, ignoreResist: e.IgnoreResist, overrideMs: e.StatusMs, ignoreShield: e.IgnoreShield); // does nothing on the dead
        if (e.Status is { } status) ApplyPlayerStatus(status, ignoreResist: e.IgnoreResist, overrideMs: e.StatusMs, ignoreShield: e.IgnoreShield);
    }

    private AreaWarningArt? _ownBlast;
    private AreaWarningArt? _ownMinionHit;
    private int _ownMinionHitMob;

    // The second byte of our State: the Poison and Blind animations, and whose hit picture plays on us (while it does): the others show it on us.
    private byte OwnStateMore => (byte)((_combat.Fighter.Poisoned ? Net.StatePoison : 0) | (_combat.Fighter.Blinded ? Net.StateBlind : 0)
        | (_ownMinionHit != null && _areaWarnings.Contains(_ownMinionHit) ? (_ownMinionHitMob - Net.StateHitBase) << Net.StateHitShift : 0));

    // While the hit on our own character plays, our State says so (Net.StateBlast) and the others show it on him. A map change drops the picture.
    private bool OwnBlasted => _ownBlast != null && _areaWarnings.Contains(_ownBlast);

    private const int BodyCentreUp = 40; // a character's body centre over his feet, for the explosion's hit: measured on the video, WZ has no place for it

    // The explosion's hit on a character, at centre() wherever he goes. A falling rock's hit (attack8/info/hit) is the same pictures: the video shows it on a rock-struck player.
    private AreaWarningArt ShowExplosionHit(Func<(float X, float Y)> centre)
    {
        var o = new GameObject();
        var hit = o.Add(new AreaWarningArt { Frames = EffectFrames("explosionhit"), Follow = centre }); // WZ 8800102 attack4/info/hit
        _areaWarnings.Add(hit);
        _world.AddChild(o);
        return hit;
    }

    // Magic Guard: the share of a touch that MP pays (0 = the character does not have the skill).
    private int MagicGuardPct(CharaSlot chara) =>
        JobSkills.Has(chara.Job, WzSkillData.MagicGuard) ? WzSkillStats.MagicGuardPct(_wzSkills) : 0;

    // The hit pose loops the two alert frames of the WZ invincible action
    // (frame 1 for 90ms, frame 0 for 360ms), counted in game frames: 5 + 22.
    private int HurtFrame() => _combat.Hurt.ElapsedFrames % 27 < 5 ? 1 : 0;

    // Purple on the first flash step, normal on the next, for the whole hurt state (nothing hurts while Ethereal Form runs: that look is the see-through draw, DrawAvatarFaded).
    private Color? HurtTint =>
        _combat.Hurt.HitShown && (_combat.Hurt.ElapsedFrames / HurtGuard.FlashFrames & 1) == 0 ? HurtPurple : null;

    // The server owns quests only on a live link (dropped links go solo and
    // trust the save again, like movement and drops).
    private bool QuestServer() => _network.Client != null && _network.Client.Connected && _mapSession.Local == null;

    // Our look, so peers draw our skin, hair, face and worn pieces (CLI
    // sessions have no chara: skip). Live play loads the current action (and stand1)
    // synchronously so equipping never stalls on all actions, then submits the rest asynchronously.
    internal static (string[] Sync, string[] Async) SplitAppearanceActions(string? currentAction, bool shot)
    {
        if (shot) return (Net.Actions, Array.Empty<string>());
        string cur = !string.IsNullOrEmpty(currentAction) && Net.Actions.Contains(currentAction) ? currentAction : "stand1";
        var sync = cur == "stand1" ? new[] { "stand1" } : new[] { cur, "stand1" };
        var async = Net.Actions.Where(a => !sync.Contains(a)).ToArray();
        return (sync, async);
    }

    private void PushAppearance()
    {
        var chara = _save?.Slots[_slot];
        if (chara != null)
        {
            _network.SendAppearance(chara);
            var (sync, async) = SplitAppearanceActions(_mover.Action, _shot.Path != null);
            var worn = chara.WornIds();
            AddLookTextures(chara.Skin, worn, chara.CashWorn, chara.Hair, chara.Face, sync);
            if (async.Length > 0)
                SubmitLookTextures(chara.Skin, worn, chara.CashWorn, chara.Hair, chara.Face, async);
        }
    }

    // Our name + plate, so peers draw our tag (CLI sessions have no chara: skip).
    private void PushName()
    {
        var chara = _save?.Slots[_slot];
        if (chara != null && _network.Client != null) _network.SendName(chara.Name, PlateFor(chara.WornIds()));
    }

    // Our quest state, so the server judges from its own copy (same skip).
    private void PushQuestSync()
    {
        var chara = _save?.Slots[_slot];
        if (chara != null) _network.SendQuestSync(chara);
    }

    // A kill we landed (net or local): claim the EXP. A level-up pushes our
    // new build and quest mirror to the server (the local judge reads the
    // build fresh every swing; level is the one quest field the server
    // cannot evolve itself).
    private void GainExp(long exp)
    {
        var chara = _save?.Slots[_slot];
        if (chara == null) return; // CLI sessions have no one to level
        int ups = Progression.ApplyExp(chara, exp, MaxHpNow(), MaxMpNow());
        if (ups > 0)
        {
            var main = StatTables.Own(chara.Job).Main;
            LogEvent($"level up! now Lv.{chara.Level} ({main} {Progression.StatValue(chara, main)})");
            TriggerUserEffect(Net.EffectLevelUp);
            PushBuild();
            chara.Hp = MaxHpNow();
            chara.Mp = MaxMpNow();
            PushQuestSync();
            if (WindowFor(HotkeyAction.Bosses) is { } w) w.Dirty = true; // the level gate of the Boss UI
        }
    }
}
