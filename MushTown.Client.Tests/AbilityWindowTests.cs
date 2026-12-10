using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Inner Ability page (T-20261210094713): the official art at the WZ origins (every number is in layouts/panel-ability.json, sign
// flipped from the WZ origin), the title bar and the three line bars in the color of their grade, the words and the Honor EXP from the
// save, a greyed Reset, an X that closes it, and the Character Info window's Ability button that opens and closes it.
[TestClass]
public class AbilityWindowTests
{
    private static AbilityWindow Window() => UiWindow.List.OfType<AbilityWindow>().Last();

    private static CharaSlot Chara(PotentialGrade total, params AbilityLine[] lines) =>
        new() { Name = "hero", Level = 200, AbilityGrade = total, Honor = 1_234_567, AbilityLines = lines.ToList() };

    private static AbilityLine L(AbilityKind kind, int value, PotentialGrade grade) => new() { Kind = kind, Value = value, Grade = grade };

    // The numbers of the layout file are the WZ origins with the sign flipped (UICharacterInfo.img/local/detailStat/ability, read with
    // catdump): backgrnd 0,0; abilityTitle -12,-34; metierLine/activated/0..2 -13,-66 / -86 / -106; vector:OptionPos1..3 17,70 / 90 / 110;
    // vector:pointPos 115,165; button:reset -172,-161; button:close -225,-11. The window box is the 246x191 background.
    [TestMethod]
    public void LayoutFile_HoldsTheWzOrigins_SignFlipped()
    {
        var lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-ability.json"));
        (string Key, int Want)[] expect =
        {
            ("w", 246), ("h", 191), ("titleX", 12), ("titleY", 34), ("lineX", 13), ("line0Y", 66), ("line1Y", 86), ("line2Y", 106),
            ("textX", 17), ("text0Y", 70), ("text1Y", 90), ("text2Y", 110), ("pointX", 115), ("pointBoxY", 162), ("pointBoxH", 21),
            ("resetX", 172), ("resetY", 161), ("resetW", 66), ("resetH", 24), ("closeX", 225), ("closeY", 11), ("closeSize", 11),
        };
        foreach (var (key, want) in expect) Assert.AreEqual(want, lay.Get(key, -9999), key);
    }

    [TestMethod]
    public void TheBuiltPage_DrawsTheArtAtTheLayoutSpots_InTheColorOfEachGrade()
    {
        var chara = Chara(PotentialGrade.Legendary, L(AbilityKind.Boss, 18, PotentialGrade.Legendary), L(AbilityKind.CritRate, 17, PotentialGrade.Unique), L(AbilityKind.Matt, 9, PotentialGrade.Epic));
        using var game = TestGame.Loaded("ability-art.png", chara);
        var window = Window();
        window.Sync();
        CollectionAssert.AreEqual(new[]
        {
            ("ui/ability_bg.png", 0, 0), ("ui/ability_title_legendary.png", 12, 34),
            ("ui/ability_line_legendary.png", 13, 66), ("ui/ability_line_unique.png", 13, 86), ("ui/ability_line_epic.png", 13, 106),
        }, Pictures(window.Host.Children[0]).Where(p => !p.Art.StartsWith("ui/ability_x") && !p.Art.StartsWith("ui/ability_reset")).ToArray());
        Assert.AreEqual(new Rectangle(0, 0, 246, 191), window.Rect());
    }

    [TestMethod]
    public void TheWords_AndTheHonorExp_ComeFromTheSave_AtTheWzSpots()
    {
        var chara = Chara(PotentialGrade.Epic, L(AbilityKind.Int, 17, PotentialGrade.Epic), L(AbilityKind.BuffDuration, 9, PotentialGrade.Rare), L(AbilityKind.AllStats, 7, PotentialGrade.Rare));
        using var game = TestGame.Loaded("ability-words.png", chara);
        var window = Window();
        window.Sync();
        var texts = Nodes(window.Host).Where(o => o.Get<Text>() != null).ToList();
        CollectionAssert.AreEqual(new[] { "INT +17", "Buff Duration +9%", "All Stats +7", "1,234,567" }, texts.Select(o => o.Get<Text>()!.Value()).ToArray());
        CollectionAssert.AreEqual(new[] { new Point(17, 70), new Point(17, 90), new Point(17, 110) }, texts.Take(3).Select(o => o.Get<Rect>()!.Offset).ToArray());
        var honor = texts[3].Get<Rect>()!;
        Assert.AreEqual(115, honor.Offset.X + honor.Size.X / 2, "the number is centered on the WZ spot");
        Assert.AreEqual(TextLine.Middle, texts[3].Get<Text>()!.Line, "the number is centered down in its bar");
        Assert.AreEqual(162 + 10, honor.Offset.Y + honor.Size.Y / 2, "the box is centered on the bar rows 162..182 (the middle row is 172)");
    }

    // A change (a reroll) goes through AbilityChanged: the page is rebuilt, so a grade that moved changes the bars.
    [TestMethod]
    public void AbilityChanged_RebuildsThePage()
    {
        var chara = Chara(PotentialGrade.Epic, L(AbilityKind.Int, 17, PotentialGrade.Epic), L(AbilityKind.BuffDuration, 9, PotentialGrade.Rare), L(AbilityKind.AllStats, 7, PotentialGrade.Rare));
        using var game = TestGame.Loaded("ability-changed.png", chara);
        var window = Window();
        window.Sync();
        chara.AbilityGrade = PotentialGrade.Unique;
        chara.AbilityLines![0] = L(AbilityKind.Boss, 8, PotentialGrade.Unique);
        TestGame.Call(game, "AbilityChanged");
        window.Sync();
        Assert.IsTrue(Pictures(window.Host.Children[0]).Any(p => p.Art == "ui/ability_title_unique.png"));
        Assert.IsTrue(Nodes(window.Host).Any(o => o.Get<Text>() is { } t && t.Value() == "Boss Monster Damage +8%"));
    }

    // The Reset button opens the reroll window (and closes it again); the X closes the page.
    [TestMethod]
    public void ResetOpensTheRerollWindow_AndTheXCloses()
    {
        using var game = TestGame.Loaded("ability-x.png", new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage));
        var window = Window();
        window.Sync();
        var root = window.Host.Children[0];
        var clicks = Nodes(root).Where(o => o.Get<Button>() is { Kind: ButtonKind.Click }).ToList();
        Assert.AreEqual(2, clicks.Count, "the Reset and the X take a click");
        var reset = clicks.Single(o => o.Get<Rect>()!.Offset == new Point(172, 161));
        var x = clicks.Single(o => o.Get<Rect>()!.Offset == new Point(225, 11));
        var rerollWindow = UiWindow.List.OfType<AbilityResetWindow>().Last();
        Assert.IsFalse(rerollWindow.Show);
        reset.Get<Button>()!.Press();
        Assert.IsTrue(rerollWindow.Show, "Reset opens the reroll window");
        reset.Get<Button>()!.Press();
        Assert.IsFalse(rerollWindow.Show, "and closes it again");
        window.Show = true;
        x.Get<Button>()!.Press();
        Assert.IsFalse(window.Show);
    }

    // The Character Info window's Ability button (343,410 on its stats page) opens the page and closes it again.
    [TestMethod]
    public void TheStatWindowsAbilityButton_OpensAndClosesThePage()
    {
        using var game = TestGame.Loaded("ability-entry.png", new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage));
        TestGame.Call(game, "BuildStatScene");
        var host = TestGame.Get<GameObject>(game, "_statHost");
        var button = Nodes(host).Single(o => o.Get<Rect>() is { } r && r.Offset == new Point(12 + 343, 268 + 410) && r.Size == new Point(106, 24));
        var window = Window();
        Assert.IsFalse(window.Show);
        button.Get<Button>()!.Press();
        Assert.IsTrue(window.Show, "the first click opens it");
        button.Get<Button>()!.Press();
        Assert.IsFalse(window.Show, "the second closes it");
    }

    // A character written to disk and read back shows the same lines on the page (the load fills an old save with the defaults).
    [TestMethod]
    public void AfterALoad_ThePageShowsTheSavedLines()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var made = store.CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
            made.AbilityGrade = PotentialGrade.Unique;
            made.AbilityLines = new List<AbilityLine> { L(AbilityKind.Boss, 9, PotentialGrade.Unique), L(AbilityKind.Matt, 12, PotentialGrade.Epic), L(AbilityKind.CooldownSkip, 5, PotentialGrade.Unique) };
            made.Honor = 4321;
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            using var game = TestGame.Loaded("ability-load.png", loaded);
            var window = Window();
            window.Sync();
            CollectionAssert.AreEqual(new[] { "Boss Monster Damage +9%", "Magic ATT +12", "Cooldown Skip Chance +5%", "4,321" },
                Nodes(window.Host).Where(o => o.Get<Text>() != null).Select(o => o.Get<Text>()!.Value()).ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var child in o.Children) found.AddRange(Nodes(child));
        return found;
    }

    // The pictures a node holds (art name and offset): the fields of Picture are private, so they are read by reflection.
    private static List<(string Art, int X, int Y)> Pictures(GameObject o)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        return o.Components.OfType<Picture>().Select(p =>
            ((string)typeof(Picture).GetField("_key", flags)!.GetValue(p)!, (int)typeof(Picture).GetField("_dx", flags)!.GetValue(p)!, (int)typeof(Picture).GetField("_dy", flags)!.GetValue(p)!)).ToList();
    }
}
