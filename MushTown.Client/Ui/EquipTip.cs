using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The tooltip of a piece of gear (official art, UIToolTip.img/Item/Equip). The left frame shows the
// item; when it is not worn and its slot holds a piece, a second frame shows that worn piece; when the item belongs to a set, a last
// frame shows the set. The left frame carries "Combat Power Increase" (what wearing it changes) or "Currently Equipped" (it is worn),
// the worn frame "Currently Equipped". The bag and the equipment window both reach it through Tips.
// Every number is in layouts/panel-itemtip.json.
// The Required Job is red when the job on show can not wear the item (the old job bar showed the jobs the item is not for in red; it did not
// compare with the character, and the Required Level never had a red). Gear with no required level (all cash gear) has no star row.
public sealed class EquipTip : Component
{
    // The tooltip text colors (UIToolTip.img/Item/Equip/font/common).
    private static readonly Color White = Color.White;
    private static readonly Color Gray = new(183, 191, 197);
    private static readonly Color Dark = new(133, 145, 159);
    private static readonly Color Emphasis = new(255, 204, 0);
    private static readonly Color Flame = new(10, 227, 173); // the flame part of a stat (font/bonusStat/normal 0AE3AD)
    // The potential grade colors (UIToolTip.img/Item/Equip/font/potential/<grade>): the title text of the block and the
    // potential part of a stat, both in the piece's own grade color.
    private static readonly string[] PotentialArt = { "rare", "epic", "unique", "legendary" };
    private static readonly Color Red = new(205, 12, 12); // a job the item is not for: the color of the reference picture (the WZ font "red" is orange)
    private static readonly Color SymbolName = new(255, 64, 96); // an Arcane Symbol's name (the reference picture's crimson)

    private const int StarsPerBlock = 5;
    private const int StarsPerRow = 15; // three groups of five

    private readonly Func<IReadOnlyCollection<int>?> _worn;
    private readonly Func<int> _job; // the job id of the character on show
    private readonly IReadOnlyDictionary<int, SetData> _sets;
    private readonly PanelLayout _lay;

    public EquipTip(Func<IReadOnlyCollection<int>?> worn, Func<int> job, IReadOnlyDictionary<int, SetData> sets, PanelLayout lay)
    {
        _worn = worn;
        _job = job;
        _sets = sets;
        _lay = lay;
    }

    // What a frame shows at the right of its icon: nothing (a piece the compare was not asked for), "Currently Equipped", or the Combat Power Increase.
    private enum Banner { None, Equipped, Increase }

    // One frame's text, measured: the same for the hovered piece and for the worn piece beside it.
    internal sealed record Body(ItemData Item, EquipPiece? Piece, List<string> Info, List<StatRow> Rows, List<string> Desc, int Height);

    // The frames in a row, measured: the hovered piece, the worn piece it would replace (null: none) and the set pane (null: none),
    // as tall as the tallest frame. Key names what is drawn, so another item or another worn piece starts the scroll again. Compare
    // is what wearing the hovered piece changes (null: no piece to compare): the left frame's banner reads it.
    internal sealed record Panel(Body Left, Body? Other, SetData? Set, EquipCompareResult? Compare, int Width, int Height, string Key)
    {
        public TipSize Size => new(Key, Width, Height);
    }

    // What the tip shows, measured: the frames of the hovered piece, the worn piece it would replace (null: none) and the set pane
    // (null: none), and what wearing the hovered piece changes. The input step measures it once and the draw of the same frame draws it.
    internal Panel Layout(UiGfx gfx, ItemData item, EquipPiece? piece, EquipCompareResult? compare, (ItemData Item, EquipPiece Piece)? worn)
    {
        var set = SetRules.Of(item, _sets);
        int leftW = gfx.Tex("ui/etip_top.png").Width;
        int setW = set == null ? 0 : gfx.Tex("ui/etip_set_top.png").Width;
        int gap = _lay.Get("setGap", 4);
        var left = Measure(gfx, item, piece);
        var other = worn is { } w ? Measure(gfx, w.Item, w.Piece) : null;
        int h = Math.Max(Math.Max(left.Height, other?.Height ?? 0), set == null ? 0 : SetHeight(gfx, set)); // the frames are as tall as the tallest one
        int width = leftW + (other == null ? 0 : gap + leftW) + (set == null ? 0 : gap + setW);
        string key = $"{item.ItemId}:{piece?.Uid}:{compare?.Shown?.Uid}:{width}x{h}"; // the geometry too: a changed piece or a changed line count starts the offset again
        return new Panel(left, other, set, compare, width, h, key);
    }

    // The panel is what the input step measured, so nothing is measured here.
    internal void Draw(UiGfx gfx, TipAnchor anchor, Panel panel, TipScroll scroll)
    {
        var compare = panel.Compare;
        var box = scroll.Box(gfx, anchor, panel.Size);
        int gap = _lay.Get("setGap", 4), leftW = gfx.Tex("ui/etip_top.png").Width;
        int x = box.X;
        DrawLeft(gfx, x, box.Y, leftW, box.Height, panel.Left, compare == null ? Banner.None : compare.Equipped ? Banner.Equipped : Banner.Increase, compare?.PowerDelta ?? 0);
        x += leftW + gap;
        if (panel.Other is { } other)
        {
            DrawLeft(gfx, x, box.Y, leftW, box.Height, other, Banner.Equipped, 0);
            x += leftW + gap;
        }
        if (panel.Set is { } set) DrawSet(gfx, x, box.Y, box.Height, set);
        scroll.DrawHint(gfx, panel.Size, box);
    }

    private Body Measure(UiGfx gfx, ItemData item, EquipPiece? piece)
    {
        var info = new List<string>();
        if (item.Category != "") info.Add("Equipment Category: " + item.Category);
        if (item.AttackSpeed != 0) info.Add("Attack Speed: " + StatTables.AttackSpeedStage(item.AttackSpeed));
        var rows = EquipStatRows.Of(item, piece?.Enhance);
        var desc = item.Desc.Length == 0 ? new List<string>() : gfx.Ui.Wrap(item.Desc, _lay.Get("descW", 290));
        int lineGap = _lay.Get("lineGap", 16);
        var enhance = piece?.Enhance;
        bool hasPotential = enhance is { Grade: not PotentialGrade.None };
        int potentialH = hasPotential ? _lay.Get("potGap", 8) + _lay.Get("potTitleGap", 8) + (1 + enhance!.Potential.Count) * lineGap : 0;
        int height = _lay.Get("textY", 219) + (info.Count + rows.Count) * lineGap
            + (desc.Count > 0 ? _lay.Get("descGap", 8) + desc.Count * lineGap : 0)
            + Math.Max(_lay.Get("portraitH", 96), potentialH) + gfx.Tex("ui/etip_btm.png").Height; // the potential block sits in the area kept for the portrait (taller than it: the frame grows)
        return new Body(item, piece, info, rows, desc, height);
    }

    private void DrawLeft(UiGfx gfx, int x, int y, int w, int h, Body body, Banner banner, long increase)
    {
        var (item, piece, info, rows, desc, _) = body;
        Frame(gfx, "etip", x, y, h);
        int margin = _lay.Get("marginX", 15);

        // the star row: groups of five, three groups a row (two rows for a 30-star piece, fewer for a lower cap); the gold ones are the stars it has.
        // Gear with no required level can not be enhanced: no stars. (Every cash gear piece in assets/item has ReqLevel 0, so this covers cash gear.)
        int stars = piece?.Enhance?.Stars ?? 0, max = item.ReqLevel == 0 || !StarForce.CanStar(item) ? 0 : StarForce.MaxStarsFor(item.ReqLevel);
        var empty = gfx.Tex("ui/etip_star_empty.png");
        var gold = gfx.Tex("ui/etip_star.png");
        int blockGap = _lay.Get("starBlockGap", 10), rowGap = _lay.Get("starRowGap", 8);
        for (int row = 0, first = 0; first < max; row++, first += StarsPerRow)
        {
            int count = Math.Min(StarsPerRow, max - first), blocks = (count + StarsPerBlock - 1) / StarsPerBlock;
            int sx = x + (w - (count * empty.Width + (blocks - 1) * blockGap)) / 2;
            int sy = y + _lay.Get("starsY", 10) + row * (empty.Height + rowGap);
            for (int s = 0; s < count; s++)
                gfx.Sb.Draw(first + s < stars ? gold : empty, new Vector2(sx + s * empty.Width + s / StarsPerBlock * blockGap, sy), Color.White);
        }

        // A trace names itself "<the piece it broke from>'s Trace" (the game's font has no Chinese; the WZ has no trace item art).
        Centered(gfx, piece is { IsTrace: true } ? $"{item.Name}'s Trace" : item.Name, x, w, y + _lay.Get("nameY", 48), White, _lay.Get("nameFont", 14));
        Line(gfx, "etip", x, y + _lay.Get("line1Y", 72));

        // the icon box, the item icon enlarged inside it, then the box shade
        int ix = x + _lay.Get("iconX", 15), iy = y + _lay.Get("iconY", 82);
        DrawIconBox(gfx, ix, iy, piece is { IsTrace: true } ? TraceIcon.Get(gfx, item.Image) : gfx.Tex(item.Image));
        if (banner != Banner.None) DrawBanner(gfx, x + w - margin, iy, banner, increase);

        // the requirements under the icon
        int vx = x + _lay.Get("reqValueX", 110);
        Text(gfx, "Required Job", x + margin, y + _lay.Get("reqJobY", 172), Gray);
        Text(gfx, ItemLines.JobText(item), vx, y + _lay.Get("reqJobY", 172), ItemLines.JobAllows(item, _job()) ? White : Red); // red: this character's job can not wear it
        if (item.ReqLevel > 0) // no required level: no row (not "Lv. 0")
        {
            Text(gfx, "Required Level", x + margin, y + _lay.Get("reqLevelY", 188), Gray);
            Text(gfx, $"Lv. {item.ReqLevel}", vx, y + _lay.Get("reqLevelY", 188), White);
        }
        Line(gfx, "etip", x, y + _lay.Get("line2Y", 209));

        int ty = y + _lay.Get("textY", 219), lineGap = _lay.Get("lineGap", 16);
        foreach (string text in info)
        {
            Text(gfx, text, x + margin, ty, White);
            ty += lineGap;
        }
        foreach (var row in rows)
        {
            DrawStatRow(gfx, x, ty, row);
            ty += lineGap;
        }
        if (desc.Count > 0) ty += _lay.Get("descGap", 8);
        foreach (string text in desc)
        {
            Text(gfx, text, x + margin, ty, Gray);
            ty += lineGap;
        }
        if (piece?.Enhance is { Grade: not PotentialGrade.None } enhance) DrawPotential(gfx, x, ty, enhance);
        // the blank area under the text is kept for the portrait
    }

    // At the right of the icon: the gray label, then under it "Currently Equipped" or the signed Combat Power Increase in the art digits (plus: green, minus: red;
    // 0 has no sign). The numbers have a thousands comma; the comma art hangs lower than the digits (its WZ origin is 0,-14).
    private void DrawBanner(UiGfx gfx, int right, int iconTop, Banner banner, long increase)
    {
        var label = gfx.Ui.GetSmall("Combat Power Increase");
        gfx.Sb.Draw(label, new Vector2(right - label.Width, iconTop + _lay.Get("cpLabelDy", 4)), Gray);
        int y = iconTop + _lay.Get("cpValueDy", 24);
        if (banner == Banner.Equipped)
        {
            var word = gfx.Tex("ui/etip_atk_equipped.png");
            gfx.Sb.Draw(word, new Vector2(right - word.Width, y), Color.White);
            return;
        }
        string kind = increase < 0 ? "minus" : "plus";
        var glyphs = new List<string>();
        if (increase != 0) glyphs.Add("sign");
        foreach (char c in Math.Abs(increase).ToString("N0", CultureInfo.InvariantCulture)) glyphs.Add(c == ',' ? "comma" : c.ToString());
        var art = glyphs.Select(g => gfx.Tex($"ui/etip_atk_{kind}_{g}.png")).ToList();
        int x = right - art.Sum(t => t.Width);
        for (int i = 0; i < art.Count; i++)
        {
            gfx.Sb.Draw(art[i], new Vector2(x, glyphs[i] == "comma" ? y + _lay.Get("cpCommaDy", 14) : y), Color.White);
            x += art[i].Width;
        }
    }

    // The potential block: a divider, a title badge with "Potential : <grade>" in the grade color, then a square and the text of each line. A line's square is
    // the one of the line's own grade (a Unique line has the yellow one even on an Epic piece).
    private void DrawPotential(UiGfx gfx, int x, int y, EquipEnhance enhance)
    {
        int margin = _lay.Get("marginX", 15), lineGap = _lay.Get("lineGap", 16);
        int g = (int)enhance.Grade - 1, ty = y + _lay.Get("potGap", 8);
        Line(gfx, "etip", x, ty);
        ty += _lay.Get("potTitleGap", 8);
        int iconDy = _lay.Get("potIconDy", 2), textX = x + margin + _lay.Get("potTextX", 14);
        gfx.Sb.Draw(gfx.Tex($"ui/etip_pot_title_{PotentialArt[g]}.png"), new Vector2(x + margin, ty + iconDy), Color.White);
        Text(gfx, "Potential : " + enhance.Grade, textX, ty, PotentialInk.Grade[g]);
        foreach (var line in enhance.Potential)
        {
            ty += lineGap;
            gfx.Sb.Draw(gfx.Tex($"ui/etip_pot_detail_{PotentialArt[line.Tier - 1]}.png"), new Vector2(x + margin, ty + iconDy), Color.White);
            Text(gfx, EnhanceText.Line(line), textX, ty, White);
        }
    }

    // "STR      +172 (5 +103 +64)": the label, the total in white, then the parts in brackets: the item's own number white, the star
    // part gold, the flame part blue. A part that is 0 is left out, the item's own number never is. The potential is not a part here
    // (it has its own block below).
    private void DrawStatRow(UiGfx gfx, int x, int y, StatRow row)
    {
        Text(gfx, row.Label, x + _lay.Get("marginX", 15), y, Gray);
        string unit = row.Percent ? "%" : "";
        int tx = x + _lay.Get("statValueX", 115);
        tx += Text(gfx, $"+{row.Total}{unit}", tx, y, White) + _lay.Get("statGap", 4);
        tx += Text(gfx, $"({row.Base}{unit}", tx, y, White);
        if (row.Star != 0) tx += Text(gfx, $" +{row.Star}{unit}", tx, y, Emphasis);
        if (row.Flame != 0) tx += Text(gfx, $" +{row.Flame}{unit}", tx, y, Flame);
        Text(gfx, ")", tx - _lay.Get("statCloseTrim", 5), y, White);
    }

    private int SetHeight(UiGfx gfx, SetData set)
    {
        int lineGap = _lay.Get("lineGap", 16);
        int h = _lay.Get("setPartsY", 48) + set.Parts.Sum(part => PartLines(gfx, part).Count) * lineGap + _lay.Get("setLineGap", 8);
        foreach (var tier in set.Tiers)
            h += (1 + tier.Effects.Sum(effect => EffectLines(gfx, effect).Count)) * lineGap + _lay.Get("setTierGap", 8);
        return h + _lay.Get("setPadBottom", 10) + gfx.Tex("ui/etip_set_btm.png").Height;
    }

    // A part's name and category, wrapped to the set frame (the Boss Accessory Set has names wider than it).
    private List<string> PartLines(UiGfx gfx, SetPart part) =>
        gfx.Ui.Wrap($"{part.Name} ({part.Label})", gfx.Tex("ui/etip_set_top.png").Width - 2 * _lay.Get("marginX", 15));

    // Wrap long option text lines (e.g. Cracked/Solid Gollux 10241 Freeze description) inside the set frame.
    private List<string> EffectLines(UiGfx gfx, SetEffect effect) =>
        gfx.Ui.Wrap(SetRules.Line(effect), gfx.Tex("ui/etip_set_top.png").Width - 2 * _lay.Get("marginX", 15));

    private void DrawSet(UiGfx gfx, int x, int y, int h, SetData set)
    {
        Frame(gfx, "etip_set", x, y, h);
        int w = gfx.Tex("ui/etip_set_top.png").Width, margin = _lay.Get("marginX", 15), lineGap = _lay.Get("lineGap", 16);
        Centered(gfx, set.Name, x, w, y + _lay.Get("setNameY", 12), Emphasis, _lay.Get("nameFont", 14));
        Line(gfx, "etip_set", x, y + _lay.Get("setLine1Y", 38));

        var worn = _worn();
        int ty = y + _lay.Get("setPartsY", 48);
        foreach (var part in set.Parts)
            foreach (string line in PartLines(gfx, part))
            {
                Text(gfx, line, x + margin, ty, SetRules.PartWorn(part, worn) ? White : Dark);
                ty += lineGap;
            }
        ty += _lay.Get("setLineGap", 8);
        foreach (var tier in set.Tiers)
        {
            bool lit = SetRules.TierActive(set, tier, worn);
            Text(gfx, $"{tier.Count} Set Effect", x + margin, ty, lit ? Emphasis : Dark);
            ty += lineGap;
            foreach (var effect in tier.Effects)
                foreach (string line in EffectLines(gfx, effect))
                {
                    Text(gfx, line, x + margin, ty, lit ? White : Dark);
                    ty += lineGap;
                }
            ty += _lay.Get("setTierGap", 8);
        }
    }

    // The growth block and the description of a symbol, measured: the text lines and the box they need.
    internal sealed record SymbolBody(List<string> Desc, TipSize Size);

    // What the symbol tip shows, measured: the input step measures it once and the draw of the same frame draws these lines.
    internal SymbolBody MeasureSymbol(UiGfx gfx, ItemData item, ArcaneSymbolSlot symbol)
    {
        int lineGap = _lay.Get("lineGap", 16);
        var desc = gfx.Ui.Wrap(item.Desc, _lay.Get("tipDescW", 294));
        int h = _lay.Get("tipDescY", 346) + desc.Count * lineGap + _lay.Get("tipPadBottom", 14) + gfx.Tex("ui/etip_btm.png").Height;
        return new SymbolBody(desc, new TipSize($"symbol:{item.ItemId}:{symbol.Level}:{symbol.Exp}:{h}", gfx.Tex("ui/etip_top.png").Width, h));
    }

    // The tooltip of an Arcane Symbol (T-20261208224305): the same frame and text as a piece of gear, with the growth of the
    // symbol in place of the stat rows. The job row is one text line like the gear's Required Job (T-20261114000926).
    internal void DrawSymbol(UiGfx gfx, TipAnchor anchor, ItemData item, ArcaneSymbolSlot symbol, SymbolBody body, TipScroll scroll)
    {
        int w = gfx.Tex("ui/etip_top.png").Width, margin = _lay.Get("marginX", 15);
        int lineGap = _lay.Get("lineGap", 16);
        var (desc, size) = body;
        var box = scroll.Box(gfx, anchor, size);
        int x = box.X, y = box.Y;
        Frame(gfx, "etip", x, y, size.Height);

        Text(gfx, item.Name, x + margin, y + _lay.Get("tipNameY", 40), SymbolName);
        var untradable = gfx.Ui.GetSmall("Untradable");
        gfx.Sb.Draw(untradable, new Vector2(x + w - margin - untradable.Width, y + _lay.Get("tipUntradableY", 58)), Emphasis);
        Line(gfx, "etip", x, y + _lay.Get("tipLineY", 78));

        // the icon box, the symbol icon enlarged inside it, then the box shade; at the right the ATT INCREASE and its big 0
        int ix = x + _lay.Get("iconX", 15), iy = y + _lay.Get("tipIconY", 86);
        DrawIconBox(gfx, ix, iy, gfx.Tex(item.Image));
        var att = gfx.Ui.GetSmall("ATT INCREASE");
        gfx.Sb.Draw(att, new Vector2(x + w - margin - att.Width, iy + _lay.Get("tipAttLabelDy", 6)), Gray);
        var zero = gfx.Tex("ui/etip_atk_plus_0.png");
        gfx.Sb.Draw(zero, new Vector2(x + w - margin - zero.Width, iy + _lay.Get("tipAttValueDy", 26)), Color.White);

        // the requirements: the level first, then the four stats two a row, each after a square bullet
        int ry = y + _lay.Get("tipReqY", 176), colX = x + _lay.Get("tipReqColX", 168);
        Req(gfx, x + margin, ry, $"REQ LEV : {item.ReqLevel:000}");
        Req(gfx, x + margin, ry + lineGap, $"REQ STR : {item.ReqStr:000}");
        Req(gfx, colX, ry + lineGap, $"REQ LUK : {item.ReqLuk:000}");
        Req(gfx, x + margin, ry + 2 * lineGap, $"REQ DEX : {item.ReqDex:000}");
        Req(gfx, colX, ry + 2 * lineGap, $"REQ INT : {item.ReqInt:000}");

        // the job row: one text line, the same label and value columns as a piece of gear's Required Job
        int jy = y + _lay.Get("tipJobY", 230);
        Text(gfx, "Required Job", x + margin, jy, Gray);
        Text(gfx, ItemLines.JobFamily(_job()), x + _lay.Get("reqValueX", 110), jy, White);

        // the growth of the symbol under a second divider
        Line(gfx, "etip", x, y + _lay.Get("tipLine2Y", 264));
        int gy = y + _lay.Get("tipGrowthY", 274);
        Text(gfx, $"Growth Level: {symbol.Level}", x + margin, gy, White);
        Text(gfx, "Item EXP: " + (symbol.Level >= ArcaneSymbol.MaxLevel ? "MAX" : ExpText(symbol)), x + margin, gy + lineGap, White);
        Text(gfx, $"INT : +{ArcaneSymbol.MainStat(symbol.Level)}", x + margin, gy + 2 * lineGap, White);
        Text(gfx, $"ARC : +{ArcaneSymbol.Arc(symbol.Level)}", x + margin, gy + 3 * lineGap, White);

        int ty = y + _lay.Get("tipDescY", 346);
        foreach (string text in desc)
        {
            Text(gfx, text, x + margin, ty, Gray);
            ty += lineGap;
        }
        scroll.DrawHint(gfx, size, box);
    }

    // The icon box: its frame art, the item icon enlarged inside it, then the box shade.
    private void DrawIconBox(UiGfx gfx, int x, int y, Texture2D art)
    {
        var box = gfx.Tex("ui/etip_icon_base.png");
        gfx.Sb.Draw(box, new Vector2(x, y), Color.White);
        int scale = _lay.Get("iconScale", 2);
        gfx.Sb.Draw(art, new Rectangle(x + (box.Width - art.Width * scale) / 2, y + (box.Height - art.Height * scale) / 2, art.Width * scale, art.Height * scale), Color.White);
        gfx.Sb.Draw(gfx.Tex("ui/etip_icon_shade.png"), new Vector2(x, y), Color.White);
    }

    // One requirement line, after a small square bullet.
    private void Req(UiGfx gfx, int x, int y, string text)
    {
        var tex = gfx.Ui.GetSmall(text);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(x, y + tex.Height / 2 + _lay.Get("tipReqDotDy", -2),
            _lay.Get("tipReqDotW", 4), _lay.Get("tipReqDotH", 4)), new Color(170, 220, 60));
        Text(gfx, text, x + _lay.Get("tipReqTextX", 8), y, White);
    }

    // The exp of a symbol as "x / y ( z% )" (the bar's tip and the tooltip's Item EXP line): the share is a whole percent, cut.
    public static string ExpText(ArcaneSymbolSlot symbol) =>
        $"{symbol.Exp} / {ArcaneSymbol.NextLevelCost(symbol.Level)} ( {symbol.Exp * 100 / ArcaneSymbol.NextLevelCost(symbol.Level)}% )";

    // The frame art: a top, a stretched middle, a bottom.
    private static void Frame(UiGfx gfx, string stem, int x, int y, int h)
    {
        var top = gfx.Tex($"ui/{stem}_top.png");
        var mid = gfx.Tex($"ui/{stem}_mid.png");
        var btm = gfx.Tex($"ui/{stem}_btm.png");
        gfx.Sb.Draw(top, new Vector2(x, y), Color.White);
        gfx.Sb.Draw(mid, new Rectangle(x, y + top.Height, top.Width, h - top.Height - btm.Height), Color.White);
        gfx.Sb.Draw(btm, new Vector2(x, y + h - btm.Height), Color.White);
    }

    private static void Line(UiGfx gfx, string stem, int x, int y) =>
        gfx.Sb.Draw(gfx.Tex($"ui/{stem}_line.png"), new Vector2(x, y), Color.White);

    // Draws one run of text; returns its width, so the next run of the row starts after it.
    private static int Text(UiGfx gfx, string text, int x, int y, Color color)
    {
        var tex = gfx.Ui.GetSmall(text);
        gfx.Sb.Draw(tex, new Vector2(x, y), color);
        return tex.Width;
    }

    // px 0 is the small tip font, the others a sized font.
    private static void Centered(UiGfx gfx, string text, int x, int w, int y, Color color, int px)
    {
        var tex = px == 0 ? gfx.Ui.GetSmall(text) : gfx.Ui.GetSized(text, px);
        gfx.Sb.Draw(tex, new Vector2(x + (w - tex.Width) / 2, y), color);
    }
}
