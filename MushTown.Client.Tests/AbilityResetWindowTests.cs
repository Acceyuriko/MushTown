using System.Reflection;
using Microsoft.Xna.Framework;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Inner Ability reroll window (T-20261210094714): the official art at the WZ origins (every number is in
// layouts/panel-ability-reset.json, sign flipped), a click that locks a Unique or Legendary line and no click on a Rare or Epic one,
// the cost that follows the locks, a Use that takes the cost and keeps the locked lines, and a Use that is greyed without the Honor EXP.
[TestClass]
public class AbilityResetWindowTests
{
    private static AbilityResetWindow Window() => UiWindow.List.OfType<AbilityResetWindow>().Last();

    private static AbilityLine L(AbilityKind kind, int value, PotentialGrade grade) => new() { Kind = kind, Value = value, Grade = grade };

    private static CharaSlot Legendary(long honor) => new()
    {
        Name = "hero",
        Level = 200,
        AbilityGrade = PotentialGrade.Legendary,
        Honor = honor,
        AbilityLines = new List<AbilityLine> { L(AbilityKind.Boss, 18, PotentialGrade.Legendary), L(AbilityKind.CritRate, 17, PotentialGrade.Unique), L(AbilityKind.Matt, 9, PotentialGrade.Unique) },
    };

    // UIWindow4.img/AbilitySetting read with catdump: backgrnd 0,0 (248x408); AbilityGrade -9,-162; BtAbility -9,-194; vector:OptionPos1..3
    // 14,196 / 217 / 238; vector:OptionBackPos1..3 9,194 / 215 / 236; vector:pointPos 227,295; vector:costPos 227,320; button:Use -10,-363;
    // button:close -227,-10.
    [TestMethod]
    public void LayoutFile_HoldsTheWzOrigins_SignFlipped()
    {
        var lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-ability-reset.json"));
        (string Key, int Want)[] expect =
        {
            ("w", 248), ("h", 408), ("gradeX", 9), ("gradeY", 162), ("barX", 9), ("barW", 230), ("barH", 18), ("bar0Y", 194), ("bar1Y", 215), ("bar2Y", 236),
            ("textX", 14), ("pointRight", 227), ("costRight", 227),
            ("useX", 10), ("useY", 363), ("useW", 228), ("useH", 36), ("closeX", 227), ("closeY", 10), ("closeSize", 11),
        };
        foreach (var (key, want) in expect) Assert.AreEqual(want, lay.Get(key, -9999), key);
    }

    [TestMethod]
    public void TheBuiltWindow_DrawsTheFrame_TheLines_AndTheTwoNumbers()
    {
        using var game = TestGame.Loaded("abset-art.png", Legendary(987_654));
        var window = Window();
        window.Sync();
        var root = window.Host.Children[0];
        Assert.AreEqual(new Rectangle(0, 0, 248, 408), window.Rect());
        CollectionAssert.Contains(Pictures(root), ("ui/abset_bg.png", 0, 0));
        CollectionAssert.Contains(Pictures(root), ("ui/abset_grade_legendary.png", 9, 162));
        var bars = Bars(window);
        CollectionAssert.AreEqual(new[] { new Point(9, 194), new Point(9, 215), new Point(9, 236) }, bars.Select(o => o.Get<Rect>()!.Offset).ToArray());
        CollectionAssert.AreEqual(new[] { "ui/abset_bar_legendary.png", "ui/abset_bar_unique.png", "ui/abset_bar_unique.png" },
            bars.Select(o => Pictures(o).First().Art).ToArray());
        var texts = Nodes(root).Where(o => o.Get<Text>() != null).ToList();
        CollectionAssert.AreEqual(new[] { "Boss Monster Damage +18%", "Critical Rate +17%", "Magic ATT +9", "987,654", "8,000" }, texts.Select(o => o.Get<Text>()!.Value()).ToArray()); // the Legendary cost with no lock is 8,000
    }

    // The two numbers are centered down: the Text centers on the cap band in a box, and the box is centered on the 21 rows of its bar
    // (Honor EXP Owned bar rows 292..312, Honor EXP Required bar rows 317..337 in the art; the WZ vectors 295 and 320 are text tops).
    [TestMethod]
    public void TheTwoNumbers_AreCenteredDownInTheirBars_AndRightAlignedAtTheWzEdge()
    {
        using var game = TestGame.Loaded("abset-center.png", Legendary(987_654));
        var window = Window();
        window.Sync();
        var numbers = Nodes(window.Host.Children[0]).Where(o => o.Get<Text>() is { Align: TextAlign.Right }).ToList();
        Assert.AreEqual(2, numbers.Count);
        foreach (var number in numbers) Assert.AreEqual(TextLine.Middle, number.Get<Text>()!.Line);
        var owned = numbers[0].Get<Rect>()!;
        var cost = numbers[1].Get<Rect>()!;
        Assert.AreEqual(292 + 10, owned.Offset.Y + owned.Size.Y / 2);
        Assert.AreEqual(317 + 10, cost.Offset.Y + cost.Size.Y / 2);
        Assert.AreEqual(227, owned.Offset.X + owned.Size.X);
        Assert.AreEqual(227, cost.Offset.X + cost.Size.X);
    }

    // The three line words are centered up and down on their bars (T-20261210111041): each Text sits in a box that is the bar's own 18 rows
    // and starts at the WZ OptionPos x (14); the WZ OptionPos y is a text top, 2 rows above the middle of the bar.
    [TestMethod]
    public void TheLineWords_AreCenteredUpAndDownOnTheirBars()
    {
        using var game = TestGame.Loaded("abset-linecenter.png", Legendary(987_654));
        var window = Window();
        window.Sync();
        foreach (var bar in Bars(window))
        {
            var word = bar.Children.Single(o => o.Get<Text>() != null);
            Assert.AreEqual(TextLine.Middle, word.Get<Text>()!.Line);
            var barRect = bar.Get<Rect>()!;
            var wordRect = word.Get<Rect>()!;
            Assert.AreEqual(0, wordRect.Offset.Y, "the box starts at the top row of the bar");
            Assert.AreEqual(barRect.Size.Y, wordRect.Size.Y, "and is as tall as the bar");
            Assert.AreEqual(14, barRect.Offset.X + wordRect.Offset.X, "across: the WZ OptionPos x");
        }
    }

    // A Rare or Epic line can not be locked: it shows the greyed overlay and takes no click.
    [TestMethod]
    public void RareAndEpicLines_TakeNoClick_AndShowTheGreyedLock()
    {
        var chara = new CharaSlot
        {
            Name = "hero",
            Level = 200,
            AbilityGrade = PotentialGrade.Epic,
            Honor = 1_000_000,
            AbilityLines = new List<AbilityLine> { L(AbilityKind.AllStats, 15, PotentialGrade.Epic), L(AbilityKind.AllStats, 5, PotentialGrade.Rare), L(AbilityKind.AllStats, 5, PotentialGrade.Rare) },
        };
        using var game = TestGame.Loaded("abset-nolock.png", chara);
        var window = Window();
        window.Sync();
        var bars = Bars(window);
        foreach (var bar in bars)
        {
            Assert.IsNull(bar.Get<Button>(), "no click");
            CollectionAssert.Contains(Pictures(bar), ("ui/abset_unlock_d.png", 0, 0));
        }
        Assert.AreEqual("200", CostText(window));
    }

    // A click locks a Unique or Legendary line and one more unlocks it; the cost follows (Legendary: 8,000 / 11,000 / 16,000) and the grade
    // title gets its lock layer; at two locks the third line takes no click.
    [TestMethod]
    public void ALockClick_ChangesTheCost_AndTwoLocksIsTheMost()
    {
        using var game = TestGame.Loaded("abset-cost.png", Legendary(987_654));
        var window = Window();
        window.Sync();
        Assert.AreEqual("8,000", CostText(window));
        CollectionAssert.DoesNotContain(Pictures(window.Host.Children[0]), ("ui/abset_gradelock.png", 9, 162));
        Bars(window)[0].Get<Button>()!.Press();
        window.Sync();
        Assert.AreEqual("11,000", CostText(window));
        CollectionAssert.Contains(Pictures(window.Host.Children[0]), ("ui/abset_gradelock.png", 9, 162));
        Bars(window)[1].Get<Button>()!.Press();
        window.Sync();
        Assert.AreEqual("16,000", CostText(window));
        Assert.IsNull(Bars(window)[2].Get<Button>(), "a third lock takes no click");
        CollectionAssert.Contains(Pictures(Bars(window)[2]), ("ui/abset_unlock_d.png", 0, 0));
        Bars(window)[0].Get<Button>()!.Press();
        window.Sync();
        Assert.AreEqual("11,000", CostText(window), "one more click unlocks");
    }

    // Use takes the cost of the picked grade and lock count and keeps the locked line; the page shows the new Honor EXP.
    [TestMethod]
    public void Use_TakesTheCost_KeepsTheLockedLine_AndRefreshesThePage()
    {
        var chara = Legendary(987_654);
        using var game = TestGame.Loaded("abset-use.png", chara);
        var page = UiWindow.List.OfType<AbilityWindow>().Last();
        page.Sync();
        var window = Window();
        window.Sync();
        Bars(window)[0].Get<Button>()!.Press();
        window.Sync();
        Use(window).Get<Button>()!.Press();
        Assert.AreEqual(987_654 - InnerAbility.RerollCost(PotentialGrade.Legendary, 1), chara.Honor);
        Assert.AreEqual(987_654 - 11_000, chara.Honor);
        Assert.AreEqual(AbilityKind.Boss, chara.AbilityLines![0].Kind, "the locked line is the same");
        Assert.AreEqual(18, chara.AbilityLines[0].Value);
        Assert.AreEqual(PotentialGrade.Legendary, chara.AbilityLines[0].Grade);
        window.Sync();
        page.Sync();
        Assert.AreEqual("11,000", CostText(window), "the lock stays for the next reroll");
        Assert.AreEqual("976,654", Nodes(page.Host).Where(o => o.Get<Text>() != null).Last().Get<Text>()!.Value());
        Assert.AreEqual("976,654", Nodes(window.Host).Where(o => o.Get<Text>() is { Align: TextAlign.Right }).First().Get<Text>()!.Value());
    }

    // The Honor EXP does not cover the cost: Use is the greyed art and takes no click.
    [TestMethod]
    public void Use_IsGreyed_WithoutTheHonorExp()
    {
        var chara = Legendary(5_000);
        using var game = TestGame.Loaded("abset-poor.png", chara);
        var window = Window();
        window.Sync();
        var use = Use(window);
        Assert.IsNull(use.Get<Button>());
        CollectionAssert.Contains(Pictures(use), ("ui/abset_use_d.png", 0, 0));
        Assert.AreEqual(5_000, chara.Honor);
        Assert.AreEqual("8,000", CostText(window));
    }

    // The Honor EXP is exactly the cost: Use takes the click and leaves 0.
    [TestMethod]
    public void Use_IsLive_WhenTheHonorExpIsExactlyTheCost()
    {
        var chara = Legendary(8_000);
        using var game = TestGame.Loaded("abset-exact.png", chara);
        var window = Window();
        window.Sync();
        Use(window).Get<Button>()!.Press();
        Assert.AreEqual(0, chara.Honor);
    }

    // Closing the window drops the locks.
    [TestMethod]
    public void Closing_DropsTheLocks()
    {
        using var game = TestGame.Loaded("abset-close.png", Legendary(987_654));
        var window = Window();
        window.Sync();
        Bars(window)[0].Get<Button>()!.Press();
        window.Sync();
        window.Show = true;
        window.Hide();
        window.Show = true; // opened again: a window opens with fresh content
        window.Dirty = true;
        window.Sync();
        Assert.AreEqual("8,000", CostText(window));
    }

    // The three line bars (230x18), top to bottom.
    private static List<GameObject> Bars(AbilityResetWindow window) =>
        Nodes(window.Host.Children[0]).Where(o => o.Get<Rect>() is { } r && r.Size == new Point(Lay.Get("barW", -1), Lay.Get("barH", -1))).ToList();

    private static readonly PanelLayout Lay = PanelLayout.Load(Path.Combine(MushTownGame.LayoutsDir, "panel-ability-reset.json"));

    private static GameObject Use(AbilityResetWindow window) =>
        Nodes(window.Host.Children[0]).Single(o => o.Get<Rect>() is { } r && r.Offset == new Point(10, 363) && r.Size == new Point(228, 36));

    // The second right-aligned number is the cost.
    private static string CostText(AbilityResetWindow window) =>
        Nodes(window.Host.Children[0]).Where(o => o.Get<Text>() is { Align: TextAlign.Right }).Last().Get<Text>()!.Value();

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
