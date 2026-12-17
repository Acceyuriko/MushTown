using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The official system popup (Basic.img/sysPop): a top cap, a stretchable
// middle and a bottom bar that carries the two buttons. The world map uses it
// for its teleport question; the quest window uses the same popup for its own;
// the CASH Utility popup (HudInventory) uses it for rename.
// The button row is centered here, so every caller shares one layout rule.
public static class SysPopUi
{
    public static GameObject Build(Rectangle box, IReadOnlyList<string> lines, Action yes, Action no, PanelLayout lay,
        int? textY = null)
    {
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Panel("ui/wm_pop_top.png", "ui/wm_pop_mid.png", "ui/wm_pop_bottom.png"));
        o.Add(new DragHandle()); // a click on the body (no button or input over it) grabs the popup
        o.Add(new SysPopText
        {
            Y = textY ?? lay.Get("popTextY", 38),
            Step = lay.Get("popTextStep", 17),
            MaxWidth = box.Width - lay.Get("popTextPad", 16),
            Lines = lines,
        });
        int buttonW = lay.Get("popBtnW", 83);
        int gap = lay.Get("popBtnGap", 6);
        int bottomH = lay.Get("popBottomH", 59);
        int whiteTop = lay.Get("popWhiteTop", 3);
        int whiteH = lay.Get("popWhiteH", 46);
        int left = (box.Width - buttonW * 2 - gap) / 2;
        int by = box.Height - bottomH + whiteTop + (whiteH - lay.Get("popBtnH", 26)) / 2;
        o.AddChild(ButtonAt("ui/wm_pop_yes", left, by, yes, lay));
        o.AddChild(ButtonAt("ui/wm_pop_no", left + buttonW + gap, by, no, lay));
        return o;
    }

    // The one-button notice: the same box, one centered OK. The button top is
    // given by the caller (okY), the box art carries the rest.
    public static GameObject BuildOk(Rectangle box, IReadOnlyList<string> lines, Action ok, int textY, int textStep, int textPad, int okY, int fontPx, PanelLayout lay)
    {
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Panel("ui/wm_pop_top.png", "ui/wm_pop_mid.png", "ui/wm_pop_bottom.png"));
        o.Add(new DragHandle()); // a click on the body (no button or input over it) grabs the popup
        o.Add(new SysPopText { Y = textY, Step = textStep, MaxWidth = box.Width - textPad, Lines = lines, FontPx = fontPx });
        int buttonW = lay.Get("popBtnW", 83);
        o.AddChild(ButtonAt("ui/wm_pop_yes", (box.Width - buttonW) / 2, okY, ok, lay));
        return o;
    }

    private static GameObject ButtonAt(string stem, int x, int y, Action onClick, PanelLayout lay)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, lay.Get("popBtnW", 83), lay.Get("popBtnH", 26))));
        o.Add(new Button { LegacyId = stem, Kind = ButtonKind.Click, OnClick = onClick }); // a non-empty id is the hover tick (the host loop plays it on entry)
        o.Add(new Image(stem)); // the official button art already carries its label
        return o;
    }

    // The shared number-input popup: the NPC shop uses it for buy/sell, the
    // inventory for dropping a stack. The caller wraps it in its own modal
    // screen blocker when the popup must stop clicks behind it.
    public static GameObject BuildQuantity(Rectangle box, Func<string> title, TextField field,
        Func<long> max, Action confirm, Action cancel, PanelLayout lay, Func<KeyboardState> readKeyboard)
    {
        var o = new GameObject();
        o.Add(new Rect(box));
        o.Add(new Panel("ui/wm_pop_top.png", "ui/wm_pop_mid.png", "ui/wm_pop_bottom.png"));
        o.Add(new DragHandle()); // a click on the body (no button or input over it) grabs the popup
        var fieldBox = new GameObject();
        fieldBox.Add(new Rect(new Rectangle(0, 47, box.Width, 44)));
        fieldBox.Add(new Picture("ui/wm_pop_textbox.png"));
        o.AddChild(fieldBox);
        o.AddChild(TextAt(title, 0, lay.Get("qtyTextY", 34), box.Width, lay.Get("qtyTextH", 17)));
        var input = new GameObject();
        input.Add(new Rect(new Rectangle(lay.Get("qtyFieldX", 48), lay.Get("qtyFieldY", 62),
            lay.Get("qtyFieldW", 200), lay.Get("qtyFieldH", 20))));
        input.Add(field);
        o.AddChild(input);
        o.AddChild(ButtonAt("ui/shop_max",
            lay.Get("qtyMaxX", 250), lay.Get("qtyMaxY", 61),
            lay.Get("qtyMaxW", 41), lay.Get("qtyMaxH", 23), () =>
            {
                field.SetText(max().ToString());
                field.ReplaceOnType = true;
                field.Focus(readKeyboard());
            }));
        o.AddChild(ButtonAt("ui/wm_pop_yes", lay.Get("qtyYesX", 73), lay.Get("qtyYesY", 105), confirm, lay));
        o.AddChild(ButtonAt("ui/wm_pop_no", lay.Get("qtyNoX", 162), lay.Get("qtyNoY", 105), cancel, lay));
        return o;
    }

    private static GameObject ButtonAt(string stem, int x, int y, int w, int h, Action onClick)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Button { LegacyId = stem, Kind = ButtonKind.Click, OnClick = onClick }); // the hover tick, like the popup buttons
        o.Add(new Image(stem));
        return o;
    }

    private static GameObject TextAt(Func<string> value, int x, int y, int w, int h)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Text
        {
            Value = value,
            X = 0,
            W = w,
            Ink = Color.White,
            Line = TextLine.Middle,
            Align = TextAlign.Center,
            Font = LabelFont.Mid,
        });
        return o;
    }
}

// The lines of the popup, centred on the blue body. The list is built once when
// the popup opens, so a redraw does not allocate.
public sealed class SysPopText : Component, IDrawable
{
    public required IReadOnlyList<string> Lines { get; init; }
    public required int Y { get; init; }
    public required int Step { get; init; }
    public required int MaxWidth { get; init; }
    public int FontPx { get; init; } // 0 = the small 12px text; a bigger size comes wrapped by the caller

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int y = r.Y + Y;
        foreach (string line in Lines)
        {
            var t = FontPx > 0 ? gfx.Ui.GetSized(line, FontPx) : Text.Fit(gfx, line, MaxWidth);
            gfx.Sb.Draw(t, new Vector2(r.X + (r.Width - t.Width) / 2, y), Color.White);
            y += Step;
        }
    }
}
