using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Official Medal/Title collection book & reissue window (UIWindow2.img/Title/main, T-20261227160005).
// All layout coordinates live in layouts/panel-medals.json; official art is drawn unstretched.
// Backfills worn/bag medals on open so older saves see their existing medals immediately.
public sealed class MedalWindow : UiWindow
{
    private readonly MushTownGame _game;
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-medals.json"));

    private bool _sortByName;
    private int _selectedId;
    private string _notice = "";

    public MedalWindow(MushTownGame game) : base(HotkeyAction.Medals) { _game = game; }

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 262), _lay.Get("h", 374));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 552), _lay.Get("y", 90));

    internal int SelectedId => _selectedId;
    internal void SelectForShot(int itemId) { _selectedId = itemId; Dirty = true; }

    private void LoadArt()
    {
        _game.LoadTexture("ui/medal_bg.png");
        _game.LoadTexture("ui/medal_grid.png");
        foreach (string stem in new[] { "medal_btn_name", "medal_btn_time", "medal_btn_reissue" })
            foreach (string s in new[] { "n", "h", "p", "d" })
                _game.LoadTexture($"ui/{stem}_{s}.png");
        _game.LoadTexture("ui/hud_statx.png");
        foreach (var d in _game.Items.Values)
            if (d.Slot == "Me" && d.Image != "")
                _game.LoadTexture(d.Image);
    }

    public override void OnShown()
    {
        // Keep persisted Pos from GameSettings (do NOT reset Pos here).
        _notice = "";
        if (_game.Chara is { } chara)
        {
            if (MedalCollection.SyncFromChara(chara, _game.Items) > 0)
                _game.SaveEquipChange();
            if (_selectedId == 0)
                _selectedId = DisplayedMedals(chara).FirstOrDefault();
        }
        Dirty = true;
    }

    private List<int> DisplayedMedals(CharaSlot chara)
    {
        var collected = MedalCollection.Ensure(chara)
            .Where(id => _game.Items.TryGetValue(id, out var d) && d.Slot == "Me")
            .ToList();
        var uncollected = _game.Items.Values
            .Where(d => d.Slot == "Me" && !collected.Contains(d.ItemId))
            .Select(d => d.ItemId)
            .OrderBy(id => id)
            .ToList();
        if (_sortByName)
        {
            collected = collected.OrderBy(id => _game.Items[id].Name, StringComparer.OrdinalIgnoreCase).ToList();
            uncollected = uncollected.OrderBy(id => _game.Items[id].Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
        collected.AddRange(uncollected);
        return collected;
    }

    internal void ReissueSelected()
    {
        if (_game.Chara is not { } chara || _selectedId == 0) return;
        if (!MedalCollection.TryReissue(chara, _selectedId, _game.Items, out string err))
        {
            _notice = err;
            Dirty = true;
            return;
        }
        _notice = "Reissued to EQUIP bag.";
        _game.SaveEquipChange();
        _game.MarkInventoryDirty();
        _game.PlaySfx("click");
        Dirty = true;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture("ui/medal_bg.png"));
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));

        // Inner official 5x5 grid & blue header/footer art at WZ origin (6, 23).
        var gridBg = new GameObject { NoHit = true };
        gridBg.Add(new Rect(new Rectangle(_lay.Get("gridBgX", 6), _lay.Get("gridBgY", 23), _lay.Get("gridBgW", 250), _lay.Get("gridBgH", 345))));
        gridBg.Add(new Picture("ui/medal_grid.png"));
        root.AddChild(gridBg);

        // Close X button.
        var close = new GameObject();
        close.Add(new Rect(new Rectangle(_lay.Get("closeX", 240), _lay.Get("closeY", 6), _lay.Get("closeW", 11), _lay.Get("closeH", 11))));
        close.Add(new Button { LegacyId = "medal_close", Kind = ButtonKind.Click, OnClick = Hide });
        close.Add(new Picture("ui/hud_statx.png"));
        root.AddChild(close);

        // Title label centered in top bar.
        var title = new GameObject { NoHit = true };
        title.Add(new Rect(new Rectangle(0, 2, Rect().Width, _lay.Get("titleH", 22))));
        title.Add(new Text { Value = () => "MEDAL", Ink = Color.White, Line = TextLine.Middle, Align = TextAlign.Center, Font = LabelFont.Mid });
        root.AddChild(title);

        if (_game.Chara is not { } chara) { Host.AddChild(root); return; }
        var medals = DisplayedMedals(chara);
        if (_selectedId == 0 || !medals.Contains(_selectedId))
            _selectedId = medals.FirstOrDefault();

        // Top blue header: selected medal icon, name, and status.
        int hx = _lay.Get("headIconX", 15), hy = _lay.Get("headIconY", 55), hw = _lay.Get("headIconW", 35), hh = _lay.Get("headIconH", 34);
        if (_selectedId != 0 && _game.Items.TryGetValue(_selectedId, out var selDef))
        {
            var hIcon = new GameObject { NoHit = true };
            hIcon.Add(new Rect(new Rectangle(hx + (hw - 30) / 2, hy + (hh - 30) / 2, 30, 30)));
            hIcon.Add(new Picture(selDef.Image));
            root.AddChild(hIcon);

            bool isCollected = chara.CollectedMedals?.Contains(_selectedId) == true;
            string status = _notice != "" ? _notice
                : !isCollected ? "Not collected"
                : MedalCollection.IsWorn(chara, _selectedId) ? "Equipped"
                : MedalCollection.IsInBag(chara, _selectedId) ? "In EQUIP bag"
                : "Available to reissue";

            var hName = new GameObject { NoHit = true };
            hName.Add(new Rect(new Rectangle(_lay.Get("headTextX", 56), _lay.Get("headNameY", 56), _lay.Get("headTextW", 192), 16)));
            hName.Add(new Text { Value = () => selDef.Name, Ink = Color.White, Line = TextLine.Middle, Font = LabelFont.SmallBold });
            root.AddChild(hName);

            var hStatus = new GameObject { NoHit = true };
            hStatus.Add(new Rect(new Rectangle(_lay.Get("headTextX", 56), _lay.Get("headStatusY", 74), _lay.Get("headTextW", 192), 14)));
            hStatus.Add(new Text { Value = () => status, Ink = new Color(235, 245, 255), Line = TextLine.Middle, Font = LabelFont.Small });
            root.AddChild(hStatus);
        }

        // 5x5 medal grid.
        int sx = _lay.Get("slotX", 15), sy = _lay.Get("slotY", 104), sw = _lay.Get("slotW", 35), sh = _lay.Get("slotH", 34);
        int px = _lay.Get("slotPitchX", 46), py = _lay.Get("slotPitchY", 45);
        int cols = _lay.Get("cols", 5), rows = _lay.Get("rows", 5);
        int maxCells = cols * rows;
        for (int i = 0; i < Math.Min(medals.Count, maxCells); i++)
        {
            int itemId = medals[i];
            int col = i % cols, row = i / cols;
            var cellRect = new Rectangle(sx + col * px, sy + row * py, sw, sh);
            bool collected = chara.CollectedMedals?.Contains(itemId) == true;
            bool selected = itemId == _selectedId;
            var def = _game.Items[itemId];

            var cell = new GameObject();
            cell.Add(new Rect(cellRect));
            if (selected)
                cell.Add(new Fill(new Color(80, 160, 235, 110), 0));
            cell.Add(new Button
            {
                LegacyId = $"medal_cell_{itemId}",
                Kind = ButtonKind.Click,
                OnClick = () => { _selectedId = itemId; _notice = ""; Dirty = true; },
            });
            var icon = new GameObject { NoHit = true };
            icon.Add(new Rect(new Rectangle((sw - 30) / 2, (sh - 30) / 2, 30, 30)));
            icon.Add(new Picture(def.Image) { Tint = collected ? Color.White : new Color(110, 110, 110, 150) });
            cell.AddChild(icon);
            root.AddChild(cell);
        }

        // Footer count inside the official "CURRENT MEDALS:" bar.
        int collectedCount = MedalCollection.Ensure(chara).Count(id => _game.Items.TryGetValue(id, out var d) && d.Slot == "Me");
        int totalCount = _game.Items.Values.Count(d => d.Slot == "Me");
        var footer = new GameObject { NoHit = true };
        footer.Add(new Rect(new Rectangle(_lay.Get("footerX", 124), _lay.Get("footerY", 327), _lay.Get("footerW", 120), _lay.Get("footerH", 15))));
        footer.Add(new Text { Value = () => $"{collectedCount} / {totalCount}", Ink = Color.White, Line = TextLine.Middle, Font = LabelFont.Small });
        root.AddChild(footer);

        // Official bottom buttons: SORT-NAME, SORT-TIME, REISSUE (disabled if owned/worn/uncollected).
        AddActionButton(root, "sortName", "ui/medal_btn_name", enabled: true, () => { _sortByName = true; _notice = ""; Dirty = true; });
        AddActionButton(root, "sortTime", "ui/medal_btn_time", enabled: true, () => { _sortByName = false; _notice = ""; Dirty = true; });
        bool canReissue = _selectedId != 0 && MedalCollection.CanReissue(chara, _selectedId, _game.Items);
        AddActionButton(root, "reissue", "ui/medal_btn_reissue", enabled: canReissue, ReissueSelected);

        Host.AddChild(root);
    }

    private void AddActionButton(GameObject root, string key, string stem, bool enabled, Action onClick)
    {
        var rect = new Rectangle(_lay.Get(key + "X", 0), _lay.Get(key + "Y", 0), _lay.Get(key + "W", 0), _lay.Get(key + "H", 0));
        var btn = new GameObject();
        btn.Add(new Rect(rect));
        if (enabled)
        {
            btn.Add(new Button { LegacyId = $"medal_{key}", Kind = ButtonKind.Click, OnClick = onClick });
            btn.Add(new Image(stem));
        }
        else
        {
            btn.Add(new Picture($"{stem}_d.png"));
        }
        root.AddChild(btn);
    }
}
