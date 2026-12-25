using Microsoft.Xna.Framework.Audio;
using MushTown.Shared;

namespace MushTown.Client;

// Sound: short WAV effects plus the music (the BgmPlayer component owns
// the track). Volumes live in data/settings.json (0-100 each); a missing
// or broken file falls back to the defaults (prefs must never block boot).
// The picture preferences of the same file (screen shake, skill effect opacity) are read and saved with them.
public partial class MushTownGame
{
    private readonly Dictionary<string, SoundEffect> _sfx = new();
    private readonly Dictionary<string, SoundEffect?> _enhanceSfx = new(); // the enhancement show sounds, read on first use
    private readonly Dictionary<string, (SoundEffect Effect, SoundEffectInstance Instance)> _enhanceLoops = new(); // the full-screen loops, held only while a show runs
    private int _sfxVol = 80;
    private int _skillSfxVol = 80;
    internal Action<string, int>? SfxAsked; // tests: every effect asked for and the volume it goes out with (a quiet game plays none)
    private string _settingsPath { get => _session.SettingsPath; set => _session.SettingsPath = value; }
    private GameSettings _settings = new();

    private void LoadAudio()
    {
        LoadSettings();
        foreach (string key in SoundKey.Sfx)
            _sfx[key] = Wav.Load(Path.Combine(_assetsDir, "sound", key + ".wav"));
    }

    private void LoadSettings()
    {
        _settings = GameSettings.Load(_settingsPath);
        _bgm.Volume = _settings.Bgm;
        _sfxVol = Math.Clamp(_settings.Sfx, 0, 100);
        _skillSfxVol = Math.Clamp(_settings.SkillSfx, 0, 100);
        _shakeOn = _settings.Shake;
        _ownFxPct = Math.Clamp(_settings.OwnSkillFx, 0, 100);
        _otherFxPct = Math.Clamp(_settings.OtherSkillFx, 0, 100);
    }

    private void SaveSettings()
    {
        GameSettings.Save(_settingsPath, settings =>
        {
            settings.Bgm = _bgm.Volume;
            settings.Sfx = _sfxVol;
            settings.SkillSfx = _skillSfxVol;
            settings.Shake = _shakeOn;
            settings.OwnSkillFx = _ownFxPct;
            settings.OtherSkillFx = _otherFxPct;
        });
    }

    private bool _firstFrameDrawn; // the first Draw has run (its frame is shown when the loop presents it)
    private bool _bgmStarted; // the first track was started, after the first frame: from then on PlayScreenBgm plays at once
    private bool _bgmAfterFrame; // a screen change asked for its track after the next game frame: the world shows before the wav is read
    private bool _gameFrameDrawn; // a Game-screen Draw has run since that ask

    // The track for the screen: the login theme over the menus, the map's
    // own track in the game, the cash shop theme in the shop scene.
    private void PlayScreenBgm()
    {
        if (_shot.Path == null && !_bgmStarted) return; // the first frame is not on the screen yet: Update starts the track after it (the window and the music come up together)
        bool inGame = _screen == Screen.Game;
        string key = _cashShopScene ? SoundKey.CashShop : inGame ? SoundKey.FromBgm(_mapSession.Map.Info.Bgm) : SoundKey.Login;
        if (key == "")
            throw new InvalidDataException($"map {_mapSession.Id} has a bad bgm '{_mapSession.Map.Info.Bgm}'");
        if (!_bgm.Play(key)) return;
        GameLog($"bgm: {(_cashShopScene ? "Sound/BgmUI.img/CashShop" : inGame ? _mapSession.Map.Info.Bgm : "Sound/BgmUI.img/Title")}");
    }

    internal void PlaySfx(string key) => PlayEffect(key, _sfxVol);

    // A sound that comes from a skill (the cast, the swing of a skill, its hit): it follows the Skill SFX slider.
    private void PlaySkillSfx(string key) => PlayEffect(key, _skillSfxVol);

    private void PlayEffect(string key, int volume)
    {
        SfxAsked?.Invoke(key, volume);
        if (_quiet || _shot.Path != null) return; // shots and quiet tests pose silent: no sfx blast (the music is guarded in the player)
        _sfx[key].Play(volume / 100f, 0f, 0f);
    }

    // The cash shop preview jumps with its own mover: it uses the same sound
    // as the world player without opening PlaySfx to the panels.
    internal void PlayJumpSfx() => PlaySfx("jump");

    // The enhancement window's show sounds (ench_sf_*.wav). They are read the first time one is asked for: about 8 MB is too much to
    // hold from boot (they are not in SoundKey.Sfx). A missing file plays nothing and logs instead of failing boot like the
    // preloaded set; a shot stays silent (the same guard as PlaySfx).
    internal void PlayEnhanceSfx(string key)
    {
        if (_quiet || _shot.Path != null) return;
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
        if (_quiet || _shot.Path != null) return;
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

    private void DisposeAudio()
    {
        _bgm.Dispose();
        StopEnhanceLoops();
        foreach (var effect in _sfx.Values) effect.Dispose();
        _sfx.Clear();
        foreach (var effect in _enhanceSfx.Values) effect?.Dispose();
        _enhanceSfx.Clear();
    }

    // The mop whooshes like a polearm; bare beginner hands swing a sword.
    private string SwingKey() =>
        _save?.Slots[_slot]?.WornIds().Contains(ItemData.Mop) == true ? "swing_pole" : "swing_sword";
}
