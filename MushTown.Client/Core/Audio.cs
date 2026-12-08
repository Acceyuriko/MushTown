using System.Text.Json;
using Microsoft.Xna.Framework.Audio;
using MushTown.Shared;

namespace MushTown.Client;

// Sound: short WAV effects plus the music (the BgmPlayer component owns
// the track). Volumes live in data/settings.json (0-100 each); a missing
// or broken file falls back to the defaults (prefs must never block boot).
public partial class MushTownGame
{
    private readonly Dictionary<string, SoundEffect> _sfx = new();
    private readonly Dictionary<string, SoundEffect?> _enhanceSfx = new(); // the enhancement show sounds, read on first use
    private readonly Dictionary<string, (SoundEffect Effect, SoundEffectInstance Instance)> _enhanceLoops = new(); // the full-screen loops, held only while a show runs
    private int _sfxVol = 80;
    private string _settingsPath = "";
    private GameSettings _settings = new(); // the file as read: a save writes it back with the two volumes, so the other fields (ExpRate) survive

    private void LoadAudio()
    {
        _settingsPath = Path.Combine(Path.GetDirectoryName(_savesPath)!, "settings.json");
        LoadSettings();
        foreach (string key in SoundKey.Sfx)
            _sfx[key] = Wav.Load(Path.Combine(_assetsDir, "sound", key + ".wav"));
    }

    private void LoadSettings()
    {
        try
        {
            var json = JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(_settingsPath));
            if (json == null) return;
            _settings = json;
            _bgm.Volume = json.Bgm;
            _sfxVol = Math.Clamp(json.Sfx, 0, 100);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void SaveSettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!); // fresh checkouts have no data/ yet (SaveStore.Save does the same)
        _settings.Bgm = _bgm.Volume;
        _settings.Sfx = _sfxVol;
        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_settings));
    }

    private bool _firstFrameDrawn; // the first Draw has run (its frame is shown when the loop presents it)
    private bool _bgmStarted; // the first track was started, after the first frame: from then on PlayScreenBgm plays at once

    // The track for the screen: the login theme over the menus, the map's
    // own track in the game, the cash shop theme in the shop scene.
    private void PlayScreenBgm()
    {
        if (_shot.Path == null && !_bgmStarted) return; // the first frame is not on the screen yet: Update starts the track after it (the window and the music come up together)
        bool inGame = _screen == Screen.Game;
        string key = _cashShopScene ? SoundKey.CashShop : inGame ? SoundKey.FromBgm(_map.Info.Bgm) : SoundKey.Login;
        if (key == "")
            throw new InvalidDataException($"map {_mapId} has a bad bgm '{_map.Info.Bgm}'");
        if (!_bgm.Play(key)) return;
        GameLog($"bgm: {(_cashShopScene ? "Sound/BgmUI.img/CashShop" : inGame ? _map.Info.Bgm : "Sound/BgmUI.img/Title")}");
    }

    internal void PlaySfx(string key)
    {
        if (_shot.Path != null) return; // shots pose silent: no sfx blast (the music is guarded in the player)
        _sfx[key].Play(_sfxVol / 100f, 0f, 0f);
    }

    // The cash shop preview jumps with its own mover: it uses the same sound
    // as the world player without opening PlaySfx to the panels.
    internal void PlayJumpSfx() => PlaySfx("jump");

    // The enhancement window's show sounds (ench_sf_*.wav). They are read the first time one is asked for: about 8 MB is too much to
    // hold from boot (they are not in SoundKey.Sfx). A missing file plays nothing and logs instead of failing boot like the
    // preloaded set; a shot stays silent (the same guard as PlaySfx).
    internal void PlayEnhanceSfx(string key)
    {
        if (_shot.Path != null) return;
        if (!_enhanceSfx.TryGetValue(key, out var effect))
        {
            try
            {
                effect = Wav.Load(Path.Combine(_assetsDir, "sound", key + ".wav"));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException) // not exported yet: stay silent
            {
                GameLog($"missing enhance sound {key}: {ex.Message}");
                effect = null;
            }
            _enhanceSfx[key] = effect;
        }
        if (effect == null) return;
        effect.Play(_sfxVol / 100f, 0f, 0f);
        GameLog($"sfx: {key}"); // one line per play, so the sound can be checked off inside a quiet room
    }

    // A full-screen show's looped track (ench_fs_*_loop*.wav): read now, not held from boot or after the show (the 52-59 s tracks are
    // some 10 MB of PCM). Harmless overlap with the map BGM: the show does not pause or lower it (the user decided both play). A shot and
    // a missing file stay silent (the same guard and log as PlayEnhanceSfx).
    internal void PlayEnhanceLoop(string key)
    {
        if (_shot.Path != null) return;
        SoundEffect effect;
        try
        {
            effect = Wav.Load(Path.Combine(_assetsDir, "sound", key + ".wav"));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            GameLog($"missing enhance loop {key}: {ex.Message}");
            return;
        }
        var instance = effect.CreateInstance();
        instance.IsLooped = true;
        instance.Volume = _sfxVol / 100f;
        instance.Play();
        _enhanceLoops[key] = (effect, instance);
        GameLog($"loop: {key}");
    }

    // Stops and releases every full-screen loop (the show is over).
    internal void StopEnhanceLoops()
    {
        foreach (var (effect, instance) in _enhanceLoops.Values)
        {
            instance.Stop();
            instance.Dispose();
            effect.Dispose(); // the instance does not own its buffer: drop it too
        }
        _enhanceLoops.Clear();
    }

    // The mop whooshes like a polearm; bare beginner hands swing a sword.
    private string SwingKey() =>
        _save?.Slots[_slot]?.WornIds().Contains(ItemData.Mop) == true ? "swing_pole" : "swing_sword";
}
