using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// Which page of the enhancement window is open: the three type entries down the frame's left side.
public enum EnhancePage { Star, Flame, Potential }

// The equipment enhancement window (Enchant.img): one 565x720 frame, the list of three types down its left side and one
// page per type. This ticket is the shell: the pages show what one worn piece carries (Star Force stars, four flame
// lines, the potential grade and three lines) and every action button is the official disabled picture with no click.
// Who fills what next:
//   - Star Force ticket T-20261114000513: the mid three blocks are drawn here now (the 2x3x5 30-star strip, the
//     ★NN >>> ★NN+1 box, the six-row bonus table of the piece's star increments); the odds come from StarForceTable,
//     the meso from StarForce.Cost and the table from StarForce.Gain. At 30 stars (the table's max) the page draws no
//     odds box, rows, cost box or meso line and no diff box. The Enhance button and the Safeguard switch are wired here:
//     an attempt pays StarForce.Cost (x3 while Safeguarded), rolls StarForce.Roll and changes the stars locally. The
//     30-star MAX line and the success/failure full-screen show are still to do.
//   - Flame ticket T-20261114000514: the reroll. Its flame item and price are not named yet, so the box under the four
//     lines stays empty.
//   - Potential ticket T-20261114000515: the cubes. Same: the grade bar and the lines show, the cost box stays empty.
// Neither ticket has a manual/automatic switch here: the user decided on 2026-12-06 that the window has no automatic
// enhancement (recorded in this ticket and in T-20261114000513).
// The piece: the official window takes an item dragged in. The player grabs an equipment piece from the equipment or
// inventory panel (the shared pick-up/drop system) and drops it on the item slot below; the three pages then show that
// piece. A click on the slot with an empty hand does nothing.
public sealed class EnhanceWindow : UiWindow
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-enhance.json"));

    // The dashed frame the page art bakes around the piece: also the picture's click target.
    private const int ItemFrame = 94;

    private readonly MushTownGame _game;
    private EnhancePage _page = EnhancePage.Star;
    private int _selectedId; // the piece the window shows; 0 = nothing dropped in yet
    private bool _selectedFromBag; // the piece came from the bag (not the equipment slots): Destroy removes it there
    private bool _safeguard; // the Safeguard switch: only usable at 15-17 stars, off everywhere else
    private readonly Random _rng = new();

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
        if (Piece() != 0)
        {
            if (_page == EnhancePage.Star) AddStarPage(page);
            else if (_page == EnhancePage.Flame) AddFlamePage(page);
            else AddPotentialPage(page);
        }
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

    // The item slot on every page: the dashed frame baked in the page art. It always has a hit box (the drop target the
    // shared pick-up/drop system uses). With a piece dropped in, its picture sits at its native size times the WZ
    // itemIconScale (2: a 33x32 icon is drawn 66x64, a whole multiple, so the official art is never stretched) and its
    // name is centred in the name plate under the frame.
    private void AddPiece(GameObject page)
    {
        var slot = new GameObject();
        slot.Add(new Rect(new Rectangle(_lay.Get("itemIconX", 162), _lay.Get("itemIconY", 64), ItemFrame, ItemFrame)));
        page.AddChild(slot);
        int id = Piece();
        if (id == 0) return;
        var data = _game.Items[id];
        slot.Add(new InvItem(() => data.Image, scale: _lay.Get("itemIconScale", 2)));
        int w = _lay.Get("itemNameW", 260);
        // The name sits centred in the rounded name plate the page bakes under the item frame: its box is the plate's
        // vertical span (itemNameTop/itemNameH), so the cap band centres on the plate instead of a fixed 12px row.
        var name = new GameObject { NoHit = true };
        name.Add(new Rect(new Rectangle(_lay.Get("itemNameX", 200) - w / 2, _lay.Get("itemNameTop", 180), w,
            _lay.Get("itemNameH", 30))));
        name.Add(new Text
        {
            Value = () => data.Name,
            W = w,
            Align = TextAlign.Center,
            Ink = Color.White,
            Font = LabelFont.ItemName
        });
        page.AddChild(name);
    }

    // The game dropped a piece in (the shared pick-up/drop system): show it and rebuild the page. fromBag says which
    // container it came from, so a Destroy removes it from the right one.
    public void SelectPiece(int id, bool fromBag)
    {
        _selectedId = id;
        _selectedFromBag = fromBag;
        Dirty = true;
    }

    // The screen box of the item slot: the drop check reads it (the page canvas sits at pageX/pageY inside the frame).
    private Rectangle ItemSlotBox() => OnScreen(new Rectangle(
        _lay.Get("pageX", 147) + _lay.Get("itemIconX", 162), _lay.Get("pageY", 0) + _lay.Get("itemIconY", 64),
        ItemFrame, ItemFrame));

    public bool ItemSlotContains(int gx, int gy) => ItemSlotBox().Contains(gx, gy);

    // The pieces the window takes: any non-cash enhanceable equip, any slot (weapon or armor), never a cash cosmetic.
    public bool CanEnhancePiece(int id) =>
        _game.Items.TryGetValue(id, out var data) && data.Slot != null && !data.Cash;

    // The item id of the piece on show, 0 = nothing dropped in yet.
    private int Piece() => _selectedId;

    // What the piece carries, or null when it was never enhanced: every page reads 0 stars and no lines then.
    private EquipEnhance? Enhance()
    {
        int id = Piece();
        return id == 0 ? null : _game.Chara!.Enhance?.GetValueOrDefault(id);
    }

    private void AddStarPage(GameObject page)
    {
        int stars = Enhance()?.Stars ?? 0;
        Art(page, _lay.Get("starBoxX", 66), _lay.Get("starBoxY", 226), "ui/ench_star_summary.png");
        AddStarStrip(page, stars);
        if (stars < StarForceTable.MaxStars) AddStarDiff(page, stars);
        AddStarStatTable(page);

        // The odds of the next star and its meso. The rows sit centred in the box below its baked title: the odds labels
        // start at x=160, the odds values are right-aligned to the shared 300 line (so the percent signs line up), and the
        // meso amount shares that line. Destroy is hidden while its rate is 0 (low stars show only Success/Failure).
        if (stars < StarForceTable.MaxStars)
        {
            Art(page, _lay.Get("probX", 10), _lay.Get("probY", 465), "ui/ench_star_prob.png");
            var next = StarForceTable.Step(stars);
            int rowStep = _lay.Get("probRowStep", 16);
            int nameX = _lay.Get("probNameX", 160), nameW = _lay.Get("probNameW", 100);
            int valueRight = _lay.Get("probValueRight", 300), valueW = _lay.Get("probValueW", 120);
            var rows = new List<(string Name, string Value)>
            {
                ("Success", Percent(next.Success)),
                ("Failure", Percent(next.Fail)),
            };
            if (next.Destroy > 0) rows.Add(("Destroy", Percent(next.Destroy)));
            int boxCenter = _lay.Get("probY", 465) + _lay.Get("probBoxH", 70) / 2;
            int firstY = boxCenter - (rows.Count - 1) * rowStep / 2 - 6;
            for (int i = 0; i < rows.Count; i++)
            {
                string name = rows[i].Name, value = rows[i].Value; // a per-iteration copy: the row reads it every frame
                int y = firstY + i * rowStep;
                Row(page, nameX, y, nameW, () => name, TextAlign.Left, Grey);
                Row(page, valueRight - valueW, y, valueW, () => value, TextAlign.Right, Color.White, LabelFont.SmallBold);
            }

            Art(page, _lay.Get("costX", 10), _lay.Get("costY", 539), "ui/ench_star_cost.png");
            int costY = _lay.Get("costRowY", 556);
            Art(page, _lay.Get("costIconX", 210), _lay.Get("costIconY", 550), "ui/shop_meso.png"); // 12x12, centre (216,556)
            int costRight = _lay.Get("costValueRight", 300), costW = _lay.Get("costValueW", 120);
            Row(page, costRight - costW, costY, costW, () => AttemptCost().ToString("#,##0"), TextAlign.Right,
                Color.White, LabelFont.SmallBold);
            Row(page, _lay.Get("costMesosX", 302), costY, _lay.Get("costMesosW", 60), () => "Mesos", TextAlign.Left, Grey);
        }

        // The Safeguard toggle: the official label box and its switch. It can be clicked only at 15-17 stars (the switch's
        // bright c art is on, the dark n art off); everywhere else it shows off and does nothing.
        Art(page, _lay.Get("guardBoxX", 111), _lay.Get("guardBoxY", 579), "ui/ench_guard_box.png");
        bool canGuard = stars < StarForceTable.MaxStars && StarForce.CanSafeguard(stars);
        var guard = new GameObject();
        guard.Add(new Rect(new Rectangle(_lay.Get("guardX", 278), _lay.Get("guardY", 584),
            _lay.Get("guardW", 25), _lay.Get("guardH", 13))));
        if (canGuard) guard.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { _safeguard = !_safeguard; Dirty = true; } });
        guard.Add(new Picture(canGuard && _safeguard ? "ui/ench_guard_c.png" : "ui/ench_guard_n.png", 0, 0));
        page.AddChild(guard);

        // The Enhance button: enabled when this attempt can run (a piece, below its cap, the meso in hand), then the
        // official normal/hover/pressed art (Image picks the state); else the official disabled art with no click.
        bool canEnhance = CanEnhance();
        var btn = new GameObject();
        btn.Add(new Rect(new Rectangle(_lay.Get("btnX", 147), _lay.Get("btnY", 675), _lay.Get("btnW", 129), _lay.Get("btnH", 35))));
        if (canEnhance)
        {
            btn.Add(new Button { Kind = ButtonKind.Click, OnClick = TryEnhance });
            btn.Add(new Image("ui/ench_btn_star"));
        }
        else
            btn.Add(new Picture("ui/ench_btn_star_d.png", 0, 0));
        page.AddChild(btn);
    }

    // The meso one attempt costs right now (Safeguard's x3 while it is on and allowed), 0 with no piece.
    private long AttemptCost()
    {
        int id = Piece();
        if (id == 0) return 0;
        var item = _game.Items[id];
        int stars = Enhance()?.Stars ?? 0;
        return _safeguard && StarForce.CanSafeguard(stars)
            ? StarForce.SafeguardCost(stars, item.ReqLevel)
            : StarForce.Cost(stars, item.ReqLevel);
    }

    private bool CanEnhance()
    {
        int id = Piece();
        if (id == 0) return false;
        if ((Enhance()?.Stars ?? 0) >= StarForce.MaxStarsFor(_game.Items[id].ReqLevel)) return false;
        return _game.Meso >= AttemptCost();
    }

    // One Enhancement attempt, done locally (the ticket's decision, like VMatrix): pay, roll StarForce.Roll, then raise a
    // star on Success, keep it on Fail, or remove the piece on Destroy (Safeguard turns that into a Fail). Saves the char.
    private void TryEnhance()
    {
        if (!CanEnhance()) return;
        int id = Piece();
        var chara = _game.Chara!;
        int stars = Enhance()?.Stars ?? 0;
        long cost = AttemptCost();
        bool guard = _safeguard && StarForce.CanSafeguard(stars);
        chara.Mesos -= cost;
        var outcome = StarForce.Roll(_rng.NextDouble(), stars, guard);
        if (outcome == StarForceOutcome.Success) SetStars(chara, id, stars + 1);
        else if (outcome == StarForceOutcome.Destroy) DestroyPiece(chara, id);
        _game.SaveEquipChange();
        Dirty = true;
    }

    private static void SetStars(CharaSlot chara, int id, int stars)
    {
        chara.Enhance ??= new Dictionary<int, EquipEnhance>();
        if (chara.Enhance.TryGetValue(id, out var enh)) enh.Stars = stars;
        else chara.Enhance[id] = new EquipEnhance { Stars = stars };
    }

    // Destroy = the equipment disappears (the ticket: 破坏时装备消失). It leaves the container it came from: the
    // equipment slots or the bag, then the star record goes; the slot goes back to empty.
    private void DestroyPiece(CharaSlot chara, int id)
    {
        if (_selectedFromBag) Inventory.Remove(chara, "equip", id, 1);
        else chara.Equips!.Remove(id);
        chara.Enhance!.Remove(id);
        _selectedId = 0;
        _selectedFromBag = false;
    }

    // The 30 stars: 2 rows x 3 groups x 5, centred in the summary box. A star up to the piece's stars is the gold art, the
    // next one is the blue art (the star this attempt is for), the rest the empty art.
    private void AddStarStrip(GameObject page, int stars)
    {
        int left = _lay.Get("starLeft", 117), top = _lay.Get("starTop", 247);
        int step = _lay.Get("starStep", 11), groupStep = 5 * step + _lay.Get("starGroupGap", 9);
        int rowStep = _lay.Get("starRowStep", 17);
        for (int i = 0; i < StarForceTable.MaxStars; i++)
        {
            int row = i / 15, pos = i % 15, group = pos / 5, within = pos % 5;
            string art = i < stars ? "ui/ench_star_n.png"
                : i == stars && stars < StarForceTable.MaxStars ? "ui/ench_star_b.png" : "ui/ench_star_e.png";
            Art(page, left + group * groupStep + within * step, top + row * rowStep, art);
        }
    }

    // The star diff box: the gold "star + NN" for the piece's stars, the ">>>" arrow, then the white "star + NN+1".
    private void AddStarDiff(GameObject page, int stars)
    {
        Art(page, _lay.Get("diffX", 66), _lay.Get("diffY", 282), "ui/ench_star_diff.png");
        int y = _lay.Get("diffTextY", 289);
        int before = _lay.Get("diffBeforeX", 154), after = _lay.Get("diffAfterX", 259);
        DiffSide(page, before, y, stars, Gold);
        Row(page, (before + after) / 2 - 20, y, 40, () => ">>>", TextAlign.Center, Gold, LabelFont.SmallBold);
        DiffSide(page, after, y, stars + 1, Color.White);
    }

    private void DiffSide(GameObject page, int center, int y, int stars, Color ink)
    {
        Art(page, center - _lay.Get("diffStarDx", 24), y + 1, "ui/ench_star_n.png");
        Row(page, center - 20, y, 40, () => stars.ToString("00"), TextAlign.Center, ink, LabelFont.SmallBold);
    }

    // The bonus table of the NEXT star's increments (the four main stats share one value, Attack and Defense are flat
    // points). A stat whose next-star increment is 0 gets no row. At the 30-star cap there is no next star, so no table.
    private void AddStarStatTable(GameObject page)
    {
        int stars = Enhance()?.Stars ?? 0;
        if (stars >= StarForceTable.MaxStars) return;
        Art(page, _lay.Get("statBoxX", 10), _lay.Get("statBoxY", 311), "ui/ench_star_stat.png");
        int id = Piece();
        if (id == 0) return;
        var item = _game.Items[id];
        var now = StarForce.Gain(item, stars);
        var next = StarForce.Gain(item, stars + 1);
        var rows = new List<(string Name, int Value)>
        {
            ("STR", next.MainStat - now.MainStat),
            ("DEX", next.MainStat - now.MainStat),
            ("INT", next.MainStat - now.MainStat),
            ("LUK", next.MainStat - now.MainStat),
            ("Max HP", next.MaxHp - now.MaxHp),
            ("Attack", next.Attack - now.Attack),
        };
        rows.Add(("Defense", next.Defense - now.Defense));
        int nameRight = _lay.Get("statNameRight", 187), nameW = 60;
        int valueLeft = _lay.Get("statValueLeft", 196), valueW = 80;
        int rowY = _lay.Get("statRowY", 345), rowStep = _lay.Get("statRowStep", 16);
        int shown = 0;
        foreach (var (name, value) in rows)
        {
            if (value == 0) continue;
            int y = rowY + shown * rowStep;
            Row(page, nameRight - nameW, y, nameW, () => name, TextAlign.Right, Grey);
            Row(page, valueLeft, y, valueW, () => Signed(value), TextAlign.Left, Grey, LabelFont.SmallBold);
            shown++;
        }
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
    private static readonly Color Gold = new(255, 216, 79);

    // A star table value: always signed (the table shows "+3").
    private static string Signed(int value) => "+" + value;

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
            "ench_star_summary.png", "ench_star_diff.png", "ench_star_stat.png", "ench_star_prob.png", "ench_star_cost.png",
            "ench_star_n.png", "ench_star_b.png", "ench_star_e.png",
            "ench_guard_box.png", "ench_guard_n.png", "ench_guard_c.png",
            "ench_btn_star_n.png", "ench_btn_star_h.png", "ench_btn_star_p.png", "ench_btn_star_d.png",
            "ench_btn_flame_d.png", "ench_btn_pot_d.png",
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
