using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The Inner Ability reroll window (UI/UIWindow4.img/AbilitySetting, T-20261210094714): the official 248x408 frame with the rules, the
// PRESETS strip and the Honor EXP Owned / Required labels baked in; the grade title bar, three line bars (each in the color of its own
// line's grade) with their words, a lock overlay over each line, the Honor EXP in hand and the cost of this reroll (both centered down in
// their bars), and the big Use button. A line is a button: one click locks it (a dark layer with a lock; the grade title bar gets its
// lock layer too, because a locked line keeps the grade) and one more unlocks it. A Rare or Epic line can not be locked and draws the greyed
// overlay with no click, and so does a line when two are locked already. The cost follows the grade and the lock count (InnerAbility.
// RerollCost); Use is live while the Honor EXP covers it, then it rerolls (InnerAbility.Reroll: the rules, the draw and the charge are
// that function's) and the page and this window redraw (AbilityChanged). The Inner Ability page's Reset button opens it. Every number of it lives in layouts/panel-ability-reset.json.
public sealed class AbilityResetWindow : UiWindow
{
    private readonly MushTownGame _game;
    private readonly Random _rng = new(); // the client rolls, like the potion cubes and the Star Force
    private readonly bool[] _locked = new bool[InnerAbility.Lines];

    public AbilityResetWindow(MushTownGame game) : base(HotkeyAction.AbilityReset) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-ability-reset.json"));

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 248), _lay.Get("h", 408));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 30));
    public override Point LayoutPos() => new(_lay.Get("x", 559), _lay.Get("y", 180));

    private static string Name(PotentialGrade grade) => grade.ToString().ToLowerInvariant();

    private int LockCount => _locked.Count(l => l);

    // Closing drops the locks: the next time it opens, nothing is picked.
    public override void OnClosed() => Array.Clear(_locked);

    // The --screen innerreset* shots lock lines the way a click does.
    internal void LockForShot(int line)
    {
        _locked[line] = true;
        Dirty = true;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture("ui/abset_bg.png", 0, 0));
        if (_game.Chara is { AbilityLines: { } lines, AbilityGrade: { } grade, Honor: { } honor })
        {
            int gx = _lay.Get("gradeX", 9), gy = _lay.Get("gradeY", 162);
            root.Add(new Picture($"ui/abset_grade_{Name(grade)}.png", gx, gy));
            if (LockCount > 0) root.Add(new Picture("ui/abset_gradelock.png", gx, gy)); // a locked line keeps the grade
            for (int i = 0; i < InnerAbility.Lines; i++) root.AddChild(Line(i, lines[i]));
            long cost = InnerAbility.RerollCost(grade, LockCount);
            int numW = _lay.Get("numW", 120), h = _lay.Get("numBoxH", 21);
            root.AddChild(TextBox(honor.ToString("#,##0"), _lay.Get("pointRight", 227) - numW, _lay.Get("pointBoxY", 292), numW, h, TextAlign.Right, line: TextLine.Middle));
            root.AddChild(TextBox(cost.ToString("#,##0"), _lay.Get("costRight", 227) - numW, _lay.Get("costBoxY", 317), numW, h, TextAlign.Right, line: TextLine.Middle));
            root.AddChild(PopButton(new Rectangle(_lay.Get("useX", 10), _lay.Get("useY", 363), _lay.Get("useW", 228), _lay.Get("useH", 36)),
                "ui/abset_use", honor >= cost, Use));
            root.AddChild(MapWindowParts.TitleDrag(this, TitleRect())); // the top strip drags the window
            int close = _lay.Get("closeSize", 11); // added after the title strip so a click on it closes the window instead of starting a drag
            root.AddChild(ImageButton(new Rectangle(_lay.Get("closeX", 227), _lay.Get("closeY", 10), close, close), "ui/abset_x", Hide));
        }
        Host.AddChild(root);
    }

    // One line: its bar, the lock overlay (a button when this line can be locked or unlocked), its words above them.
    private GameObject Line(int i, AbilityLine line)
    {
        int x = _lay.Get("barX", 9), y = _lay.Get($"bar{i}Y", 194 + i * 21);
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, _lay.Get("barW", 230), _lay.Get("barH", 18))));
        o.Add(new Picture($"ui/abset_bar_{Name(line.Grade)}.png", 0, 0));
        bool canToggle = _locked[i] || InnerAbility.CanLock(line, LockCount); // a locked line can always be unlocked
        string stem = _locked[i] ? "ui/abset_lock" : "ui/abset_unlock";
        if (canToggle)
        {
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _locked[i] = !_locked[i]; Dirty = true; } });
            o.Add(new Image(stem));
        }
        else
            o.Add(new Picture(stem + "_d.png", 0, 0));
        // The words are centered up and down on the bar: the box is the bar's own rows (the WZ OptionPos y is the top of a text box, 2 rows
        // above the middle of an 18 row bar); across they start at the WZ OptionPos x.
        o.AddChild(TextBox(InnerAbility.LineText(line), _lay.Get("textX", 14) - x, 0, _lay.Get("textW", 214), _lay.Get("barH", 18), TextAlign.Left, line: TextLine.Middle));
        return o;
    }

    // Use: the reroll. The button is live only while the Honor EXP covers the cost and a line can be locked only when its grade allows it,
    // so the rules' refusals (InnerAbility.Reroll) can not come from here.
    private void Use()
    {
        InnerAbility.Reroll(_game.Chara!, _locked, _rng);
        _game.AbilityChanged(); // saves, sends the Build and redraws this window and the page
    }

    private void LoadArt()
    {
        var arts = new List<string> { "abset_bg", "abset_gradelock", "abset_x_n", "abset_x_h", "abset_x_p" };
        foreach (string grade in new[] { "rare", "epic", "unique", "legendary" })
        {
            arts.Add($"abset_grade_{grade}");
            arts.Add($"abset_bar_{grade}");
        }
        foreach (string stem in new[] { "abset_lock", "abset_unlock", "abset_use" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" })
                arts.Add(stem + state);
        foreach (string art in arts)
            _game.LoadTexture($"ui/{art}.png");
    }
}
