using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The Inner Ability page (UICharacterInfo.img/local/detailStat/ability, T-20261210094713): the official 246x191 frame with the title
// and the Honor EXP label baked in, the grade title bar (it changes with the total grade), three line bars (each takes the color of its
// own line's grade) with one line of words each (InnerAbility.LineText), and the Honor EXP in hand, centered up and down in its bar. The
// Reset button opens the reroll window (HudAbilityReset.cs). It only shows: the lines and the Honor EXP are CharaSlot's, changed by
// InnerAbility.Reroll. The Character Info window's Ability button opens it and its own X closes it. Every number of it lives in
// layouts/panel-ability.json.
public sealed class AbilityWindow : UiWindow
{
    private readonly MushTownGame _game;
    public AbilityWindow(MushTownGame game) : base(HotkeyAction.Ability) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-ability.json"));

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 246), _lay.Get("h", 191));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 30));
    public override Point LayoutPos() => new(_lay.Get("x", 919), _lay.Get("y", 259));

    private static string Name(PotentialGrade grade) => grade.ToString().ToLowerInvariant();

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture("ui/ability_bg.png", 0, 0));
        if (_game.Chara is { AbilityLines: { } lines, AbilityGrade: { } grade, Honor: { } honor })
        {
            root.Add(new Picture($"ui/ability_title_{Name(grade)}.png", _lay.Get("titleX", 12), _lay.Get("titleY", 34)));
            for (int i = 0; i < InnerAbility.Lines; i++)
            {
                var line = lines[i];
                root.Add(new Picture($"ui/ability_line_{Name(line.Grade)}.png", _lay.Get("lineX", 13), _lay.Get($"line{i}Y", 66 + i * 20)));
                root.AddChild(Words(InnerAbility.LineText(line), _lay.Get("textX", 17), _lay.Get($"text{i}Y", 70 + i * 20), _lay.Get("textW", 210), TextAlign.Left));
            }
            // The number is centered across on the WZ spot (115, the middle of the strip right of the baked label) and down on the bar the art
            // draws (pointBoxY / pointBoxH are that bar's rows: the WZ spot is the top of a text box, not the middle of the bar).
            int pointW = _lay.Get("pointW", 106);
            root.AddChild(TextBox(honor.ToString("#,##0"), _lay.Get("pointX", 115) - pointW / 2, _lay.Get("pointBoxY", 162), pointW,
                _lay.Get("pointBoxH", 21), TextAlign.Center, line: TextLine.Middle));
            root.AddChild(ImageButton(new Rectangle(_lay.Get("resetX", 172), _lay.Get("resetY", 161), _lay.Get("resetW", 66), _lay.Get("resetH", 24)),
                "ui/ability_reset", _game.ToggleAbilityResetWindow));
            root.AddChild(MapWindowParts.TitleDrag(this, TitleRect())); // the top strip drags the window
            int close = _lay.Get("closeSize", 11); // added after the title strip so a click on it closes the window instead of starting a drag
            root.AddChild(ImageButton(new Rectangle(_lay.Get("closeX", 225), _lay.Get("closeY", 11), close, close), "ui/ability_x", Hide));
        }
        Host.AddChild(root);
    }

    private static GameObject Words(string value, int x, int y, int w, TextAlign align) =>
        TextBox(value, x, y, w, _lay.Get("textH", 12), align);

    private void LoadArt()
    {
        foreach (string art in new[]
        {
            "ability_bg", "ability_reset_n", "ability_reset_h", "ability_reset_p",
            "ability_title_rare", "ability_title_epic", "ability_title_unique", "ability_title_legendary",
            "ability_line_rare", "ability_line_epic", "ability_line_unique", "ability_line_legendary",
            "ability_x_n", "ability_x_h", "ability_x_p",
        })
            _game.LoadTexture($"ui/{art}.png");
    }
}

// The game side of the Inner Ability page: the way in from the Character Info window.
public partial class MushTownGame
{
    // The Character Info window's Ability button opens the page, and closes it again.
    internal void ToggleAbilityWindow() => ToggleWindow(HotkeyAction.Ability);

    // The Inner Ability page's Reset button opens the reroll window, and closes it again.
    internal void ToggleAbilityResetWindow() => ToggleWindow(HotkeyAction.AbilityReset);
}
