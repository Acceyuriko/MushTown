using MushTown.Shared;

namespace MushTown.Client;

// World-space player celebration/enhancement effects (LevelUp, Enchant/Success, Enchant/Failure)
// anchored at the target player's feet (WZ origins place LevelUp on the floor and Enchant/* overhead).
public partial class MushTownGame
{
    private sealed class UserEffectInstance
    {
        public int PlayerId;
        public int Map;
        public byte Kind;
        public string ArtKey = "";
        public float ElapsedMs;
        public int DurationMs;
    }

    private readonly List<UserEffectInstance> _userEffects = new();

    internal static string UserEffectArtKey(byte kind) => kind switch
    {
        Net.EffectLevelUp => "levelup",
        Net.EffectEnchantSuccess => "enchant_success",
        Net.EffectEnchantFailure => "enchant_failure",
        _ => "",
    };

    internal static string UserEffectSfxKey(byte kind) => kind switch
    {
        Net.EffectLevelUp => "levelup",
        Net.EffectEnchantSuccess => "enchant_success",
        Net.EffectEnchantFailure => "enchant_failure",
        _ => "",
    };

    internal void TriggerUserEffect(byte kind)
    {
        string artKey = UserEffectArtKey(kind);
        if (artKey == "") return;
        SpawnLocalUserEffect(MyId, _mapSession.Id, kind, artKey);
        // Local enhance window already plays its own ench_*.wav cues; only play levelup locally.
        if (kind == Net.EffectLevelUp) PlaySfx("levelup");
        if (_network.Client is { Connected: true }) _network.SendUserEffect(kind);
    }

    private void ApplyUserEffect(UserEffectEvent e)
    {
        if (e.Map != _mapSession.Id) return;
        if (e.PlayerId == MyId) return; // already played immediately on trigger
        if (!_remotes.ContainsKey(e.PlayerId)) return;
        string artKey = UserEffectArtKey(e.Kind);
        if (artKey == "") return;
        SpawnLocalUserEffect(e.PlayerId, e.Map, e.Kind, artKey);
        string sfx = UserEffectSfxKey(e.Kind);
        if (sfx != "") PlaySfx(sfx);
    }

    private void SpawnLocalUserEffect(int playerId, int mapId, byte kind, string artKey)
    {
        int duration = LoadCraStatusArt(artKey).Frames.Sum(f => f.Delay);
        _userEffects.Add(new UserEffectInstance
        {
            PlayerId = playerId,
            Map = mapId,
            Kind = kind,
            ArtKey = artKey,
            DurationMs = Math.Max(1, duration),
        });
    }

    private void StepUserEffects(float dtMs)
    {
        for (int i = _userEffects.Count - 1; i >= 0; i--)
        {
            var fx = _userEffects[i];
            fx.ElapsedMs += dtMs;
            if (fx.Map != _mapSession.Id || fx.ElapsedMs >= fx.DurationMs)
                _userEffects.RemoveAt(i);
        }
    }

    private void ClearUserEffects() => _userEffects.Clear();

    private void DrawUserEffects()
    {
        foreach (var fx in _userEffects)
        {
            if (fx.Map != _mapSession.Id) continue;
            float x, y;
            if (fx.PlayerId == MyId)
            {
                x = _mover.X;
                y = _mover.Y;
            }
            else if (_remotes.TryGetValue(fx.PlayerId, out var r))
            {
                x = r.Death.Dead ? r.Death.X : r.X;
                y = r.Death.Dead ? r.Death.GroundY : r.Y;
            }
            else continue;
            DrawFrameAt(LoadCraStatusArt(fx.ArtKey), (int)Math.Floor(x), (int)Math.Floor(y), (int)fx.ElapsedMs, loop: false);
        }
    }

    private void PoseUserEffectShot()
    {
        if (_shot.Path == null) return;
        string name = Path.GetFileNameWithoutExtension(_shot.Path);
        if (name.Contains("userfx-levelup", StringComparison.Ordinal))
        {
            _userEffects.Add(new UserEffectInstance { PlayerId = MyId, Map = _mapSession.Id, Kind = Net.EffectLevelUp, ArtKey = "levelup", ElapsedMs = 1500, DurationMs = 2300 });
        }
        else if (name.Contains("userfx-ench-success", StringComparison.Ordinal))
        {
            _userEffects.Add(new UserEffectInstance { PlayerId = MyId, Map = _mapSession.Id, Kind = Net.EffectEnchantSuccess, ArtKey = "enchant_success", ElapsedMs = 550, DurationMs = 1050 });
        }
        else if (name.Contains("userfx-ench-failure", StringComparison.Ordinal))
        {
            _userEffects.Add(new UserEffectInstance { PlayerId = MyId, Map = _mapSession.Id, Kind = Net.EffectEnchantFailure, ArtKey = "enchant_failure", ElapsedMs = 400, DurationMs = 800 });
        }
    }
}
