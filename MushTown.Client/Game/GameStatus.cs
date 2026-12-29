using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The abnormal statuses on a player (Zakum's Stun and Slow, T-20261222220531, Reverse, T-20261222220539, Poison and Blind, T-20261224201227): putting one on,
// what the poison and the blindness do, and the animation of each (Stun: turning mushrooms; Slow: a spider web; Reverse, Poison: their MobSkill's picture on the
// head; Blind: the cloth two bats hold over the eyes). There is no status bar icon.
public partial class MushTownGame
{
    private readonly Dictionary<PlayerStatus, UiFramesData> _statusArt = new();

    // A boss or summon attack puts a status on the character (the Zakum explosion, rocks and summons). Active invincibility and Will of Erda
    // stop it, an Elemental Adaptation layer takes it, status resistance shortens it.
    internal void ApplyPlayerStatus(PlayerStatus status, bool ignoreResist = false, int overrideMs = 0, bool ignoreShield = false)
    {
        if (_save?.Slots[_slot] is not { } chara || _combat.Death.Dead) return;
        var shield = _wzSkills[WzSkillData.ElementalAdaptation];
        int layers = _combat.Fighter.StatusShield;
        int baseMs = overrideMs > 0 ? overrideMs : status switch
        {
            PlayerStatus.Stun => Fighter.StunMs,
            PlayerStatus.Slow => Fighter.SlowMs,
            PlayerStatus.Reverse => Fighter.ReverseMs,
            PlayerStatus.Poison => Fighter.PoisonMs,
            PlayerStatus.Blind => Fighter.BlindMs,
            PlayerStatus.Seal => Fighter.SealMs,
            PlayerStatus.Seduce => Fighter.SeduceMs,
            PlayerStatus.Petrify => Fighter.PetrifyMs,
            PlayerStatus.Weakness => PrincessNoData.RenkaWeaknessMs,
            _ => Fighter.BlindMs,
        };
        if (!_combat.Fighter.TryApplyStatus(status == PlayerStatus.Blind ? 0 : (int)_stats.Additive(StatKey.STATUS_RESISTANCE), baseMs,
            chara, shield, WzLv(shield), (int)MaxMpNow(), out int ms, CharaPassives(), Skip(), ignoreResist, ignoreShield))
        {
            if (_combat.Fighter.StatusShield < layers) ShowBlock(shield);
            return;
        }
        _combat.Fighter.SetStatus(status, ms);
        if (status == PlayerStatus.Stun) CancelRopeLift(); // a stunned character does not go on rising
    }

    // One second of the poison: the fixed damage of a boss attack (no DEF, no dodge, Magic Guard pays none), but never the last HP (user 2026-12-25). The active
    // invincibility blocks it, the passive one does not.
    private void PoisonHurts()
    {
        if (_save?.Slots[_slot] is not { } chara || _combat.Death.Dead || _combat.Fighter.Invincible) return;
        long dealt = Progression.ApplyHurt(chara, Math.Min(Fighter.PoisonDamage, chara.Hp - 1));
        if (dealt == 0) return;
        var num = TakeNumber();
        num.Text = dealt.ToString(); num.Skin = FloatingNumber.HurtSkin;
        num.X = _mover.X; num.Y = _mover.Y - 90;
    }

    internal enum HeadDebuffKind { Stun, Reverse, Poison, Seal, Zombify }

    // Collects active single-slot overhead debuff icons (pos=1) in a stable rotation order.
    // Body/feet/special effects (Blind, Slow, Seduce, Petrify, Burn, Hat, Tornado, Bomb) draw separately.
    internal static List<HeadDebuffKind> CollectHeadDebuffs(bool stunned, bool reversed, bool poisoned, bool sealed_, bool zombified)
    {
        var list = new List<HeadDebuffKind>(5);
        if (stunned) list.Add(HeadDebuffKind.Stun);
        if (reversed) list.Add(HeadDebuffKind.Reverse);
        if (poisoned) list.Add(HeadDebuffKind.Poison);
        if (sealed_) list.Add(HeadDebuffKind.Seal);
        if (zombified) list.Add(HeadDebuffKind.Zombify);
        return list;
    }

    internal static HeadDebuffKind? PickHeadDebuff(IReadOnlyList<HeadDebuffKind> active, double timeMs)
    {
        if (active.Count == 0) return null;
        int slot = (int)Math.Max(0, Math.Floor(timeMs / 1000.0)) % active.Count;
        return active[slot];
    }

    private void DrawRotatingHeadDebuff(bool stunned, bool reversed, bool poisoned, bool sealed_, bool zombified, int centerX, int feetY)
    {
        var pick = PickHeadDebuff(CollectHeadDebuffs(stunned, reversed, poisoned, sealed_, zombified), TimeMs);
        if (pick == null) return;
        int headUp = _buffLay.Get("statusHeadUp", 68);
        switch (pick.Value)
        {
            case HeadDebuffKind.Stun: DrawStatusHead(PlayerStatus.Stun, centerX, feetY); break;
            case HeadDebuffKind.Reverse: DrawStatusHead(PlayerStatus.Reverse, centerX, feetY); break;
            case HeadDebuffKind.Poison: DrawStatusHead(PlayerStatus.Poison, centerX, feetY); break;
            case HeadDebuffKind.Seal: DrawFrameAt(LoadCraStatusArt("seal"), centerX, feetY - headUp, (int)TimeMs); break;
            case HeadDebuffKind.Zombify: DrawFrameAt(LoadCraStatusArt("cygnus_zombie"), centerX, feetY - headUp, (int)TimeMs); break;
        }
    }

    // The animation of a status on the character whose body centre is at centerX. WZ affected with pos = 1 has its anchor at the top of the head, statusHeadUp px
    // over the feet; Blind's has no pos: its anchor is at the feet. It loops on the shared clock; Blind's plays from ageMs after it was put on (its last picture
    // stays). Loaded the first time it is drawn.
    private void DrawStatusHead(PlayerStatus status, int centerX, int feetY, double? ageMs = null)
    {
        if (!_statusArt.TryGetValue(status, out var art))
        {
            art = _statusArt[status] = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "effect", $"{status.ToString().ToLowerInvariant()}.json"));
            foreach (var frame in art.Frames) LoadTexture(frame.Image);
        }
        int age = (int)((ageMs ?? TimeMs) % art.Frames.Sum(f => f.Delay));
        var shown = art.Frames.First(f => (age -= f.Delay) < 0);
        int up = status == PlayerStatus.Blind ? 0 : _buffLay.Get("statusHeadUp", 68);
        _spriteBatch.Draw(_textures[shown.Image], new Vector2(centerX - _camera.X - shown.Ox, feetY - _camera.Y - up - shown.Oy), Color.White);
    }

    // A blind player (or a map with WZ info/isDecView = 1 like Von Bon realm 105200520) sees only round himself:
    // black everywhere in the world but what effect/blindsight.png leaves clear (WZ Effect/MapEff.img/Viewrange/3,
    // origin (75, 105) on his feet). The HUD draws after it.
    internal static bool ShouldDrawBlindness(bool isDecView, bool blinded, bool dead) =>
        isDecView || (blinded && !dead);

    private void DrawBlindness()
    {
        if (!ShouldDrawBlindness(_mapSession.Map.Info.IsDecView, _combat.Fighter.Blinded, _combat.Death.Dead)) return;
        const string image = "effect/blindsight.png";
        if (!_textures.ContainsKey(image)) LoadTexture(image);
        var sight = _textures[image];
        int left = (int)Math.Floor(_mover.X) - 75 - _camera.X, top = (int)Math.Floor(_mover.Y) - 105 - _camera.Y;
        int right = left + sight.Width, bottom = top + sight.Height;
        _spriteBatch.Draw(_pixel, new Rectangle(0, 0, GameWidth, Math.Max(0, top)), Color.Black);
        _spriteBatch.Draw(_pixel, new Rectangle(0, bottom, GameWidth, Math.Max(0, GameHeight - bottom)), Color.Black);
        _spriteBatch.Draw(_pixel, new Rectangle(0, top, Math.Max(0, left), sight.Height), Color.Black);
        _spriteBatch.Draw(_pixel, new Rectangle(right, top, Math.Max(0, GameWidth - right), sight.Height), Color.Black);
        _spriteBatch.Draw(sight, new Vector2(left, top), Color.White);
    }
}
