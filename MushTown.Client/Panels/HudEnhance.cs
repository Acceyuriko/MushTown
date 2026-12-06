using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Which page of the enhancement window is open: the three type entries down the frame's left side.
public enum EnhancePage { Star, Flame, Potential }

// The equipment enhancement window (Enchant.img): one 565x720 frame, the list of three types down its left side and one
// page per type. This ticket is the shell: the pages show what one worn piece carries (Star Force stars, four flame
// lines, the potential grade and three lines) and every action button is the official disabled picture with no click.
// Who fills what next:
//   - Star Force ticket T-20261114000513: rolls the odds, spends the meso, adds the stats. The odds and the meso shown
//     here come from StarForceTable for the display only. At 30 stars (the table's max) this page draws no odds box,
//     rows, cost box or meso line: the 30-star MAX line belongs to T-20261114000513.
//   - Flame ticket T-20261114000514: the reroll. Its flame item and price are not named yet, so the box under the four
//     lines stays empty.
//   - Potential ticket T-20261114000515: the cubes. Same: the grade bar and the lines show, the cost box stays empty.
// Neither ticket has a manual/automatic switch here: the user decided on 2026-12-06 that the window has no automatic
// enhancement (recorded in this ticket and in T-20261114000513).
// The piece: the official window takes an item dragged in. This ticket has no drag target, so a click on the item
// picture walks through the worn pieces (a shot starts at the first one).
public sealed class EnhanceWindow : UiWindow
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-enhance.json"));

    // The dashed frame the page art bakes around the piece: also the picture's click target.
    private const int ItemFrame = 94;

    private readonly MushTownGame _game;
    private EnhancePage _page = EnhancePage.Star;
    private int _wornIndex; // which worn piece the window shows

    public EnhanceWindow(MushTownGame game) : base(HotkeyAction.EnhanceEquip) => _game = game;

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 565), _lay.Get("h", 720));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 22));
    public override Point LayoutPos() => new(_lay.Get("x", 400), _lay.Get("y", 24));

    // The shot opens a page directly (its --tab).
    public void ShowPage(EnhancePage page)
    {
        _page = page;
        Dirty = true;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect()));
        root.Add(new Picture("ui/ench_bg.png", _lay.Get("bgX", 0), _lay.Get("bgY", 0)));
        // The Mesos Owned field the frame bakes at its bottom left: the purse of this character, shown only (no page
        // spends it in this ticket). The WZ vector:meso (73,701) is the centre of that field.
        Row(root, _lay.Get("mesoX", 0), _lay.Get("mesoY", 695), _lay.Get("mesoW", 146),
            () => _game.Meso.ToString("#,##0"), TextAlign.Center, Color.White, LabelFont.SmallBold);
        int pageX = _lay.Get("pageX", 147), pageY = _lay.Get("pageY", 0);
        root.Add(new Picture(PageArt(), pageX, pageY));
        AddTabs(root);
        // The page container holds the whole page's Rect, so it must sit under the title drag bar and the close button:
        // add it first, then those two, or its full rect catches the click and the X never gets it.
        var page = new GameObject();
        page.Add(new Rect(new Rectangle(pageX, pageY, 418, 720))); // page-local coords below, exactly as the WZ vectors give them
        root.AddChild(page);
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));
        root.AddChild(FixedButton(CloseRect(), "ui/ench_close.png", () => Show = false));
        AddPiece(page);
        if (_page == EnhancePage.Star) AddStarPage(page);
        else if (_page == EnhancePage.Flame) AddFlamePage(page);
        else AddPotentialPage(page);
        Host.AddChild(root);
    }

    private string PageArt() => _page switch
    {
        EnhancePage.Flame => "ui/ench_page_flame.png",
        EnhancePage.Potential => "ui/ench_page_pot.png",
        _ => "ui/ench_page_star.png",
    };

    private Rectangle CloseRect() => new(_lay.Get("closeX", 542), _lay.Get("closeY", 12),
        _lay.Get("closeW", 11), _lay.Get("closeH", 11));

    // One type entry: the lit art while its page is open, the plain art otherwise.
    private void AddTabs(GameObject root)
    {
        foreach ((EnhancePage page, string stem, int i) in new[]
        {
            (EnhancePage.Star, "ench_tab_star", 0), (EnhancePage.Flame, "ench_tab_flame", 1), (EnhancePage.Potential, "ench_tab_pot", 2),
        })
        {
            var o = new GameObject();
            o.Add(new Rect(new Rectangle(_lay.Get("tabX", 13), _lay.Get("tabY", 66) + i * _lay.Get("tabStep", 62),
                _lay.Get("tabW", 120), _lay.Get("tabH", 59))));
            o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _page = page; Dirty = true; } });
            string art = $"ui/{stem}_{(_page == page ? "s" : "n")}.png";
            o.Add(new Picture(art, 0, 0));
            root.AddChild(o);
        }
    }

    // The piece on every page: its picture at its native size times the WZ itemIconScale (2: a 33x32 icon is drawn
    // 66x64, a whole multiple, so the official art is never stretched), centred in the dashed frame, and its name.
    private void AddPiece(GameObject page)
    {
        int id = Piece();
        if (id == 0) return;
        var data = _game.Items[id];
        var icon = new GameObject();
        icon.Add(new Rect(new Rectangle(_lay.Get("itemIconX", 162), _lay.Get("itemIconY", 64), ItemFrame, ItemFrame)));
        icon.Add(new Button { Kind = ButtonKind.Click, OnClick = NextPiece });
        icon.Add(new InvItem(() => data.Image, scale: _lay.Get("itemIconScale", 2)));
        page.AddChild(icon);
        int w = _lay.Get("itemNameW", 260);
        Row(page, _lay.Get("itemNameX", 208) - w / 2, _lay.Get("itemNameY", 160), w, () => data.Name, TextAlign.Center,
            Color.White, LabelFont.ItemName);
    }

    // The worn pieces walk in the order of the equipment list; the shot starts at the first.
    private void NextPiece()
    {
        _wornIndex++;
        Dirty = true;
    }

    // The item id of the piece on show, 0 = nothing worn.
    private int Piece()
    {
        var worn = EquipSlots.Worn(_game.Chara!, _game.Items);
        return worn.Count == 0 ? 0 : worn[_wornIndex % worn.Count].Id;
    }

    // What the piece carries, or null when it was never enhanced: every page reads 0 stars and no lines then.
    private EquipEnhance? Enhance()
    {
        int id = Piece();
        return id == 0 ? null : _game.Chara!.Enhance?.GetValueOrDefault(id);
    }

    private void AddStarPage(GameObject page)
    {
        int stars = Enhance()?.Stars ?? 0;
        Art(page, _lay.Get("starBoxX", 66), _lay.Get("starBoxY", 242), "ui/ench_star_summary.png");
        int step = _lay.Get("starStep", 9);
        for (int i = 0; i < StarForceTable.MaxStars; i++)
            Art(page, _lay.Get("starX", 74) + i * step, _lay.Get("starY", 255),
                i < stars ? "ui/ench_star_n.png" : "ui/ench_star_e.png");

        // The odds of the next star and its meso, straight from the table. The rows sit centred in the box below its
        // baked title: the odds labels start at x=160, the odds values are right-aligned to the shared 300 line (so the
        // percent signs line up), and the meso amount shares that line. 30 stars is the top of the table and there is
        // no next star, so those boxes and rows are not drawn at all.
        if (stars < StarForceTable.MaxStars)
        {
            Art(page, _lay.Get("probX", 10), _lay.Get("probY", 465), "ui/ench_star_prob.png");
            var next = StarForceTable.Step(stars);
            int rowY = _lay.Get("probRowY", 478), rowStep = _lay.Get("probRowStep", 16);
            int nameX = _lay.Get("probNameX", 160), nameW = _lay.Get("probNameW", 100);
            int valueRight = _lay.Get("probValueRight", 300), valueW = _lay.Get("probValueW", 120);
            string[] names = { "Success", "Failure", "Destroy" };
            string[] values = { Percent(next.Success), Percent(next.Fail), Percent(next.Destroy) };
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i], value = values[i]; // a per-iteration copy: the row reads it every frame
                int y = rowY + i * rowStep;
                Row(page, nameX, y, nameW, () => name, TextAlign.Left, Grey);
                Row(page, valueRight - valueW, y, valueW, () => value, TextAlign.Right, Color.White, LabelFont.SmallBold);
            }

            Art(page, _lay.Get("costX", 10), _lay.Get("costY", 539), "ui/ench_star_cost.png");
            int costY = _lay.Get("costRowY", 556);
            Art(page, _lay.Get("costIconX", 210), _lay.Get("costIconY", 550), "ui/shop_meso.png"); // 12x12, centre (216,556)
            int costRight = _lay.Get("costValueRight", 300), costW = _lay.Get("costValueW", 120);
            Row(page, costRight - costW, costY, costW, () => next.Cost.ToString("#,##0"), TextAlign.Right,
                Color.White, LabelFont.SmallBold);
            Row(page, _lay.Get("costMesosX", 302), costY, _lay.Get("costMesosW", 60), () => "Mesos", TextAlign.Left, Grey);
        }

        // The Safeguard toggle: the official label box and its switch (the dark n art is the official 5-star look; the
        // bright c art waits for the star force ticket T-20261114000513).
        Art(page, _lay.Get("guardBoxX", 111), _lay.Get("guardBoxY", 579), "ui/ench_guard_box.png");
        Art(page, _lay.Get("guardX", 278), _lay.Get("guardY", 584), "ui/ench_guard_n.png");
        DeadButton(page, "ui/ench_btn_star_d.png");
    }

    private void AddFlamePage(GameObject page)
    {
        var flame = Enhance()?.Flame ?? new List<EnhanceLine>();
        Art(page, _lay.Get("flameBoxX", 10), _lay.Get("flameBoxY", 271), "ui/ench_flame_stat.png");
        int rowY = _lay.Get("flameRowY", 306), step = _lay.Get("flameRowStep", 19);
        int nameW = _lay.Get("flameNameW", 150), nameR = _lay.Get("flameNameAlignR", 205);
        int valueW = _lay.Get("flameValueW", 160);
        for (int i = 0; i < flame.Count; i++)
        {
            var line = flame[i];
            int y = rowY + i * step;
            Row(page, nameR - nameW, y, nameW, () => KeyName(line.Key), TextAlign.Right, Grey);
            Row(page, _lay.Get("flameValueRight", 300) - valueW, y, valueW, () => Amount(line), TextAlign.Right, Grey);
        }
        Art(page, _lay.Get("flameCostX", 11), _lay.Get("flameCostY", 491), "ui/ench_flame_cost.png");
        DeadButton(page, "ui/ench_btn_flame_d.png");
    }

    private void AddPotentialPage(GameObject page)
    {
        var enh = Enhance();
        var grade = enh?.Grade ?? PotentialGrade.None;
        if (grade != PotentialGrade.None)
            Art(page, _lay.Get("potGradeX", 11), _lay.Get("potGradeY", 261), $"ui/ench_grade_{(int)grade - 1}.png");
        Art(page, _lay.Get("potBoxX", 10), _lay.Get("potBoxY", 291), "ui/ench_pot_stat.png");
        var lines = enh?.Potential ?? new List<EnhanceLine>();
        int rowY = _lay.Get("potRowY", 312), step = _lay.Get("potRowStep", 26), textW = _lay.Get("potTextW", 274);
        int iconX = _lay.Get("potIconX", 105), textX = _lay.Get("potTextX", 126);
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            int y = rowY + i * step;
            if (grade != PotentialGrade.None)
                Art(page, iconX, y + 1, $"ui/ench_gradeicon_{(int)grade - 1}.png"); // 10x10 badge, level with the line
            Row(page, textX, y, textW, () => KeyName(line.Key) + " " + Amount(line), TextAlign.Left, Grey);
        }
        Art(page, _lay.Get("potCostX", 10), _lay.Get("potCostY", 460), "ui/ench_pot_cost.png");
        DeadButton(page, "ui/ench_btn_pot_d.png");
    }

    // The page button is the official disabled picture with no Button component: it cannot be clicked until its own
    // ticket takes it over.
    private void DeadButton(GameObject page, string art)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("btnX", 147), _lay.Get("btnY", 675),
            _lay.Get("btnW", 129), _lay.Get("btnH", 35))));
        o.Add(new Picture(art, 0, 0));
        page.AddChild(o);
    }

    // A picture at its own spot: the art is never stretched, so the rect is only a box for the swallow test.
    private static void Art(GameObject page, int x, int y, string art)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, 1, 1)));
        o.Add(new Picture(art, 0, 0));
        page.AddChild(o);
    }

    private static void Row(GameObject page, int x, int y, int w, Func<string> text, TextAlign align,
        Color ink, LabelFont font = LabelFont.Small)
    {
        var o = new GameObject { NoHit = true };
        o.Add(new Rect(new Rectangle(x, y, w, 12)));
        o.Add(new Text { Value = text, W = w, Align = align, Ink = ink, Font = font });
        page.AddChild(o);
    }

    private static readonly Color Grey = new(190, 208, 211);

    private static string Percent(double pct) => pct.ToString("0.##") + "%";

    // One flame or potential line's number, with the percent sign on a percent record.
    private static string Amount(EnhanceLine line) =>
        (line.Value >= 0 ? "+" : "") + line.Value + (line.Type == StatValueType.PERCENT ? "%" : "");

    // The names a flame or a potential line shows. Only the stat keys this ticket's demo lines carry have a short name;
    // the flame ticket (T-20261114000514) and the potential ticket (T-20261114000515) add the rest with their own tables.
    private static string KeyName(StatKey key) => key switch
    {
        StatKey.INT => "INT",
        StatKey.MAX_HP => "Max HP",
        StatKey.MATT => "Magic ATT",
        _ => key.ToString(),
    };

    private void LoadArt()
    {
        foreach (string f in new[]
        {
            "ench_bg.png", "ench_page_star.png", "ench_page_flame.png", "ench_page_pot.png", "ench_close.png",
            "ench_star_summary.png", "ench_star_prob.png", "ench_star_cost.png", "ench_star_n.png", "ench_star_e.png",
            "ench_guard_box.png", "ench_guard_n.png",
            "ench_btn_star_d.png", "ench_btn_flame_d.png", "ench_btn_pot_d.png",
            "ench_flame_stat.png", "ench_flame_cost.png", "ench_pot_stat.png", "ench_pot_cost.png",
            "ench_grade_0.png", "ench_grade_1.png", "ench_grade_2.png", "ench_grade_3.png",
            "ench_gradeicon_0.png", "ench_gradeicon_1.png", "ench_gradeicon_2.png", "ench_gradeicon_3.png",
            "shop_meso.png",
        })
            _game.LoadTexture("ui/" + f);
        foreach (string stem in new[] { "ench_tab_star", "ench_tab_flame", "ench_tab_pot" })
            foreach (string s in new[] { "n", "s" })
                _game.LoadTexture($"ui/{stem}_{s}.png");
    }
}
