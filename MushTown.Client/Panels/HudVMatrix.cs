using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The V Matrix window (UI/VMatrixUI.img): the 4 job nodes, the 6 boost nodes and the 19 common nodes of the Fire/Poison group, each cell
// with its icon and its level "current/max" read from the character. Every cell is open except the two GemOnly nodes until their gem opens them (VMatrixData.IsLocked: Locked art, the WZ desc_disabled tip, no upgrade). A click on a cell opens the upgrade box and Reset asks first (HudVMatrixPopup.cs).
// The art is baked in assets/ui/vmatrix_*.png (ExportVMatrixUi) and every number lives in layouts/panel-vmatrix.json.
public sealed partial class VMatrixWindow : UiWindow
{
    private readonly MushTownGame _game;
    public VMatrixWindow(MushTownGame game) : base(HotkeyAction.VMatrix) { _game = game; }

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-vmatrix.json"));

    // The window box (the official art is 506x719).
    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 506), _lay.Get("h", 719));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 48));
    public override Point LayoutPos() => new(_lay.Get("x", 430), _lay.Get("y", 24));

    public override void Build()
    {
        foreach (string art in new[] { "bg", "transform_d", "over", "box_n", "box_h", "pop_bg", "pop_cover", "res_bg" }) _game.LoadTexture($"ui/vmatrix_{art}.png");
        foreach (string stem in new[] { "close", "help", "special", "reset", "transform", "plus", "max", "init", "enhance", "cancel", "done" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" }) _game.LoadTexture($"ui/vmatrix_{stem}{state}.png");
        for (int i = 0; i < 10; i++) _game.LoadTexture($"ui/vmatrix_fx_{i}.png");
        foreach (string cell in new[] { "job", "jobLocked", "enforce", "enforceLocked", "common", "commonLocked" }) _game.LoadTexture($"ui/vmatrix_cell_{cell}.png");
        foreach (string digit in new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "slash" }) _game.LoadTexture($"ui/vmatrix_num_{digit}.png");
        var data = _game.VMatrix;
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect())); // the window box: the children ride it
        root.Add(new Picture("ui/vmatrix_bg.png"));
        root.Add(new RightLabel((ui, text) => ui.GetMeso(text), () => PointsOf(_game.Chara).ToString(), _lay.Get("vPointRight", 302), _lay.Get("vPointY", 61), () => Color.White));
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect()));

        // the three groups: the nodes in WZ order (job, boost, common) on the WZ slots
        int[] count = new int[3];
        foreach (var node in data.Nodes)
        {
            int slot = count[(int)node.Kind]++;
            root.AddChild(Cell(node, SlotPos(_lay, node.Kind, slot)));
        }

        // the special nodes: the empty box and the button, drawn as the WZ has them; a click does nothing (the Special Nodes panel is not made)
        root.AddChild(StateButton("ui/vmatrix_box", _lay.Get("boxX", 380), _lay.Get("boxY", 132), _lay.Get("boxW", 66), _lay.Get("boxH", 68), _lay.Get("boxHoverDx", -2), _lay.Get("boxHoverDy", -2), null, hasPressed: false));
        root.AddChild(StateButton("ui/vmatrix_special", _lay.Get("specialX", 347), _lay.Get("specialY", 98), _lay.Get("specialW", 135), _lay.Get("specialH", 29), _lay.Get("specialHoverDx", 2), 0, null));
        // Reset works while some V points sit in nodes (the WZ tips of both states); Convert opens the V point -> Nodestone box while the character can pay for one Nodestone, else the disabled art and the WZ tip
        bool canReset = _game.Chara != null && data.Refundable(_game.Chara) > 0;
        var reset = StateButton("ui/vmatrix_reset", _lay.Get("resetX", 327), _lay.Get("resetY", 57), _lay.Get("resetW", 76), _lay.Get("resetH", 23), 0, 0, canReset ? AskReset : null,
            canReset ? "Resets and refunds allocated V Points." : "You haven't allocated enough Nodes to reset.", disabled: () => !canReset);
        root.AddChild(reset);
        root.AddChild(TransformButton());
        // the close and help buttons ride the title strip: they come after it, so they are hit first
        // The tip texts are the WZ ToolTip nodes of UI/VMatrixUI.img/main/button:help and button:close (read with `cat UI ...`, they match word for word).
        root.AddChild(StateButton("ui/vmatrix_help", _lay.Get("helpX", 449), _lay.Get("helpY", 16), _lay.Get("helpW", 11), _lay.Get("helpH", 16), _lay.Get("helpHoverDx", -5), _lay.Get("helpHoverDy", -5), null,
            "Displays helpful information about how to use the V Matrix."));
        root.AddChild(StateButton("ui/vmatrix_close", _lay.Get("closeX", 470), _lay.Get("closeY", 16), _lay.Get("closeW", 14), _lay.Get("closeH", 16), _lay.Get("closeHoverDx", -5), _lay.Get("closeHoverDy", -5), Close,
            "Closes the V Matrix window."));
        AddPopups(root);
        Host.AddChild(root);
    }

    // The window top-left of the cell art of a node: the WZ slot minus the art anchor.
    internal static Point SlotPos(PanelLayout lay, NodeKind kind, int slot)
    {
        int cols = kind == NodeKind.Common ? lay.Get("commonCols", 6) : int.MaxValue;
        int row = slot / cols, col = slot % cols;
        int y = kind switch
        {
            NodeKind.Job => lay.Get("jobY", 172),
            NodeKind.Boost => lay.Get("boostY", 302),
            _ => lay.Get("commonY", 432) + row * lay.Get("commonStepY", 75),
        };
        return new Point(lay.Get("slotX", 63) + col * lay.Get("slotStepX", 78) - lay.Get("cellOriginX", 34), y - lay.Get("cellOriginY", 39));
    }

    // What the window shows of a character: a session with no character (--host and --join have no save) shows 0 V points and every node at level 0.
    internal static int PointsOf(CharaSlot? chara) => chara?.VPoints ?? 0;
    internal static int LevelOf(CharaSlot? chara, VNode node) => chara == null ? 0 : VMatrixData.Level(chara, node);

    private void Close() => Hide();

    private GameObject Cell(VNode node, Point at)
    {
        _game.LoadTexture($"ui/vmatrix_node_{node.Id}.png");
        _game.LoadTexture($"ui/vmatrix_node_{node.Id}_g.png");
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(at.X, at.Y, _lay.Get("cellW", 58), _lay.Get("cellH", 68))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { if (_game.Chara != null && !VMatrixData.IsLocked(_game.Chara, node)) OpenUpgrade(node); } }); // a session with no character has nothing to pay with; a locked node cannot be raised
        o.Add(new NodeCell(node, () => LevelOf(_game.Chara, node)));
        o.Add(new NodeTip(node, () => NextRank(node), () => _game.Chara != null && VMatrixData.IsLocked(_game.Chara, node), () => _game.NodeSkillView(node)));
        return o;
    }

    // A button of four art states at their own sizes. The pressed art is the normal art's size; the mouse-over art can be larger and sits at the given offset.
    private GameObject StateButton(string stem, int x, int y, int w, int h, int hoverDx, int hoverDy, Action? onClick, string? tip = null, bool hasPressed = true, Func<bool>? disabled = null)
    {
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(x, y, w, h)));
        o.Add(new Button { Kind = onClick == null ? ButtonKind.Silent : ButtonKind.Click, OnClick = onClick }); // a button with no effect makes no click sound
        o.Add(new StateArt(stem, hoverDx, hoverDy, hasPressed, disabled));
        if (tip != null) o.Add(new HoverTip(() => tip));
        return o;
    }

    // The tip line of a node: what its next rank costs (the V points of the next level), or that it is at its max.
    private string NextRank(VNode node)
    {
        int level = LevelOf(_game.Chara, node);
        return level >= node.MaxLevel ? "Max Rank" : $"Next Rank: {_game.VMatrix.LevelCost(node, level + 1)} V Points";
    }

    // The Convert button: opens the Convert box while the character can pay for at least one Nodestone; otherwise the disabled art and the WZ "Not enough V Points to convert." tip.
    private GameObject TransformButton()
    {
        int value = _game.VMatrix.TransformValue;
        Func<bool> can = () => _game.Chara != null && value > 0 && _game.Chara.VPoints >= value;
        var o = new GameObject();
        o.Add(new Rect(new Rectangle(_lay.Get("transformX", 407), _lay.Get("transformY", 57), _lay.Get("transformW", 76), _lay.Get("transformH", 23))));
        o.Add(new Button { Kind = ButtonKind.Click, OnClick = () => { if (can()) _game.ShowWindow(HotkeyAction.VPointTransform); } });
        o.Add(new StateArt("ui/vmatrix_transform", 0, 0, true, () => !can()));
        o.Add(new HoverTip(() => can() ? "Converts V Points to Nodestones." : "Not enough V Points to convert."));
        return o;
    }
}

// Button art drawn at its own size: stem + _n/_h/_p (a stem without pressed art shows the mouse-over art). The mouse-over art starts at (dx, dy) from the normal art.
public sealed class StateArt : Component, IDrawable
{
    private readonly string _stem;
    private readonly int _dx, _dy;
    private readonly bool _hasPressed;
    private readonly Func<bool>? _disabled;
    public StateArt(string stem, int dx, int dy, bool hasPressed = true, Func<bool>? disabled = null) { _stem = stem; _dx = dx; _dy = dy; _hasPressed = hasPressed; _disabled = disabled; }
    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        if (_disabled?.Invoke() == true)
        {
            gfx.Sb.Draw(gfx.Tex($"{_stem}_d.png"), new Vector2(r.X, r.Y), Color.White);
            return;
        }
        bool hover = gfx.Hovered == Owner, pressed = hover && gfx.Pressed && _hasPressed;
        string state = pressed ? "_p" : hover ? "_h" : "_n";
        int dx = hover && !pressed ? _dx : 0, dy = hover && !pressed ? _dy : 0;
        gfx.Sb.Draw(gfx.Tex($"{_stem}{state}.png"), new Vector2(r.X + dx, r.Y + dy), Color.White);
    }
}

// One node cell: the cell art by kind (the locked art at level 0), the icon, the level "current/max" in the digit art, and the mouse-over frame.
public sealed class NodeCell : Component, IDrawable
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-vmatrix.json"));
    private readonly VNode _node;
    private readonly Func<int> _level;
    public NodeCell(VNode node, Func<int> level) { _node = node; _level = level; }

    public void Draw(UiGfx gfx)
    {
        var r = Owner.Get<Rect>()!.Screen;
        int level = _level();
        string kind = _node.Kind switch { NodeKind.Job => "job", NodeKind.Boost => "enforce", _ => "common" };
        gfx.Sb.Draw(gfx.Tex($"ui/vmatrix_cell_{kind}{(level == 0 ? "Locked" : "")}.png"), new Vector2(r.X, r.Y), Color.White);
        gfx.Sb.Draw(gfx.Tex($"ui/vmatrix_node_{_node.Id}{(level == 0 ? "_g" : "")}.png"), new Vector2(r.X + _lay.Get("iconDx", 13), r.Y + _lay.Get("iconDy", 12)), Color.White);
        if (level > 0) DrawLevel(gfx, r, $"{level:00}/{_node.MaxLevel:00}");
        if (gfx.Hovered == Owner)
            gfx.Sb.Draw(gfx.Tex("ui/vmatrix_over.png"), new Vector2(r.X + _lay.Get("overDx", -2), r.Y + _lay.Get("overDy", -3)), Color.White);
    }

    // The level text is the tiny digit art of the WZ (levelNumber), centered on the cell.
    private static void DrawLevel(UiGfx gfx, Rectangle r, string text)
    {
        int gap = _lay.Get("levelGap", 1);
        var glyphs = text.Select(c => gfx.Tex($"ui/vmatrix_num_{(c == '/' ? "slash" : c.ToString())}.png")).ToList();
        int x = r.X + _lay.Get("levelCx", 29) - (glyphs.Sum(g => g.Width) + gap * (glyphs.Count - 1)) / 2;
        foreach (var g in glyphs)
        {
            gfx.Sb.Draw(g, new Vector2(x, r.Y + _lay.Get("levelY", 52)), Color.White);
            x += g.Width + gap;
        }
    }
}

// The hover box of a node: its name, its description and the next rank (a node whose V skill has an effect shows the skill window's tooltip at its level instead, the next rank as its last line). A locked node (a GemOnly node its gem has not opened) shows its WZ desc_disabled text (how it is unlocked) and no next rank. The tip layer draws it next to the cursor.
public sealed class NodeTip : Component
{
    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-vmatrix.json"));
    internal static readonly Color Cyan = new(0x9a, 0xf7, 0xff); // the color of the current numbers of the upgrade box (WZ font:levelBefore)
    private readonly VNode _node;
    private readonly Func<string> _next;
    private readonly Func<bool> _locked;
    private readonly Func<SkillView?> _skill;
    public NodeTip(VNode node, Func<string> next, Func<bool> locked, Func<SkillView?> skill) { _node = node; _next = next; _locked = locked; _skill = skill; }

    // What one node tip draws, measured: a skill tip (a usable skill node), or the plain box (every other node, locked or not). Key is
    // the content, so another node, another rank or another text starts the scroll again. When Skill is set, the other fields are unused.
    internal sealed record Body(SkillTip.Body? Skill, List<Texture2D> Rows, bool Locked, int W, int H, string Key)
    {
        public TipSize Size => Skill?.Size ?? new TipSize(Key, W, H);
    }

    internal Body Layout(UiGfx gfx)
    {
        bool locked = _locked();
        if (!locked && _skill() is { } view)
            return new Body(SkillTip.Build(gfx, view with { Effect = view.Effect.Append(_next()).ToList() }), new List<Texture2D>(), false, 0, 0, ""); // the reference tip has no next-rank row; B4's next-rank row stays as its last line
        int pad = _lay.Get("tipPad", 6), line = _lay.Get("tipLine", 16), px = _lay.Get("tipPx", 12);
        var rows = new List<Texture2D> { gfx.Ui.GetSized(_node.Name, px) };
        string desc = locked ? _node.LockedDesc : _node.Desc;
        foreach (string text in gfx.Ui.Wrap(desc, _lay.Get("tipW", 250) - pad * 2, px)) rows.Add(gfx.Ui.GetSized(text, px));
        string next = locked ? "" : _next();
        if (!locked) rows.Add(gfx.Ui.GetSized(next, px));
        int w = rows.Max(t => t.Width) + pad * 2, h = rows.Count * line + pad * 2;
        return new Body(null, rows, locked, w, h, $"node:{_node.Name}:{locked}\n{desc}\n{next}");
    }

    internal void Draw(UiGfx gfx, TipAnchor anchor, Body body, TipScroll scroll)
    {
        if (body.Skill is { } skill)
        {
            SkillTip.Draw(gfx, anchor, skill, scroll);
            return;
        }
        int pad = _lay.Get("tipPad", 6), line = _lay.Get("tipLine", 16);
        var rows = body.Rows;
        var box = scroll.Box(gfx, anchor, body.Size);
        HoverTip.DrawBox(gfx, box);
        for (int i = 0; i < rows.Count; i++)
            gfx.Sb.Draw(rows[i], new Vector2(box.X + pad, box.Y + pad + i * line), i == 0 ? Color.White : i == rows.Count - 1 && !body.Locked ? Cyan : new Color(214, 216, 222));
        scroll.DrawHint(gfx, body.Size, box);
    }
}

public partial class MushTownGame
{
    private VMatrixData _vmatrix = null!; // assets/vmatrix.json: the node table (LoadVMatrix)

    // The Matrix window changed a saved value (a node level, V points, mesos): write it to the save file. A node level may have changed and the Build carries the V skill levels: it goes to the server again.
    internal void SaveMatrixChange()
    {
        SaveChara();
        PushBuild();
        _skillBuilt = false; // the skill window builds its page again: a V skill shows from level 1 and its tooltip is at the new level
    }

    // A V skill node whose skill has an effect in this game (its WZ skill is exported and is not NoEffectYet: A1 to A4b make them): the tip is the skill window's tooltip at the node's level (the same view the skill window shows, SkillViewOf).
    // A boost node (1 to 3 boost skills) shows its own name and WZ description, the milestone rows of its skills and one effect row for each skill, at the node's level. A node of several skills shows the rows
    // in a group for each skill (the skill's name, then its own rows): the skills of a node have not the same rows (Explosion: a target, Poison Mist: crit rate).
    // The other nodes (no effect yet) keep the WZ description.
    internal SkillView? NodeSkillView(VNode node)
    {
        if (node.Kind != NodeKind.Boost)
            return node.Skills.Where(id => _wzSkills.TryGetValue(id, out var wz) && wz.VSkill && !wz.Traits.HasFlag(SkillTraits.NoEffectYet)).Select(SkillViewOf).FirstOrDefault();
        var views = node.Skills.Select(SkillViewOf).ToList();
        return views[0]! with
        {
            Name = node.Name,
            Desc = new[] { node.Desc },
            Effect = views.SelectMany(v => v!.Effect).ToList(),
            Milestones = views.Count == 1 ? views[0]!.Milestones : views.SelectMany(v => v!.Milestones.Prepend(v.Name)).ToList(),
        };
    }

    internal VMatrixData VMatrix => _vmatrix;

    private void LoadVMatrix() => _vmatrix = LoadJson<VMatrixData>(Path.Combine(_assetsDir, "vmatrix.json"));
}
