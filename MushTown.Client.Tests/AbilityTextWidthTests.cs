using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261210111043: every line the Inner Ability can write (each word, each grade it comes at, each number) fits the line box of the page (layouts/panel-ability.json textW) and of the reroll window
// (layouts/panel-ability-reset.json textW) on one line, so Text.Fit never cuts it with "..". The width is measured with the game's own small font (UiText, the real Maplestory-Light file): UiText.Wrap measures a text
// with GDI+ MeasureString in the same Maple(12) font that bakes the small texts, and gives more than one line when the text is wider than the box. The baked width is the measured width rounded up, so for a whole-pixel box
// the two tests agree; MeasureString is never smaller than the baked width, so a line that passes here is not cut by Fit.
[TestClass]
public class AbilityTextWidthTests
{
    private static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "assets", "fonts", "Maplestory-Light.ttf"))) return d.FullName;
        Assert.Inconclusive("needs assets/fonts/Maplestory-Light.ttf (the game's font) above the test output");
        return "";
    }

    private static int TextW(string root, string layout) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "layouts", layout))).RootElement.GetProperty("textW").GetInt32();

    [TestMethod]
    public void EveryLine_FitsTheLineBoxOfBothWindows_OnOneLine()
    {
        string root = Root();
        int pageW = TextW(root, "panel-ability.json"), resetW = TextW(root, "panel-ability-reset.json");
        using var ui = new UiText(null!, Path.Combine(root, "assets", "fonts"));
        int checkedLines = 0;
        foreach (var kind in Enum.GetValues<AbilityKind>())
            foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
                foreach (var (value, _) in InnerAbility.Slots(kind, grade) ?? Array.Empty<(int, int)>())
                {
                    string text = InnerAbility.LineText(new AbilityLine { Kind = kind, Value = value, Grade = grade });
                    Assert.AreEqual(1, ui.Wrap(text, pageW).Count, $"{text}: cut in the page ({pageW})");
                    Assert.AreEqual(1, ui.Wrap(text, resetW).Count, $"{text}: cut in the reroll window ({resetW})");
                    checkedLines++;
                }
        Assert.IsTrue(checkedLines > 400, $"{checkedLines} lines");
        Assert.IsTrue(ui.Wrap("Magic ATT +1 every 10 Levels and a long text that is wider than any line box of the page", pageW).Count > 1, "the measure can fail a long text");
    }
}
