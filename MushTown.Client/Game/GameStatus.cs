using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The abnormal statuses on a player (Zakum's Stun and Slow, T-20261222220531, and Reverse, T-20261222220539; what each stops is at PlayerStatus): putting one on,
// and the animation on the head (Stun: turning mushrooms; Slow: a spider web; Reverse: MobSkill 132's picture). There is no status bar icon.
public partial class MushTownGame
{
    private readonly Dictionary<PlayerStatus, UiFramesData> _statusArt = new();

    // A boss or summon attack puts a status on the character (the Zakum explosion, rocks and summons). Active invincibility and Will of Erda
    // stop it, an Elemental Adaptation layer takes it, status resistance shortens it.
    internal void ApplyPlayerStatus(PlayerStatus status)
    {
        if (_save?.Slots[_slot] is not { } chara || _combat.Death.Dead) return;
        var shield = _wzSkills[WzSkillData.ElementalAdaptation];
        int layers = _combat.Fighter.StatusShield;
        int baseMs = status switch { PlayerStatus.Stun => Fighter.StunMs, PlayerStatus.Slow => Fighter.SlowMs, _ => Fighter.ReverseMs };
        if (!_combat.Fighter.TryApplyStatus((int)_stats.Additive(StatKey.STATUS_RESISTANCE), baseMs,
            chara, shield, WzLv(shield), (int)MaxMpNow(), out int ms, CharaPassives(), Skip()))
        {
            if (_combat.Fighter.StatusShield < layers) ShowBlock(shield);
            return;
        }
        if (status == PlayerStatus.Slow) _combat.Fighter.SlowLeftMs = ms;
        else if (status == PlayerStatus.Reverse) _combat.Fighter.ReverseLeftMs = ms;
        else
        {
            _combat.Fighter.StunLeftMs = ms;
            CancelRopeLift(); // a stunned character does not go on rising
        }
    }

    // The animation of a status on the head of the character whose body centre is at centerX (WZ affected with pos = 1: its anchor is at
    // the top of the head, statusHeadUp px over the feet). Loaded the first time it is drawn.
    private void DrawStatusHead(PlayerStatus status, int centerX, int feetY)
    {
        if (!_statusArt.TryGetValue(status, out var art))
        {
            art = _statusArt[status] = LoadJson<UiFramesData>(Path.Combine(_assetsDir, "effect", $"{status.ToString().ToLowerInvariant()}.json"));
            foreach (var frame in art.Frames) LoadTexture(frame.Image);
        }
        int age = (int)(TimeMs % art.Frames.Sum(f => f.Delay));
        var shown = art.Frames.First(f => (age -= f.Delay) < 0);
        _spriteBatch.Draw(_textures[shown.Image],
            new Vector2(centerX - _camera.X - shown.Ox, feetY - _camera.Y - _buffLay.Get("statusHeadUp", 68) - shown.Oy), Color.White);
    }
}
