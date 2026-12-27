using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The minimap window: the official frame, the map picture with the dots, the
// row of buttons, the layout pair and the two panels on its right side. Every
// part is a component; the window measures itself, places them, and builds the
// buttons, the NPC rows and the filter hit boxes.
public sealed class MinimapWindow : UiWindow
{
    private readonly MushTownGame _game;
    private readonly MinimapState _state = new();

    // The frame art fixes these: the side border is 9 wide, the bottom bar 10
    // tall, the buttons 21x21. They live in the layout file with the rest of
    // the numbers (borderX, bottomH, btnSize), the defaults are the art size.
    private int BorderX => Lay.Get("borderX", 9);
    private int BottomH => Lay.Get("bottomH", 10);
    private int BtnSize => Lay.Get("btnSize", 21);

    private int TopH => Lay.Get(_state.Big ? "bigTop" : "smallTop", _state.Big ? 70 : 30);
    private string Frame => _state.Big ? "mini_frame_big" : "mini_frame";
    private int RowH => Lay.Get("listRowH", 18);

    public MinimapWindow(MushTownGame game) : base(HotkeyAction.Minimap) { _game = game; Show = true; } // the minimap is always on screen

    // Esc does not close the minimap: it is always on screen.
    public override void OnClosed() => Show = true;

    // Every number of this window lives in layouts/panel-minimap.json.
    private static PanelLayout Lay => MinimapLay.Lay;
    private Rectangle _box; // measured on every rebuild

    // The box is measured on every rebuild (map change, layout switch, panel
    // open, first show), the frame asks for it every frame.
    public override Rectangle Rect() => _box;

    // The size rule of the reference client (UIMiniMap.cs: the canvas plus the
    // frame borders, floored by the smallest map area and, in the large layout,
    // by the names). Every map sizes itself, nothing is special cased.
    private Rectangle Measure()
    {
        var mini = _game.GameMap.MiniMap;
        int w = BorderX * 2 + Math.Max(Lay.Get("minArtW", 167), mini.ArtW);
        if (_state.Big) w = Math.Max(w, NameRight() + BorderX);
        int h = TopH + BottomH + Math.Max(Lay.Get("minArtH", 50), mini.ArtH);
        return new Rectangle(0, 0, w, h);
    }

    // The right edge the two names reach: the street name starts at streetX,
    // the map name at nameX, and the wider one decides.
    private int NameRight()
    {
        var name = MapUi.Name(_game.GameMap.MapId);
        int street = Lay.Get("streetX", 50), x = Lay.Get("nameX", 50);
        return Math.Max(street + TextWidth(name.Street), x + TextWidth(name.Name));
    }

    // The baked text is the real measure. A build only happens after
    // LoadContent, so the fonts are always there.
    private int TextWidth(string text) => text == "" ? 0 : _game.Ui.GetSmall(text).Width;

    // The window plus the open panels: the rebuild and the drag clamp both use
    // these rects, so a panel move cannot drift between them.
    private (int W, int H) Extent()
    {
        int w = Rect().Width, h = Rect().Height;
        if (_state.NpcList) { w = Math.Max(w, NpcListRect().Right); h = Math.Max(h, NpcListRect().Bottom); }
        if (_state.Filter) { w = Math.Max(w, FilterRect().Right); h = Math.Max(h, FilterRect().Bottom); }
        return (w, h);
    }

    // The side panels must stay on the screen, so a window that has one open
    // cannot hang over the right or bottom edge.
    public override Point ClampPos(Point p)
    {
        if (!HasPanels) return base.ClampPos(p);
        var span = Extent();
        return MushTownGame.ClampBox(p, Rect().Width, 1366 - span.W, 768 - span.H);
    }

    private bool HasPanels => _state.NpcList || _state.Filter;

    public override Rectangle TitleRect() => new(0, 0, Rect().Width, TopH);
    public override Point LayoutPos() => new(Lay.Get("x", 0), Lay.Get("y", 0));

    // The map area inside the frame.
    private Rectangle Well() => new(BorderX, TopH, Rect().Width - BorderX * 2, Rect().Height - TopH - BottomH);

    // The panels stand on the right of the window, one pixel over it: the NPC
    // list art has a see through left column, the filter art does not, and the
    // 1px overlap hides the seam either way.
    private int PanelX => Rect().Width + Lay.Get("panelGap", -1);
    private int PanelY => Lay.Get("panelY", 0);
    private int NpcListH => Lay.Get("listH", 286);
    private int FilterY => _state.NpcList ? PanelY + NpcListH + Lay.Get("panelGap", -1) : PanelY;
    private Rectangle NpcListRect() => new(PanelX, PanelY, Lay.Get("listW", 184), NpcListH);
    private Rectangle FilterRect() => new(PanelX, FilterY, Lay.Get("filterW", 133), Lay.Get("filterH", 286));

    public override void Build()
    {
        // A map whose WZ has no miniMap (or sets hideMinimap=1, e.g. Von Bon 105200510) draws no minimap window at all.
        if (_game.GameMap.MiniMap.Image == "" || _game.GameMap.Info.HideMinimap) { _box = Rectangle.Empty; Host.Clear(); return; }
        _box = Measure();
        Pos = ClampPos(Pos); // a wider layout or an open panel may push it off the screen
        foreach (string piece in new[] { "nw", "n", "ne", "w", "e", "sw", "s", "se" })
        {
            _game.LoadTexture($"ui/mini_frame_{piece}.png");
            _game.LoadTexture($"ui/mini_frame_big_{piece}.png");
        }
        foreach (string name in new[] { "map", "npc", "filter", "zoomout", "zoomin" })
            foreach (string state in new[] { "_n.png", "_h.png", "_p.png" })
                _game.LoadTexture($"ui/mini_btn_{name}{state}");
        foreach (string dot in new[] { "user", "npc", "npcstart", "npcend", "shop", "portal" })
            _game.LoadTexture($"ui/mini_dot_{dot}.png");
        foreach (string state in new[] { "_n.png", "_h.png", "_p.png" })
            _game.LoadTexture($"ui/map_x{state}");
        _game.LoadTexture("ui/mini_filter_bg.png");
        _game.LoadTexture("ui/npclist_bg.png");
        _game.LoadTexture("ui/npclist_dot.png");
        _game.LoadTexture("ui/npclist_shop.png");
        _game.LoadTexture("ui/check_0.png");
        _game.LoadTexture("ui/check_1.png");
        _game.LoadTexture(_game.GameMap.MiniMap.Image);
        string mark = _game.GameMap.MiniMap.Mark;
        if (mark != "") _game.LoadTexture($"ui/map_mark_{mark}.png");
        // The tip of an NPC row of the list and of an NPC dot: the same box and grey rule the
        // world map tips use.
        foreach (string piece in new[] { "nw", "n", "ne", "w", "e", "sw", "s", "se", "c" })
            _game.LoadTexture($"ui/tip_{piece}.png");
        _game.LoadTexture("ui/wm_tip_line.png");

        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect())); // the window box: the children ride it

        var art = new GameObject();
        art.Add(new Rect(Well()));
        art.Add(new MinimapArt { Game = _game, State = _state });
        root.AddChild(art);

        // The frame goes over the map: as a child it draws after the art, and its
        // center is off because the map itself fills the well.
        var frame = new GameObject();
        frame.Add(new Rect(Rect()));
        frame.Add(new Box(Frame, center: false));
        root.AddChild(frame);

        // The NPC dots show the NPC tip on hover: one box per NPC, over the frame so the frame does not take the hover.
        foreach (var n in _game.GameMap.Npcs)
        {
            var spot = new GameObject();
            spot.Add(new Rect(new Rectangle(0, 0, 0, 0)));
            var place = new MinimapNpcSpot { Game = _game, State = _state, Npc = n, Well = Well().Location, WellSize = Well().Size };
            spot.Add(place);
            spot.Add(new LifeStand { Game = _game, Kind = 0, Id = n.NpcId });
            spot.Add(new LifeTip());
            place.Place();
            root.AddChild(spot);
        }

        if (_state.Big)
        {
            var head = new GameObject();
            head.Add(new Rect(new Rectangle(0, 0, Rect().Width, TopH)));
            head.Add(new MinimapHeader { Game = _game });
            root.AddChild(head);
        }
        if (_state.NpcList) root.AddChild(NpcListPanel());
        if (_state.Filter) root.AddChild(FilterPanel());

        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));
        AddRow(root);
        AddLayout(root);
        Host.AddChild(root);
    }

    // The three buttons on the top bar, right aligned like the official window
    // (the vectors live in the layout file): the book opens the world map, the
    // person the NPC list, the funnel the filter.
    private void AddRow(GameObject root)
    {
        (string Name, Action Click)[] row =
        {
            ("map", () => _game.ShowWindow(HotkeyAction.WorldMap)),
            ("npc", () => SetNpcListOpen(!_state.NpcList)),
            ("filter", () => SetFilterOpen(!_state.Filter))
        };
        for (int i = 0; i < row.Length; i++)
        {
            root.AddChild(ImageButton(new Rectangle(Rect().Width + Lay.Get("rowRight", -26) - (row.Length - 1 - i) * Lay.Get("rowPitch", 22),
                Lay.Get("rowY", 4), BtnSize, BtnSize), $"ui/mini_btn_{row[i].Name}", row[i].Click));
        }
    }

    // The minus and the plus switch the layout (the official pair is not a
    // zoom): the small frame, then the big one with the map icon and names.
    private void AddLayout(GameObject root)
    {
        int x = Lay.Get("zoomX", 6), y = Lay.Get("zoomY", 4);
        int pitch = Lay.Get("zoomPitch", 22);
        root.AddChild(ImageButton(new Rectangle(x, y, BtnSize, BtnSize), "ui/mini_btn_zoomout", () => SwitchLayout(false)));
        root.AddChild(ImageButton(new Rectangle(x + pitch, y, BtnSize, BtnSize), "ui/mini_btn_zoomin", () => SwitchLayout(true)));
    }

    // The shots pose the panels and the large layout; a player uses the buttons.
    public void SetBig() => SwitchLayout(true);
    public void SetNpcList() { _state.NpcList = true; Dirty = true; }
    public void SetFilter() { _state.Filter = true; Dirty = true; }

    // Restores saved layout and sidebar states without writing back to disk.
    internal void ApplyStates(bool? big, bool? npcList, bool? filter)
    {
        if (big.HasValue) _state.Big = big.Value;
        if (npcList.HasValue) _state.NpcList = npcList.Value;
        if (filter.HasValue) _state.Filter = filter.Value;
        Dirty = true;
    }

    // Clamps p using the current map's measured size when fonts are ready.
    // Skips clamping while unmeasured (e.g. menu/chars screen) so X=0 is not pushed to 80.
    internal Point ClampToCurrentMap(Point p)
    {
        if (_game.Ui != null && !_game.GameMap.Info.HideMinimap && _game.GameMap?.MiniMap.Image is { Length: > 0 })
            _box = Measure();
        if (_box.IsEmpty)
            return p;
        return ClampPos(p);
    }

    // The layout changes the frame, so the window is rebuilt once.
    private void SwitchLayout(bool big)
    {
        if (_state.Big == big) return;
        _state.Big = big;
        Dirty = true;
        _game.SavePanelState(MushTownGame.StateMinimapBig, big);
    }

    private void SetNpcListOpen(bool open)
    {
        if (_state.NpcList == open) return;
        _state.NpcList = open;
        Dirty = true;
        _game.SavePanelState(MushTownGame.StateMinimapNpcList, open);
    }

    private void SetFilterOpen(bool open)
    {
        if (_state.Filter == open) return;
        _state.Filter = open;
        Dirty = true;
        _game.SavePanelState(MushTownGame.StateMinimapFilter, open);
    }

    // The list of this map's NPCs, on the right of the window. The frame art
    // already carries the NPC label. A row shows the same tip as a left column
    // row of the world map.
    private GameObject NpcListPanel()
    {
        int w = NpcListRect().Width;
        var box = new GameObject();
        box.Add(new Rect(NpcListRect()));
        box.Add(new MinimapNpcList { Game = _game });
        box.AddChild(MapWindowParts.Close(() => SetNpcListOpen(false), new Rectangle(w + Lay.Get("listCloseX", -21), Lay.Get("listCloseY", 11), 11, 11)));

        for (int i = 0; i < Math.Min(_game.GameMap.Npcs.Count, MinimapNpcList.RowCount); i++)
        {
            var n = _game.GameMap.Npcs[i];
            int y = MinimapNpcList.RowY(i);
            var row = new GameObject();
            row.Add(new Rect(new Rectangle(0, y, w, RowH)));
            row.Add(new Text
            {
                Value = () => _game.NpcName(n.NpcId),
                X = Lay.Get("listTextX", 30),
                W = w - Lay.Get("listTextX", 30),
            });
            row.Add(new LifeStand { Game = _game, Kind = 0, Id = n.NpcId });
            row.Add(new LifeTip());
            box.AddChild(row);
        }
        return box;
    }

    // The filter panel: the official art, the official checkboxes and the rows
    // the exporter read from the window.
    private GameObject FilterPanel()
    {
        int w = FilterRect().Width;
        var box = new GameObject();
        box.Add(new Rect(FilterRect()));
        box.Add(new MinimapFilter { State = _state });
        box.AddChild(MapWindowParts.Close(() => SetFilterOpen(false), new Rectangle(w + Lay.Get("filterCloseX", -20), Lay.Get("filterCloseY", 11), 11, 11)));

        foreach (var row in MinimapFilter.Rows)
        {
            var hit = new GameObject();
            // The whole row toggles: the box spans the panel and is as tall as a row.
            hit.Add(new Rect(new Rectangle(0, row.CheckY - Lay.Get("filterHitPad", 2), w, Lay.Get("filterRowH", 18))));
            hit.Add(new Button { Kind = ButtonKind.Click, OnClick = () => _state.Toggle(row.Row) });
            box.AddChild(hit);
        }
        return box;
    }
}
