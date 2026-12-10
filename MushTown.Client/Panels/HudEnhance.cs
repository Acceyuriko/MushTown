using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Which page of the enhancement window is open: the type entries down the frame's left side.
public enum EnhancePage { Star, Flame, Potential, Trace }

// The equipment enhancement window (Enchant.img): one 565x720 frame, the list of types down its left side and one
// page per type. Each page shows what the piece carries (Star Force stars, four flame lines, the potential grade and
// three lines) and its own action button: all pages except Trace are wired and clickable (below).
//   - Star Force ticket T-20261114000513: the mid three blocks are drawn here now (the 2x3x5 30-star strip, the
//     ★NN >>> ★NN+1 box, the six-row bonus table of the piece's star increments); the odds come from StarForce.Step,
//     the meso from StarForce.Charge (both with the Sunny Sunday event, StarForceEvent) and the table from StarForce.Gain. At 30 stars (the table's max) the page draws no
//     odds box, rows, cost box or meso line and no diff box. The Enhance button and the Safeguard switch are wired here:
//     an attempt pays StarForce.Charge (the event discount, plus 200% of the base while Safeguarded), rolls StarForce.Roll and changes the stars locally. The
//     result show (T-20261206230334) plays in the window at once after the click: the light around the item, the banner word (SUCCESS! / FAILED /
//     DESTROYED / PROTECTED) and, on success, the burst on the star strip (HudEnhanceFx.cs). The page keeps showing the piece as it was until the show
//     ends, then shows the real state. The attempt itself is judged and saved at the click. A success or a destroy that goes to 20 stars or more (layout
//     fullFromStars) plays the full-screen show instead (T-20261206230355, HudEnhanceFull.cs: it sits over the whole game in a modal root; the window keeps the
//     piece as it was under it and shows the real state after the second click). The Safeguard label box and switch are drawn only where StarForce.CanSafeguard
//     is true. The 30-star MAX line is still to do.
//   - Flame ticket T-20261114000514: the reroll. The four lines, the Combat Power row and the Material Cost row (the two
//     rebirth flames, each infinite, one picked and its price spent on a reroll) are drawn here; the Enhance button rerolls
//     the four lines locally and takes the picked flame's meso from the purse. The flames are the Eternal (12,000,000) and the Black (22,000,000) one
//     (T-20261208094042). A reroll plays a show in the window (the flame's light around the item and its try sound only: a reroll cannot fail, so no
//     SUCCESS word, T-20261209163457; HudEnhanceFx.cs): the page keeps the piece as it was and the clicks are held until it ends. Its Combat Power row is the Combat Power Change
//     the four lines make (PowerChange).
//   - Potential ticket T-20261114000515: the grade bar, the three typed lines with their own grade badges, the Combat Power
//     row and the Material Cost row (Glowing and Bright cubes, each infinite, one picked and its price spent). Reset spends
//     the picked cube's meso, lifts the grade with the cube's chance (PotentialEvent doubles it) and rerolls three lines
//     locally. A reset plays a show in the window first (T-20261208094043: the grade's light around the item and its try sound only; a reset that lifts the
//     grade goes on with the rank-up light, word and sound; the page keeps the piece as it was and the clicks are held until it ends). The Combat Power row is the Combat Power Change the grade and lines make. Then a Glowing result is applied; a Bright result goes to the
//     full-screen keep/replace screen (T-20261208094915, HudEnhanceChoice.cs): the piece keeps what it had until the player picks the new card.
// The Material Cost cells of both rows are one shared renderer (AddCostSlot, the page's layout prefix tells them apart): the art
// at native size in the middle of the cell, the count at the count spot the ItemNo digits use; an infinite count is the game
// font's "∞" there, white inside the four-way 1px black outline those digits have.
// Neither page has a manual/automatic switch here: the user decided on 2026-12-06 that the window has no automatic
// enhancement (recorded in this ticket and in T-20261114000513).
// The piece: the official window takes an item dragged in. The player grabs an equipment piece from the equipment or
// inventory panel (the shared pick-up/drop system) and drops it on the item slot below; the three pages then show that
// piece. A click on the slot with an empty hand does nothing.
public sealed class EnhanceWindow : UiWindow
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-enhance.json"));

    // The dashed frame the page art bakes around the piece: also the picture's click target.
    private const int ItemFrame = 94;

    private readonly MushTownGame _game;
    private EnhancePage _page = EnhancePage.Star;
    private int _selectedUid; // the Uid of the piece the window shows; 0 = nothing dropped in yet (a piece that left the character since reads as none)
    private int _traceUid; // the Trace Restoration page: the trace in the top slot (0 = none), and the recipient below it
    private int _recipientUid;
    private bool _safeguard; // the Safeguard switch: drawn and usable only where StarForce.CanSafeguard is true (16 and 17 stars with the event), off everywhere else
    private readonly Random _rng = new();
    private RebirthFlame _flameKind = RebirthFlame.Eternal; // the Flame page's Material Cost row: which flame one reroll spends
    private PotentialCube _potCube = PotentialCube.Glowing; // the Potential page's Material Cost row: which cube one reset spends
    private EnhanceFxData? _fx; // the exported result show frames, read when the window first builds
    private EnhanceFxPlay? _play; // the result show that is playing (null = none): the page shows the piece as it was and the clicks are held
    private EnhanceFullData? _fullData; // the exported full-screen show, read when the first one starts
    private EnhanceFullLayer? _fullLayer; // the full-screen show that is playing (it sits in the game's modal root, over every window)
    private EnhanceFullSfx? _fullSfx; // the full-screen show's sounds (wait loop, result end + loop), dropped when the show ends
    private PotentialChoiceData? _choiceData; // the exported Bright Cube keep/replace screen, read when the first one opens
    private PotentialChoiceLayer? _choiceLayer; // the keep/replace screen that is open (the game's modal root holds it)
    private PotentialChoiceData? _flameChoiceData; // the exported Black Rebirth Flame keep/replace screen, read when the first one opens
    private Action? _afterShow; // the keep/replace screen (a Bright cube's or a Black flame's) waiting for the window show to end (null = none)
    private Action? _choicePick; // what the new (right) card does (null = no screen open): writes the roll taken at the Reset click; any other end of the screen writes nothing, the piece keeps its old lines

    public EnhanceWindow(MushTownGame game) : base(HotkeyAction.EnhanceEquip) => _game = game;

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 565), _lay.Get("h", 720));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 400), _lay.Get("y", 24));

    // The shot opens a page directly (its --tab).
    public void ShowPage(EnhancePage page)
    {
        _page = page;
        Dirty = true;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture("ui/ench_bg.png", _lay.Get("bgX", 0), _lay.Get("bgY", 0)));
        int pageX = _lay.Get("pageX", 147), pageY = _lay.Get("pageY", 0);
        root.Add(new Picture(PageArt(), pageX, pageY));
        // The page art is 90% opaque (alpha 230) and the frame 97% (alpha 248), so the HUD key hints and the map showed through them (T-20261209163457). The same art drawn once more over
        // itself is 99% / 99.9% opaque with the same colours, which hides them without a new base picture or a change of the window layers.
        var pageRect = new Rectangle(pageX, pageY, 418, 720);
        var solid = new GameObject { NoHit = true };
        solid.Add(new Rect(pageRect));
        solid.Add(new Picture(PageArt(), 0, 0));
        root.AddChild(solid);
        var frameSolid = new GameObject { NoHit = true }; // the frame and the type list (ench_bg.png) are 97% opaque: the same once more
        frameSolid.Add(new Rect(Rect()));
        frameSolid.Add(new Picture("ui/ench_bg.png", _lay.Get("bgX", 0), _lay.Get("bgY", 0)));
        root.AddChild(frameSolid);
        // The Mesos Owned number goes after the frame's second layer, so that layer does not cover it. The Mesos Owned field the frame bakes at its bottom left: the purse of this character; Star Force and the Flame
        // reroll draw from it. The WZ vector:meso (73,701) is the centre of that field.
        Row(root, _lay.Get("mesoX", 0), _lay.Get("mesoY", 695), _lay.Get("mesoW", 146),
            () => (_play?.Meso ?? _game.Meso).ToString("#,##0"), TextAlign.Center, Color.White, LabelFont.SmallBold);
        AddTabs(root);
        // The page container holds the whole page's Rect, so it must sit under the title drag bar and the close button:
        // add it first, then those two, or its full rect catches the click and the X never gets it.
        var page = new GameObject();
        page.Add(new Rect(pageRect)); // page-local coords below, exactly as the WZ vectors give them
        root.AddChild(page);
        if (_play != null) root.AddChild(PlayCover());
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));
        root.AddChild(FixedButton(CloseRect(), "ui/ench_close.png", Hide));
        if (_page == EnhancePage.Trace)
            AddTracePage(page);
        else
        {
            AddPiece(page);
            if (Piece() != 0)
            {
                if (_page == EnhancePage.Star) AddStarPage(page);
                else if (_page == EnhancePage.Flame) AddFlamePage(page);
                else AddPotentialPage(page);
            }
        }
        if (_play?.Show != null) root.AddChild(PlayLayers());
        Host.AddChild(root);
    }

    // While a show plays, a silent cover over the tabs and the page takes the clicks (the title bar and the close button stay on top of it).
    private GameObject PlayCover()
    {
        var cover = new GameObject();
        cover.Add(new Rect(new Rectangle(0, 0, Rect().Width, Rect().Height)));
        cover.Add(new Button { Kind = ButtonKind.Silent });
        return cover;
    }

    // The show's three layers, on top of everything. The anchors are page-local: the item light on the WZ itemIcon origin (209,114), the burst on the centre of the
    // star strip, the banner word 115 below the strip centre (the WZ vector:textScreenOffset is 214,115; relative to what is 未核实, the official picture of an attempt has the word over the stat rows).
    private GameObject PlayLayers()
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(_lay.Get("pageX", 147), _lay.Get("pageY", 0), 1, 1)));
        // The Trace Restoration page's show sits on the recipient slot (the light) and above it (the word); the other pages' on the item and the strip. The anchor of the light (-81,194) was found by
        // eye, not read from the WZ: the origins of these frames are near 0 and negative, and this spot puts the light's ball at 540 ms on the centre of the recipient slot (209,309); the official anchor is 未核实.
        bool trace = _page == EnhancePage.Trace;
        var item = trace ? (_lay.Get("traceFxItemX", -81), _lay.Get("traceFxItemY", 194)) : (_lay.Get("fxItemX", 209), _lay.Get("fxItemY", 114));
        var text = trace ? (_lay.Get("traceFxTextX", 214), _lay.Get("traceFxTextY", 225)) : (_lay.Get("fxTextX", 214), _lay.Get("fxTextY", 359));
        o.Add(new EnhanceFxLayer(_play!, item, _play!.Show!.SummaryOnItem ? item : (_lay.Get("fxSummaryX", 209), _lay.Get("fxSummaryY", 244)), text, _game.PlayEnhanceSfx, EndShow));
        return o;
    }

    // The exported result show frames (Star Force, Flame and Potential shows share the file), read the first time a show is built.
    private EnhanceFxData Fx() => _fx ??= MushTownGame.LoadJson<EnhanceFxData>(Path.Combine(MushTownGame.AssetsDir, "ui", "enchfx", "fx.json"));

    // The window-in show of one Flame reroll with the picked flame.
    private EnhanceFxShow BuildFlameShow() => new(Fx(), _flameKind);

    // The window-in show of one Potential reset from a piece of that grade (rankUp: the reset lifts the grade).
    private EnhanceFxShow BuildPotentialShow(PotentialGrade grade, bool rankUp) =>
        new(Fx(), grade, rankUp, _lay.Get("fxTextMsPotential", 720), _lay.Get("fxHoldMs", 400));

    // Builds the window-in result show of one attempt.
    private EnhanceFxShow BuildShow(string action, int stars) =>
        new(Fx(), stars, action, _lay.Get("fxTextMs" + char.ToUpperInvariant(action[0]) + action[1..], 0), _lay.Get("fxSummaryGapMs", 100), _lay.Get("fxHoldMs", 400));

    // Starts the show of one attempt (the action is success, fail, destroy or protected; stars is what the attempt started from)
    // over the piece as it is now. The cues are the show's sounds (EnhanceSound.Cues: the try at the click, then each layer where it
    // starts). The banner starts at fxTextMs<Action> of the layout: success 1500 ms after the item light (the GIF's pace); fail,
    // destroy and protected 0, with the light (research enhance-ui-video.md 13.3: the light and the word play together, about 0.7 s; 未核实).
    // startMs is where the clock starts (a shot poses a later moment).
    private void StartPlay(EnhanceFxShow show, List<(int Ms, string Key)> cues, float startMs = 0)
    {
        foreach (var clip in show.Clips)
            for (int i = 0; i < clip.Frames.Count; i++)
                if (!clip.Frames[i].Blank) _game.LoadTexture($"ui/enchfx/{clip.Stem}_{i}.png");
        _play = new EnhanceFxPlay(show, Selected(), _game.Meso, startMs, cues);
        Dirty = true;
    }

    // Starts the full-screen show (result: success or destroy; stars: what the attempt started from) and keeps the window as it was under it. It takes every
    // click: the first one after the wait stage shows the result, the next one after the result stage closes it and the window shows the real state.
    private EnhanceFullShow StartFull(string result, int stars, int itemId)
    {
        _fullData ??= MushTownGame.LoadJson<EnhanceFullData>(Path.Combine(MushTownGame.AssetsDir, "ui", "enchfull", "fx.json"));
        var show = new EnhanceFullShow(_fullData, result, stars, itemId);
        string icon = _game.Items[itemId].Image;
        _game.LoadTexture(icon);
        _play = new EnhanceFxPlay(null, Selected(), _game.Meso);
        _fullSfx = new EnhanceFullSfx(show, _game.PlayEnhanceSfx, _game.PlayEnhanceLoop, _game.StopEnhanceLoops, () => _rng.Next(2));
        _fullSfx.Begin(); // the wait intro + one wait loop (the loop track is picked at random here)
        _fullLayer = new EnhanceFullLayer(show, (_lay.Get("fullAnchorX", 683), _lay.Get("fullAnchorY", 384)), icon, _game.LoadTexture, _game.UnloadTexture, _fullSfx);
        var body = new GameObject();
        body.Add(new Rect(new Rectangle(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight)));
        body.Add(new Button { Kind = ButtonKind.Silent, OnClick = () => ClickFull(show) });
        body.Add(_fullLayer);
        _game.OpenFullScreen(body);
        Dirty = true;
        return show;
    }

    // The full-screen show's one click button: the first click that the show takes moves Wait -> Result (the wait loop stops, the result
    // end sound plays and the result loop starts); the next one closes it (EndFull stops and releases the loop).
    private void ClickFull(EnhanceFullShow show)
    {
        if (!show.Click()) return;
        if (show.Phase == EnhanceFullPhase.Result) _fullSfx?.Tick();
        else if (show.Phase == EnhanceFullPhase.Closed) EndFull();
    }

    private void EndFull()
    {
        _fullSfx?.End();
        _fullSfx = null;
        _fullLayer!.Release();
        _game.CloseFullScreen();
        EndPlay();
    }

    private void EndPlay()
    {
        _play = null;
        Dirty = true;
    }

    // The window show ran its course: the page shows the real state, and a keep/replace screen waiting for it (a Bright cube's, a Black flame's) opens over it.
    private void EndShow()
    {
        EndPlay();
        var next = _afterShow;
        _afterShow = null;
        next?.Invoke();
    }

    // A show (the window show, the full-screen show, the transfer) is not interrupted: Esc, the key and the menu icon close the window only after it ended (T-20261208093339).
    // CloseAllWindows (leaving the game) does not ask: OnClosed then drops the show.
    public override bool CanClose => _play == null;

    // OnClosed drops a show that is playing (only CloseAllWindows and the tests reach it with a show up): the attempt was judged and paid at the click, so only the show is lost.
    // The full-screen show may still be running (Esc or CloseAllWindows); that must end it (stops the loop, closes the modal) first.
    // The keep/replace screen ends as "keep the old" (EndChoice without the pick): a roll waiting for the new card is never written, so the piece stays as it was.
    public override void OnClosed()
    {
        _afterShow = null; // a show that is dropped opens no screen: the roll is not written either, the old lines stay
        if (_choicePick != null) EndChoice(apply: false);
        else if (_fullSfx != null) EndFull();
        else EndPlay();
    }

    // The shot shows a result show of the piece on show (the page keeps its stars as the "before") at a moment of it.
    public void ShowPlayForShot(string action, float ms)
    {
        var show = BuildShow(action, Enhance()?.Stars ?? 0);
        StartPlay(show, EnhanceSound.Cues(show), ms);
    }

    // The shot poses the show of a Flame reroll with that flame (the page's pick) at a moment of it, over the piece on show.
    public void ShowFlameForShot(RebirthFlame flame, float ms)
    {
        _page = EnhancePage.Flame;
        _flameKind = flame;
        var show = BuildFlameShow();
        StartPlay(show, EnhanceSound.FlameCues(flame), ms);
    }

    // The shot poses the show of a Potential reset of the piece on show (its grade is the one the show starts from; rankUp: the reset lifts it) at a moment of it.
    public void ShowPotentialForShot(bool rankUp, float ms)
    {
        _page = EnhancePage.Potential;
        var grade = Enhance()!.Grade;
        var show = BuildPotentialShow(grade, rankUp);
        StartPlay(show, EnhanceSound.PotentialCues(show), ms);
    }

    // The shot poses the Black Rebirth Flame's keep/replace screen over the piece on show: the piece's own four lines are the Before card, a flame roll taken
    // with a fixed random the After. ms is the moment of the screen; a negative one poses the settled cards.
    // keepOld true / false makes the pick (the left / the right card) and poses the window after it.
    public void ShowFlameChoiceForShot(float ms, bool? keepOld = null)
    {
        _page = EnhancePage.Flame;
        _flameKind = RebirthFlame.Black;
        var piece = Selected()!;
        piece.Enhance ??= new EquipEnhance();
        var show = StartFlameChoice(piece, Flame.RollFlame(_game.Items[piece.ItemId], new Random(7)));
        show.Pose(ms < 0 ? show.SettleMs : ms);
        if (keepOld is { } pickLeft) EndChoice(apply: !pickLeft); // the pick is made: the window under the screen shows what the piece holds now
        Dirty = true;
    }

    // The shot poses the full-screen show (result: success or destroy) in a phase at a moment of it.
    public void ShowFullForShot(string result, EnhanceFullPhase phase, float ms) =>
        StartFull(result, Enhance()?.Stars ?? 0, Piece()).Pose(phase, ms);

    // The shot poses the Bright Cube keep/replace screen of the piece on show (T-20261208094915): Before is the piece's own roll,
    // After a roll of that grade taken with a fixed random (so every run of the shot is the same picture). ms is the moment of the
    // screen; a negative one poses the moment it has shown everything (the settled cards).
    public void ShowChoiceForShot(PotentialGrade grade, float ms)
    {
        if (Selected() is not { } piece) return;
        var lines = Potential.Roll(_game.Items[piece.ItemId], grade, PotentialCube.Bright, new Random(7));
        var show = StartChoice(piece, grade, lines);
        show.Pose(ms < 0 ? show.SettleMs : ms);
    }

    private string PageArt() => _page switch
    {
        EnhancePage.Flame => "ui/ench_page_flame.png",
        EnhancePage.Potential => "ui/ench_page_pot.png",
        EnhancePage.Trace => "ui/ench_trace_bg.png",
        _ => "ui/ench_page_star.png",
    };

    private Rectangle CloseRect() => new(_lay.Get("closeX", 542), _lay.Get("closeY", 12),
        _lay.Get("closeW", 11), _lay.Get("closeH", 11));

    // One type entry: the lit art while its page is open, the plain art otherwise.
    private void AddTabs(GameObject root)
    {
        foreach ((EnhancePage page, string stem, int i) in new[]
        {
            (EnhancePage.Star, "ench_tab_star", 0), (EnhancePage.Flame, "ench_tab_flame", 1), (EnhancePage.Potential, "ench_tab_pot", 2),
            (EnhancePage.Trace, "ench_tab_trace", 3),
        })
        {
            var o = new GameObject();
            o.Add(new Rect(new Rectangle(_lay.Get("tabX", 13), _lay.Get("tabY", 66) + i * _lay.Get("tabStep", 62),
                _lay.Get("tabW", 120), _lay.Get("tabH", 59))));
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _page = page; Dirty = true; } });
            string art = $"ui/{stem}_{(_page == page ? "s" : "n")}.png";
            o.Add(new Picture(art, 0, 0));
            root.AddChild(o);
        }
    }

    // The item slot on every page: the dashed frame baked in the page art. It always has a hit box (the drop target the
    // shared pick-up/drop system uses). With a piece dropped in, its picture sits at its native size times the WZ
    // itemIconScale (2: a 33x32 icon is drawn 66x64, a whole multiple, so the official art is never stretched) and its
    // name is centred in the name plate under the frame.
    private void AddPiece(GameObject page)
    {
        var slot = new GameObject();
        slot.Add(new Rect(new Rectangle(_lay.Get("itemIconX", 162), _lay.Get("itemIconY", 64), ItemFrame, ItemFrame)));
        page.AddChild(slot);
        int id = Piece();
        if (id == 0) return;
        var data = _game.Items[id];
        slot.Add(new InvItem(() => data.Image, scale: _lay.Get("itemIconScale", 2)));
        int w = _lay.Get("itemNameW", 260);
        // The name sits centred in the rounded name plate the page bakes under the item frame: its box is the plate's
        // vertical span (itemNameTop/itemNameH), so the cap band centres on the plate instead of a fixed 12px row.
        var name = new GameObject { NoHit = true };
        name.Add(new Rect(new Rectangle(_lay.Get("itemNameX", 200) - w / 2, _lay.Get("itemNameTop", 180), w,
            _lay.Get("itemNameH", 30))));
        name.Add(new Text
        {
            Value = () => data.Name,
            W = w,
            Align = TextAlign.Center,
            Ink = Color.White,
            Font = LabelFont.ItemName
        });
        page.AddChild(name);
    }

    // The game dropped a piece in (the shared pick-up/drop system): show it and rebuild the page. A trace cannot be enhanced,
    // so it is refused (the hand keeps it) and false comes back.
    public bool SelectPiece(int uid)
    {
        if (_game.Chara?.FindPiece(uid) is { IsTrace: true }) return false;
        _selectedUid = uid;
        if (_game.EnhanceStartStars > 0 && _game.Chara!.FindPiece(uid) is { } piece && (piece.Enhance?.Stars ?? 0) == 0)
        {
            SetStars(piece, _game.EnhanceStartStars); // --enhance-start-stars: the piece really has these stars from now on
            _game.GearChanged();
        }
        Dirty = true;
        return true;
    }

    // The Trace Restoration page takes a trace in its top slot (refused when the piece is not a trace) and any real equip in the
    // recipient slot (worn or bag; a trace is refused there too). The transfer itself is checked by TransferNote.
    public bool SelectTrace(int uid)
    {
        if (_play != null || _game.Chara?.FindPiece(uid) is not { IsTrace: true }) return false; // a transfer show holds the pair
        _traceUid = uid;
        Dirty = true;
        return true;
    }

    public bool SelectRecipient(int uid)
    {
        if (_play != null || _game.Chara?.FindPiece(uid) is not { IsTrace: false } piece) return false;
        if (!CanEnhancePiece(piece.ItemId)) return false;
        _recipientUid = uid;
        Dirty = true;
        return true;
    }

    // The screen box of the item slot: the drop check reads it (the page canvas sits at pageX/pageY inside the frame).
    private Rectangle ItemSlotBox() => OnScreen(new Rectangle(
        _lay.Get("pageX", 147) + _lay.Get("itemIconX", 162), _lay.Get("pageY", 0) + _lay.Get("itemIconY", 64),
        ItemFrame, ItemFrame));

    public bool ItemSlotContains(int gx, int gy) => _page != EnhancePage.Trace && ItemSlotBox().Contains(gx, gy);

    // The Trace Restoration page's two dashed slots (page-local, the same page canvas as every other page).
    private Rectangle TraceSlotBox() => OnScreen(new Rectangle(
        _lay.Get("pageX", 147) + _lay.Get("traceSlotX", 148), _lay.Get("pageY", 0) + _lay.Get("traceSlotY", 40),
        _lay.Get("slotSize", 122), _lay.Get("slotSize", 122)));

    private Rectangle RecipientSlotBox() => OnScreen(new Rectangle(
        _lay.Get("pageX", 147) + _lay.Get("recSlotX", 148), _lay.Get("pageY", 0) + _lay.Get("recSlotY", 224),
        _lay.Get("slotSize", 122), _lay.Get("slotSize", 122)));

    public bool IsTracePage => _page == EnhancePage.Trace;
    public bool TraceSlotContains(int gx, int gy) => IsTracePage && TraceSlotBox().Contains(gx, gy);
    public bool RecipientSlotContains(int gx, int gy) => IsTracePage && RecipientSlotBox().Contains(gx, gy);

    // The pieces the window takes: any non-cash equip, any slot (weapon or armor), never a cash cosmetic and never a totem.
    public bool CanEnhancePiece(int id) =>
        _game.Items.TryGetValue(id, out var data) && data.Slot != null && !data.Cash && !EnhanceRules.NoEnhance(data);

    // The piece on show (worn or in the bag), null = nothing dropped in yet or it is gone.
    // While a result show plays this is the copy of the piece from before the attempt.
    private EquipPiece? Selected() => _play != null ? _play.Piece : _selectedUid == 0 ? null : _game.Chara!.FindPiece(_selectedUid);

    // The item id of the piece on show, 0 = nothing dropped in yet.
    private int Piece() => Selected()?.ItemId ?? 0;

    // What the piece carries, or null when it was never enhanced: every page reads 0 stars and no lines then.
    private EquipEnhance? Enhance() => Selected()?.Enhance;

    private void AddStarPage(GameObject page)
    {
        int stars = Enhance()?.Stars ?? 0;
        Art(page, _lay.Get("starBoxX", 66), _lay.Get("starBoxY", 226), "ui/ench_star_summary.png");
        AddStarStrip(page, stars);
        if (stars < StarForceTable.MaxStars) AddStarDiff(page, stars);
        AddStarStatTable(page);

        // The odds of the next star and its meso. The rows sit centred in the box below its baked title: the odds labels
        // start at x=160, the odds values are right-aligned to the shared 300 line (so the percent signs line up), and the
        // meso amount shares that line. Destroy is hidden while its rate is 0 (low stars show only Success/Failure).
        if (stars < StarForceTable.MaxStars)
        {
            Art(page, _lay.Get("probX", 10), _lay.Get("probY", 465), "ui/ench_star_prob.png");
            var next = StarForce.Step(stars); // the odds with the Sunny Sunday event (StarForceEvent)
            int rowStep = _lay.Get("probRowStep", 16);
            int nameX = _lay.Get("probNameX", 160), nameW = _lay.Get("probNameW", 100);
            int valueRight = _lay.Get("probValueRight", 300), valueW = _lay.Get("probValueW", 120);
            var rows = new List<(string Name, string Value)>
            {
                ("Success", Percent(next.Success)),
                ("Failure", Percent(next.Fail)),
            };
            if (next.Destroy > 0) rows.Add(("Destroy", Percent(next.Destroy)));
            int boxCenter = _lay.Get("probY", 465) + _lay.Get("probBoxH", 70) / 2;
            int firstY = boxCenter - (rows.Count - 1) * rowStep / 2 - 6;
            for (int i = 0; i < rows.Count; i++)
            {
                string name = rows[i].Name, value = rows[i].Value; // a per-iteration copy: the row reads it every frame
                int y = firstY + i * rowStep;
                Row(page, nameX, y, nameW, () => name, TextAlign.Left, Grey);
                Row(page, valueRight - valueW, y, valueW, () => value, TextAlign.Right, Color.White, LabelFont.SmallBold);
            }

            Art(page, _lay.Get("costX", 10), _lay.Get("costY", 539), "ui/ench_star_cost.png");
            int costY = _lay.Get("costRowY", 556);
            Art(page, _lay.Get("costIconX", 210), _lay.Get("costIconY", 550), "ui/shop_meso.png"); // 12x12, centre (216,556)
            int costRight = _lay.Get("costValueRight", 300), costW = _lay.Get("costValueW", 120);
            Row(page, costRight - costW, costY, costW, () => AttemptCost().ToString("#,##0"), TextAlign.Right,
                Color.White, LabelFont.SmallBold);
            Row(page, _lay.Get("costMesosX", 302), costY, _lay.Get("costMesosW", 60), () => "Mesos", TextAlign.Left, Grey);
        }

        // The Safeguard toggle: the official label box and its switch, drawn only at 16-17 stars (StarForce.CanSafeguard); everywhere else
        // neither is drawn (the user asked for it hidden when disabled; the label box is the switch's own label, so it goes with it).
        if (stars < StarForceTable.MaxStars && StarForce.CanSafeguard(stars))
        {
            Art(page, _lay.Get("guardBoxX", 111), _lay.Get("guardBoxY", 579), "ui/ench_guard_box.png");
            var guard = new GameObject();
            guard.Add(new Rect(new Rectangle(_lay.Get("guardX", 278), _lay.Get("guardY", 584),
                _lay.Get("guardW", 25), _lay.Get("guardH", 13))));
            guard.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _safeguard = !_safeguard; Dirty = true; } });
            guard.Add(new Picture(_safeguard ? "ui/ench_guard_c.png" : "ui/ench_guard_n.png", 0, 0));
            page.AddChild(guard);
        }

        // The Enhance button: enabled when this attempt can run (a piece, below its cap, the meso in hand), then the
        // official normal/hover/pressed art (Image picks the state); else the official disabled art with no click.
        bool canEnhance = CanEnhance();
        var btn = new GameObject();
        btn.Add(new Rect(new Rectangle(_lay.Get("btnX", 147), _lay.Get("btnY", 675), _lay.Get("btnW", 129), _lay.Get("btnH", 35))));
        if (canEnhance)
        {
            btn.Add(new Button { Kind = ButtonKind.Click, OnClick = TryEnhance });
            btn.Add(new Image("ui/ench_btn_star"));
        }
        else
            btn.Add(new Picture("ui/ench_btn_star_d.png", 0, 0));
        page.AddChild(btn);
        if (_game.EnhanceStartStars > 0) Row(page, _lay.Get("startX", 10), _lay.Get("startY", 646), _lay.Get("startW", 398), () => $"TEST: start at {_game.EnhanceStartStars} stars", TextAlign.Center, Gold, LabelFont.SmallBold);
        if (_game.SureEnhance) Row(page, _lay.Get("sureX", 10), _lay.Get("sureY", 658), _lay.Get("sureW", 398), () => "TEST: always success", TextAlign.Center, Gold, LabelFont.SmallBold);
        if (BagBlocksEnhance()) Row(page, _lay.Get("bagFullX", 10), _lay.Get("bagFullY", 634), _lay.Get("bagFullW", 398), () => "Bag full: clear an equipment slot first.", TextAlign.Center, Warn);
    }

    // The meso one attempt costs right now (the event discount; Safeguard's extra 200% while it is on and allowed), 0 with no piece.
    private long AttemptCost()
    {
        int id = Piece();
        if (id == 0) return 0;
        var item = _game.Items[id];
        int stars = Enhance()?.Stars ?? 0;
        return StarForce.Charge(stars, item.ReqLevel, _safeguard);
    }

    private bool CanEnhance()
    {
        int id = Piece();
        if (id == 0 || _play != null) return false;
        if (!StarForce.CanStar(_game.Items[id]) || (Enhance()?.Stars ?? 0) >= StarForce.MaxStarsFor(_game.Items[id].ReqLevel)) return false;
        if (BagBlocksEnhance()) return false; // a break needs an empty equip-bag cell (the trace takes it)
        return _game.Meso >= AttemptCost();
    }

    // The attempt can destroy the piece: the step's destroy chance is above 0 and Safeguard does not turn it into a fail.
    private bool CanDestroyThisAttempt(int stars) => StarForce.Step(stars).Destroy > 0 && !(_safeguard && StarForce.CanSafeguard(stars));

    // A destroy leaves a trace that needs one equip-bag cell. Destroying a worn piece frees none (a bagged piece frees its own), so whenever the
    // attempt can destroy, the bag must already have a free cell: with the bag full the Enhance button is disabled and a line says to clear one.
    private bool BagBlocksEnhance()
    {
        int id = Piece();
        if (id == 0) return false;
        return CanDestroyThisAttempt(Enhance()?.Stars ?? 0) && Inventory.Used(_game.Chara!, "equip") >= Inventory.Capacity;
    }

    // One Enhancement attempt, done locally (the ticket's decision, like VMatrix): pay, roll StarForce.Roll, then raise a
    // star on Success, keep it on Fail, or remove the piece on Destroy (Safeguard turns that into a Fail). Saves the char.
    private void TryEnhance() => Attempt(_rng.NextDouble());

    // roll is the uniform [0, 1) value of the attempt (a test fixes it).
    private void Attempt(double roll)
    {
        if (!CanEnhance()) return;
        if (_game.SureEnhance) roll = 0.0; // --sure-enhance: the lowest roll succeeds at every star
        var piece = Selected()!; // CanEnhance proves one is on show
        var chara = _game.Chara!;
        int stars = Enhance()?.Stars ?? 0;
        long cost = AttemptCost();
        bool guard = _safeguard && StarForce.CanSafeguard(stars);
        var outcome = StarForce.Roll(roll, stars, guard);
        string action = EnhanceFxData.ActionFor(StarForce.Roll(roll, stars, false), guard);
        // A success or destroy that reaches fullFromStars plays the full-screen show: the window keeps the piece as it was under it,
        // and this ticket plays no window-in sound for it (T-20261207174532 owns the full-screen sound).
        if (EnhanceFullData.Applies(action, stars, _lay.Get("fullFromStars", 20))) StartFull(action, stars, piece.ItemId);
        else
        {
            var show = BuildShow(action, stars);
            StartPlay(show, EnhanceSound.Cues(show)); // copies the piece and the purse as they are before the change
        }
        chara.Mesos -= cost;
        if (outcome == StarForceOutcome.Success) SetStars(piece, stars + 1);
        else if (outcome == StarForceOutcome.Destroy) DestroyPiece(chara, piece);
        if (outcome == StarForceOutcome.Fail) _game.SaveEquipChange(); // only the mesos changed
        else _game.GearChanged(); // the stars changed the stats, or the piece is gone: the equipment window, the build and the doll follow
    }

    private static void SetStars(EquipPiece piece, int stars)
    {
        piece.Enhance ??= new EquipEnhance();
        piece.Enhance.Stars = stars;
    }

    // Destroy = the equipment breaks and a trace of it stays in the equip bag (T-20261207163805); the window's slot goes back to empty.
    private void DestroyPiece(CharaSlot chara, EquipPiece piece)
    {
        chara.DestroyPiece(piece.Uid);
        _selectedUid = 0;
    }

    // The 30 stars: 2 rows x 3 groups x 5, centred in the summary box. A star up to the piece's stars is the gold art, the
    // next one is the blue art (the star this attempt is for), the rest the empty art.
    private void AddStarStrip(GameObject page, int stars)
    {
        int left = _lay.Get("starLeft", 117), top = _lay.Get("starTop", 247);
        int step = _lay.Get("starStep", 11), groupStep = 5 * step + _lay.Get("starGroupGap", 9);
        int rowStep = _lay.Get("starRowStep", 17);
        for (int i = 0; i < StarForceTable.MaxStars; i++)
        {
            int row = i / 15, pos = i % 15, group = pos / 5, within = pos % 5;
            string art = i < stars ? "ui/ench_star_n.png"
                : i == stars && stars < StarForceTable.MaxStars ? "ui/ench_star_b.png" : "ui/ench_star_e.png";
            Art(page, left + group * groupStep + within * step, top + row * rowStep, art);
        }
    }

    // The star diff box: the gold "star + NN" for the piece's stars, the ">>>" arrow, then the white "star + NN+1".
    private void AddStarDiff(GameObject page, int stars)
    {
        Art(page, _lay.Get("diffX", 66), _lay.Get("diffY", 282), "ui/ench_star_diff.png");
        int y = _lay.Get("diffTextY", 289);
        int before = _lay.Get("diffBeforeX", 154), after = _lay.Get("diffAfterX", 259);
        DiffSide(page, before, y, stars, Gold);
        Row(page, (before + after) / 2 - 20, y, 40, () => ">>>", TextAlign.Center, Gold, LabelFont.SmallBold);
        DiffSide(page, after, y, stars + 1, Color.White);
    }

    private void DiffSide(GameObject page, int center, int y, int stars, Color ink)
    {
        Art(page, center - _lay.Get("diffStarDx", 24), y + 1, "ui/ench_star_n.png");
        Row(page, center - 20, y, 40, () => stars.ToString("00"), TextAlign.Center, ink, LabelFont.SmallBold);
    }

    // The bonus table of the NEXT star's increments (the four main stats share one value, Attack, Magic Attack and Defense are flat
    // points). A stat whose next-star increment is 0 gets no row. At the 30-star cap there is no next star, so no table.
    private void AddStarStatTable(GameObject page)
    {
        int stars = Enhance()?.Stars ?? 0;
        if (stars >= StarForceTable.MaxStars) return;
        Art(page, _lay.Get("statBoxX", 10), _lay.Get("statBoxY", 311), "ui/ench_star_stat.png");
        int id = Piece();
        if (id == 0) return;
        var item = _game.Items[id];
        var now = StarForce.Gain(item, stars);
        var next = StarForce.Gain(item, stars + 1);
        var rows = new List<(string Name, int Value)>
        {
            (EnhanceText.Name(StatKey.STR), next.MainStat - now.MainStat),
            (EnhanceText.Name(StatKey.DEX), next.MainStat - now.MainStat),
            (EnhanceText.Name(StatKey.INT), next.MainStat - now.MainStat),
            (EnhanceText.Name(StatKey.LUK), next.MainStat - now.MainStat),
            (EnhanceText.Name(StatKey.MAX_HP), next.MaxHp - now.MaxHp),
            (EnhanceText.Name(StatKey.ATT), next.Attack - now.Attack),
            (EnhanceText.Name(StatKey.MATT), next.MagicAttack - now.MagicAttack),
        };
        rows.Add((EnhanceText.Name(StatKey.DEF), next.Defense - now.Defense));
        int nameRight = _lay.Get("statNameRight", 187), nameW = _lay.Get("statNameW", 110);
        int valueLeft = _lay.Get("statValueLeft", 196), valueW = 80;
        int rowY = _lay.Get("statRowY", 345), rowStep = _lay.Get("statRowStep", 16);
        int shown = 0;
        foreach (var (name, value) in rows)
        {
            if (value == 0) continue;
            int y = rowY + shown * rowStep;
            Row(page, nameRight - nameW, y, nameW, () => name, TextAlign.Right, Grey);
            Row(page, valueLeft, y, valueW, () => Signed(value), TextAlign.Left, Grey, LabelFont.SmallBold);
            shown++;
        }
    }

    // The Trace Restoration page: a trace slot (top), a drawn "+", a recipient slot, a drawn double chevron, the two notes, the
    // recipient note and the Transfer button. The slots are the official blue dashed art cut from the traceTransfer page; the
    // trace's icon is drawn like a trace in the bag (the original icon, tinted pale blue). Only the Transfer button clicks.
    private void AddTracePage(GameObject page)
    {
        int size = _lay.Get("slotSize", 122);
        int tx = _lay.Get("traceSlotX", 148), ty = _lay.Get("traceSlotY", 40);
        int rx = _lay.Get("recSlotX", 148), ry = _lay.Get("recSlotY", 224);
        Art(page, tx, ty, "ui/ench_trace_slot.png");
        Art(page, rx, ry, "ui/ench_trace_slot.png");
        int inset = _lay.Get("slotIconInset", 12), inner = size - inset * 2;
        if (FindTrace() is { } trace && _game.Items.TryGetValue(trace.ItemId, out var tdata))
        {
            var slot = new GameObject();
            slot.Add(new Rect(new Rectangle(tx + inset, ty + inset, inner, inner)));
            slot.Add(new ItemTip(() => trace.ItemId, () => FindTrace())); // hover the item: its equipment tooltip
            slot.Add(new InvItem(() => tdata.Image, fill: true, paint: (gfx, path) => TraceIcon.Get(gfx, path)));
            page.AddChild(slot);
        }
        if (FindRecipient() is { } rec)
        {
            var rdata = _game.Items[rec.ItemId];
            var slot = new GameObject();
            slot.Add(new Rect(new Rectangle(rx + inset, ry + inset, inner, inner)));
            slot.Add(new ItemTip(() => rec.ItemId, () => FindRecipient())); // hover the item: its equipment tooltip
            slot.Add(new InvItem(() => rdata.Image, fill: true));
            page.AddChild(slot);
        }
        else
        {
            // The empty recipient slot shows the white down arrow that says "drop the item here" (as the reference does).
            int aw = _lay.Get("arrowW", 44), ah = _lay.Get("arrowH", 48);
            var arrow = new GameObject { NoHit = true };
            arrow.Add(new Rect(new Rectangle(rx + (size - aw) / 2, ry + (size - ah) / 2, aw, ah)));
            arrow.Add(new DownArrow(new Color(235, 240, 250, 190)));
            page.AddChild(arrow);
        }
        Row(page, tx, ty + size + _lay.Get("slotLabelGap", 4), size, () => "Trace", TextAlign.Center, Color.White, LabelFont.SmallBold, _lay.Get("slotLabelH", 16));
        Row(page, rx, ry + size + _lay.Get("slotLabelGap", 4), size, () => "Recipient", TextAlign.Center, Color.White, LabelFont.SmallBold, _lay.Get("slotLabelH", 16));
        Row(page, tx, _lay.Get("plusY", 190), size, () => "+", TextAlign.Center, Color.White, LabelFont.Large, _lay.Get("plusH", 30));
        var chev = new GameObject { NoHit = true };
        chev.Add(new Rect(new Rectangle(_lay.Get("chevX", 189), _lay.Get("chevY", 384), _lay.Get("chevW", 40), _lay.Get("chevH", 34))));
        chev.Add(new DoubleChevron(_lay.Get("chevGap", 8), Color.White));
        page.AddChild(chev);
        int paraX = _lay.Get("noteX", 10), paraW = _lay.Get("noteW", 398);
        Row(page, paraX, _lay.Get("note1Y", 430), paraW, () => "Once the trace and recipient are chosen,", TextAlign.Center, Grey, LabelFont.Small, 14);
        Row(page, paraX, _lay.Get("note1bY", 446), paraW, () => "the resulting item's information will appear.", TextAlign.Center, Grey, LabelFont.Small, 14);
        Row(page, paraX, _lay.Get("note2Y", 472), paraW, () => "The recipient will vanish after the transfer.", TextAlign.Center, Grey, LabelFont.Small, 14);
        var note = TransferNote();
        if (note is { } n)
            Row(page, paraX, _lay.Get("noteY", 508), paraW, () => n.Text, TextAlign.Center, n.Ink, LabelFont.Small, 14);

        bool can = note is null;
        var btn = new GameObject();
        btn.Add(new Rect(new Rectangle(_lay.Get("btnX", 147), _lay.Get("btnY", 675), _lay.Get("btnW", 129), _lay.Get("btnH", 35))));
        if (can)
        {
            btn.Add(new Button { Kind = ButtonKind.Click, OnClick = TryTransfer });
            btn.Add(new Image("ui/ench_trace_btn"));
        }
        else
            btn.Add(new Picture("ui/ench_trace_btn_d.png", 0, 0));
        page.AddChild(btn);
    }

    // The slot uids are only ever set by SelectTrace / SelectRecipient, which already checked the kind, so resolving them needs no
    // second check here.
    private EquipPiece? FindTrace() => _traceUid != 0 ? _game.Chara?.FindPiece(_traceUid) : null;

    private EquipPiece? FindRecipient() => _recipientUid != 0 ? _game.Chara?.FindPiece(_recipientUid) : null;

    // The line under the notes: what still has to be done, or why the chosen pair cannot transfer. Null means the transfer can run,
    // so the Transfer button is enabled on the same answer (the checks live here only, not in a second copy).
    private (string Text, Color Ink)? TransferNote()
    {
        if (FindRecipient() is not { } rec) return ("Select an item to be the recipient of the transfer.", Grey);
        if (FindTrace() is not { } trace) return ("Drop a trace into the top slot.", Grey);
        if (rec.ItemId != trace.TraceOf) return ("The two items must be the same piece.", Warn);
        if ((rec.Enhance?.Stars ?? 0) > EquipTrace.RestoreStars(trace.Enhance!.Stars)) return ("The recipient's stars are higher than the trace can restore.", Warn);
        return null;
    }

    // Transfer: a show plays first (the light around the recipient and the success word, the clicks held, the window still showing the pair), then the transfer is done (ApplyTransfer) and the page
    // shows the real state. A show that is dropped (the window closed) does no transfer: nothing was spent. The pair is the one at the click.
    private void TryTransfer()
    {
        if (TransferNote() != null) return;
        int traceUid = _traceUid, recUid = _recipientUid;
        var show = BuildTraceShow();
        StartPlay(show, EnhanceSound.TraceCues(show));
        _afterShow = () => ApplyTransfer(traceUid, recUid);
    }

    // The window-in show of one transfer (keep variant).
    private EnhanceFxShow BuildTraceShow() => new(Fx(), _lay.Get("traceFxTextMs", 540), _lay.Get("fxHoldMs", 400));

    // The recipient takes the trace's potential and flame and the table's stars; the trace is used up. A worn recipient
    // rebuilds the equipment window, the stats and the appearance the peers see.
    private void ApplyTransfer(int traceUid, int recUid)
    {
        var chara = _game.Chara!;
        // The bag and the shop are not held during the show: a piece may have been dropped or sold meanwhile. Then nothing is transferred and nothing is spent.
        if (chara.FindPiece(traceUid) is not { } trace || chara.FindPiece(recUid) is not { } rec) return;
        var enh = trace.Enhance!.Clone();
        enh.Stars = EquipTrace.RestoreStars(trace.Enhance!.Stars);
        rec.Enhance = enh;
        Inventory.RemovePiece(chara, trace.Uid);
        _traceUid = 0;
        _recipientUid = 0;
        bool worn = chara.Gear?.Any(p => p.Uid == rec.Uid) == true;
        if (worn) _game.GearChanged(); else _game.SaveEquipChange();
        Dirty = true;
    }

    // The shot poses the page after a transfer: the trace is gone and the recipient (now restored) is shown again.
    public void RunTransferForShot()
    {
        int rec = _recipientUid;
        ApplyTransfer(_traceUid, rec);
        if (_game.Chara?.FindPiece(rec) is { } r) SelectRecipient(r.Uid);
    }

    // The shot poses the show of a transfer over the page's pair at a moment of it.
    public void ShowTransferForShot(float ms)
    {
        var show = BuildTraceShow();
        StartPlay(show, EnhanceSound.TraceCues(show), ms);
    }

    private void AddFlamePage(GameObject page)
    {
        var flame = EnhanceText.Sorted(Enhance()?.Flame ?? new List<EnhanceLine>()); // shown by name (the piece keeps its own order)
        Art(page, _lay.Get("flameBoxX", 10), _lay.Get("flameBoxY", 271), "ui/ench_flame_stat.png");
        int rowY = _lay.Get("flameRowY", 306), step = _lay.Get("flameRowStep", 19);
        int nameW = _lay.Get("flameNameW", 150), nameR = _lay.Get("flameNameAlignR", 205);
        int valueW = _lay.Get("flameValueW", 160);
        for (int i = 0; i < flame.Count; i++)
        {
            var line = flame[i];
            int y = rowY + i * step;
            var ink = PotentialInk.OfFlameTier(line.Tier, Grey); // T4..T7 in the potential grade colors, T1..T3 the page's grey
            Row(page, nameR - nameW, y, nameW, () => EnhanceText.Name(line), TextAlign.Right, ink);
            Row(page, _lay.Get("flameValueRight", 300) - valueW, y, valueW, () => EnhanceText.Amount(line), TextAlign.Right, ink);
        }

        // Combat Power Change: what the four flame lines add to the character's Combat Power (PowerChange), in the box the page art carries.
        Art(page, _lay.Get("atkPowX", 10), _lay.Get("atkPowY", 415), "ui/ench_flame_atkpow.png");
        PowerChangeRow(page, _lay.Get("atkPowValueRight", 392) - _lay.Get("atkPowValueW", 110), _lay.Get("atkPowValueY", 427), _lay.Get("atkPowValueW", 110), TextAlign.Right, flame: true);

        // Material Cost: the two flames, each with an infinite count. The box's title is baked in its art. A click picks one;
        // the picked slot glows gold behind its icon, and the line under the box names it with the meso one reroll spends.
        int costX = _lay.Get("flameCostX", 11), costY = _lay.Get("flameCostY", 491);
        Art(page, costX, costY, "ui/ench_flame_cost.png");
        AddCostSlot(page, costX, costY, "flame", 0, "ui/ench_flame_rainbow.png", _flameKind == RebirthFlame.Eternal, () => _flameKind = RebirthFlame.Eternal);
        AddCostSlot(page, costX, costY, "flame", 1, "ui/ench_flame_black.png", _flameKind == RebirthFlame.Black, () => _flameKind = RebirthFlame.Black);
        Row(page, _lay.Get("flameSelectX", 10), _lay.Get("flameSelectY", 608), _lay.Get("flameSelectW", 398),
            () => "Select which Rebirth Flame to use.", TextAlign.Center, Grey, LabelFont.Small, 14);
        Row(page, _lay.Get("flamePickX", 10), _lay.Get("flamePickY", 625), _lay.Get("flamePickW", 398),
            () => FlameName(_flameKind) + "  ·  " + Flame.Price(_flameKind).ToString("#,##0") + " Mesos", TextAlign.Center, Gold, LabelFont.SmallBold, 14);

        // The page button rerolls the four lines with the picked flame and spends its meso (local, like Star Force).
        var btn = new GameObject();
        btn.Add(new Rect(new Rectangle(_lay.Get("btnX", 147), _lay.Get("btnY", 675), _lay.Get("btnW", 129), _lay.Get("btnH", 35))));
        if (CanRerollFlame())
        {
            btn.Add(new Button { Kind = ButtonKind.Click, OnClick = TryRerollFlame });
            btn.Add(new Image("ui/ench_btn_flame"));
        }
        else
            btn.Add(new Picture("ui/ench_btn_flame_d.png", 0, 0));
        page.AddChild(btn);
    }

    private static string FlameName(RebirthFlame flame) =>
        flame == RebirthFlame.Eternal ? "Eternal Rebirth Flame" : "Black Rebirth Flame";

    // The reroll can run: a flameable piece is on show (no result show playing) and its purse holds the picked flame's price.
    private bool CanRerollFlame() => Piece() != 0 && _play == null && Flame.CanFlame(_game.Items[Piece()]) && _game.Meso >= Flame.Price(_flameKind);

    // One Flame reroll, done locally (the ticket's decision, like Star Force and VMatrix): spend the picked flame's meso,
    // roll four new lines and save. A worn piece rebuilds the stats, the build and the doll; a bagged one only saves.
    // The Eternal flame writes the roll; the Black one (T-20261208095253) only pays and keeps the roll for its keep/replace screen, which writes it when the new card is picked.
    // The show (T-20261208094042: the flame's light around the item and its try sound) starts first, so it keeps the piece and the purse as they were; the page shows the real state when it ends and the clicks are held until then.
    private void TryRerollFlame()
    {
        if (!CanRerollFlame()) return;
        if (_flameKind == RebirthFlame.Black) FlameChoiceData(); // read before anything is paid: a missing exported screen stops here, not after the meso is gone
        var piece = Selected()!; // the real piece: while the show plays Selected() is the copy the page keeps as the "before"
        var show = BuildFlameShow();
        StartPlay(show, EnhanceSound.FlameCues(_flameKind));
        piece.Enhance ??= new EquipEnhance();
        var lines = Flame.RollFlame(_game.Items[piece.ItemId], _rng);
        _game.Chara!.Mesos -= Flame.Price(_flameKind);
        if (_flameKind == RebirthFlame.Black)
        {
            _game.SaveEquipChange(); // the purse is spent now; the lines wait for the pick, after the show
            _afterShow = () => StartFlameChoice(piece, lines);
            return;
        }
        piece.Enhance.Flame = lines;
        SavePieceChange(piece);
    }

    private void AddPotentialPage(GameObject page)
    {
        var enh = Enhance();
        var grade = enh?.Grade ?? PotentialGrade.None;
        if (grade != PotentialGrade.None)
            Art(page, _lay.Get("potGradeX", 11), _lay.Get("potGradeY", 261), $"ui/ench_grade_{(int)grade - 1}.png");
        Art(page, _lay.Get("potBoxX", 10), _lay.Get("potBoxY", 291), "ui/ench_pot_stat.png");
        var lines = enh?.Potential ?? new List<EnhanceLine>();
        int rowY = _lay.Get("potRowY", 312), step = _lay.Get("potRowStep", 26), textW = _lay.Get("potTextW", 274);
        int iconX = _lay.Get("potIconX", 105), textX = _lay.Get("potTextX", 126);
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            int y = rowY + i * step;
            if (line.Tier is >= 1 and <= 4)
                Art(page, iconX, y + 1, $"ui/ench_gradeicon_{line.Tier - 1}.png"); // the line's own grade badge, 10x10, level with it
            Row(page, textX, y, textW, () => EnhanceText.Name(line) + " " + EnhanceText.Amount(line), TextAlign.Left, Grey);
        }

        // Combat Power Change: what the grade and the three lines add to the character's Combat Power, in the page's own box.
        Art(page, _lay.Get("potAtkPowX", 10), _lay.Get("potAtkPowY", 395), "ui/ench_pot_atkpow.png");
        PowerChangeRow(page, _lay.Get("potAtkPowValueX", 209), _lay.Get("potAtkPowValueY", 409), _lay.Get("potAtkPowValueW", 180), TextAlign.Left, flame: false);

        // Material Cost: the two cubes, each drawn like an inventory cell (art centred, the count at the inventory count spot)
        // and each infinite. A click picks one; the picked slot glows gold, and the line under the box names it with the meso
        // one reset spends.
        int costX = _lay.Get("potCostX", 11), costY = _lay.Get("potCostY", 461);
        Art(page, costX, costY, "ui/ench_pot_costitem.png");
        AddCostSlot(page, costX, costY, "pot", 0, "ui/ench_cube_glowing.png", _potCube == PotentialCube.Glowing, () => _potCube = PotentialCube.Glowing);
        AddCostSlot(page, costX, costY, "pot", 1, "ui/ench_cube_bright.png", _potCube == PotentialCube.Bright, () => _potCube = PotentialCube.Bright);
        Row(page, _lay.Get("potSelectX", 10), _lay.Get("potSelectY", 579), _lay.Get("potSelectW", 398),
            () => "Select which Cube to use.", TextAlign.Center, Grey, LabelFont.Small, 14);
        Row(page, _lay.Get("potPickX", 10), _lay.Get("potPickY", 596), _lay.Get("potPickW", 398),
            () => CubeName(_potCube) + "  ·  " + Potential.Price(_potCube).ToString("#,##0") + " Mesos", TextAlign.Center, Gold, LabelFont.SmallBold, 14);

        // The page button rerolls the three lines with the picked cube, may lift the grade, and spends its meso (local, like Star
        // Force and the Flame page). A Glowing result is written at once; a Bright one waits for the keep/replace screen
        // (T-20261208094915), which writes it only if the player picks the new card.
        var btn = new GameObject();
        btn.Add(new Rect(new Rectangle(_lay.Get("btnX", 147), _lay.Get("btnY", 675), _lay.Get("btnW", 129), _lay.Get("btnH", 35))));
        if (CanRerollPotential())
        {
            btn.Add(new Button { Kind = ButtonKind.Click, OnClick = TryRerollPotential });
            btn.Add(new Image("ui/ench_btn_pot"));
        }
        else
            btn.Add(new Picture("ui/ench_btn_pot_d.png", 0, 0));
        page.AddChild(btn);
    }

    private static string CubeName(PotentialCube cube) => cube == PotentialCube.Glowing ? "Glowing Cube" : "Bright Cube";

    // The reset can run: a piece with potential is on show (no result show playing) and its purse holds the picked cube's price.
    private bool CanRerollPotential() => Piece() != 0 && _play == null && Potential.CanReroll(_game.Items[Piece()]) && _game.Meso >= Potential.Price(_potCube);

    // One Potential reset, done locally: spend the picked cube's meso, roll the grade up (or not) and roll three new lines. The Glowing
    // Cube writes the new roll at once. The Bright Cube opens the keep/replace screen instead (T-20261208094915): the roll waits there and
    // only the new card writes it, so the piece keeps what it had while the screen is up (the meso is spent either way).
    // The show (T-20261208094043) starts first and keeps the piece and the purse as they were; the clicks are held until it ends, then the Glowing result is on the page or the Bright
    // one's screen opens (EndShow). A piece with no grade rolls up to Rare, and its show is the Rare one (the one that starts a piece).
    private void TryRerollPotential()
    {
        if (!CanRerollPotential()) return;
        var piece = Selected()!; // the real piece: while the show plays Selected() is the copy the page keeps as the "before"
        if (_potCube == PotentialCube.Bright) ChoiceData(); // read before anything is paid: a missing exported screen stops here, not after the meso is gone
        piece.Enhance ??= new EquipEnhance();
        var from = piece.Enhance.Grade;
        var grade = Potential.Upgrade(from, _potCube, _rng);
        var lines = Potential.Roll(_game.Items[piece.ItemId], grade, _potCube, _rng);
        var show = BuildPotentialShow(from == PotentialGrade.None ? PotentialGrade.Rare : from, grade > from && from != PotentialGrade.None);
        StartPlay(show, EnhanceSound.PotentialCues(show));
        _game.Chara!.Mesos -= Potential.Price(_potCube);
        if (_potCube == PotentialCube.Bright)
        {
            _game.SaveEquipChange(); // the purse is spent now; the potential waits for the pick, after the show
            _afterShow = () => StartChoice(piece, grade, lines);
            return;
        }
        Potential.Apply(piece.Enhance, grade, lines);
        SavePieceChange(piece);
    }

    // The piece's potential or flame lines changed (a cube's pick, a flame reroll or its old lines given back): a worn piece rebuilds the stats, the build and the doll; a bagged one only saves.
    private void SavePieceChange(EquipPiece piece)
    {
        bool worn = _game.Chara!.Gear?.Any(p => p.Uid == piece.Uid) == true;
        if (worn) _game.GearChanged(); else _game.SaveEquipChange();
        Dirty = true;
    }

    // The keep/replace screen is up. It draws over the window (the screen's black layer is above every window), so Esc looks the
    // screen up by this instead of closing the window behind it (Input.cs).
    internal bool ChoiceOpen => _choicePick != null;

    // The Bright Cube's keep/replace screen (T-20261208094915): the piece keeps the roll it has (the Before card) and the roll just
    // taken waits in _choicePick for the After card. The screen sits in the game's modal root like the full-screen star show, so it
    // draws over the window and takes every click; the old card, and closing the window, keep what the piece had.
    private PotentialChoiceShow StartChoice(EquipPiece piece, PotentialGrade grade, List<EnhanceLine> lines)
    {
        var enh = piece.Enhance!;
        var after = enh.Clone();
        after.Grade = grade;
        after.Potential = lines;
        var show = new PotentialChoiceShow(ChoiceData(), enh.Grade, enh.Potential.ToList(), grade, lines)
        {
            CombatPowerChange = _game.CombatPowerWith(piece, after) - _game.CombatPowerWith(piece, enh),
        };
        _choicePick = () =>
        {
            Potential.Apply(enh, grade, lines);
            SavePieceChange(piece);
        };
        OpenChoice(show, piece);
        return show;
    }

    private PotentialChoiceData ChoiceData() =>
        _choiceData ??= MushTownGame.LoadJson<PotentialChoiceData>(Path.Combine(MushTownGame.AssetsDir, "ui", "potchoice", "fx.json"));

    private PotentialChoiceData FlameChoiceData() =>
        _flameChoiceData ??= MushTownGame.LoadJson<PotentialChoiceData>(Path.Combine(MushTownGame.AssetsDir, "ui", "flamechoice", "fx.json"));

    // The Black Rebirth Flame's keep/replace screen (T-20261208095253, assets/ui/flamechoice, the same layer as the cube's): the left card is the four lines the piece
    // has, the right one the four just rolled (lines), which wait in _choicePick: only the right card writes them (and saves), the left card, Esc and closing the window keep
    // the piece's own lines (the meso is spent either way, as with the cube). The screen opens after the window show (EndShow).
    private PotentialChoiceShow StartFlameChoice(EquipPiece piece, List<EnhanceLine> lines)
    {
        var data = FlameChoiceData();
        var enh = piece.Enhance!;
        var after = enh.Clone();
        after.Flame = lines;
        var show = new PotentialChoiceShow(data, PotentialGrade.None, EnhanceText.Sorted(enh.Flame), PotentialGrade.None, EnhanceText.Sorted(lines)) // the cards show them by name; the pick writes `lines` as rolled
        {
            CombatPowerChange = _game.CombatPowerWith(piece, after) - _game.CombatPowerWith(piece, enh),
        };
        _choicePick = () =>
        {
            enh.Flame = lines;
            SavePieceChange(piece);
        };
        OpenChoice(show, piece);
        return show;
    }

    // Puts a keep/replace screen over the game: the layer draws it, the two card buttons end it (EndChoice runs _choicePick for the right, new card only), and a silent button
    // under them takes every other click.
    private void OpenChoice(PotentialChoiceShow show, EquipPiece piece)
    {
        _choiceLayer = new PotentialChoiceLayer(show, _lay, _game.Items[piece.ItemId].Image, _game.PlayEnhanceSfx, _game.LoadTexture, _game.UnloadTexture);
        var body = new GameObject();
        body.Add(new Rect(new Rectangle(0, 0, MushTownGame.GameWidth, MushTownGame.GameHeight)));
        body.Add(new Button { Kind = ButtonKind.Silent }); // a click anywhere else picks nothing
        body.Add(_choiceLayer);
        body.AddChild(CardButton(_choiceLayer.BeforeRect(), () => EndChoice(apply: false)));
        body.AddChild(CardButton(_choiceLayer.AfterRect(), () => EndChoice(apply: true)));
        _game.OpenFullScreen(body);
    }

    // The click target of one card: the layer draws it, the button is the pick.
    private static GameObject CardButton(Rectangle rect, Action onClick)
    {
        var o = new GameObject();
        o.Add(new Rect(rect));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = onClick });
        return o;
    }

    // Ends the keep/replace screen: the new card (apply) writes the roll, anything else (the old card, Esc, closing the window) keeps what the piece has. The pictures go back
    // and the window shows whatever the piece now has. Esc hands here (Input.cs): it counts as keeping the old, so the screen never falls
    // through to the window behind it.
    internal void EndChoice(bool apply)
    {
        var pick = _choicePick;
        _choicePick = null;
        _choiceLayer!.Release();
        _choiceLayer = null;
        _game.CloseFullScreen();
        if (apply) pick!();
        Dirty = true;
    }

    // One Material Cost cell of either page, drawn the way an inventory cell draws its item (T-20261114000515): the art at its
    // native size in the middle of the cell, the count at the inventory count spot (Enchant.img/potential/costItem/inven/
    // vector:numInvenCnt = 0,25 inside the 38x38 cell; the digits are 11 tall there, left-aligned). keys is the page's layout
    // prefix (flame… / pot…) for the cell's own numbers, boxX/boxY the box the cell sits in. A Material Cost cell is infinite:
    // the game font's "∞" at that spot (ItemNo has no ∞ glyph), white inside a four-way 1px black outline, the way the ItemNo
    // digits read on bright and dark art alike.
    private void AddCostSlot(GameObject page, int boxX, int boxY, string keys, int index, string art, bool picked, Action onClick)
    {
        int x = boxX + _lay.Get(keys + "SlotLeft", 9) + index * _lay.Get(keys + "SlotStep", 41);
        int y = boxY + _lay.Get(keys + "SlotTop", 26);
        int w = _lay.Get(keys + "SlotW", 38), h = _lay.Get(keys + "SlotH", 38);
        var slot = new GameObject();
        slot.Add(new Rect(new Rectangle(x, y, w, h)));
        slot.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { onClick(); Dirty = true; } });
        if (picked) slot.Add(new Fill(new Color(255, 216, 79, 110), 0));
        var icon = new GameObject { NoHit = true };
        icon.Add(new Rect(new Rectangle(0, 0, w, h)));
        icon.Add(new InvItem(() => art));
        slot.AddChild(icon);
        int dx = _lay.Get("materialCountX", 0), dy = _lay.Get("materialCountY", 25), shadow = _lay.Get("materialCountShadow", 1);
        InfiniteCount(slot, dx - shadow, dy, w, Color.Black);
        InfiniteCount(slot, dx + shadow, dy, w, Color.Black);
        InfiniteCount(slot, dx, dy - shadow, w, Color.Black);
        InfiniteCount(slot, dx, dy + shadow, w, Color.Black);
        InfiniteCount(slot, dx, dy, w, Color.White);
        page.AddChild(slot);
    }

    // The infinite count's glyph in one child of the Material Cost cell: left-aligned, its ink bottom on the count spot's own
    // height below it (the same box the ItemNo digits fill).
    private void InfiniteCount(GameObject parent, int x, int y, int w, Color ink)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, _lay.Get("materialCountH", 11))));
        o.Add(new Text { Value = () => "∞", Align = TextAlign.Left, Line = TextLine.Bottom, Ink = ink, Font = LabelFont.Large });
        parent.AddChild(o);
    }

    // A picture at its own spot: the art is never stretched, so the rect is only a box for the swallow test.
    private static void Art(GameObject page, int x, int y, string art)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, 1, 1)));
        o.Add(new Picture(art, 0, 0));
        page.AddChild(o);
    }

    // A text line in a box: the enhancement page's rows, labels and notes.
    private static void Row(GameObject page, int x, int y, int w, Func<string> text, TextAlign align,
        Color ink, LabelFont font = LabelFont.Small, int h = 12)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Text { Value = text, W = w, Align = align, Ink = ink, Font = font });
        page.AddChild(o);
    }

    // The Combat Power Change of the piece on show (a flame page's four lines, a potential page's grade and three lines): the character's Combat Power with the piece as it is minus the
    // same piece with those lines taken away (the stat panel's own snapshot and formula, CombatPowerWith; a bagged piece is counted as worn, in the place of what it would push off, like the
    // equipment tooltip's compare). While a show plays, Selected() is the piece as it was, so the number is the old one until the show ends. The window is rebuilt (Dirty) whenever the piece
    // changes, so the sign colour and the text are read once per build.
    private long PowerChange(bool flame)
    {
        var piece = Selected()!;
        var with = piece.Enhance ?? new EquipEnhance();
        var without = with.Clone();
        if (flame) without.Flame = new List<EnhanceLine>();
        else (without.Grade, without.Potential) = (PotentialGrade.None, new List<EnhanceLine>());
        return _game.CombatPowerWith(piece, with) - _game.CombatPowerWith(piece, without);
    }

    // A positive change reads "+1,234" in green, a negative one "-1,234" in red, zero "0" in white.
    private void PowerChangeRow(GameObject page, int x, int y, int w, TextAlign align, bool flame)
    {
        long change = PowerChange(flame);
        string text = (change > 0 ? "+" : change < 0 ? "-" : "") + Math.Abs(change).ToString("#,##0");
        Row(page, x, y, w, () => text, align, change > 0 ? Gain : change < 0 ? Warn : Color.White, LabelFont.SmallBold);
    }

    private static readonly Color Grey = new(190, 208, 211);
    private static readonly Color Gain = new(120, 230, 130);
    internal static readonly Color Gold = new(255, 216, 79); // the potential keep/replace screen shows it too
    private static readonly Color Warn = new(255, 120, 120);

    // A star table value: always signed (the table shows "+3").
    private static string Signed(int value) => "+" + value;

    private static string Percent(double pct) => pct.ToString("0.##") + "%";

    private void LoadArt()
    {
        foreach (string f in new[]
        {
            "ench_bg.png", "ench_page_star.png", "ench_page_flame.png", "ench_page_pot.png", "ench_close.png",
            "ench_star_summary.png", "ench_star_diff.png", "ench_star_stat.png", "ench_star_prob.png", "ench_star_cost.png",
            "ench_star_n.png", "ench_star_b.png", "ench_star_e.png",
            "ench_guard_box.png", "ench_guard_n.png", "ench_guard_c.png",
            "ench_btn_star_n.png", "ench_btn_star_h.png", "ench_btn_star_p.png", "ench_btn_star_d.png",
            "ench_btn_flame_n.png", "ench_btn_flame_h.png", "ench_btn_flame_p.png", "ench_btn_flame_d.png",
            "ench_btn_pot_n.png", "ench_btn_pot_h.png", "ench_btn_pot_p.png", "ench_btn_pot_d.png",
            "ench_trace_bg.png", "ench_trace_slot.png",
            "ench_trace_btn_n.png", "ench_trace_btn_h.png", "ench_trace_btn_p.png", "ench_trace_btn_d.png",
            "ench_flame_stat.png", "ench_flame_cost.png", "ench_flame_atkpow.png", "ench_flame_black.png", "ench_flame_rainbow.png",
            "ench_pot_stat.png", "ench_pot_atkpow.png", "ench_pot_costitem.png",
            "ench_cube_glowing.png", "ench_cube_bright.png",
            "ench_grade_0.png", "ench_grade_1.png", "ench_grade_2.png", "ench_grade_3.png",
            "ench_gradeicon_0.png", "ench_gradeicon_1.png", "ench_gradeicon_2.png", "ench_gradeicon_3.png",
            "ench_flameicon_1.png", "ench_flameicon_2.png", "ench_flameicon_3.png", "ench_flameicon_4.png", "ench_flameicon_5.png", "ench_flameicon_6.png", "ench_flameicon_7.png",
            "shop_meso.png",
        })
            _game.LoadTexture("ui/" + f);
        foreach (string stem in new[] { "ench_tab_star", "ench_tab_flame", "ench_tab_pot", "ench_tab_trace" })
            foreach (string s in new[] { "n", "s" })
                _game.LoadTexture($"ui/{stem}_{s}.png");
    }
}
