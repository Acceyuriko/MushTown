using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// One bound target. A combo key ("I+K") is an alias: either key fires it.
public sealed class BoundAction
{
    public BindTarget Target { get; }
    public Keys[] Keys { get; }
    public bool Fire { get; internal set; }
    public bool Down { get; internal set; }
    internal bool Suppress { get; set; }
    private int _wait;

    public BoundAction(BindTarget target, Keys[] keys)
    {
        Target = target;
        Keys = keys;
    }

    // Held keys fire again after their throttling interval. A release clears
    // the wait, so the next press starts at once.
    internal void Tick(bool down, int frames)
    {
        if (!down) { _wait = 0; Fire = false; return; }
        if (_wait > 0) { _wait--; Fire = false; return; }
        Fire = true;
        _wait = Math.Max(0, frames - 1);
    }

    internal void Reset()
    {
        _wait = 0;
        Fire = false;
    }
}

// The one input entry: the game reads the keyboard and mouse once a frame
// and updates every bound action. Consumers ask their own action.
public sealed class InputController
{
    private readonly List<BoundAction> _actions = new();
    private readonly HashSet<Keys> _down = new();
    private readonly HashSet<Keys> _last = new();
    private readonly Dictionary<Keys, int> _keyWait = new();

    public IReadOnlyList<BoundAction> Actions => _actions;
    // While a text input has the keys, no action fires: the raw keyboard still
    // reaches the typing window, the bound keys read as nothing.
    public bool Capture { get; set; }
    public Point Mouse { get; private set; } // 1366x768 game coordinates
    public bool Click { get; private set; }
    public bool Held { get; private set; }
    public int Wheel { get; private set; }
    private int _rawWheel;

    // Rebuild the actions from a key -> target table. The table is small
    // (the keyboard size), never the skill or item count.
    public void Install(Dictionary<string, string> table)
    {
        _actions.Clear();
        foreach (var (key, text) in table)
        {
            if (!TryParseKeys(key, out var keys)) continue;
            if (!BindTarget.TryParse(text, out var target)) continue;
            _actions.Add(new BoundAction(target, keys));
        }
    }

    // Once a frame, with the keyboard and mouse the game already read.
    public void Poll(KeyboardState keyboard, Point mouse, bool click, bool held, int wheel, bool discardWheel = false)
    {
        Mouse = mouse;
        Click = click;
        Held = held;
        if (!discardWheel) Wheel += wheel - _rawWheel;
        _rawWheel = wheel;
        foreach (var key in _keyWait.Keys)
            if (_keyWait[key] > 0) _keyWait[key]--;
        _last.Clear();
        foreach (var key in _down) _last.Add(key);
        _down.Clear();
        foreach (var key in keyboard.GetPressedKeys()) _down.Add(key);
        foreach (var action in _actions)
        {
            bool down = false;
            foreach (var key in action.Keys)
                if (_down.Contains(key)) { down = true; break; }
            if (Capture)
            {
                action.Reset();
                action.Down = false;
                action.Suppress = down; // a key held into the field waits for release
                continue;
            }
            action.Down = down;
            if (action.Suppress)
            {
                action.Fire = false;
                if (!down)
                {
                    action.Reset();
                    action.Suppress = false;
                }
                continue;
            }
            action.Tick(down, FireFrames(action.Target));
        }
    }

    // Per-target throttling: UI switches 60 frames (~1s), pickup 6 (~100ms),
    // items 30 (~500ms). Attack and skills use AttackLock / their own
    // cooldowns, so the input layer does not gate them.
    private static int FireFrames(BindTarget target) => target.Kind switch
    {
        BindKind.Item => 30,
        BindKind.Skill => 0,
        BindKind.Macro => 0, // a running macro ignores the key: the macro itself gates it
        _ => (HotkeyAction)target.Id switch
        {
            HotkeyAction.Pickup => 6,
            HotkeyAction.Attack => 0,
            _ => 60,
        },
    };

    // Keys held while the menu was open must not fire on the first frame.
    public void Seed(KeyboardState keyboard)
    {
        _keyWait.Clear();
        _down.Clear();
        foreach (var key in keyboard.GetPressedKeys()) _down.Add(key);
        _last.Clear();
        foreach (var key in _down) _last.Add(key);
        foreach (var action in _actions)
        {
            action.Reset();
            action.Down = _down.Overlaps(action.Keys);
            action.Suppress = action.Down; // wait for release, then the next press fires
        }
    }

    public bool Fresh(Keys key) => _down.Contains(key) && !_last.Contains(key);

    // Any key of the target pressed this frame that was not pressed last frame.
    public bool Fresh(BindTarget target)
    {
        if (Capture) return false;
        foreach (var action in _actions)
        {
            if (action.Target != target) continue;
            foreach (var key in action.Keys)
                if (_down.Contains(key) && !_last.Contains(key)) return true;
        }
        return false;
    }

    // A raw key (not in the binding table) on the same held/throttle rule.
    public bool Fire(Keys key, int frames)
    {
        if (Capture) { _keyWait.Remove(key); return false; }
        if (!_down.Contains(key)) { _keyWait.Remove(key); return false; }
        if (_keyWait.TryGetValue(key, out int wait) && wait > 0) return false;
        _keyWait[key] = Math.Max(0, frames);
        return true;
    }

    // The skill casts of this frame, in ascending skill id (two skills on one frame cast in id order, not in the table's order). A held key repeats a cast, but a skill a press turns over
    // (pressOnly: a toggle, Ethereal Form's return) fires only on the frame the key goes down. Null when nothing casts.
    public List<BoundAction>? SkillCasts(Func<int, bool> pressOnly)
    {
        var casts = Fired(BindKind.Skill, pressOnly);
        casts?.Sort((a, b) => a.Target.Id.CompareTo(b.Target.Id));
        return casts;
    }

    // The macro keys that start a run this frame (in the table's order). A held key repeats a start, but a macro with a skill a press turns over (pressOnly, by macro number: Ethereal Form's return, a toggle) starts only on the frame
    // the key goes down: a second start on the next held frame would bring Ethereal Form back at once or turn a toggle off again. Null when nothing starts.
    public List<BoundAction>? MacroStarts(Func<int, bool> pressOnly) => Fired(BindKind.Macro, pressOnly);

    private List<BoundAction>? Fired(BindKind kind, Func<int, bool> pressOnly)
    {
        List<BoundAction>? fired = null;
        foreach (var action in _actions)
            if (action.Target.Kind == kind && action.Fire && (!pressOnly(action.Target.Id) || Fresh(action.Target))) (fired ??= new()).Add(action);
        return fired;
    }

    public BoundAction? Action(BindTarget target)
    {
        foreach (var action in _actions)
            if (action.Target == target) return action;
        return null;
    }

    public bool Fire(BindTarget target) => Action(target)?.Fire ?? false;
    public bool Down(BindTarget target) => Action(target)?.Down ?? false;
    public bool Fresh(HotkeyAction action) => Fresh(BindTarget.Ui(action));
    public bool Fire(HotkeyAction action) => Fire(BindTarget.Ui(action));
    public bool Down(HotkeyAction action) => Down(BindTarget.Ui(action));

    // The target on one key; a combo part counts (either Ctrl side shows
    // the Attack cell). Null when the key has nothing.
    public BindTarget? TargetOf(Keys key)
    {
        foreach (var action in _actions)
            foreach (var bound in action.Keys)
                if (bound == key) return action.Target;
        return null;
    }

    // A key name ("D1", "OemPipe", "LeftControl"). A combo joins names
    // with '+'. Only exact enum names parse (a bare "1" is not "D1").
    // Esc, Enter, Tab and the arrows are not bindable: the game itself
    // reads them.
    public static bool TryParseKeys(string text, out Keys[] keys)
    {
        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries);
        keys = new Keys[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!Enum.TryParse(parts[i], out keys[i]) || Enum.GetName(keys[i]) != parts[i] || !IsBindable(keys[i]))
            {
                keys = Array.Empty<Keys>();
                return false;
            }
        }
        return keys.Length > 0;
    }

    // One strip cell key: a single key name, no "+" combo (the strip parses it with Enum.Parse).
    public static bool IsSingleKey(string name) => !name.Contains('+') && TryParseKeys(name, out _);

    public static bool IsBindable(Keys key) =>
        key is not (Keys.None or Keys.Escape or Keys.Enter or Keys.Tab
            or Keys.Up or Keys.Down or Keys.Left or Keys.Right);
}

public partial class MushTownGame
{
    // The one poll of the keyboard and the mouse: the panels read this copy
    // instead of asking the devices again.
    internal InputController Input => _hud.Input;

    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_GetKeyboardFocus();
    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_StartTextInput();
    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_StopTextInput();

    private bool? _textInputEnabled;

    private void SyncTextInput()
    {
        // DesktopGL's Window.Handle is an SDL_Window. Never toggle input for a different window.
        bool focused = IsActive && SDL_GetKeyboardFocus() == Window.Handle;
        if (TextInputChange(focused) is not { } enable) return;
        if (enable) SDL_StartTextInput();
        else SDL_StopTextInput();
    }

    // Force a fresh decision even if the game received no Update while minimized.
    protected override void OnDeactivated(object sender, EventArgs args)
    {
        _textInputEnabled = null;
        base.OnDeactivated(sender, args);
    }

    internal bool? TextInputChange(bool focused)
    {
        if (!focused)
        {
            _textInputEnabled = null;
            return null;
        }
        bool enable = EditingText();
        if (_textInputEnabled == enable) return null;
        _textInputEnabled = enable;
        return enable;
    }

    private bool EditingText()
    {
        if (_screen != Screen.Game) return FocusBelongs();
        if (_loadBeat > 0 || _bossPreload.Active || EnhancementInputLocked || KeyWindow is { QuickKeyWaiting: true }
            || _shopQtyId != 0 || DropQtyOpen || _vstoneWindow.Show || _vpointWindow.Show
            || _combat.Death.Dead || _talkNpc != 0 || _menuWindow.Show || _worldMapWindow.ConfirmOpen) return false;
        if (_cashShopWindow.Show)
            return _cashShopWindow.SearchFocused && _uiScene.TopModal == _cashShopWindow.Host;
        if (_cashUseId != 0)
        {
            if (!_showInv || !_cashUseField.Focused) return false;
            var modal = _uiScene.TopModal;
            for (var p = _cashUseField.Owner; p != null; p = p.Parent)
                if (p == modal) return true;
            return false;
        }
        return ((_chatWindow.Show && _chatWindow.Focused) || _worldMapWindow.SearchFocused) && !_uiScene.ModalOpen;
    }

    private EnhanceWindow? EnhancementWindow => WindowFor(HotkeyAction.EnhanceEquip) as EnhanceWindow;
    private bool EnhancementInputLocked => EnhancementWindow is { Playing: true };

    // The input step of a game frame: the Esc layer, then the mouse and the key poll, then the typing modes (a popup, the chat, a
    // search field) that take the keys from the character. Returns false when an Esc closed a layer: the frame ends there.
    private bool UpdateInput(GameTime gameTime, KeyboardState kb, MouseState ms, ref FrameInput f)
    {
        if (EnhancementInputLocked)
        {
            _tipScroll.Reset(ms.ScrollWheelValue);
            f = _hud.TakeLockedFrame(kb, ms);
            return true;
        }
        // One layer per press: the edge is taken here, before the chat sees the
        // keys. The chat keeps its own Esc (it leaves the input), so the layer
        // below runs only while the chat does not have the input.
        bool esc = _hud.EscEdge(kb);
        // Esc closes one layer. The chat keeps its own Esc (it leaves the input),
        // so the layer runs here, before the poll: a frame that closes a window
        // must not eat the click or the key the player pressed with it.
        if (esc && _shopQtyId == 0 && !DropQtyOpen && !_chatWindow.Focused && !_worldMapWindow.SearchFocused)
        {
            _tipScroll.Reset(ms.ScrollWheelValue);
            CloseEscLayer();
            return false;
        }
        bool click = _hud.ClickEdge(ms);
        var (mx, my) = MouseGamePos(ms);
        bool held = ms.LeftButton == ButtonState.Pressed;
        InstallPendingKeys(); // a key window Save/Apply waits for this frame's poll
        if (_worldMapWindow.SearchFocused && click && !_worldMapWindow.SearchPanelAt(new Point(mx, my)))
            _worldMapWindow.UnfocusSearch(); // the field must not keep the keyboard while the player clicks elsewhere
        if (_cashShopWindow.SearchFocused && click && !_cashShopWindow.SearchPanelAt(new Point(mx, my)))
            _cashShopWindow.UnfocusSearch();
        bool shopPopupOpen = _shopQtyId != 0;
        bool dropPopupOpen = DropQtyOpen;
        bool quickKeyWaiting = KeyWindow is { QuickKeyWaiting: true }; // a strip cell waits for its new key: the key is not an action, not a step
        _hud.Input.Capture = quickKeyWaiting || _chatWindow.Focused || _worldMapWindow.SearchFocused || _cashShopWindow.SearchFocused || shopPopupOpen || dropPopupOpen || _cashUseId != 0 || _vstoneWindow.Show || _vpointWindow.Show; // typing must not fire the actions the same keys bind
        // The tip under the mouse (a life row, an item cell, a symbol) takes the wheel when it is taller or wider than the screen.
        bool tipTakesWheel = _tips.UpdateWheel(_gfx, new Point(mx, my), _uiScene.TopAt(mx, my), ms.ScrollWheelValue,
            kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift));
        _hud.Input.Poll(kb, new Point(mx, my), click, held, ms.ScrollWheelValue, discardWheel: tipTakesWheel);
        _chatWindow.UpdateFrame(); // see the filtered wheel before any other panel reads it
        if (quickKeyWaiting)
        {
            foreach (var key in kb.GetPressedKeys())
            {
                if (!_hud.Input.Fresh(key) || !InputController.TryParseKeys(key.ToString(), out _)) continue; // Esc, Enter, Tab and the arrows take no cell
                KeyWindow!.SetQuickKey(key.ToString());
                break; // several keys in one frame: the first usable one wins
            }
            kb = new KeyboardState(); // the arrows must not walk the character, Enter must not open the chat
        }
        if (_showShop && !_hud.Input.Capture && !_menuWindow.Show && !_uiScene.ModalOpen && _talkNpc == 0 && _shopNotice == "")
        {
            UpdateShopKeys(kb);
            kb = new KeyboardState(); // shop arrows must not move the character
        }
        // Death popup: 30s auto-revive countdown + Space / Talk key revives immediately (blocked while typing).
        if (_combat.Death.Dead)
        {
            _deathAutoReviveMs = Math.Max(0f, _deathAutoReviveMs - (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            bool keyRevive = !_hud.Input.Capture && !_chatWindow.Focused && (_hud.Input.Fresh(Keys.Space) || _hud.Input.Fresh(HotkeyAction.Talk));
            if (_deathAutoReviveMs <= 0f || keyRevive)
            {
                Revive();
                return false; // prevent same-frame Space/Talk bleed-through into TalkNearest or world actions
            }
        }
        // Boss Entry / Boss Contents window keyboard controls (BossEnter takes priority over BossWindow).
        if (!_hud.Input.Capture && !_chatWindow.Focused && !_worldMapWindow.SearchFocused && !_cashShopWindow.SearchFocused)
        {
            if (_bossEnterWindow.Show)
            {
                if (_bossEnterWindow.UpdateKeys(_hud.Input)) return false; // consume Space/Enter so it never bleeds into TalkNearest
                kb = new KeyboardState();
            }
            else if (_bossWindow.Show)
            {
                if (_bossWindow.UpdateKeys(_hud.Input)) return false;
                kb = new KeyboardState();
            }
        }
        if (shopPopupOpen)
        {
            UpdateShopPopupKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            UpdateShopPopupWheel();
        }
        if (dropPopupOpen)
        {
            UpdateDropPopupKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            UpdateDropPopupWheel();
        }
        if (_vstoneWindow.Show) _vstoneWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
        if (_vpointWindow.Show) _vpointWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
        // Enter starts a chat line: the input row only shows while one is typed.
        // The check sits before the chat block, so the Enter that sends a line
        // cannot open the next one.
        if (!_showShop && !_bossWindow.Show && !_bossEnterWindow.Show && !_chatWindow.Focused && !_worldMapWindow.SearchFocused && !_menuWindow.Show && !_uiScene.ModalOpen && _talkNpc == 0 && !shopPopupOpen && !quickKeyWaiting && _hud.Input.Fresh(Keys.Enter))
            _chatWindow.FocusInput(kb);
        if (_chatWindow.Focused)
        {
            _chatWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            kb = new KeyboardState(); // the arrows and Up/Down must not move the character while typing
        }
        if (_worldMapWindow.SearchFocused)
        {
            _worldMapWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            kb = new KeyboardState();
        }
        if (_cashShopWindow.SearchFocused)
        {
            _cashShopWindow.UpdateKeys(kb, (float)gameTime.ElapsedGameTime.TotalMilliseconds);
            kb = new KeyboardState();
        }
        if (_cashShopWindow.Show) _cashShopWindow.UpdateWheel(_hud.Input.Wheel);
        // Talk opened by Space needs presence: walking out of reach closes it.
        // A mouse-opened dialog has no distance rule and stays.
        if (_talkNpc != 0 && !_talkByMouse && !_mapSession.NpcArts.Any(a => a.Spawn.NpcId == _talkNpc && InTalkReach(a)))
        {
            _talkNpc = 0; _talkQuest = 0; _talkReward = 0; _talkPage = 0;
            _talkHost.Enabled = false; // the one early layer write: this frame's hover and click run later and would still see the modal
        }
        // Space is the Next/Confirm key of NPC dialogue; holding it turns pages every 30 frames (~500ms).
        bool talkSpace = _hud.Input.Fire(Keys.Space, 30);
        if (_talkNpc != 0 && _craPieceId == 0 && !_hud.Input.Capture && !_chatWindow.Focused && !_worldMapWindow.SearchFocused && !_cashShopWindow.SearchFocused)
        {
            SyncTalkSel();
            var options = TalkOptionActions();
            if (options.Count > 0)
            {
                if (_hud.Input.Fresh(Keys.Up)) _talkSel = (_talkSel - 1 + options.Count) % options.Count;
                else if (_hud.Input.Fresh(Keys.Down)) _talkSel = (_talkSel + 1) % options.Count;
                else if (_hud.Input.Fresh(Keys.Space) || _hud.Input.Fresh(Keys.Enter))
                {
                    options[Math.Clamp(_talkSel, 0, options.Count - 1)].Run();
                    _uiScene.ClearHover();
                }
            }
            else
            {
                var btns = TalkButtons();
                if (talkSpace && btns.Contains("Next")) { _talkPage++; _talkSel = 0; _uiScene.ClearHover(); }
                else if (_hud.Input.Fresh(Keys.Space) && btns.Contains("Yes")) { TalkAction("Yes"); _uiScene.ClearHover(); }
                else if (_hud.Input.Fresh(Keys.Space) && btns.Contains("OK")) { TalkAction("OK"); _uiScene.ClearHover(); }
            }
            kb = new KeyboardState(); // prevent talk arrows/Space from moving/jumping the character
        }
        f.Kb = kb;
        f.Ms = ms;
        f.Click = click;
        f.Held = held;
        f.Mx = mx;
        f.My = my;
        return true;
    }

    // Esc closes one layer, the top one first (the order of the lines is the order of the layers). Each line that closes
    // something ends the frame's input here: the caller stops the frame after it. Nothing open: Esc rests.
    private void CloseEscLayer()
    {
        if (HandFull) { ClearHeld(); _hand.Return(); PlaySfx("click"); return; } // hands first: a held bag cell, worn piece, skin or picked-up target goes back and this Esc is eaten, no window closes
        if (_worldMapWindow.EscLayer()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // the world map closes its dialog and search board first
        if (_showQuest && _questConfirm != QuestConfirmKind.None) { CloseQuestConfirm(); _uiScene.ClearHover(); PlaySfx("click"); return; } // the quest question first
        if (_talkNpc != 0) { _talkNpc = 0; _talkQuest = 0; _talkPage = 0; _uiScene.ClearHover(); return; } // modal first: Esc closes talk before panels
        if (_showShop && _shopNotice != "") { _shopNotice = ""; _shopQtyField.Unfocus(); _uiScene.ClearHover(); PlaySfx("click"); return; } // the notice closes before its shop
        if (_cashShopWindow.EscLayer()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // CHECK OUT and its notice close before the shop
        if (_cashShopWindow.SearchFocused) { _cashShopWindow.UnfocusSearch(); _uiScene.ClearHover(); PlaySfx("click"); return; } // search next: the next Esc closes the shop
        if (_cashUseId != 0) { EscCashUse(); _uiScene.ClearHover(); PlaySfx("click"); return; } // the CASH Utility popup closes before its inventory
        if (_craPieceId != 0) { CloseCraPiece(); _uiScene.ClearHover(); PlaySfx("click"); return; }
        if (_petNotice != "") { ClosePetNotice(); _uiScene.ClearHover(); PlaySfx("click"); return; }
        if (WindowFor(HotkeyAction.Equip) is EquipWindow equipWindow && equipWindow.EscNotice()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // the Damage Skins notice closes before its window
        if (WindowFor(HotkeyAction.Arcane) is ArcWindow arcWindow && arcWindow.EscAsk()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // the ENHANCE question closes before its window
        if (WindowFor(HotkeyAction.HyperStat) is HyperStatWindow hyperWindow && hyperWindow.EscPopup()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // the level up popup and the reset question close before their window
        if (WindowFor(HotkeyAction.VMatrix) is VMatrixWindow matrixWindow && matrixWindow.EscPopup()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // the V Matrix notice, question, upgrade and result box close before the window
        if (KeyWindow is { QuickKeyWaiting: true } quickWindow) { quickWindow.ClearQuickSelect(); _uiScene.ClearHover(); PlaySfx("click"); return; } // a picked cell: Esc only drops the pick, the window and the draft stay
        if (WindowFor(HotkeyAction.EnhanceEquip) is EnhanceWindow { ChoiceOpen: true } choiceWindow) { choiceWindow.EndChoice(apply: false); _uiScene.ClearHover(); PlaySfx("click"); return; } // the keep/replace screen first: it draws over the window, so Esc keeps what the piece had
        if (EscCloseFront()) { _uiScene.ClearHover(); PlaySfx("click"); return; } // one layer per press: the top of the raise row
        // nothing open: Esc rests (exit lives in the menu)
    }
}
