using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The skill window: the official MapleStory skill window (UIWindow2.img/Skill/main).
// The frame, the page tabs, the two columns of skill cells and the button row are WZ
// art; the text is baked from the skill data. No skill points: every skill stands at
// its max level.
public partial class MushTownGame
{
    // Every number of this window lives in layouts/panel-skill.json.
    internal static readonly PanelLayout _skillLay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-skill.json"));

    // The window box (the official art is 318x361).
    private static int SkillW => _skillLay.Get("w", 318);
    private static int SkillBodyH => _skillLay.Get("h", 361);

    // The window art (MushTown.Exporter ExportSkillUi). Missing files fail loud.
    private static readonly string[] SkillFiles = new[]
    {
        "skill_bg.png", "skill_panel.png", "skill_bar.png", "skill_row.png", "skill_blank.png",
        "skill_tab0.png", "skill_tab1.png", "skill_tab2.png", "skill_tab3.png", "skill_tab4.png", "skill_tab5.png",
        "skill_tabsel0.png", "skill_tabsel1.png", "skill_tabsel2.png", "skill_tabsel3.png", "skill_tabsel4.png", "skill_tabsel5.png",
        "skill_tabdis6.png",
        "skill_bt_macro_n.png", "skill_bt_macro_h.png", "skill_bt_macro_p.png",
        "skill_bt_hyper_d.png", "skill_bt_guild_d.png", "skill_bt_alarm_d.png", "skill_bt_sequence_d.png",
        "skill_tip_nw.png", "skill_tip_ne.png", "skill_tip_sw.png", "skill_tip_se.png",
        "skill_tip_n.png", "skill_tip_s.png", "skill_tip_w.png", "skill_tip_e.png",
        "skill_tip_c.png", "skill_tip_dotw.png", "skill_tip_dotc.png", "skill_tip_dote.png", "skill_tip_iconbg.png",
        "skill_book200.png",
    };

    // The skill window pages: the beginner page (the default passives), then the Roman
    // numerals I to V. VI (6) stays gray until the character changes jobs (not made yet). The hyper skills are on page IV.
    private const int SkillTabBeginner = 0;
    private const int SkillTabLast = 5;
    private const int SkillTabVI = 6;
    private const int SkillRows = 7; // the rows of the two columns, the pages scroll by row
    private int _skillScroll;  // the first row shown
    private int _skillWheel;   // the last wheel value the list saw
    private bool _skillDragged;
    private ScrollBar? _skillBar;
    private DefaultPassiveSkillData _passives = new();
    private List<SkillView> _skillPage = new();
    private int SkillScrollMax => Math.Max(0, (_skillPage.Count + 1) / 2 - SkillRows);

    // The name and the book of each page (the blue bar). Fire/Poison has book art on its 1st job page. The names of the Fire/Poison pages are the job names of its four stages (String.wz has no
    // job name table; the Skill.img book names such as "Intro to Magic" are not the job names).
    private static readonly string[] FirePoisonTabNames = { "Legendary Skill", "Magician", "Wizard (Fire, Poison)", "Mage (Fire, Poison)", JobNames.Of(StatTables.FirePoisonMage), "5th Job" };
    private static readonly string?[] FirePoisonTabBooks = { null, "ui/skill_book200.png", null, null, null, null }; // only the 1st job page

    // The job of the character whose skill window this is.
    private int SkillJob => _save?.Slots[_slot]?.Job ?? 0;

    // Where the skill window is (the macro list docks beside it).
    internal Point SkillSpot => _skillDragged ? _skillPos : new Point(_skillLay.Get("x", 326), _skillLay.Get("y", 130));

    private Rectangle SkillRect() => new(0, 0, SkillW, SkillBodyH);
    private Rectangle SkillTitleRect() => new(0, 0, SkillW, _skillLay.Get("titleH", 20));

    // The cells of one page: the default passives or the skills of the job. A skill that WZ marks invisible (Meteor Shower's passive, which is the same skill as the active) has no cell: it still works.
    // A V skill whose node is at level 0 has none either (JobSkills.Listed); SaveMatrixChange builds the page again when a node level changes.
    private List<SkillView> SkillPageOf(int tab) => tab == SkillTabBeginner
        ? _passives.Rows.Select(r => new SkillView(r.Name, r.Icon, r.MaxLevel, r.MaxLevel, r.Desc, r.Effect, 0, true)).ToList()
        : JobSkills.Listed(SkillJob, tab - 1, _wzSkills, NodeLevelOf).Select(id => SkillViewOf(id)!).ToList();

    // One skill as the cell and the tooltip show it: the skill window, the key window and the quick slots all read it from here.
    // Null for an id with no skill (an old save may bind one that is gone).
    internal SkillView? SkillViewOf(int id)
    {
        if (!_wzSkills.TryGetValue(id, out var wz)) return null;
        bool atNode = wz.VSkill || wz.Boost;
        // A V skill and a boost skill show the numbers of their node's level; a CombatOrders skill shows its effective level (its max level, one higher while Decent Combat Orders' V Matrix node has a level, and one more for a passive with the Inner Ability's Passive Skills +Level); any other skill its max level.
        int level;
        if (atNode) level = NodeLevelOf(wz);
        else if (_save?.Slots[_slot] is { } chara)
        {
            var (orders, passive) = LevelBonuses(chara);
            level = wz.LevelAt(orders, passive);
        }
        else level = wz.MaxLevel;
        return new SkillView(wz.Name, wz.Icon, wz.MaxLevel, level, wz.Desc, atNode || wz.CombatOrders ? SkillText.EffectAt(wz, level) : wz.Effect, id, wz.Kind == WzSkillData.KindPassive) { Milestones = wz.Milestones };
    }

    // The skill a key or a quick slot binds: its view, null when the cell binds no skill.
    internal SkillView? SkillViewOn(BindTarget? target) =>
        target is { Kind: BindKind.Skill } skill ? SkillViewOf(skill.Id) : null;

    private void BuildSkillScene()
    {
        if (!_skillDragged) _skillPos = new Point(_skillLay.Get("x", 326), _skillLay.Get("y", 130));
        foreach (string f in SkillFiles) LoadTexture("ui/" + f);
        _skillPage = SkillPageOf(_skillTab);
        foreach (var view in _skillPage) LoadTexture(view.Icon);
        _skillScroll = Math.Min(_skillScroll, SkillScrollMax);
        _skillHost.Clear();
        var body = new GameObject();
        body.Add(new Rect(SkillRect()));
        body.Add(new Picture("ui/skill_bg.png")); // the window frame (the SKILL title is baked in)
        body.Add(new Picture("ui/skill_panel.png", _skillLay.Get("panelX", 6), _skillLay.Get("panelY", 22))); // the light body panel
        var bar = new GameObject();
        bar.Add(new Rect(new Rectangle(_skillLay.Get("barX", 8), _skillLay.Get("barY", 47), _skillLay.Get("barW", 304), _skillLay.Get("barH", 45))));
        bar.Add(new Picture("ui/skill_bar.png", 0, 0)); // the blue bar: the name of the page
        bar.Add(new SkillPageBar(FirePoisonTabNames[_skillTab], FirePoisonTabBooks[_skillTab]));
        body.AddChild(bar);
        if (_skillTab == SkillTabLast) // the V page: the V Matrix banner on the bar opens the Matrix window
        {
            foreach (string state in new[] { "_n", "_h", "_p" }) LoadTexture($"ui/vmatrix_banner{state}.png");
            body.AddChild(UiWindow.ImageButton(new Rectangle(_skillLay.Get("matrixX", 10), _skillLay.Get("matrixY", 52), _skillLay.Get("matrixW", 297), _skillLay.Get("matrixH", 35)),
                "ui/vmatrix_banner", () => ShowWindow(HotkeyAction.VMatrix)));
        }
        for (int t = 0; t <= SkillTabLast; t++)
        {
            int i = t;
            var tb = PanelButton(SkillTabRect(i), "skilltab" + i, () => { _skillTab = i; _skillScroll = 0; }, ButtonKind.Click);
            tb.Add(new SkillTabArt(i, () => _skillTab == i));
            body.AddChild(tb);
        }
        var locked = new GameObject(); // VI: gray, nothing to click
        locked.Add(new Rect(SkillTabRect(SkillTabVI)));
        locked.Add(new Picture("ui/skill_tabdis6.png", 0, _skillLay.Get("tabArtY", 2)));
        body.AddChild(locked);
        BuildSkillCells(body);
        BuildSkillButtons(body);
        body.AddChild(PanelButton(SkillTitleRect(), "", () => { _skillDragged = true; _dragSkill = _uiScene.LastClick - _skillPos; })); // silent, like legacy
        var x = PanelButton(SkillXRect(), "x2", CloseSkillWindow, ButtonKind.Click);
        x.Add(new Picture("ui/hud_statx.png")); // the skill window has no X of its own in the WZ
        body.AddChild(x);
        _skillHost.AddChild(body);
    }

    // Two columns of cells, SkillRows rows. A cell reads its skill from the scroll row (so a
    // scroll needs no rebuild); a cell with no skill is the empty cell art. A job page lets a
    // click pick an active skill up (the strip and the keys take the drop); a passive does not.
    private void BuildSkillCells(GameObject body)
    {
        LoadTexture("ui/inv_scroll_base.png");
        for (int t = 0; t < 3; t++) LoadTexture($"ui/inv_scroll_thumb{t}.png");
        for (int slot = 0; slot < SkillRows * 2; slot++)
        {
            int i = slot;
            SkillView? View() => _skillScroll * 2 + i < _skillPage.Count ? _skillPage[_skillScroll * 2 + i] : null;
            var cell = new GameObject();
            cell.Add(new Rect(SkillCellRect(i)));
            if (_skillTab != SkillTabBeginner)
            {
                cell.Add(new Button { Kind = ButtonKind.Click, OnClick = () => PickUpSkill(View()) });
                cell.Add(new Grab(() => CanPickUp(View())));
            }
            cell.Add(new SkillCell(View, v => TimerOf(v.SkillId)));
            cell.Add(new SkillTip(View));
            body.AddChild(cell);
        }
        var scroll = new ScrollBar(
            () => (float)_skillScroll / Math.Max(1, SkillScrollMax),
            value => _skillScroll = (int)MathF.Round(value * SkillScrollMax),
            () => SkillScrollMax > 0,
            "ui/inv_scroll_base.png", "ui/inv_scroll_thumb", _skillLay.Get("scrollThumbH", 28));
        _skillBar = scroll;
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_skillLay.Get("scrollX", 297), _skillLay.Get("scrollY", 92),
            _skillLay.Get("scrollW", 5), SkillRows * _skillLay.Get("rowPitch", 34))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => scroll.Grab(_uiScene.LastClick.Y) });
        o.Add(scroll);
        body.AddChild(o);
    }

    // The button row under the cells: only MACRO NOTIFIER is lit, and it opens the macro list.
    // The others show their gray art.
    private void BuildSkillButtons(GameObject body)
    {
        int y = _skillLay.Get("btnY", 336);
        foreach (var (art, key) in new[] { ("hyper", "hyperX"), ("guild", "guildX"), ("alarm", "alarmX"), ("sequence", "sequenceX") })
        {
            var gray = new GameObject();
            gray.Add(new Rect(new Rectangle(_skillLay.Get(key, 8), y, _skillLay.Get("grayW", 50), _skillLay.Get("btnH", 16))));
            gray.Add(new Picture($"ui/skill_bt_{art}_d.png", 0, 0));
            body.AddChild(gray);
        }
        var macro = new GameObject();
        macro.Add(new Rect(new Rectangle(_skillLay.Get("macroX", 220), y, _skillLay.Get("macroW", 89), _skillLay.Get("btnH", 16))));
        macro.Add(new Button { LegacyId = "skillmacro", Kind = ButtonKind.Click, OnClick = OpenMacroList });
        macro.Add(new Image("ui/skill_bt_macro"));
        body.AddChild(macro);
    }

    private static bool CanPickUp(SkillView? view) => view is { Passive: false };

    private void PickUpSkill(SkillView? view)
    {
        if (CanPickUp(view)) Hold(new BindTarget(BindKind.Skill, view!.SkillId));
    }

    // A skill in hand dropped back on its own cell: the grab is cancelled (the hand clears, nothing changes).
    private bool DropOnOwnSkillCell(int gx, int gy, BindTarget target) =>
        target.Kind == BindKind.Skill && _uiScene.TopAt(gx, gy)?.Get<SkillCell>() is { SkillId: var id } && id == target.Id;

    // The countdown of a skill, for the skill window, the quick slots and the key window: the cooldown left while it runs, else nothing. The fighter keeps only what is left: the whole time comes
    // from the data, and only when something is left (an id with nothing running, a default passive (0) or an old key id, asks the data nothing).
    internal SkillTimer TimerOf(int id) =>
        _combat.Fighter.Cooldowns.TryGetValue(id, out float cd) && cd > 0
            ? new SkillTimer(cd, SkillCost.CutMs(SkillCost.CooldownMs(_wzSkills[id], WzLv(_wzSkills[id]), CharaPassives()), CdrSeconds)) // the whole time the cast started (the Cooldown Reduction seconds cut it)
            : default;

    // The wheel scrolls the cells while the mouse is over the window: one notch is one row.
    private void UpdateSkillWheel()
    {
        int wheel = _hud.Input.Wheel;
        bool over = _showSkill && RootOf(_uiScene.Hovered) == _skillHost;
        if (!over) { _skillWheel = wheel; return; }
        int notches = (wheel - _skillWheel) / 120;
        _skillWheel = wheel;
        _skillScroll = Math.Clamp(_skillScroll - notches, 0, SkillScrollMax);
    }

    // The skill window closes. A skill a click picked up stays in hand: the
    // quick slot strip and the keys are drop areas with or without this window.
    private void CloseSkillWindow()
    {
        _showSkill = false;
        _dragSkill = null;
        _dragStartSkill = null;
    }

    // Skill window page tabs (the beginner tab and the Roman numerals under the title).
    private Rectangle SkillTabRect(int t) => new(_skillLay.Get("tabX", 10) + t * _skillLay.Get("tabStep", 26),
        _skillLay.Get("tabY", 27), _skillLay.Get("tabW", 25), _skillLay.Get("tabH", 20));

    // One cell of the two columns (the cell art is cut to this height).
    private Rectangle SkillCellRect(int slot)
    {
        int pitch = _skillLay.Get("rowPitch", 34);
        return new Rectangle(_skillLay.Get("listX", 8) + slot % 2 * _skillLay.Get("colStep", 142),
            _skillLay.Get("listY", 92) + slot / 2 * pitch, _skillLay.Get("cellW", 140), pitch);
    }

    private Rectangle SkillXRect() => new(SkillRect().Width - _skillLay.Get("closeX", 15) - 11,
        _skillLay.Get("closeY", 2), 11, 11);
}

// One skill of a page, as the cell and the tooltip show it: a job skill or a default
// passive (SkillId 0). The numbers are those of Level (the max level, or the node level of a V skill or a boost skill), read once when the page is built.
// Milestones are the orange rows under the description ("Lv. 20 - Max Targets: +1": a boost skill's).
public sealed record SkillView(string Name, string Icon, int MaxLevel, int Level,
    IReadOnlyList<string> Desc, IReadOnlyList<string> Effect, int SkillId, bool Passive)
{
    public IReadOnlyList<string> Milestones { get; init; } = Array.Empty<string>();
}

// One page tab: the official Roman numeral art (the selected tab is orange).
public sealed class SkillTabArt : Component, IDrawable
{
    private readonly int _index;
    private readonly Func<bool> _selected;
    public SkillTabArt(int index, Func<bool> selected) { _index = index; _selected = selected; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        bool sel = _selected();
        gfx.Sb.Draw(gfx.Tex(sel ? $"ui/skill_tabsel{_index}.png" : $"ui/skill_tab{_index}.png"),
            new Vector2(r.X, r.Y + (sel ? 0 : MushTownGame._skillLay.Get("tabArtY", 2))), Color.White);
    }
}

// The blue bar: the book of the page and its name, centered.
public sealed class SkillPageBar : Component, IDrawable
{
    private readonly string _name;
    private readonly string? _book;
    public SkillPageBar(string name, string? book) { _name = name; _book = book; }
    public void Draw(UiGfx gfx)
    {
        var lay = MushTownGame._skillLay;
        var r = Owner.Get<Rect>()!.Screen;
        if (_book != null)
            gfx.Sb.Draw(gfx.Tex(_book), new Vector2(r.X + lay.Get("bookX", 6), r.Y + lay.Get("bookY", 7)), Color.White);
        var name = gfx.Ui.GetSmall(_name);
        gfx.Sb.Draw(name, new Vector2(r.X + lay.Get("barNameX", 171) - name.Width / 2, r.Y + lay.Get("barNameY", 14)), Color.White);
    }
}

// One cell of the list: the official cell art (or the empty cell), the icon, the name
// and the max level. The icon carries the countdown of the skill (TimerOverlay).
public sealed class SkillCell : Component, IDrawable
{
    private readonly Func<SkillView?> _view;
    private readonly Func<SkillView, SkillTimer> _timer;
    public SkillCell(Func<SkillView?> view, Func<SkillView, SkillTimer> timer) { _view = view; _timer = timer; }
    public int SkillId => _view()?.SkillId ?? 0;
    public void Draw(UiGfx gfx)
    {
        var lay = MushTownGame._skillLay;
        var r = Owner.Get<Rect>()!.Screen;
        var view = _view();
        var art = gfx.Tex(view == null ? "ui/skill_blank.png" : "ui/skill_row.png");
        gfx.Sb.Draw(art, r, new Rectangle(0, 0, art.Width, r.Height), Color.White);
        if (view == null) return;
        var icon = gfx.Tex(view.Icon);
        int iconX = r.X + lay.Get("rowIconX", 1), iconY = r.Y + lay.Get("rowIconY", 0);
        gfx.Sb.Draw(icon, new Vector2(iconX, iconY), Color.White);
        TimerOverlay.Draw(gfx, new Rectangle(iconX, iconY, icon.Width, icon.Height), _timer(view));
        int textW = lay.Get("rowRightX", 136) - lay.Get("rowNameX", 38);
        gfx.Sb.Draw(Text.Fit(gfx, view.Name, textW), new Vector2(r.X + lay.Get("rowNameX", 38), r.Y + lay.Get("rowNameY", 3)), new Color(30, 30, 40));
        gfx.Sb.Draw(gfx.Ui.GetSmall(view.Level.ToString()), new Vector2(r.X + lay.Get("rowSubX", 38), r.Y + lay.Get("rowSubY", 19)), new Color(105, 105, 115));
    }
}

// The hover box of a cell (the official skill tooltip frame): the name, the icon in its frame,
// the master level and the description, then a dotted line, the current level and the effect.
// The tip layer draws it next to the cursor.
public sealed class SkillTip : Component
{
    // The colour of the milestone rows (WZ colours them with #c: orange in the reference picture).
    private static readonly Color MilestoneInk = new(255, 153, 0);

    private readonly Func<SkillView?> _view;
    public SkillTip(Func<SkillView?> view) => _view = view;

    // The tip of this cell as measured (null: the cell shows no skill now). The tip layer's input step asks it to know whether the tip
    // scrolls, and the draw of the same frame draws that measurement.
    internal Body? Layout(UiGfx gfx) => _view() is { } view ? Build(gfx, view) : null;

    // The size of the box of one view and the lines of its text. The width starts at tipW and grows by tipWStep until the box is not taller than the screen, but never past tipMaxW: a long text
    // (Poison Chain's is 30 lines beside the icon at 270 px) widens the box, and a text that is still too tall at tipMaxW stops there and scrolls (TipScroll) instead of measuring wider for ever. Tops: topY = the icon row, lineY = the dotted
    // line, levelY = the first row of the current level and the effect. Header 1 = the "[Current Level]" row is drawn: a V skill at level 0 has no current level and no effect, so no row
    // (the leader's call: the reference picture has no such case). Milestones: the orange rows, one line each (never wrapped: the box grows to the longest); they follow the description after one empty row.
    internal readonly record struct TipBox(int W, List<string> Desc, List<string> Milestones, List<string> Effect, int TopY, int LineY, int LevelY, int Header, int H);

    internal static TipBox Measure(UiText ui, SkillView view, int frameW, int frameH, Func<string, int, int> get)
    {
        int pad = get("tipPad", 12), gap = get("tipLine", 16);
        int textX = pad + frameW + get("tipIconGap", 8);
        int header = view.Level > 0 ? 1 : 0;
        int maxW = get("tipMaxW", 900);
        for (int w = Math.Min(get("tipW", 360), maxW); ; w = Math.Min(w + get("tipWStep", 30), maxW))
        {
            var desc = view.Desc.SelectMany(t => ui.Wrap(t, w - textX - pad)).ToList();
            var milestones = view.Milestones.ToList(); // one line each: Draw widens the box to the longest
            var effect = view.Effect.SelectMany(t => ui.Wrap(t, w - pad * 2)).ToList();
            int topH = Math.Max(frameH, (1 + desc.Count + (milestones.Count > 0 ? 1 + milestones.Count : 0)) * gap); // the master level line, the description and the milestones
            int topY = pad + gap + get("tipTitleGap", 6), lineY = topY + topH + get("tipSectionGap", 8);
            int levelY = lineY + get("tipLineGap", 3) + get("tipSectionGap", 8);
            int h = levelY + (header + effect.Count) * gap + pad;
            if (h <= MushTownGame.GameHeight || w == maxW) return new TipBox(w, desc, milestones, effect, topY, lineY, levelY, header, h);
        }
    }

    // Everything one skill tip draws, measured: the box numbers, the text pictures and the size the tip needs on the screen. Key is the
    // content (the skill, its level and every line), so a changed skill or text starts the scroll again.
    internal sealed record Body(SkillView View, TipBox M, Texture2D Frame, Texture2D Title, List<(Texture2D? Tex, Color Ink)> Side,
        List<Texture2D> Effect, int TextX, int W, string Key)
    {
        public TipSize Size => new(Key, W, M.H);
    }

    // The tip of one view as measured: the skill window and the V Matrix node tip build it the same way.
    internal static Body Build(UiGfx gfx, SkillView view)
    {
        var lay = MushTownGame._skillLay;
        int pad = lay.Get("tipPad", 12);
        var frame = gfx.Tex("ui/skill_tip_iconbg.png");
        var m = Measure(gfx.Ui, view, frame.Width, frame.Height, lay.Get);
        int textX = pad + frame.Width + lay.Get("tipIconGap", 8);
        var title = gfx.Ui.GetSmall(view.Name);
        var side = new List<(Texture2D? Tex, Color Ink)> { (gfx.Ui.GetSmall($"[Master Level: {view.MaxLevel}]"), Color.White) };
        foreach (string wrapped in m.Desc)
            side.Add((gfx.Ui.GetSmall(wrapped), new Color(221, 221, 226)));
        if (m.Milestones.Count > 0) side.Add((null, Color.White)); // the empty row between the description and the milestones
        foreach (string wrapped in m.Milestones)
            side.Add((gfx.Ui.GetSmall(wrapped), MilestoneInk));
        var effect = m.Effect.Select(gfx.Ui.GetSmall).ToList();
        // The wrap measures a little narrower than the drawn text: the box grows to the widest line, the title included.
        int w = Math.Max(m.W, Math.Max(textX + side.Max(l => l.Tex?.Width ?? 0) + pad, effect.Count == 0 ? 0 : effect.Max(t => t.Width) + pad * 2));
        w = Math.Max(w, pad + lay.Get("tipTitleX", 10) + title.Width + pad);
        string key = $"skill:{view.SkillId}:{view.Level}:{view.Name}\n{string.Join("\n", view.Desc)}\n{string.Join("\n", view.Milestones)}\n{string.Join("\n", view.Effect)}";
        return new Body(view, m, frame, title, side, effect, textX, w, key);
    }

    // Draws a measured tip at the pointer's corner, moved by the scroll offset when it is taller or wider than the screen.
    internal static void Draw(UiGfx gfx, TipAnchor anchor, Body body, TipScroll scroll)
    {
        var lay = MushTownGame._skillLay;
        int pad = lay.Get("tipPad", 12), gap = lay.Get("tipLine", 16);
        var (view, m, frame, title, side, effect, textX, w, _) = body;
        int titleY = pad, topY = m.TopY, lineY = m.LineY, levelY = m.LevelY, header = m.Header;
        var box = scroll.Box(gfx, anchor, body.Size);
        NineSlice.Draw(gfx, "skill_tip", box);
        int dot = lay.Get("tipDot", 5);
        gfx.Sb.Draw(gfx.Pixel, new Rectangle(box.X + pad, box.Y + titleY + lay.Get("tipDotY", 5), dot, dot), new Color(90, 200, 240)); // the dot before the name
        gfx.Sb.Draw(title, new Vector2(box.X + pad + lay.Get("tipTitleX", 10), box.Y + titleY), Color.White);
        gfx.Sb.Draw(frame, new Vector2(box.X + pad, box.Y + topY), Color.White);
        var icon = gfx.Tex(view.Icon);
        int iconW = icon.Width * lay.Get("tipIconScale", 2), iconH = icon.Height * lay.Get("tipIconScale", 2);
        gfx.Sb.Draw(icon, new Rectangle(box.X + pad + (frame.Width - iconW) / 2, box.Y + topY + (frame.Height - iconH) / 2, iconW, iconH), Color.White);
        int y = box.Y + topY;
        foreach (var (tex, ink) in side)
        {
            if (tex != null) gfx.Sb.Draw(tex, new Vector2(box.X + textX, y), ink);
            y += gap;
        }
        var west = gfx.Tex("ui/skill_tip_dotw.png"); var centre = gfx.Tex("ui/skill_tip_dotc.png"); var east = gfx.Tex("ui/skill_tip_dote.png");
        int x0 = box.X + pad, x1 = box.Right - pad;
        gfx.Sb.Draw(west, new Vector2(x0, box.Y + lineY), Color.White);
        gfx.Sb.Draw(centre, new Rectangle(x0 + west.Width, box.Y + lineY, x1 - x0 - west.Width - east.Width, centre.Height), Color.White);
        gfx.Sb.Draw(east, new Vector2(x1 - east.Width, box.Y + lineY), Color.White);
        y = box.Y + levelY;
        if (header > 0) gfx.Sb.Draw(gfx.Ui.GetSmall($"[Current Level: {view.Level}]"), new Vector2(box.X + pad, y), Color.White);
        y += header * gap;
        foreach (var tex in effect)
        {
            gfx.Sb.Draw(tex, new Vector2(box.X + pad, y), Color.White);
            y += gap;
        }
        scroll.DrawHint(gfx, body.Size, box);
    }
}
