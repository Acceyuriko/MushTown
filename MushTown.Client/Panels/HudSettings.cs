using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The settings window keeps its frame, categories and footer while the right page changes.
public partial class MushTownGame
{
    private enum SettingsPage { Sound, WorldRates, Effects }
    private static readonly PanelLayout _settingsLay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-settings.json"));
    private static int SettingsW => _settingsLay.Get("w", 530);
    private static int SettingsH => _settingsLay.Get("h", 344);
    private static readonly Color SettingsInk = new(27, 52, 44);
    private static readonly Color SettingsMuted = new(64, 83, 74);
    private static readonly Color SettingsLight = new(236, 247, 237);

    private int _bgmAtOpen, _sfxAtOpen, _skillSfxAtOpen;
    private bool _shakeOn = true, _shakeAtOpen;
    private int _ownFxPct = 100, _ownFxAtOpen; // opacity % of my skill effects
    private int _otherFxPct = 100, _otherFxAtOpen; // of the other players'
    private readonly List<Slider> _sliders = new();
    private bool _ratesSaveFailed;
    private SettingsPage _settingsPage;
    private readonly GameObject _settingsContent = new();
    private GameObject _settingsSelection = new();

    private bool CanChangeWorldRates => _network.Server != null || _network.Client?.Connected != true;
    private WorldRates? CurrentWorldRates => _network.Server?.Rates ??
        (_network.Client?.Connected == true ? _network.Client.Rates : _mapSession.Local?.Rates ?? _settings.Rates);

    private void SetWorldRates(WorldRates rates)
    {
        if (!CanChangeWorldRates || rates == CurrentWorldRates) return;
        try
        {
            if (_network.Server != null)
            {
                _network.Server.SetWorldRates(rates);
                _settings.Rates = rates;
            }
            else _settings = GameSettings.Save(_settingsPath, settings => settings.Rates = rates);
            if (_mapSession.Local != null) _mapSession.Local.Rates = rates;
            _ratesSaveFailed = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!_ratesSaveFailed) GameLog($"world rates save failed: {ex.Message}");
            _ratesSaveFailed = true;
        }
    }

    private string WorldRatesHint()
    {
        if (CurrentWorldRates == null) return "Loading…";
        if (!CanChangeWorldRates) return "Host only";
        return _ratesSaveFailed ? "Save failed" : "5×–100×";
    }

    internal void OpenSettings()
    {
        _showSettings = true;
        _dragSettings = null;
        SelectSettingsPage(SettingsPage.Sound);
        RaisePanel(PanelId(Feature.Settings));
        _bgmAtOpen = _bgm.Volume;
        _sfxAtOpen = _sfxVol;
        _skillSfxAtOpen = _skillSfxVol;
        _shakeAtOpen = _shakeOn;
        _ownFxAtOpen = _ownFxPct;
        _otherFxAtOpen = _otherFxPct;
    }

    internal void CloseSettings()
    {
        foreach (var slider in _sliders) slider.Release();
        _showSettings = false;
        _dragSettings = null;
    }

    private void CancelSettings()
    {
        bool changed = _bgm.Volume != _bgmAtOpen || _sfxVol != _sfxAtOpen || _skillSfxVol != _skillSfxAtOpen ||
            _shakeOn != _shakeAtOpen || _ownFxPct != _ownFxAtOpen || _otherFxPct != _otherFxAtOpen;
        (_bgm.Volume, _sfxVol, _skillSfxVol) = (_bgmAtOpen, _sfxAtOpen, _skillSfxAtOpen);
        (_shakeOn, _ownFxPct, _otherFxPct) = (_shakeAtOpen, _ownFxAtOpen, _otherFxAtOpen);
        if (changed) SaveSettings(); // the sliders save on let go, so save the restored values
        CloseSettings();
    }

    private void SelectSettingsPage(SettingsPage page)
    {
        if (_settingsPage == page) return;
        _settingsPage = page;
        if (_settingsBuilt) BuildSettingsContent();
    }

    internal static Point SettingsLayoutPos() => new(_settingsLay.Get("x", 418), _settingsLay.Get("y", 190));

    private void UpdateSettingsDrag(bool held, int gx, int gy)
    {
        if (_dragSettings is Point grab)
        {
            if (held) _settingsPos = ClampPanel(new Point(gx, gy) - grab, SettingsW);
            else _dragSettings = null;
        }
        foreach (var slider in _sliders) slider.Drag(held, gx);
    }

    private void SyncSettings()
    {
        _settingsHost.Enabled = _showSettings;
        if (!_settingsBuilt)
        {
            BuildSettingsScene();
            _settingsBuilt = true;
        }
        PlaceHost(_settingsHost, _settingsPos, SettingsW, SettingsH);
    }

    private void BuildSettingsScene()
    {
        _sliders.Clear(); // A full layout rebuild drops a drag without saving it.
        _settingsHost.Clear();
        int radius = _settingsLay.Get("frameRadius", 12);
        int border = _settingsLay.Get("frameBorder", 1);
        int titleH = _settingsLay.Get("titleH", 54);
        int buttonRadius = _settingsLay.Get("buttonRadius", 7);
        var body = SettingsBox(new Rectangle(0, 0, SettingsW, SettingsH), radius, new Color(89, 118, 101));
        body.AddChild(SettingsBox(new Rectangle(border, border, SettingsW - 2 * border, SettingsH - 2 * border), radius, new Color(22, 42, 36)));
        body.AddChild(SettingsBox(new Rectangle(border, border, SettingsW - 2 * border, titleH), radius, new Color(32, 59, 50)));
        var title = PanelButton(new Rectangle(0, 0, SettingsW, titleH), "", () => _dragSettings = _uiScene.LastClick - _settingsPos);
        title.Add(new Label("Settings", _settingsLay.Get("titleX", 20), _settingsLay.Get("titleY", 11),
            _settingsLay.Get("titlePx", 22))
        { Tint = SettingsLight });
        body.AddChild(title);
        var close = PanelButton(new Rectangle(_settingsLay.Get("closeX", 478), _settingsLay.Get("closeY", 10),
            _settingsLay.Get("closeW", 34), _settingsLay.Get("closeH", 34)), "x4", CloseSettings, ButtonKind.Click);
        close.Add(new Round(buttonRadius, new Color(53, 79, 69)));
        close.Add(new Label("×", _settingsLay.Get("closeLabelX", 3), _settingsLay.Get("closeLabelY", 5),
            _settingsLay.Get("closePx", 22))
        { Tint = SettingsLight });
        body.AddChild(close);

        var navIdle = new Color(33, 57, 49);
        body.AddChild(SettingsBox(SettingsTabRect(SettingsPage.Sound), buttonRadius, navIdle));
        body.AddChild(SettingsBox(SettingsTabRect(SettingsPage.WorldRates), buttonRadius, navIdle));
        body.AddChild(SettingsBox(SettingsTabRect(SettingsPage.Effects), buttonRadius, navIdle));
        _settingsSelection = SettingsBox(SettingsTabRect(_settingsPage), buttonRadius, new Color(65, 109, 87));
        body.AddChild(_settingsSelection);
        AddTab(SettingsPage.Sound, "Sound");
        AddTab(SettingsPage.WorldRates, "World Rates");
        AddTab(SettingsPage.Effects, "Effects");
        body.AddChild(_settingsContent);

        int footerY = _settingsLay.Get("footerY", 287), footerH = _settingsLay.Get("footerH", 36);
        var secondary = (new Color(53, 79, 69), new Color(74, 108, 94), new Color(40, 62, 54));
        AddFooter("Key Bindings", "key", 18, 128, secondary, SettingsLight, OpenKeyWindow);
        AddFooter("Confirm", "ok", 316, 92,
            (new Color(155, 206, 127), new Color(182, 224, 155), new Color(123, 174, 96)), SettingsInk, CloseSettings);
        AddFooter("Cancel", "cancel", 420, 92, secondary, SettingsLight, CancelSettings);
        _settingsHost.AddChild(body);
        BuildSettingsContent();

        void AddTab(SettingsPage page, string label)
        {
            var tab = PanelButton(SettingsTabRect(page), "", () => SelectSettingsPage(page), ButtonKind.Click);
            tab.Add(new Text { Value = () => label, Ink = SettingsLight, Align = TextAlign.Center, Font = LabelFont.Mid });
            body.AddChild(tab);
        }

        void AddFooter(string text, string key, int x, int w,
            (Color Normal, Color Hover, Color Pressed) fill, Color ink, Action onClick)
        {
            var button = PanelButton(new Rectangle(_settingsLay.Get(key + "X", x), footerY, _settingsLay.Get(key + "W", w), footerH),
                "", onClick, ButtonKind.Click);
            button.Add(new Round(buttonRadius, fill.Normal, fill.Hover, fill.Pressed));
            button.Add(new Text { Value = () => text, Ink = ink, Align = TextAlign.Center, Font = LabelFont.Mid });
            body.AddChild(button);
        }
    }

    private static Rectangle SettingsTabRect(SettingsPage page) =>
        new(_settingsLay.Get("tabX", 18), _settingsLay.Get("tabY", 66) + (int)page * _settingsLay.Get("tabStep", 46),
            _settingsLay.Get("tabW", 128), _settingsLay.Get("tabH", 38));

    private static GameObject SettingsBox(Rectangle r, int radius, Color color)
    {
        var box = new GameObject();
        box.Add(new Rect(r));
        box.Add(new Round(radius, color));
        return box;
    }

    private static GameObject SettingsCard() => SettingsBox(
        new Rectangle(_settingsLay.Get("pageX", 164), _settingsLay.Get("pageY", 66),
            _settingsLay.Get("pageW", 348), _settingsLay.Get("pageH", 202)),
        _settingsLay.Get("pageRadius", 10), new Color(239, 244, 233));

    private void BuildSettingsContent()
    {
        foreach (var slider in _sliders) slider.Release();
        _sliders.Clear();
        _settingsContent.Clear();
        var tab = SettingsTabRect(_settingsPage);
        PlaceHost(_settingsSelection, tab.Location, tab.Width, tab.Height);
        if (_settingsPage == SettingsPage.WorldRates) AddWorldRateSliders(_settingsContent);
        else if (_settingsPage == SettingsPage.Effects) AddEffectSettings(_settingsContent);
        else AddVolumeSliders(_settingsContent);
    }

    private void AddWorldRateSliders(GameObject body)
    {
        var card = SettingsCard();
        int left = _settingsLay.Get("pageInset", 18);
        card.Add(new LiveTint(() => (WorldRatesHint(), _ratesSaveFailed && CanChangeWorldRates ? new Color(141, 49, 34) : SettingsMuted),
            left, _settingsLay.Get("pageHeadingY", 11), px: _settingsLay.Get("notePx", 12)));
        card.Add(new LiveTint(() => (CanChangeWorldRates && CurrentWorldRates != null && !_ratesSaveFailed
            ? "Rates save now. Cancel keeps them."
            : "Cancel does not restore rates.", SettingsMuted), left,
            _settingsLay.Get("ratesNoteY", 174), px: _settingsLay.Get("notePx", 12)));

        int y = _settingsLay.Get("ratesFirstY", 34), step = _settingsLay.Get("ratesRowH", 45);
        Add("Meso", y, r => r.Meso, (r, value) => new WorldRates(value, r.Exp, r.Drop));
        Add("EXP", y + step, r => r.Exp, (r, value) => new WorldRates(r.Meso, value, r.Drop));
        Add("Drop", y + step * 2, r => r.Drop, (r, value) => new WorldRates(r.Meso, r.Exp, value));
        body.AddChild(card);

        void Add(string label, int top, Func<WorldRates, int> read, Func<WorldRates, int, WorldRates> edit)
        {
            const int range = WorldRates.Max - WorldRates.Min;
            AddSettingsSlider(card, label, top,
                () => CurrentWorldRates is { } rates ? $"{read(rates)}×" : "—",
                () => CurrentWorldRates is { } rates ? (int)Math.Round((read(rates) - WorldRates.Min) * 100.0 / range) : null,
                position =>
                {
                    if (CurrentWorldRates is { } rates)
                        SetWorldRates(edit(rates, WorldRates.Min + (int)Math.Round(position * range / 100.0)));
                },
                () => { }, () => CanChangeWorldRates);
        }
    }

    private void AddVolumeSliders(GameObject body)
    {
        var card = SettingsCard();
        card.Add(new Label("Volume", _settingsLay.Get("pageInset", 18), _settingsLay.Get("pageHeadingY", 11),
            _settingsLay.Get("headingPx", 17))
        { Tint = SettingsInk });
        Add("BGM", _settingsLay.Get("bgmY", 42), () => _bgm.Volume, value => _bgm.Volume = value);
        Add("Normal SFX", _settingsLay.Get("sfxY", 96), () => _sfxVol, value => _sfxVol = value);
        Add("Skill SFX", _settingsLay.Get("skillSfxY", 150), () => _skillSfxVol, value => _skillSfxVol = value);
        body.AddChild(card);

        void Add(string label, int top, Func<int> volume, Action<int> set) =>
            AddSettingsSlider(card, label, top, () => $"{volume()}%", () => volume(), set, SaveSettings);
    }

    // Screen shake (an On/Off button) and the opacity of the skill effects, mine and the others'. Like the volumes: they apply at once, save on the click or the release, and Cancel takes them back.
    private void AddEffectSettings(GameObject body)
    {
        var card = SettingsCard();
        int left = _settingsLay.Get("pageInset", 18);
        card.Add(new Label("Effects", left, _settingsLay.Get("pageHeadingY", 11), _settingsLay.Get("headingPx", 17)) { Tint = SettingsInk });
        card.Add(new Label("Screen Shake", left, _settingsLay.Get("shakeY", 44), _settingsLay.Get("rowPx", 14)) { Tint = SettingsInk });
        var toggle = PanelButton(new Rectangle(_settingsLay.Get("shakeToggleX", 250), _settingsLay.Get("shakeToggleY", 38),
            _settingsLay.Get("shakeToggleW", 80), _settingsLay.Get("shakeToggleH", 28)), "", () =>
            {
                _shakeOn = !_shakeOn;
                SaveSettings();
            }, ButtonKind.Click);
        toggle.Add(new Round(_settingsLay.Get("buttonRadius", 7), new Color(53, 79, 69), new Color(74, 108, 94), new Color(40, 62, 54)));
        toggle.Add(new Text { Value = () => _shakeOn ? "On" : "Off", Ink = SettingsLight, Align = TextAlign.Center, Font = LabelFont.Mid });
        card.AddChild(toggle);
        Add("My Skill Effects", _settingsLay.Get("ownFxY", 84), () => _ownFxPct, value => _ownFxPct = value);
        Add("Others' Skill Effects", _settingsLay.Get("otherFxY", 138), () => _otherFxPct, value => _otherFxPct = value);
        body.AddChild(card);

        void Add(string label, int top, Func<int> opacity, Action<int> set) =>
            AddSettingsSlider(card, label, top, () => $"{opacity()}%", () => opacity(), set, SaveSettings);
    }

    private void AddSettingsSlider(GameObject card, string label, int top, Func<string> text,
        Func<int?> value, Action<int> set, Action released, Func<bool>? editable = null)
    {
        int left = _settingsLay.Get("pageInset", 18), px = _settingsLay.Get("rowPx", 14);
        card.Add(new Label(label, left, top, px) { Tint = SettingsInk });
        card.Add(new LiveTint(() => (text(), SettingsInk), _settingsLay.Get("valueX", 285), top, px: px));
        int knobSize = _settingsLay.Get("knobSize", 14);
        var slider = new Slider(value, set, released, knobSize);
        _sliders.Add(slider);
        int w = _settingsLay.Get("trackW", 312), h = Math.Max(_settingsLay.Get("trackHitH", 22), knobSize);
        int y = top + _settingsLay.Get("trackY", 18), lineH = _settingsLay.Get("trackLineH", 4);
        card.AddChild(SettingsBox(new Rectangle(left, y + (h - lineH) / 2, w, lineH), lineH / 2, new Color(128, 149, 133)));
        var track = new GameObject();
        track.Add(new Rect(new Rectangle(left, y, w, h)));
        track.Add(new Button
        {
            Kind = editable == null ? ButtonKind.Click : ButtonKind.Silent,
            OnClick = () => { if (editable?.Invoke() != false) slider.Grab(_uiScene.LastClick.X); },
        });
        track.Add(slider);
        card.AddChild(track);
    }
}
