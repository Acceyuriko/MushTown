using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Official Medal/Title collection book & reissue window (UIWindow2.img/Title/main, T-20261227160005).
// All layout coordinates live in layouts/panel-medals.json; official art is drawn unstretched
// (slicing out the 22px empty tab gap in code without modifying assets/).
// Backfills worn/bag medals on open so older saves see their existing medals immediately.
public sealed class MedalWindow : UiWindow
{
    private readonly MushTownGame _game;
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-medals.json"));

    private bool _sortByName;
    private int _selectedId;
    private string _notice = "";

    public MedalWindow(MushTownGame game) : base(HotkeyAction.Medals) { _game = game; }

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 262), _lay.Get("h", 352));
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
        int cropTop = _lay.Get("cropTop", 22);
        int bgTopH = _lay.Get("bgTopH", 23);
        int gridBgX = _lay.Get("gridBgX", 6), gridBgY = _lay.Get("gridBgY", 23);
        int gridBgW = _lay.Get("gridBgW", 250), gridBgH = _lay.Get("gridBgH", 323);
        root.Add(new MedalBackdrop(cropTop, bgTopH, gridBgX, gridBgY, gridBgW, gridBgH));
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));

        // Close X button (top bar already has yellow "MEDAL" baked into medal_bg.png).
        var close = new GameObject();
        close.Add(new Rect(new Rectangle(_lay.Get("closeX", 240), _lay.Get("closeY", 6), _lay.Get("closeW", 11), _lay.Get("closeH", 11))));
        close.Add(new Button { LegacyId = "medal_close", Kind = ButtonKind.Click, OnClick = Hide });
        close.Add(new Picture("ui/hud_statx.png"));
        root.AddChild(close);

        if (_game.Chara is not { } chara) { Host.AddChild(root); return; }
        var medals = DisplayedMedals(chara);
        if (_selectedId == 0 || !medals.Contains(_selectedId))
            _selectedId = medals.FirstOrDefault();

        // Top blue header: selected medal icon (aspect-preserved & centered), name, and status.
        int hx = _lay.Get("headIconX", 16), hy = _lay.Get("headIconY", 34), hw = _lay.Get("headIconW", 34), hh = _lay.Get("headIconH", 33);
        if (_selectedId != 0 && _game.Items.TryGetValue(_selectedId, out var selDef))
        {
            var hIcon = new GameObject { NoHit = true };
            hIcon.Add(new Rect(new Rectangle(hx, hy, hw, hh)));
            hIcon.Add(new MedalIconFit(selDef.Image, Color.White));
            root.AddChild(hIcon);

            bool isCollected = chara.CollectedMedals?.Contains(_selectedId) == true;
            string status = _notice != "" ? _notice
                : !isCollected ? "Not collected"
                : MedalCollection.IsWorn(chara, _selectedId) ? "Equipped"
                : MedalCollection.IsInBag(chara, _selectedId) ? "In EQUIP bag"
                : "Available to reissue";

            var hName = new GameObject { NoHit = true };
            hName.Add(new Rect(new Rectangle(_lay.Get("headTextX", 56), _lay.Get("headNameY", 34), _lay.Get("headTextW", 192), 16)));
            hName.Add(new Text { Value = () => selDef.Name, Ink = Color.White, Line = TextLine.Middle, Font = LabelFont.SmallBold });
            root.AddChild(hName);

            var hStatus = new GameObject { NoHit = true };
            hStatus.Add(new Rect(new Rectangle(_lay.Get("headTextX", 56), _lay.Get("headStatusY", 52), _lay.Get("headTextW", 192), 14)));
            hStatus.Add(new Text { Value = () => status, Ink = new Color(235, 245, 255), Line = TextLine.Middle, Font = LabelFont.Small });
            root.AddChild(hStatus);
        }

        // 5x5 medal grid (exact white inner boxes so selection fill leaves zero seam).
        int sx = _lay.Get("slotX", 16), sy = _lay.Get("slotY", 82), sw = _lay.Get("slotW", 34), sh = _lay.Get("slotH", 34);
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
            icon.Add(new Rect(new Rectangle(0, 0, sw, sh)));
            icon.Add(new MedalIconFit(def.Image, collected ? Color.White : new Color(110, 110, 110, 150)));
            cell.AddChild(icon);
            root.AddChild(cell);
        }

        // Disabled scrollbar track in the official reserved 12px right trough (winX=239..250).
        int sbX = _lay.Get("scrollX", 240), sbY = _lay.Get("scrollY", sy);
        int sbW = _lay.Get("scrollW", 10), sbH = _lay.Get("scrollH", (rows - 1) * py + sh);
        var sb = new GameObject { NoHit = true };
        sb.Add(new Rect(new Rectangle(sbX, sbY, sbW, sbH)));
        sb.Add(new MedalScrollTrack());
        root.AddChild(sb);

        // Footer count vertically centered inside the official "CURRENT MEDALS:" blue bar.
        int collectedCount = MedalCollection.Ensure(chara).Count(id => _game.Items.TryGetValue(id, out var d) && d.Slot == "Me");
        int totalCount = _game.Items.Values.Count(d => d.Slot == "Me");
        var footer = new GameObject { NoHit = true };
        footer.Add(new Rect(new Rectangle(_lay.Get("footerX", 124), _lay.Get("footerY", 302), _lay.Get("footerW", 108), _lay.Get("footerH", 16))));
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

// Draws medal_bg.png and medal_grid.png with the empty 22px top tab band spliced out purely in code.
internal sealed class MedalBackdrop : Component, IDrawable
{
    private readonly int _cropTop, _bgTopH, _gx, _gy, _gw, _gh;
    public MedalBackdrop(int cropTop, int bgTopH, int gx, int gy, int gw, int gh)
    { _cropTop = cropTop; _bgTopH = bgTopH; _gx = gx; _gy = gy; _gw = gw; _gh = gh; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var bg = gfx.Tex("ui/medal_bg.png");
        gfx.Sb.Draw(bg, new Vector2(r.X, r.Y), new Rectangle(0, 0, bg.Width, _bgTopH), Color.White);
        int bgBotSrcY = _bgTopH + _cropTop;
        int bgBotH = bg.Height - bgBotSrcY;
        gfx.Sb.Draw(bg, new Vector2(r.X, r.Y + _bgTopH), new Rectangle(0, bgBotSrcY, bg.Width, bgBotH), Color.White);

        var grid = gfx.Tex("ui/medal_grid.png");
        gfx.Sb.Draw(grid, new Vector2(r.X + _gx, r.Y + _gy), new Rectangle(0, _cropTop, _gw, _gh), Color.White);
    }
}

// Draws a medal icon aspect-preserved (max 30px) and centered inside its white slot rectangle.
internal sealed class MedalIconFit : Component, IDrawable
{
    private readonly string _key;
    private readonly Color _tint;
    public MedalIconFit(string key, Color tint) { _key = key; _tint = tint; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        var tex = gfx.Tex(_key);
        float scale = Math.Min(1f, Math.Min(30f / tex.Width, 30f / tex.Height));
        int dw = (int)Math.Round(tex.Width * scale);
        int dh = (int)Math.Round(tex.Height * scale);
        gfx.Sb.Draw(tex, new Rectangle(r.X + (r.Width - dw) / 2, r.Y + (r.Height - dh) / 2, dw, dh), _tint);
    }
}

// Minimal disabled-state scrollbar rail matching the reserved 12px right trough of medal_grid.png.
internal sealed class MedalScrollTrack : Component, IDrawable
{
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        gfx.Sb.Draw(gfx.Pixel, r, new Color(224, 229, 235));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Y, r.Width, 1), new Color(188, 195, 204));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), new Color(188, 195, 204));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X, r.Y, 1, r.Height), new Color(188, 195, 204));
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), new Color(188, 195, 204));
        int thumbH = Math.Min(r.Height - 4, 34);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, thumbH), new Color(199, 206, 215));
    }
}
