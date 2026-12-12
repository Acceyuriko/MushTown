using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client;

// Lobby: saves -> server -> characters -> job -> setup -> game.
// Art is official modern UI from assets/ui (normal states only, hover is a
// white overlay); every string is baked white and tinted at draw time.
public partial class MushTownGame
{
    private enum Screen { Saves, Server, Chars, Job, Setup, Loading, Game }

    private Screen _screen = Screen.Game;
    private SaveStore _store { get => _session.Store; set => _session.Store = value; }
    private string _savesPath { get => _session.SavesPath; set => _session.SavesPath = value; }
    private SaveData? _save { get => _session.Save; set => _session.Save = value; }
    private int _saveSlot { get => _session.SaveSlot; set => _session.SaveSlot = value; }
    private int _slot { get => _session.Slot; set => _session.Slot = value; }
    private string? _hostPick; // null = this PC (host here), else the LAN IP to join
    private Task<List<FoundHost>>? _scanTask; // a running LAN scan (UpdateServer collects it; shots never start one)
    private List<FoundHost> _hosts = new();
    private bool _scanWasDown;
    private Scene _menuScene = null!; // rebuilt on every menu entry (rows/slots follow live data)
    private GameObject _csDeleteModal = null!; // delete root; Enabled is the open flag
    private GameObject _pager = null!; // pager container (enter-select yields to it)
    private string _focus = "";
    private string _name = "";
    private string _error = "";
    private bool _mouseWasDown, _rightWasDown, _enterWasDown, _escWasDown, _backWasDown;
    private float _backTimer;
    private UiText _ui = null!;
    private Texture2D _pixel = null!;
    private RollLog? _rollLog;
    private int _page; // char-select page 0-4 (12 slots each)
    private List<JobData> _jobs = new(); // class roster (assets/ui/jobs.json)
    private int _jobPick; // picked class: index into _jobs
    private int _jobPage; // class card page (14 cards each)
    private int _walkFrame;
    private float _walkT;
    private int _walkSlot = -1; // walk restarts when the selection moves
    private string _hoverId = ""; // last hovered button id (hover sfx plays on change)

    private static readonly Color Ink = new(50, 50, 50); // dark text on white art
    private static readonly Color Hint = new(153, 153, 153); // official hint gray
    private static readonly Color ErrRed = new(220, 60, 50);
    private static readonly Color ListGray = new(140, 149, 153); // official font:charNumNormal #8C9599
    private static readonly Color MenuInk = new(43, 8, 5); // baked button text median, sampled off btn_astra

    private Texture2D MenuTex(string file) => _textures["menu/" + file];

    // Wooden sign board (saves + server): a header sign, a stretchable cream
    // body, a mushroom base. Rows are baked pill buttons with gaps between;
    // the Exit and Cancel plaques match each other. All numbers live in
    // layouts/menu-layout.json (DEBUG builds reload it live); code only centers.
    private int PanelTop(int bodyH) => (GameHeight - (MenuTex("sign_top.png").Height + bodyH + MenuTex("sign_bot.png").Height - MenuLayout.OverlapTop - MenuLayout.BotUp)) / 2;
    private int BodyY(int bodyH) => PanelTop(bodyH) + MenuTex("sign_top.png").Height - MenuLayout.OverlapTop;
    private int PanelBottom(int bodyH) => BodyY(bodyH) + bodyH - MenuLayout.BotUp + MenuTex("sign_bot.png").Height;
    // Menu space shrinks toward the panel center: layout math above runs
    // full-size (the file's numbers), every rect below comes out scaled.
    private float MS => MenuLayout.Scale;
    private int MSS(int v) => (int)(v * MS);
    private int MSX(int x) => GameWidth / 2 + (int)((x - GameWidth / 2) * MS);
    private int PanelTopS(int bodyH) => (GameHeight - (int)((MenuTex("sign_top.png").Height + bodyH + MenuTex("sign_bot.png").Height - MenuLayout.OverlapTop - MenuLayout.BotUp) * MS)) / 2;
    private int MSY(int y, int bodyH) => PanelTopS(bodyH) + (int)((y - PanelTop(bodyH)) * MS);
    private Rectangle MSR(Rectangle r, int bodyH) => new(MSX(r.X), MSY(r.Y, bodyH), MSS(r.Width), MSS(r.Height));
    private int PanelBottomS(int bodyH) => MSY(PanelBottom(bodyH), bodyH);

    private void InitializeMenu(string? shotScreen)
    {
        if (SaveNames.Length != SaveStore.MaxSaves || SaveBtnFiles.Length != SaveStore.MaxSaves)
            throw new InvalidDataException("save names/buttons drifted from MaxSaves");
        if (PageSlots * Pages != SaveStore.MaxCharas)
            throw new InvalidDataException("char pages drifted from MaxCharas");
        _savesPath = Path.Combine(_dataDir, "saves.json");
        Window.TextInput += (_, e) => MenuTextInput(e.Character);
        if (_shot.Path == null && !_host && _joinHost == null) // real menu session only: CLI never touches saves
        {
            _rollLog ??= new RollLog(NetLogPath());
            _store = SaveStore.Load(_savesPath, InputController.IsSingleKey, _rollLog.Write);
            _screen = Screen.Saves; // every launch starts at saves (no session skip)
        }
        if (_shot.Path != null) InitializeShotScreen(shotScreen); // every shot rides on the demo save: the HUD, the name plate and the panels read it
    }

    // One hit test for clicks and hovers (the menu Update keeps a short closure over this).
    private static bool HitRect(Rectangle r, int gx, int gy) =>
        gx >= r.X && gx < r.X + r.Width && gy >= r.Y && gy < r.Y + r.Height;

    internal (int gx, int gy) MouseGamePos(MouseState ms)
    {
        int screenW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        int screenH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var (bx, by, w, h) = SceneMath.BlitRect(screenW, screenH, GameWidth, GameHeight);
        return ((int)Math.Floor((ms.X - bx) * (float)GameWidth / w), (int)Math.Floor((ms.Y - by) * (float)GameHeight / h));
    }

    // One click edge: remembers the button state and reports the press that
    // starts a click.
    private static bool Edge(bool down, ref bool was)
    {
        bool edge = down && !was;
        was = down;
        return edge;
    }

    // One left-click edge for menu and game updates (both share _mouseWasDown).
    private bool ClickEdge(MouseState ms) => Edge(ms.LeftButton == ButtonState.Pressed, ref _mouseWasDown);

    // One right-click edge (the click puts a piece back with it).
    private bool RightEdge(MouseState ms) => Edge(ms.RightButton == ButtonState.Pressed, ref _rightWasDown);

    private void UpdateMenu(float dtMs)
    {
        _hoverGrab = false; // menus have nothing to pick up
        _hoverNpc = false; // the game's NPC hover ends with the game
        var ms = _readMouse();
        var (gx, gy) = MouseGamePos(ms);
        bool click = ClickEdge(ms);
        bool held = ms.LeftButton == ButtonState.Pressed;

        var kb = _readKeyboard();
        bool enter = kb.IsKeyDown(Keys.Enter) && !_enterWasDown;
        _enterWasDown = kb.IsKeyDown(Keys.Enter);
        bool esc = kb.IsKeyDown(Keys.Escape) && !_escWasDown;
        _escWasDown = kb.IsKeyDown(Keys.Escape);
        bool r = kb.IsKeyDown(Keys.R) && !_scanWasDown;
        _scanWasDown = kb.IsKeyDown(Keys.R);
        if (click || enter || esc || r) _error = ""; // old errors die on the next click, key, or Esc

        // backspace with key repeat (fresh press deletes one at once)
        bool back = kb.IsKeyDown(Keys.Back);
        if (back && !_backWasDown) { MenuBackspace(); _backTimer = 0.4f; }
        else if (back)
        {
            _backTimer -= 1f / 60;
            if (_backTimer <= 0) { MenuBackspace(); _backTimer = 0.05f; }
        }
        _backWasDown = back;

        switch (_screen)
        {
            case Screen.Saves: UpdateSaves(click, enter, gx, gy); break;
            case Screen.Server: UpdateServer(click, enter, esc, gx, gy, r); break;
            case Screen.Chars: UpdateChars(click, held, enter, esc, gx, gy, dtMs); break;
            case Screen.Job: UpdateJob(click, enter, esc, gx, gy, dtMs); break;
            case Screen.Setup: UpdateSetup(click, enter, esc, gx, gy, dtMs); break;
            case Screen.Loading: UpdateLoading(dtMs); break;
        }
    }

    // Hover sfx plays once per row entry (leaving plays nothing).
    private void SfxOnHover(string id)
    {
        if (id == _hoverId) return;
        _hoverId = id;
        if (id != "") PlaySfx("over");
    }

    // Menu scenes hold invisible Buttons (input only): row art, alpha
    // states, glass underlays and conditional buttons stay legacy-drawn.
    // Click sounds play by Button Kind; conditional clicks play their own.
    private static GameObject MenuButton(Rectangle r, string id, Action onClick, ButtonKind kind = ButtonKind.Silent)
    {
        var o = new GameObject();
        o.Add(new Rect(r));
        o.Add(new Button { LegacyId = id, Kind = kind, OnClick = onClick });
        return o;
    }

    private static GameObject MenuBg()
    {
        var bg = new GameObject { NoHit = true };
        bg.Add(new Rect(new Rectangle(0, 0, GameWidth, GameHeight)));
        bg.Add(new Picture("ui/worldbg.png", 0, 0));
        return bg;
    }

    // Menu screens rebuild on every entry (rows/slots follow live data);
    // layout reload reuses the same switch. A rebuild resets open-state
    // (MENU window, modal), same as the panel positions.
    private void BuildScreenScene()
    {
        switch (_screen)
        {
            case Screen.Saves: BuildSavesScene(); _scenes.Show(_menuScene); break;
            case Screen.Server: BuildServerScene(); _scenes.Show(_menuScene); break;
            case Screen.Chars: BuildCharsScene(); _scenes.Show(_menuScene); break;
            case Screen.Job: BuildJobScene(); _scenes.Show(_menuScene); break;
            case Screen.Setup: BuildSetupScene(); _scenes.Show(_menuScene); break;
            case Screen.Game: BuildGameScene(); break;
            case Screen.Loading: break; // drawn straight to the render target, no scene tree
            default: break;
        }
    }

    // Char select draws in screen pixels (no map behind it now): park the
    // camera at the origin; StartGame snaps it back on entry.
    private void ZeroCamera() { _camera.FX = _camera.FY = _camera.X = _camera.Y = 0; }

    private void DrawMenu()
    {
        GraphicsDevice.Clear(_screen == Screen.Chars ? new Color(120, 170, 210) : _screen == Screen.Job ? new Color(16, 24, 64) : new Color(20, 24, 48));
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);
        var ms0 = Mouse.GetState();
        var (gx, gy) = MouseGamePos(ms0);
        bool down = ms0.LeftButton == ButtonState.Pressed;

        _gfx.Pressed = down;
        _scenes.Current?.Draw(_gfx); // menus render from the tree now
        _spriteBatch.End();
    }

    private void DrawUi(string file, int x, int y, bool flip = false)
    {
        _spriteBatch.Draw(_textures["ui/" + file], new Vector2(x, y), null, Color.White, 0f,
            Vector2.Zero, 1f, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

}
