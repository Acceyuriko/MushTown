using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The Arcane Equipment window (UIArcaneForce.img/ArcEquip, T-20261208224304): the official frame with its title, the star
// field of the top area (the ARC and the main stat the six symbols give) and the six symbol cards in two rows of three, one
// per Arcane River area. Each card shows its symbol, its level and its exp: a bar that fills with the symbols of that area
// picked up, the "MAX Lv" plate at level 20, and the ENHANCE button once the exp is full. ENHANCE asks first (the system
// popup) and then pays the mesos and plays the upgrade show. The equipment window's SYMBOL button opens this window. Every
// number of the window lives in layouts/arc.json.
public sealed class ArcWindow : UiWindow
{
    private readonly MushTownGame _game;
    public ArcWindow(MushTownGame game) : base(HotkeyAction.Arcane) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "arc.json"));

    private int _ask = -1; // the card whose ENHANCE question is open (-1 = none)
    private FrameShow? _fx; // the upgrade show (null = none): a rebuild puts the same one back, so the frames go on instead of starting over

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 189), _lay.Get("h", 320));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 917), _lay.Get("y", 45));

    private CharaSlot? Chara => _game.Chara;

    // The --screen arcask shot opens one card's question, so the popup can be photographed.
    internal void AskForShot(int area)
    {
        _ask = area;
        Dirty = true;
    }

    // The --screen arcfx shot plays the upgrade show up to a time, so its frames can be photographed.
    internal void ShowFxForShot(float seconds)
    {
        _fx = NewFx(seconds);
        Dirty = true;
    }

    // Esc closes the question first: the game calls this before it closes a window.
    internal bool EscAsk()
    {
        if (_ask < 0) return false;
        _ask = -1;
        Dirty = true;
        return true;
    }

    public override void OnClosed()
    {
        _ask = -1;
        _fx = null;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect())); // the window box: the click catcher and the children's base
        // The box is 189 wide and 320 tall: the frame, a 84 tall band per card row, then the 26 tall cap. The bands start at
        // 126 and 210 and the cap at 294, so the first band covers the last 9 pixels of the 135 tall frame.
        root.Add(new Picture("ui/arc_bg.png", 0, 0));
        root.Add(new Picture("ui/arc_star.png", _lay.Get("starX", 4), _lay.Get("starY", 16)));
        root.Add(new Picture("ui/arc_band.png", 0, _lay.Get("band0Y", 126)));
        root.Add(new Picture("ui/arc_band.png", 0, _lay.Get("band1Y", 210)));
        root.Add(new Picture("ui/arc_bottom.png", 0, _lay.Get("capY", 294)));
        AddTotals(root);
        int x0 = _lay.Get("slotX", 20), y0 = _lay.Get("slot0Y", 126);
        int cols = _lay.Get("cols", 3), w = _lay.Get("slotW", 48), h = _lay.Get("slotH", 84);
        for (int area = 0; area < ArcaneLoadout.Slots; area++)
            root.AddChild(Card(area, x0 + area % cols * w, y0 + area / cols * h));
        if (_fx is { } fx) root.AddChild(Fx(fx));
        if (_ask >= 0) root.AddChild(ModalPopup(AskBox()));
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));
        Host.AddChild(root);
    }

    // The top area: the ARC the symbols give and the job's main stat they give.
    private void AddTotals(GameObject root)
    {
        if (Chara is not { } chara) return;
        var symbols = ArcaneLoadout.Owned(chara);
        int arc = ArcaneSymbol.TotalArc(symbols), stat = ArcaneSymbol.TotalMainStat(symbols);
        int labelX = _lay.Get("labelX", 24), arcY = _lay.Get("arcY", 28), statY = _lay.Get("statY", 58);
        int right = _lay.Get("numberRight", 168);
        root.Add(new Picture("ui/arc_arcane.png", labelX, arcY));
        root.Add(new Picture(StatArt(StatTables.Job(chara.Job).Main), labelX, statY));
        root.Add(new ArcDigits(() => arc.ToString(), "ui/arc_plus.png", right, _lay.Get("arcNumY", 30), small: false, center: false));
        root.Add(new ArcDigits(() => stat.ToString(), "ui/arc_plus.png", right, _lay.Get("statNumY", 60), small: false, center: false));
    }

    // One card: its frame, the symbol it holds, its level, and the exp bar, the MAX Lv plate or the ENHANCE button under it.
    private GameObject Card(int area, int x, int y)
    {
        var card = new GameObject();
        card.Add(new Rect(new Rectangle(x, y, _lay.Get("slotW", 48), _lay.Get("slotH", 84))));
        card.Add(new Picture("ui/arc_slot.png", 0, 0));
        if (Chara is { } chara && ArcaneLoadout.InSlot(chara, area) is { } symbol)
        {
            card.Add(new Picture(_game.Items[symbol.ItemId].Image, _lay.Get("iconX", 7), _lay.Get("iconY", 6)));
            card.Add(new ArcDigits(() => symbol.Level.ToString(), "ui/arc_lv.png",
                _lay.Get("lvX", 24), _lay.Get("lvY", 48), small: true, center: true, gap: _lay.Get("lvGap", 2)));
            if (symbol.Level >= ArcaneSymbol.MaxLevel)
                card.Add(new Picture("ui/arc_max.png", _lay.Get("maxX", 1), _lay.Get("maxY", 63)));
            else if (ArcaneLoadout.ExpFull(symbol))
                card.AddChild(Enhance(area));
            else
                ExpBar(card, symbol);
        }
        return card;
    }

    // The card's exp bar: the dark track (the two caps and the middle of the gauge art, centred in the plate's box) with the gold
    // plate (arc_base) over it, cut to the share of the level's exp it holds.
    private void ExpBar(GameObject card, ArcaneSymbolSlot symbol)
    {
        var bar = BarBox();
        int gaugeH = _lay.Get("gaugeH", 11);
        var track = new GameObject();
        track.Add(new Rect(new Rectangle(bar.X, bar.Y + (bar.Height - gaugeH) / 2, bar.Width, gaugeH)));
        track.Add(new PanelH("ui/arc_gauge_l.png", "ui/arc_gauge_m.png", "ui/arc_gauge_r.png"));
        card.AddChild(track);
        var plate = new GameObject();
        plate.Add(new Rect(bar));
        plate.Add(new FillPicture("ui/arc_base.png", 0, 0, () => (symbol.Exp, ArcaneSymbol.NextLevelCost(symbol.Level))));
        card.AddChild(plate);
    }

    // The upgrade show, over the whole window (a frame is wider than a card): the WZ gives its frames no position node, so they
    // play on the window's middle. Added after the cards, so they do not cut it.
    private GameObject Fx(FrameShow show)
    {
        var node = new GameObject { NoHit = true };
        node.Add(new Rect(new Rectangle(_lay.Get("fxX", 94), _lay.Get("fxY", 160), 1, 1)));
        node.Add(show);
        return node;
    }

    private FrameShow NewFx(float start)
    {
        int frameMs = _lay.Get("fxFrameMs", 60);
        return new FrameShow("ui/arc_fx_", ArcaneSymbol.FxFrames, start, frameMs / 1000f, ArcaneSymbol.FxFrames * frameMs / 1000f, FxDone);
    }

    private Rectangle BarBox() =>
        new(_lay.Get("barX", 3), _lay.Get("barY", 63), _lay.Get("barW", 42), _lay.Get("barH", 13));

    // The card's ENHANCE button: live when the purse covers the upgrade, the disabled art when the exp is full but the mesos
    // are not.
    private GameObject Enhance(int area)
    {
        var box = new Rectangle(_lay.Get("btnX", 4), _lay.Get("btnY", 62), _lay.Get("btnW", 40), _lay.Get("btnH", 16));
        if (ArcaneLoadout.CanUpgrade(Chara!, area)) return ImageButton(box, "ui/arc_btn", () => Ask(area));
        var off = new GameObject();
        off.Add(new Rect(box));
        off.Add(new Picture("ui/arc_btn_d.png", 0, 0));
        return off;
    }

    private void Ask(int area)
    {
        _ask = area;
        Dirty = true;
    }

    // The question the button asks, in the system popup: the upgrade, and what it costs.
    private GameObject AskBox()
    {
        var symbol = ArcaneLoadout.InSlot(Chara!, _ask)!;
        var lines = new List<string>
        {
            "Arcane Symbol Enhancement",
            $"Lv. {symbol.Level} > Lv. {symbol.Level + 1}",
            $"{ArcaneSymbol.Meso(_ask, symbol.Level):#,##0} mesos required",
            "Enhance?",
        };
        var box = new Rectangle(_lay.Get("askX", -64), _lay.Get("askY", 60), _lay.Get("askW", 318), _lay.Get("askH", 160));
        return ModalPopup(SysPopUi.Build(box, lines, ConfirmAsk, CancelAsk, _lay, _lay.Get("askTextY", 34)));
    }

    // Yes: one level, paid from the purse, then the show over the window.
    private void ConfirmAsk()
    {
        int area = _ask;
        _ask = -1;
        Dirty = true;
        ArcaneLoadout.ApplyUpgrade(Chara!, area);
        _fx = NewFx(0f); // a new show from its first frame
        _game.PlaySfx("symbol_enchant");
        _game.SymbolSetChanged();
    }

    private void CancelAsk()
    {
        _ask = -1;
        Dirty = true;
    }

    private void FxDone()
    {
        _fx = null;
        Dirty = true;
    }

    private static string StatArt(StatKey main) => main switch
    {
        StatKey.STR => "ui/arc_str.png",
        _ => "ui/arc_int.png", // INT: the Fire/Poison Mage line is the only one the game plays
    };

    private void LoadArt()
    {
        foreach (string art in new[]
        {
            "arc_bg", "arc_star", "arc_band", "arc_bottom", "arc_slot", "arc_max", "arc_lv", "arc_plus",
            "arc_btn_n", "arc_btn_h", "arc_btn_p", "arc_btn_d",
            "arc_arcane", "arc_str", "arc_int", "arc_base", "arc_gauge_l", "arc_gauge_m", "arc_gauge_r",
        })
            _game.LoadTexture($"ui/{art}.png");
        for (int i = 0; i < ArcaneSymbol.FxFrames; i++)
            _game.LoadTexture($"ui/arc_fx_{i}.png");
        for (int d = 0; d <= 9; d++)
        {
            _game.LoadTexture($"ui/arc_d{d}.png");
            _game.LoadTexture($"ui/arc_n{d}.png");
        }
        foreach (int id in ArcaneSymbol.ItemIds)
            _game.LoadTexture(_game.Items[id].Image);
    }
}

// A number in the ARC window's own digit art: the big white totals (the "+" before them, the right edge at x) or a card's
// small "Lv." row (centered on x). The digits step by their own width: "1" is narrower than "4". Gap is the space the prefix
// art leaves before its first digit.
public sealed class ArcDigits : Component, IDrawable
{
    private readonly Func<string> _digits;
    private readonly string _prefix;
    private readonly int _x, _y, _gap;
    private readonly bool _small, _center;
    public ArcDigits(Func<string> digits, string prefix, int x, int y, bool small, bool center, int gap = 0)
    {
        _digits = digits;
        _prefix = prefix;
        _x = x;
        _y = y;
        _small = small;
        _center = center;
        _gap = gap;
    }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        string digits = _digits();
        string kind = _small ? "n" : "d";
        var prefix = _prefix == "" ? null : gfx.Tex(_prefix);
        int gap = prefix == null ? 0 : _gap; // the "Lv." art has no room for its digit after the dot
        int w = (prefix?.Width ?? 0) + gap;
        foreach (char c in digits) w += gfx.Tex($"ui/arc_{kind}{c}.png").Width;
        int x = r.X + (_center ? _x - w / 2 : _x - w);
        int bottom = r.Y + _y + gfx.Tex($"ui/arc_{kind}0.png").Height;
        if (prefix != null)
        {
            gfx.Sb.Draw(prefix, new Vector2(x, bottom - prefix.Height), Color.White);
            x += prefix.Width + gap;
        }
        foreach (char c in digits)
        {
            var d = gfx.Tex($"ui/arc_{kind}{c}.png");
            gfx.Sb.Draw(d, new Vector2(x, bottom - d.Height), Color.White);
            x += d.Width;
        }
    }
}

// The game side of the Arcane Equipment window: the save, the stats and the way in from the equipment window
// (T-20261114000522).
public partial class MushTownGame
{
    // The equipment window's SYMBOL button opens the Arcane Equipment window, and closes it again.
    internal void ToggleArcWindow() => ToggleWindow(HotkeyAction.Arcane);

    // A symbol went on or a level went up: the save, the ARC the stat panel and the Build read, and the window's own cards.
    internal void SymbolSetChanged()
    {
        SaveChara();
        PushBuild();
        if (WindowFor(HotkeyAction.Arcane) is { } window) window.Dirty = true;
    }
}
