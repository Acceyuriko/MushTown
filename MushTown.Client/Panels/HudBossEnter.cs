using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Shared;

namespace MushTown.Client;

// The Boss Entry window (UIBossEnter.img/main, T-20261220103747): the official 802x602 frame with the
// Zakum illustration, the implemented difficulties (Chaos today, shown checked), ENTER, Close and the
// decorative PRACTICE MODE and Help art. Adobis in the Zakum lobby opens it; ENTER enters the battle map
// through EnterBossRoom (and stays open when the ETC bag is full). Every number lives in
// layouts/panel-boss-enter.json.
public sealed class BossEnterWindow : UiWindow
{
    private readonly MushTownGame _game;

    private static readonly PanelLayout _lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-boss-enter.json"));

    private int _picked; // the picked index into the family's implemented difficulties
    private int? _selectedFamilyId; // explicit family when multiple bosses share one lobby (e.g. CRA 105200000)

    public BossEnterWindow(MushTownGame game) : base(HotkeyAction.BossEnter) { _game = game; }

    public override Rectangle Rect() => new(0, 0, _lay.Get("w", 802), _lay.Get("h", 602));
    public override Rectangle TitleRect() => new(0, 0, Rect().Width, _lay.Get("titleH", 24));
    public override Point LayoutPos() => new(_lay.Get("x", 282), _lay.Get("y", 83));

    // The explicit family (for shared lobbies like CRA) or the implemented family whose lobby the player is in; null outside a lobby.
    private BossFamily? Family =>
        _selectedFamilyId is { } id
            ? MushTownGame.ImplementedFamilies(_game.BossParty).FirstOrDefault(f => f.Id == id)
            : MushTownGame.ImplementedFamilies(_game.BossParty)
                .FirstOrDefault(f => MushTownGame.ImplementedDifficulties(f).Any(d => d.EnterFieldId == _game.GameMap.MapId));

    internal void OpenForFamily(int familyId)
    {
        _selectedFamilyId = familyId;
        _picked = 0;
        Dirty = true;
        _game.ShowWindow(HotkeyAction.BossEnter);
    }

    public override void OnClosed() => _selectedFamilyId = null;

    // The implemented difficulties of the family, bottom row first.
    internal List<BossDifficulty> Difficulties => Family is { } family ? MushTownGame.ImplementedDifficulties(family) : new();

    public override void OnShown() => _picked = 0;

    internal int PickedIndex => _picked;

    internal bool UpdateKeys(InputController input)
    {
        var diffs = Difficulties;
        if (diffs.Count == 0 || Family is not { } family) return false;
        if (input.Fresh(Keys.Up))
        {
            int next = Math.Min(diffs.Count - 1, _picked + 1); // row 0 is at the bottom; Up steps to higher rows
            if (next != _picked) { _picked = next; Dirty = true; }
        }
        else if (input.Fresh(Keys.Down))
        {
            int next = Math.Max(0, _picked - 1);
            if (next != _picked) { _picked = next; Dirty = true; }
        }
        else if (input.Fresh(Keys.Space) || input.Fresh(Keys.Enter))
        {
            if (!_posedMember && (_game.PartyMembers.Length == 0 || _game.PartyLeader)
                && _game.EnterBossRoom(family, diffs[_picked]))
                Hide();
            return true; // consume confirm key so it never bleeds through to TalkNearest
        }
        return false;
    }

    private bool _posedMember;

    // --screen bossentermember: the window as a member of a party sees it (a shot has no net game, so no leader but the player).
    internal void PoseMemberForShot() => (_posedMember, Dirty) = (true, true);

    // The difficulty buttons: the picked row uses the checked art (154x42) and the others the normal art
    // (146x34). Row 0 is centred on the WZ btDifficulty anchor; every row above it is 47 px higher.
    internal List<(BossDifficulty Difficulty, string Key, Rectangle Box)> DifficultyArt()
    {
        var rows = new List<(BossDifficulty, string, Rectangle)>();
        var diffs = Difficulties;
        int centerX = _lay.Get("childX", 20) + _lay.Get("diffX", 666);
        int bottomY = _lay.Get("childY", 40) + _lay.Get("diffY", 393);
        int step = _lay.Get("diffCheckedH", 42) + _lay.Get("diffGap", 5);
        for (int i = 0; i < diffs.Count; i++)
        {
            bool picked = i == _picked;
            int w = picked ? _lay.Get("diffCheckedW", 154) : _lay.Get("diffW", 146);
            int h = picked ? _lay.Get("diffCheckedH", 42) : _lay.Get("diffH", 34);
            var box = new Rectangle(centerX - w / 2, bottomY - i * step - h / 2, w, h);
            rows.Add((diffs[i], $"ui/bossenter_diff_{diffs[i].Difficulty}{(picked ? "_c" : "_n")}.png", box));
        }
        return rows;
    }

    public override void Build()
    {
        LoadArt();
        Host.Clear();
        var root = new GameObject();
        root.Add(new Rect(Rect())); // the window box: the click catcher
        root.Add(new Picture("ui/bossenter_bg.png", 0, 0));
        if (Family is not { } family)
        {
            Host.AddChild(root);
            return;
        }
        root.Add(new Picture($"ui/bossenter_mob_{family.Id}.png", _lay.Get("mobX", 12), _lay.Get("mobY", 32)));
        // PRACTICE MODE and Help are the original normal art and do nothing: no button sits on them.
        root.Add(new Picture("ui/bossenter_help_n.png", _lay.Get("helpX", 24), _lay.Get("helpY", 44)));
        root.Add(new Picture("ui/bossenter_practice_n.png", _lay.Get("practiceX", 32), _lay.Get("practiceY", 530)));
        AddDifficulties(root);
        AddEntry(root, family, Difficulties[_picked]);
        root.AddChild(MapWindowParts.TitleDrag(this, TitleRect())); // before the X: a click on the X closes, not drags
        AddClose(root);
        Host.AddChild(root);
    }

    private void LoadArt()
    {
        _game.LoadTexture("ui/bossenter_bg.png");
        if (Family is not { } family) return;
        _game.LoadTexture($"ui/bossenter_mob_{family.Id}.png");
        _game.LoadTexture("ui/bossenter_help_n.png");
        _game.LoadTexture("ui/bossenter_practice_n.png");
        _game.LoadTexture("ui/bossenter_entry_d.png");
        foreach (string suffix in new[] { "_n", "_h", "_p" })
        {
            _game.LoadTexture($"ui/bossenter_entry{suffix}.png");
            _game.LoadTexture($"ui/bossenter_close{suffix}.png");
        }
        foreach (var d in MushTownGame.ImplementedDifficulties(family))
            foreach (string suffix in new[] { "_n", "_h", "_c" })
                _game.LoadTexture($"ui/bossenter_diff_{d.Difficulty}{suffix}.png");
    }

    private void AddDifficulties(GameObject root)
    {
        var rows = DifficultyArt();
        for (int i = 0; i < rows.Count; i++)
        {
            int row = i;
            var (difficulty, _, box) = rows[i];
            var o = new GameObject();
            o.Add(new Rect(box));
            o.Add(new Button
            {
                Kind = ButtonKind.Click,
                LegacyId = $"bossenter_diff_{difficulty.Difficulty}",
                OnClick = () => { if (_picked != row) { _picked = row; Dirty = true; } },
            });
            o.Add(new Invoke(gfx =>
            {
                bool picked = row == _picked;
                string key = picked ? $"ui/bossenter_diff_{difficulty.Difficulty}_c.png"
                    : gfx.Hovered == o ? $"ui/bossenter_diff_{difficulty.Difficulty}_h.png"
                    : $"ui/bossenter_diff_{difficulty.Difficulty}_n.png";
                gfx.Sb.Draw(gfx.Tex(key), o.Get<Rect>()!.Screen, Color.White);
            }));
            root.AddChild(o);
        }
    }

    private void AddEntry(GameObject root, BossFamily family, BossDifficulty difficulty)
    {
        var box = new Rectangle(_lay.Get("entryX", 613), _lay.Get("entryY", 509), _lay.Get("entryW", 146), _lay.Get("entryH", 51));
        if (_posedMember || _game.PartyMembers.Length > 0 && !_game.PartyLeader) // in a party only the leader enters (and takes the members in the lobby with him)
        {
            root.Add(new Picture("ui/bossenter_entry_d.png", box.X, box.Y));
            return;
        }
        var entry = ImageButton(box, "ui/bossenter_entry", () =>
        {
            if (_game.EnterBossRoom(family, difficulty)) Hide();
        });
        entry.Get<Button>()!.LegacyId = "bossenter_entry";
        root.AddChild(entry);
    }

    private void AddClose(GameObject root)
    {
        var box = new Rectangle(_lay.Get("closeX", 776), _lay.Get("closeY", 12), _lay.Get("closeW", 11), _lay.Get("closeH", 11));
        var close = ImageButton(box, "ui/bossenter_close", Hide);
        close.Get<Button>()!.LegacyId = "bossenter_close";
        root.AddChild(close);
    }
}
