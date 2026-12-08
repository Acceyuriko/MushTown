using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The Arcane Equipment window (UIArcaneForce.img/ArcEquip, T-20261114000522): the official frame with its title, the star
// field of the top area (the ARC and main stat the symbols give, and what the picked symbol's next level costs) and the six
// symbol cards in two rows of three, one per Arcane River area. A click picks a card and the ENHANCE button upgrades it from
// the bag and the purse. A symbol goes on by double clicking it in the USE page, and it stays on. The equipment window's
// SYMBOL button opens this window. Every number of the window lives in layouts/arc.json.
public sealed class ArcWindow : UiWindow
{
    private readonly MushTownGame _game;
    public ArcWindow(MushTownGame game) : base(HotkeyAction.Arcane) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "arc.json"));

    private int _picked = -1; // the card the ENHANCE button acts on

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 189), _lay.Get("h", 320));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 917), _lay.Get("y", 45));

    private CharaSlot? Chara => _game.Chara;

    // The --screen arc shot poses the window with a card picked, so the cost lines have something to say.
    internal void PickForShot(int area) => _picked = area;

    // The symbol the picked card holds, or null (no card, or an empty one).
    private ArcaneSymbolSlot? Picked => Chara is { } chara && _picked >= 0 ? ArcaneLoadout.InSlot(chara, _picked) : null;

    public override void OnClosed() => _picked = -1;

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
        AddCost(root);
        root.AddChild(EnhanceButton());
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));
        Host.AddChild(root);
    }

    // The top area: the ARC the symbols give, the job's main stat they give, and the picked symbol's next level.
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

    // The picked symbol's level and what its next level costs: how many of the area's symbols the bag holds out of how many
    // the upgrade takes, and the mesos. Three lines under the totals (text, the digit art has no separators).
    private void AddCost(GameObject root)
    {
        int x = _lay.Get("infoX", 12), y = _lay.Get("infoY", 80), step = _lay.Get("infoStep", 13);
        var ink = new Color(240, 240, 248);
        root.Add(new LiveLabel(() => CostLevel, x, y, ink));
        root.Add(new LiveLabel(() => CostSymbols, x, y + step, ink));
        root.Add(new LiveLabel(() => CostMesos, x, y + step * 2, ink));
    }

    private string CostLevel => Picked is { } symbol
        ? symbol.Level >= ArcaneSymbol.MaxLevel ? $"Level {symbol.Level} (max)" : $"Level {symbol.Level} to {symbol.Level + 1}"
        : _picked < 0 ? "Pick a symbol" : "Empty slot";

    private string CostSymbols
    {
        get
        {
            if (Picked is not { } symbol || symbol.Level >= ArcaneSymbol.MaxLevel) return "";
            return $"{ArcaneLoadout.BagCount(Chara!, _picked)}/{ArcaneSymbol.NextLevelCost(symbol.Level)} symbols";
        }
    }

    private string CostMesos => Picked is { } symbol && symbol.Level < ArcaneSymbol.MaxLevel
        ? $"{ArcaneSymbol.Meso(_picked, symbol.Level):#,##0} mesos"
        : "";

    // One card: its frame, the symbol it holds (icon, Lv. row or MAX Lv plate), its click and the picked outline.
    private GameObject Card(int area, int x, int y)
    {
        var card = new GameObject();
        card.Add(new Rect(new Rectangle(x, y, _lay.Get("slotW", 48), _lay.Get("slotH", 84))));
        card.Add(new Button { Kind = ButtonKind.Click, OnClick = () => ClickCard(area) });
        card.Add(new Picture("ui/arc_slot.png", 0, 0));
        if (Chara is { } chara && ArcaneLoadout.InSlot(chara, area) is { } symbol)
        {
            card.Add(new Picture(_game.Items[symbol.ItemId].Image, _lay.Get("iconX", 7), _lay.Get("iconY", 6)));
            if (symbol.Level >= ArcaneSymbol.MaxLevel)
                card.Add(new Picture("ui/arc_max.png", _lay.Get("maxX", 1), _lay.Get("maxY", 63)));
            else
                card.Add(new ArcDigits(() => symbol.Level.ToString(), "ui/arc_lv.png",
                    _lay.Get("lvX", 24), _lay.Get("lvY", 48), small: true, center: true, gap: _lay.Get("lvGap", 2)));
        }
        card.Add(new PickedBox(() => _picked == area));
        return card;
    }

    // The ENHANCE button is live only when the next level can be paid for.
    private GameObject EnhanceButton()
    {
        var box = new Rectangle(_lay.Get("btnX", 141), _lay.Get("btnY", 300), _lay.Get("btnW", 40), _lay.Get("btnH", 16));
        if (CanUpgrade) return ImageButton(box, "ui/arc_btn", Upgrade);
        var off = new GameObject();
        off.Add(new Rect(box));
        off.Add(new Picture("ui/arc_btn_d.png", 0, 0));
        return off;
    }

    private bool CanUpgrade => Chara is { } chara && ArcaneLoadout.CanUpgrade(chara, _picked);

    // The upgrade: one level, paid from the bag and the purse. Nothing goes over the net: a request in flight could pay twice
    // for the same level, and the save it would be judged against is this client's anyway.
    private void Upgrade()
    {
        ArcaneLoadout.ApplyUpgrade(Chara!, _picked);
        _game.SymbolSetChanged();
    }

    // One card click picks the card: the ENHANCE button acts on it and the three lines say what its next level costs. The
    // symbols themselves go on from the bag, by double clicking one in the USE page.
    private void ClickCard(int area)
    {
        _picked = area;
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
            "arc_arcane", "arc_str", "arc_int",
        })
            _game.LoadTexture($"ui/{art}.png");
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

// The picked card's box, one pixel outside the card so the gold frame of the art still shows. The official window has no
// "picked" art for a symbol card, so the outline says which one the ENHANCE button acts on (the card art never changes).
public sealed class PickedBox : Component, IDrawable
{
    private readonly Func<bool> _on;
    public PickedBox(Func<bool> on) => _on = on;

    public void Draw(UiGfx gfx)
    {
        if (!_on()) return;
        var r = Owner.Get<Rect>()!.Screen;
        var box = new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(box.X, box.Y, box.Width, 2), Color.White);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(box.X, box.Bottom - 2, box.Width, 2), Color.White);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(box.X, box.Y, 2, box.Height), Color.White);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(box.Right - 2, box.Y, 2, box.Height), Color.White);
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
