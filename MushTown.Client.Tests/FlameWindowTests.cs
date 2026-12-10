using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Flame page of the enhancement window (T-20261208094042): the two flames (Eternal, Black), their prices, and the show in the window that plays at the Reset click:
// the sounds, the clicks held until it ends, and the real state drawn after it.
[TestClass]
public class FlameWindowTests
{
    private const int Glove = 1082609;

    private static object? Call(EnhanceWindow w, string method, params object[] args) =>
        typeof(EnhanceWindow).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(w, args);

    private static T Get<T>(EnhanceWindow w, string field) =>
        (T)typeof(EnhanceWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!;

    private static void Set(EnhanceWindow w, string field, object? value) =>
        typeof(EnhanceWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(w, value);

    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup(long mesos, bool worn = false)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = mesos };
        var piece = chara.NewPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = 10 };
        if (worn) chara.Gear = new List<EquipPiece> { piece };
        else Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("flame-window.png", chara);
        var window = UiWindow.List.OfType<EnhanceWindow>().Last();
        window.SelectPiece(piece.Uid);
        window.ShowPage(EnhancePage.Flame);
        return (game, window, chara, piece);
    }

    // Each flame takes its own price from the purse and rolls T2..T5 lines (the Black one rolls like the Eternal one); the show starts at the click.
    [TestMethod]
    public void Reroll_PaysThePickedFlame_AndRollsTheSameTiers()
    {
        foreach ((RebirthFlame flame, long price) in new[] { (RebirthFlame.Eternal, 12_000_000L), (RebirthFlame.Black, 22_000_000L) })
        {
            var (game, window, chara, piece) = Setup(100_000_000);
            using (game)
            {
                Set(window, "_flameKind", flame);
                Call(window, "TryRerollFlame");
                Assert.AreEqual(100_000_000 - price, chara.Mesos, flame.ToString());
                Assert.IsNotNull(Get<EnhanceFxPlay>(window, "_play"), "the show plays");
                if (flame == RebirthFlame.Black) // the Black roll waits for the new card
                {
                    Assert.AreEqual(0, piece.Enhance!.Flame.Count, "not written yet");
                    window.Sync();
                    EndShow(window);
                    window.EndChoice(apply: true);
                }
                Assert.AreEqual(Flame.MaxLines, piece.Enhance!.Flame.Count);
                Assert.IsTrue(piece.Enhance.Flame.All(l => l.Tier is >= 2 and <= 5), flame + " tiers");
            }
        }
    }

    // The sounds of the show: the flame's try at the click, then the success light and the banner word.
    [TestMethod]
    public void Reroll_PlaysTheFlamesTry_ThenTheSuccessLightAndBanner()
    {
        foreach ((RebirthFlame flame, string key) in new[] { (RebirthFlame.Eternal, "eternal"), (RebirthFlame.Black, "black") })
        {
            var (game, window, _, _) = Setup(100_000_000);
            using (game)
            {
                Set(window, "_flameKind", flame);
                Call(window, "TryRerollFlame");
                var play = Get<EnhanceFxPlay>(window, "_play");
                var played = new List<string>();
                new EnhanceSfx(play.Cues).Tick(1_000_000f, played.Add);
                CollectionAssert.AreEqual(new[] { $"ench_bs_try_{key}", "ench_sf_succ_item_3", "ench_sf_succ_text_3" }, played);
                Assert.AreEqual(0, play.Cues[0].Ms);
                Assert.IsTrue(play.Show!.TotalMs is >= 1000 and <= 2000, "about 1 to 2 seconds");
            }
        }
    }

    // While the show plays the page shows the piece and the purse as they were, the Reset button is not live, a silent cover takes the clicks, and when the show
    // ends the window draws the real state (the new lines, the paid purse).
    [TestMethod]
    public void WhileTheShowPlays_ClicksAreHeld_AndTheRealStateComesAtTheEnd()
    {
        var (game, window, chara, piece) = Setup(100_000_000);
        using (game)
        {
            var before = piece.Enhance!.Flame.ToList();
            Call(window, "TryRerollFlame");
            window.Sync();
            Assert.IsFalse((bool)Call(window, "CanRerollFlame")!, "no second reroll while the show plays");
            var cover = Nodes(window.Host.Children[0]).Where(o => o.Get<Button>() is { Kind: ButtonKind.Silent } && o.Get<Rect>()!.Size == new Microsoft.Xna.Framework.Point(window.Rect().Width, window.Rect().Height)).ToList();
            Assert.AreEqual(1, cover.Count, "the cover takes the clicks");
            Assert.AreEqual(100_000_000, Get<EnhanceFxPlay>(window, "_play").Meso, "the page keeps the purse as it was");
            Assert.AreEqual(before.Count, Get<EnhanceFxPlay>(window, "_play").Piece!.Enhance!.Flame.Count);
            // the layer's own clock ends the show
            var layer = Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!;
            layer.Update(5f);
            Assert.IsNull(Get<EnhanceFxPlay>(window, "_play"), "the show is over");
            Assert.IsTrue(window.Dirty);
            window.Sync();
            Assert.IsTrue((bool)Call(window, "CanRerollFlame")!, "the clicks are back");
            Assert.AreEqual(88_000_000, chara.Mesos);
        }
    }

    // The Combat Power row reads the live number, which is the new roll's at once: while the show plays it shows the number at the start (like the four lines), and after it the new one.
    [TestMethod]
    public void CombatPower_ShowsTheOldNumberWhileTheShowPlays_AndTheNewOneAfter()
    {
        var (game, window, _, _) = Setup(100_000_000, worn: true);
        using (game)
        {
            long before = (long)TestGame.Call(game, "CombatPowerNow")!;
            Call(window, "TryRerollFlame");
            long after = (long)TestGame.Call(game, "CombatPowerNow")!;
            Assert.AreNotEqual(before, after, "the roll changed the live number");
            window.Sync();
            Assert.IsTrue(HasText(window, before.ToString("#,##0")), "the old number while the show plays");
            Assert.IsFalse(HasText(window, after.ToString("#,##0")));
            Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!.Update(5f);
            window.Sync();
            Assert.IsTrue(HasText(window, after.ToString("#,##0")), "the new number after it");
        }
    }

    private static bool HasText(EnhanceWindow window, string text) =>
        Nodes(window.Host.Children[0]).Any(o => o.Get<Text>()?.Value() == text);

    // The two cost slots are the two flames; a click on the second names the Black one with its price.
    [TestMethod]
    public void TheCostRow_HasTheTwoFlames_WithTheirNamesAndPrices()
    {
        var (game, window, _, _) = Setup(100_000_000);
        using (game)
        {
            window.Sync();
            Assert.AreEqual("Eternal Rebirth Flame  ·  12,000,000 Mesos", PickLine(window));
            Set(window, "_flameKind", RebirthFlame.Black);
            window.Dirty = true;
            window.Sync();
            Assert.AreEqual("Black Rebirth Flame  ·  22,000,000 Mesos", PickLine(window));
        }
    }

    // The purse is short for the Black flame (22,000,000) but not the Eternal one (12,000,000): the page button is the greyed one.
    [TestMethod]
    public void BlackFlame_NeedsItsOwnPrice()
    {
        var (game, window, _, _) = Setup(15_000_000);
        using (game)
        {
            Assert.IsTrue((bool)Call(window, "CanRerollFlame")!);
            Set(window, "_flameKind", RebirthFlame.Black);
            Assert.IsFalse((bool)Call(window, "CanRerollFlame")!);
        }
    }

    // The Black flame opens its keep/replace screen when the window show has ended, not before; the Eternal flame opens none (T-20261208095253).
    [TestMethod]
    public void BlackFlame_OpensTheScreenAfterTheShow_EternalOpensNone()
    {
        foreach ((RebirthFlame flame, bool screen) in new[] { (RebirthFlame.Black, true), (RebirthFlame.Eternal, false) })
        {
            var (game, window, _, _) = Setup(100_000_000);
            using (game)
            {
                Set(window, "_flameKind", flame);
                Call(window, "TryRerollFlame");
                Assert.IsFalse(window.ChoiceOpen, flame + ": not while the show plays");
                Assert.IsFalse(FullHost(game).Enabled);
                window.Sync();
                Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!.Update(5f); // the show ends
                Assert.AreEqual(screen, window.ChoiceOpen, flame.ToString());
                Assert.AreEqual(screen, FullHost(game).Enabled, flame + ": the modal root holds the screen");
            }
        }
    }

    private static void EndShow(EnhanceWindow window) =>
        Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!.Update(5f);

    // The screen takes every click (a silent button under the two card buttons): the left card keeps the old four lines, only the right card writes the new ones.
    [TestMethod]
    public void TheScreen_TakesTheClicks_AndOnlyTheRightCardWritesTheNewLines()
    {
        foreach (bool pickOld in new[] { true, false })
        {
            var (game, window, chara, piece) = Setup(100_000_000);
            using (game)
            {
                var oldLines = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 840, 3) };
                piece.Enhance!.Flame = oldLines;
                Set(window, "_flameKind", RebirthFlame.Black);
                Call(window, "TryRerollFlame");
                CollectionAssert.AreEqual(oldLines, piece.Enhance.Flame, "the roll is not written at the click");
                window.Sync();
                Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!.Update(5f);
                var body = FullHost(game).Children.Single();
                Assert.IsTrue(body.Get<Button>() is { Kind: ButtonKind.Silent }, "a click anywhere else picks nothing");
                Assert.AreEqual(2, body.Children.Count(c => c.Get<Button>() is { Kind: ButtonKind.Click }), "the two cards");
                var cards = body.Children.Where(c => c.Get<Button>() is { Kind: ButtonKind.Click }).OrderBy(c => c.Get<Rect>()!.Offset.X).ToList();
                Assert.IsTrue(cards[0].Get<Rect>()!.Size.Y == 410 && cards[1].Get<Rect>()!.Offset.X > cards[0].Get<Rect>()!.Offset.X, "left card, right card, 234x410");
                cards[pickOld ? 0 : 1].Get<Button>()!.Press();
                Assert.IsFalse(window.ChoiceOpen, "the screen is gone");
                Assert.IsFalse(FullHost(game).Enabled);
                if (pickOld) CollectionAssert.AreEqual(oldLines, piece.Enhance.Flame, "the old four lines stay");
                else
                {
                    Assert.AreEqual(Flame.MaxLines, piece.Enhance.Flame.Count);
                    Assert.IsFalse(piece.Enhance.Flame.SequenceEqual(oldLines), "the new lines are written");
                }
                Assert.AreEqual(100_000_000 - 22_000_000, chara.Mesos, "the price is paid either way");
            }
        }
    }

    // Not picking is keeping the old four lines (T-20261208094043): Esc (EndChoice without the pick), closing the window with the screen up and closing it while the show plays all leave the
    // piece's lines as they were, and the purse stays paid. A dropped show opens no screen.
    [TestMethod]
    public void Esc_AndClosingTheWindow_KeepTheOldLines()
    {
        var (game, window, chara, piece) = Setup(100_000_000);
        using (game)
        {
            var oldLines = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 840, 3) };
            piece.Enhance!.Flame = oldLines;
            for (int how = 0; how < 3; how++) // Esc, closed with the screen up, closed during the show
            {
                Set(window, "_flameKind", RebirthFlame.Black);
                Call(window, "TryRerollFlame");
                window.Sync();
                if (how < 2) EndShow(window);
                Assert.AreEqual(how < 2, window.ChoiceOpen);
                if (how == 0) window.EndChoice(apply: false); // Esc
                else window.OnClosed();
                Assert.IsFalse(window.ChoiceOpen);
                Assert.IsFalse(FullHost(game).Enabled, "no screen is left open");
                CollectionAssert.AreEqual(oldLines, piece.Enhance.Flame, "case " + how);
            }
            Assert.AreEqual(100_000_000 - 3 * 22_000_000, chara.Mesos, "paid each time");
        }
    }

    private static GameObject FullHost(MushTownGame game) => TestGame.Get<GameObject>(game, "_fullHost");

    private static string PickLine(EnhanceWindow window) =>
        Nodes(window.Host.Children[0]).Select(o => o.Get<Text>()?.Value()).First(t => t != null && t.Contains("Rebirth Flame  ·"))!;

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var child in o.Children) found.AddRange(Nodes(child));
        return found;
    }
}
