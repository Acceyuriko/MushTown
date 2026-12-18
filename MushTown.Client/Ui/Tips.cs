using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The last layer of the HUD: the tip of the hovered widget (a line of text, or
// the NPC and monster tip the world map rows carry) and the item tooltip of the
// hovered cell. All read the hover the scene resolved this frame. A piece on the
// cursor covers it, so the item tooltip waits. A tip taller or wider than the
// screen scrolls (TipScroll): the input step asks this layer what the hovered tip
// measures, and the draw of the same frame reads that measurement: the item
// tooltip, the symbol tip, the skill tip and the node tip are measured once. The life tip measures again in
// DrawAt: it always did, and this layer does not change it.
public sealed class Tips : Component, IDrawable
{
    private readonly MushTownGame _game;
    private readonly Func<bool> _cursorFree;
    private readonly Dictionary<int, ItemData> _items;
    private readonly PanelLayout _invLay;  // panel-inventory.json: the item tooltip's wrap width
    private readonly PanelLayout _statLay; // panel-stat.json: the item tooltip's detail offsets and bust size
    private readonly TipScroll _scroll;
    // What the input step measured this frame: the draw of that same tip uses it instead of measuring again (the gear tip measures
    // the whole panel and the wrap of a symbol too, so a second measure would double that work). The item id must match as well: a
    // cell's content can change after the input step, and the numbers would then belong to another item. It only lives for the frame:
    // the input step clears it first, and every draw that uses it clears it as soon as it is used.
    private Component? _measuredTip;
    private int _measuredId;
    private ItemBody? _measuredBody;
    private EquipTip.Panel? _measuredPanel;
    private EquipTip.SymbolBody? _measuredSymbol;
    private SkillTip.Body? _measuredSkill;
    private NodeTip.Body? _measuredNode;

    public Tips(MushTownGame game, Func<bool> cursorFree, Dictionary<int, ItemData> items, PanelLayout invLay, PanelLayout statLay, TipScroll scroll)
    {
        _game = game;
        _cursorFree = cursorFree;
        _items = items;
        _invLay = invLay;
        _statLay = statLay;
        _scroll = scroll;
    }

    // The input step: the tip under the mouse takes the wheel when it is taller or wider than the screen. Returns whether it took
    // it, so the world, the panels and the chat do not scroll too. Owner (the EquipTip beside this layer) is set once the HUD builds
    // the tip layer; before that the scene holds no ItemTip or SymbolTip, so this never asks for it.
    public bool UpdateWheel(UiGfx gfx, Point mouse, GameObject? hovered, int wheel, bool shift)
    {
        _measuredTip = null; // this frame measures its own tip
        TipSize? size = null;
        if (hovered?.Get<LifeTip>() is LifeTip life) size = life.Measure(gfx).Size;
        else if (_cursorFree() && hovered?.Get<ItemTip>() is ItemTip cell) size = SizeOf(gfx, cell);
        // A quick slot cell carries an item tip and a skill tip: the one that shows something takes the wheel.
        if (size == null && _cursorFree() && hovered?.Get<SymbolTip>() is SymbolTip symbol)
        {
            var item = _items[symbol.Symbol.ItemId];
            var body = Owner.Get<EquipTip>()!.MeasureSymbol(gfx, item, symbol.Symbol);
            _measuredTip = symbol;
            _measuredSymbol = body;
            size = body.Size;
        }
        if (size == null && _cursorFree() && hovered?.Get<SkillTip>() is SkillTip skill && skill.Layout(gfx) is { } skillBody)
        {
            _measuredTip = skill;
            _measuredSkill = skillBody;
            size = skillBody.Size;
        }
        if (size == null && _cursorFree() && hovered?.Get<NodeTip>() is NodeTip node)
        {
            var nodeBody = node.Layout(gfx);
            _measuredTip = node;
            _measuredNode = nodeBody;
            size = nodeBody.Size;
        }
        // The world map's tip: the node mark or the link art under the mouse measures it the way its draw does.
        if (size == null && hovered?.Get<WorldMapNodeMark>() is WorldMapNodeMark mark) size = mark.MeasureTip(gfx);
        if (size == null && hovered?.Get<WorldMapArt>() is WorldMapArt art) size = art.MeasureTip(gfx, mouse);
        return _scroll.Update(hovered, size, wheel, shift);
    }

    public void Draw(UiGfx gfx)
    {
        var anchor = Owner.Get<TipAnchor>()!; // the tip layer carries it: every tip lands the same way
        if (gfx.Hovered?.Get<LifeTip>() is LifeTip life) life.DrawAt(gfx, anchor, _scroll);
        if (gfx.Hovered?.Get<HoverTip>() is HoverTip text) text.DrawAt(gfx, anchor); // Scene.Draw fills gfx.Hovered first
        if (_cursorFree() && gfx.Hovered?.Get<ItemTip>() is ItemTip item) DrawItem(gfx, anchor, item);
        if (_cursorFree() && gfx.Hovered?.Get<SymbolTip>() is SymbolTip tip)
        {
            var symbolItem = _items[tip.Symbol.ItemId];
            var body = tip == _measuredTip ? _measuredSymbol! : Owner.Get<EquipTip>()!.MeasureSymbol(gfx, symbolItem, tip.Symbol);
            _measuredTip = null; // the measurement is used up: the next frame measures again
            Owner.Get<EquipTip>()!.DrawSymbol(gfx, anchor, symbolItem, tip.Symbol, body, _scroll);
        }
        if (_cursorFree() && gfx.Hovered?.Get<StatTip>() is StatTip stat) stat.DrawAt(gfx, anchor, _statLay);
        if (_cursorFree() && gfx.Hovered?.Get<HyperTip>() is HyperTip hyper) hyper.DrawAt(gfx, anchor, _statLay); // the Hyper Stats row tip: the stat row tip's frame
        if (_cursorFree() && gfx.Hovered?.Get<SkillTip>() is SkillTip skill)
        {
            var body = skill == _measuredTip ? _measuredSkill : skill.Layout(gfx);
            _measuredTip = null;
            if (body != null) SkillTip.Draw(gfx, anchor, body, _scroll);
        }
        if (_cursorFree() && gfx.Hovered?.Get<NodeTip>() is NodeTip node)
        {
            var body = node == _measuredTip ? _measuredNode! : node.Layout(gfx);
            _measuredTip = null;
            node.Draw(gfx, anchor, body, _scroll);
        }
    }

    // A plain item's tip as measured: the name, the bonus lines and the description, and the box they need. The draw and the input
    // step's size both come from here, so the two can not disagree.
    private sealed record ItemBody(Texture2D Name, List<Texture2D> Lines, List<Texture2D> Desc, Texture2D? Sample, bool Bust,
        int IconSize, int IconX, int IconY, int NameX, int NameY, int LineX, int LineY, int LineGap, int Rows, int Width, int Height);

    private ItemBody Measure(UiGfx gfx, ItemData item)
    {
        var name = gfx.Ui.GetSmall(item.Name);
        var lines = new List<Texture2D>();
        foreach (string text in ItemLines.Detail(item)) lines.Add(gfx.Ui.GetSmall(text));
        // The description String.wz carries (potions, cash coupons and the cash rings have one).
        var desc = new List<Texture2D>();
        if (item.Desc.Length != 0)
            foreach (string text in gfx.Ui.Wrap(item.Desc, _invLay.Get("tipTextW", 180))) desc.Add(gfx.Ui.GetSmall(text));
        var sample = item.DamageSkin != 0 ? _game.DamageSample(item.DamageSkin) : null;

        int iconX = _statLay.Get("detailIconX", 8), iconY = _statLay.Get("detailIconY", 8);
        // a hair or face coupon shows the doll's bust instead of the coupon art
        bool bust = _game.HasLookBust(item.Cosmetic);
        int iconSize = bust ? _statLay.Get("detailBustSize", 48) : _statLay.Get("detailIconSize", 32);
        // the text starts after the icon whatever its size (the bust is wider than a plain icon)
        int textX = iconX + iconSize + _statLay.Get("detailIconGap", 8);
        int nameX = Math.Max(_statLay.Get("detailNameX", 48), textX), nameY = _statLay.Get("detailNameY", 6);
        int lineX = Math.Max(_statLay.Get("detailLineX", 48), textX), lineY = _statLay.Get("detailLineY", 28);
        int lineGap = _statLay.Get("detailLineGap", 16);
        int textW = name.Width;
        foreach (var line in lines) textW = Math.Max(textW, line.Width);
        foreach (var line in desc) textW = Math.Max(textW, line.Width);
        int w = nameX + textW + iconX;
        int rows = lines.Count + desc.Count; // the blank row between the two blocks
        if (lines.Count > 0 && desc.Count > 0) rows++;
        int h = Math.Max(lineY + rows * lineGap, iconY + iconSize) + iconX;
        int sampleGap = _statLay.Get("detailSampleGap", 8);
        if (sample != null) // the preview sits under the text, full size, never cut
        {
            w = Math.Max(w, sample.Width + iconX * 2);
            h = Math.Max(h, lineY + rows * lineGap + sampleGap + sample.Height + iconX);
        }
        return new ItemBody(name, lines, desc, sample, bust, iconSize, iconX, iconY, nameX, nameY, lineX, lineY, lineGap, rows, w, h);
    }

    // The item tooltip: the icon, the name, the bonuses and the description of
    // the cell whose ItemTip is hovered. It reuses the official box and the
    // detail pane of the stat window, sized to the text.
    private void DrawItem(UiGfx gfx, TipAnchor anchor, ItemTip cell)
    {
        int itemId = cell.Id();
        if (itemId == 0 || !_items.TryGetValue(itemId, out var item)) return; // an empty or unknown cell has nothing to show
        bool measured = cell == _measuredTip && itemId == _measuredId; // the input step measured this very cell and it still shows the same item
        _measuredTip = null; // the measurement is used up: the next frame measures again
        if (item.Slot != null) // gear has its own tooltip (and the set pane)
        {
            var panel = measured ? _measuredPanel! : Gear(gfx, cell, item);
            Owner.Get<EquipTip>()!.Draw(gfx, anchor, panel, _scroll);
            return;
        }
        var body = measured ? _measuredBody! : Measure(gfx, item);
        var size = new TipSize(ItemKey(item), body.Width, body.Height);
        var box = _scroll.Box(gfx, anchor, size);
        NineSlice.Draw(gfx, "tip", box);
        var icon = new Rectangle(box.X + body.IconX, box.Y + body.IconY, body.IconSize, body.IconSize);
        if (body.Bust)
            _game.DrawLookBust(gfx, icon, item.Cosmetic);
        else
        {
            var art = gfx.Tex(item.Image); // native size, like every other item icon
            gfx.Sb.Draw(art, new Vector2(icon.X + (body.IconSize - art.Width) / 2, icon.Y + (body.IconSize - art.Height) / 2), Color.White);
        }
        gfx.Sb.Draw(body.Name, new Vector2(box.X + body.NameX, box.Y + body.NameY), new Color(255, 220, 0));
        int y = box.Y + body.LineY;
        foreach (var line in body.Lines)
        {
            gfx.Sb.Draw(line, new Vector2(box.X + body.LineX, y), Color.White);
            y += body.LineGap;
        }
        if (body.Lines.Count > 0) y += body.LineGap; // the gap before the description
        foreach (var line in body.Desc)
        {
            gfx.Sb.Draw(line, new Vector2(box.X + body.LineX, y), new Color(214, 216, 222));
            y += body.LineGap;
        }
        if (body.Sample is { } sample)
            gfx.Sb.Draw(sample, new Vector2(box.X + (body.Width - sample.Width) / 2,
                box.Y + body.LineY + body.Rows * body.LineGap + _statLay.Get("detailSampleGap", 8)), Color.White);
        _scroll.DrawHint(gfx, size, box);
    }

    // What the tip of one cell would measure (null: the cell shows no tip), for the input step. The numbers stay for this frame's
    // draw of the same cell.
    internal TipSize? SizeOf(UiGfx gfx, ItemTip cell)
    {
        int itemId = cell.Id();
        if (itemId == 0 || !_items.TryGetValue(itemId, out var item)) return null;
        TipSize size;
        _measuredTip = cell;
        _measuredId = itemId;
        if (item.Slot != null)
        {
            var panel = Gear(gfx, cell, item);
            _measuredPanel = panel;
            size = panel.Size;
        }
        else
        {
            var body = Measure(gfx, item);
            _measuredBody = body;
            size = new TipSize(ItemKey(item), body.Width, body.Height);
        }
        return size;
    }

    // The gear tip of one cell as measured: the frames, and what wearing the piece changes (the left frame's banner).
    private EquipTip.Panel Gear(UiGfx gfx, ItemTip cell, ItemData item)
    {
        var (piece, compare, worn) = Compare(cell);
        return Owner.Get<EquipTip>()!.Layout(gfx, item, piece, compare, worn);
    }

    private static string ItemKey(ItemData item) => $"item:{item.ItemId}:{item.DamageSkin}";

    // The piece a hovered cell shows, what wearing it would change, and the worn piece it pushes off (the tip's second frame). A
    // trace can not be worn, so it has nothing to compare with.
    private (EquipPiece? Piece, EquipCompareResult? Compare, (ItemData Item, EquipPiece Piece)? Worn) Compare(ItemTip cell)
    {
        var piece = cell.Piece?.Invoke();
        var compare = piece is null or { IsTrace: true } ? null : _game.CompareEquip(piece); // a piece the character owns (bag or worn); a shop shelf row and the cash shop carry none, its sell and buy-back rows do
        var worn = compare?.Shown is { } shown ? (_items[shown.ItemId], shown) : ((ItemData, EquipPiece)?)null;
        return (piece, compare, worn);
    }
}
