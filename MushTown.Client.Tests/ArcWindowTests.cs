using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Arcane window's own wiring (T-20261208224304): a symbol the server says the taker took lands in its area's slot and never
// in the bag, each further one adds a point of exp, and the ENHANCE question pays the mesos, takes the level and starts the
// exp over. Cancel changes nothing.
[TestClass]
public class ArcWindowTests
{
    private const int Symbol = 1712001; // an Arcane Symbol of the first area

    // The window of the game just made: TestGame clears the static list before a game is built.
    private static ArcWindow Window() => UiWindow.List.OfType<ArcWindow>().Last();

    [TestMethod]
    public void Pickup_PutsTheSymbolInItsSlot_AndNeverInTheBag()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1_000_000 };
        using var game = TestGame.Loaded("arc-pickup.png", chara);

        TestGame.TakeSymbol(game, Symbol);
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Level, "the empty slot takes the symbol at level 1");
        Assert.AreEqual(0, ArcaneLoadout.InSlot(chara, 0)!.Exp);
        Assert.AreEqual(0, Inventory.Count(chara, "use", Symbol), "and nothing goes into the bag");

        TestGame.TakeSymbol(game, Symbol);
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Exp, "the next one is one point of exp");
        Assert.AreEqual(1, ArcaneLoadout.InSlot(chara, 0)!.Level, "a pickup never levels the symbol up");
        Assert.AreEqual(0, Inventory.Count(chara, "use", Symbol));
    }

    [TestMethod]
    public void Enhance_AsksFirst_ThenPaysAndStartsTheExpOver()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 5_000_000 };
        using var game = TestGame.Loaded("arc-enhance.png", chara);
        var symbol = new ArcaneSymbolSlot { ItemId = Symbol, Level = 1, Exp = ArcaneSymbol.NextLevelCost(1) };
        ArcaneLoadout.Owned(chara).Add(symbol);
        var window = Window();

        TestGame.Call(window, "Ask", 0);
        var question = Clicks(Question(window));
        Assert.AreEqual(2, question.Count, "Yes and Cancel");
        Assert.AreEqual(1, symbol.Level, "the question alone changes nothing");
        question[0].Press(); // Yes
        Assert.AreEqual(2, symbol.Level);
        Assert.AreEqual(0, symbol.Exp, "the new level starts at no exp");
        Assert.AreEqual(5_000_000 - ArcaneSymbol.Meso(0, 1), chara.Mesos);

        TestGame.Call(window, "Ask", 0);
        Clicks(Question(window))[1].Press(); // Cancel
        Assert.AreEqual(2, symbol.Level, "cancel changes nothing");
        Assert.AreEqual(0, symbol.Exp);
        Assert.AreEqual(5_000_000 - ArcaneSymbol.Meso(0, 1), chara.Mesos);
    }

    // The tooltip's exp line: the exp, what the level takes and the share cut to a whole percent (371 of 372 is 99%).
    [TestMethod]
    public void ExpText_IsTheExp_WhatTheLevelTakes_AndTheShareCut()
    {
        Assert.AreEqual("371 / 372 ( 99% )", EquipTip.ExpText(new ArcaneSymbolSlot { ItemId = 1712006, Level = 19, Exp = 371 }));
        Assert.AreEqual("0 / 12 ( 0% )", EquipTip.ExpText(new ArcaneSymbolSlot { ItemId = 1712001, Level = 1, Exp = 0 }));
        Assert.AreEqual("12 / 12 ( 100% )", EquipTip.ExpText(new ArcaneSymbolSlot { ItemId = 1712001, Level = 1, Exp = 12 }));
    }

    // The growth lines of a level 19 symbol are the formula's numbers the reference picture shows (INT +2100, ARC +210).
    [TestMethod]
    public void SymbolNumbers_AreTheLevelsMainStatAndArc()
    {
        Assert.AreEqual(2100, ArcaneSymbol.MainStat(19));
        Assert.AreEqual(210, ArcaneSymbol.Arc(19));
    }

    // The exporter writes one lit and one dim art file per job in ArcaneSymbol.JobLabels, and the window preloads and the tooltip
    // draws those same names: a file renamed or missing on disk shows here (a --shot loads on demand and would not).
    [TestMethod]
    public void JobLabels_AreTheTwelveArtFilesTheExportWrites()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "assets", "ui", "arc_slot.png")))
        {
            if (dir.Parent == null) Assert.Inconclusive("no assets/ui above the test output: this check needs the repo");
            dir = dir.Parent;
        }
        foreach (string job in ArcaneSymbol.JobLabels)
        {
            Assert.IsTrue(File.Exists(Path.Combine(dir.FullName, "assets", "ui", $"arc_job_{job}.png")), job);
            Assert.IsTrue(File.Exists(Path.Combine(dir.FullName, "assets", "ui", $"arc_job_{job}_d.png")), job);
        }
    }

    // The question the window builds for the open card: the modal root, its silent blocker and the popup.
    private static GameObject Question(ArcWindow window) => (GameObject)TestGame.Call(window, "AskBox")!;

    // The click buttons of a tree, in draw order: the question's Yes, then Cancel (the blocker is Silent).
    private static List<Button> Clicks(GameObject o)
    {
        var found = new List<Button>();
        if (o.Get<Button>() is { Kind: ButtonKind.Click } button) found.Add(button);
        foreach (var child in o.Children) found.AddRange(Clicks(child));
        return found;
    }
}
