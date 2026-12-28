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
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = 10 };
        if (worn) chara.Gear = new List<EquipPiece> { piece };
        else Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("flame-window.png", chara);
        try
        {
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            window.SelectPiece(piece.Uid);
            window.ShowPage(EnhancePage.Flame);
            return (game, window, chara, piece);
        }
        catch { game.Dispose(); throw; }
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

    // The sound and length of the show (T-20261209163457): the flame's try at the click and nothing else, and it ends with the light (about 0.7 s): no success light sound, no word sound.
    [TestMethod]
    public void Reroll_PlaysOnlyTheFlamesTry()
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
                CollectionAssert.AreEqual(new[] { $"ench_bs_try_{key}" }, played);
                Assert.AreEqual(0, play.Cues[0].Ms);
                Assert.AreEqual(0, play.Show!.Text.Frames.Count, "no SUCCESS word");
                Assert.IsTrue(play.Show.TotalMs is >= 600 and <= 900, "about 0.7 seconds");
            }
        }
    }

    // While the show plays the page shows the piece and the purse as they were, Reset and Close are held, and when the show
    // ends the window draws the real state (the new lines, the paid purse).
    [TestMethod]
    public void WhileTheShowPlays_ResetAndCloseAreHeld_AndTheRealStateComesAtTheEnd()
    {
        var (game, window, chara, piece) = Setup(100_000_000);
        using (game)
        {
            var before = piece.Enhance!.Flame.ToList();
            Call(window, "TryRerollFlame");
            window.Sync();
            Assert.IsFalse((bool)Call(window, "CanRerollFlame")!, "no second reroll while the show plays");
            Assert.IsFalse(window.CanClose, "the window stays open during the show");
            Assert.AreEqual(100_000_000, Get<EnhanceFxPlay>(window, "_play").Meso, "the page keeps the purse as it was");
            Assert.AreEqual(before.Count, Get<EnhanceFxPlay>(window, "_play").Piece!.Enhance!.Flame.Count);
            // the layer's own clock ends the show
            var layer = Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!;
            layer.Update(5f);
            Assert.IsNull(Get<EnhanceFxPlay>(window, "_play"), "the show is over");
            Assert.IsTrue(window.Dirty);
            window.Sync();
            Assert.IsTrue((bool)Call(window, "CanRerollFlame")!, "Reset is back");
            Assert.IsTrue(window.CanClose, "the window can close after the show");
            Assert.AreEqual(88_000_000, chara.Mesos);
        }
    }

    // The Combat Power row is the change the four flame lines make (T-20261209163457): the character's Combat Power with the piece as it is minus the same piece without its flame lines,
    // written with a sign (+ green, - red). While the show plays the page keeps the piece as it was, so it shows the old change (the one of the lines before the roll); after it, the new one.
    [TestMethod]
    public void CombatPower_IsTheSignedChange_OldWhileTheShowPlays_NewAfter()
    {
        var (game, window, _, piece) = Setup(100_000_000, worn: true);
        using (game)
        {
            var oldLines = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 840, 3) };
            piece.Enhance!.Flame = oldLines;
            string before = Change(game, piece);
            Assert.IsTrue(before.StartsWith('+'), "the old lines add power: " + before);
            Set(window, "_rng", new Random(1)); // a fixed roll: the real dice can give the same change as the old lines, which the next assert forbids (the roll is the window's own _rng)
            Call(window, "TryRerollFlame");
            string after = Change(game, piece);
            Assert.AreNotEqual(before, after, "the roll changed the change");
            window.Sync();
            Assert.IsTrue(HasText(window, before), "the old change while the show plays");
            Assert.IsFalse(HasText(window, after));
            Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!.Update(5f);
            window.Sync();
            Assert.IsTrue(HasText(window, after), "the new change after it");
            var ink = Nodes(window.Host.Children[0]).Select(o => o.Get<Text>()).First(t => t != null && t.Value() == after)!.Ink;
            Assert.IsTrue(after.StartsWith('+') ? ink.G > ink.R : after.StartsWith('-') ? ink.R > ink.G : ink == Microsoft.Xna.Framework.Color.White, "green for +, red for -, white for 0");
        }
    }

    // The change of the piece's flame lines as the window writes it: with the lines minus without them, the sign first, thousands commas.
    private static string Change(MushTownGame game, EquipPiece piece)
    {
        var without = piece.Enhance!.Clone();
        without.Flame = new List<EnhanceLine>();
        long change = (long)TestGame.Call(game, "CombatPowerWith", piece, piece.Enhance)! - (long)TestGame.Call(game, "CombatPowerWith", piece, without)!;
        return (change > 0 ? "+" : change < 0 ? "-" : "") + Math.Abs(change).ToString("#,##0");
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

    // T-20261208093339: the Flame page shows the lines sorted by name, each in the color of its tier (T4..T7 the Rare, Epic, Unique and Legendary potential colors, T1..T3 the page's plain grey); the piece
    // keeps the lines as they were rolled.
    [TestMethod]
    public void FlamePage_ShowsTheLinesSortedByName_InTheirTierColors()
    {
        var (game, window, _, piece) = Setup(100_000_000);
        using (game)
        {
            var rolled = new List<EnhanceLine>
            {
                new(StatKey.STR, StatValueType.FLAT, 20, 5, StatKey.DEX), new(StatKey.MAX_HP, StatValueType.FLAT, 2520, 6), new(StatKey.MATT, StatValueType.FLAT, 7, 7),
                new(StatKey.INT, StatValueType.FLAT, 32, 4), new(StatKey.DEX, StatValueType.FLAT, 16, 2),
            };
            piece.Enhance!.Flame = rolled.ToList();
            window.ShowPage(EnhancePage.Flame);
            window.Sync();

            var names = new[] { "DEX", "INT", "Magic ATT", "Max HP", "STR, DEX" };
            var rows = Nodes(window.Host.Children[0]).Where(o => o.Get<Text>() is { } t && names.Contains(t.Value())).OrderBy(o => o.Get<Rect>()!.Screen.Y).ToList();
            CollectionAssert.AreEqual(names, rows.Select(o => o.Get<Text>()!.Value()).ToArray(), "sorted by name, top to bottom");
            var grey = new Microsoft.Xna.Framework.Color(190, 208, 211);
            CollectionAssert.AreEqual(new[] { grey, PotentialInk.Grade[0], PotentialInk.Grade[3], PotentialInk.Grade[2], PotentialInk.Grade[1] },
                rows.Select(o => o.Get<Text>()!.Ink).ToArray(), "T2 grey, T4 Rare, T7 Legendary, T6 Unique, T5 Epic");
            CollectionAssert.AreEqual(rolled, piece.Enhance.Flame, "the piece keeps its own order");
        }
    }

    // The tier to color table: T4, T5, T6, T7 are the four potential grade colors (the tooltip's own), T1..T3 the plain color that is passed in.
    [TestMethod]
    public void FlameTierInk_T4ToT7ArePotentialGradeColors_BelowIsPlain()
    {
        var plain = new Microsoft.Xna.Framework.Color(1, 2, 3);
        foreach (int tier in new[] { 1, 2, 3 }) Assert.AreEqual(plain, PotentialInk.OfFlameTier(tier, plain), $"T{tier}");
        Assert.AreEqual(4, PotentialInk.Grade.Length);
        for (int tier = 4; tier <= 7; tier++) Assert.AreEqual(PotentialInk.Grade[tier - 4], PotentialInk.OfFlameTier(tier, plain), $"T{tier}");
        Assert.AreEqual(new Microsoft.Xna.Framework.Color(102, 255, 255), PotentialInk.Grade[0], "Rare");
        Assert.AreEqual(new Microsoft.Xna.Framework.Color(204, 255, 0), PotentialInk.Grade[3], "Legendary");
    }

    // The Black flame's screen shows both cards sorted by name; the roll the right card writes keeps the order it was rolled in.
    [TestMethod]
    public void BlackFlameScreen_ShowsBothCardsSorted_AndTheWriteKeepsTheRolledOrder()
    {
        var (game, window, _, piece) = Setup(100_000_000);
        using (game)
        {
            var oldLines = new List<EnhanceLine> { new(StatKey.STR, StatValueType.FLAT, 24, 3), new(StatKey.DEX, StatValueType.FLAT, 24, 3), new(StatKey.DAMAGE_PCT, StatValueType.FLAT, 2, 2), new(StatKey.ALL_STATS_PCT, StatValueType.PERCENT, 3, 3) };
            var rolled = new List<EnhanceLine> { new(StatKey.MAX_HP, StatValueType.FLAT, 840, 2), new(StatKey.MATT, StatValueType.FLAT, 3, 3), new(StatKey.INT, StatValueType.FLAT, 32, 4), new(StatKey.STR, StatValueType.FLAT, 16, 4, StatKey.DEX) };
            piece.Enhance!.Flame = oldLines.ToList();

            var show = (PotentialChoiceShow)Call(window, "StartFlameChoice", piece, rolled)!;

            CollectionAssert.AreEqual(new[] { "All Stats", "DEX", "Damage", "STR" }, show.BeforeLines.Select(EnhanceText.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "INT", "Magic ATT", "Max HP", "STR, DEX" }, show.AfterLines.Select(EnhanceText.Name).ToArray());
            CollectionAssert.AreEqual(oldLines, piece.Enhance.Flame, "nothing is written by showing it");
            window.EndChoice(apply: true);
            CollectionAssert.AreEqual(rolled, piece.Enhance.Flame, "the new card writes the roll as rolled, not sorted");
        }
    }

    // The window cannot be closed while a flame show plays (Esc, the key, the icon); the Black flame's screen opens when the show ends and Esc keeps the old lines.
    [TestMethod]
    public void Hide_DoesNothingWhileTheShowPlays()
    {
        foreach (var flame in new[] { RebirthFlame.Eternal, RebirthFlame.Black })
        {
            var (game, window, _, _) = Setup(100_000_000);
            using (game)
            {
                Set(window, "_flameKind", flame);
                window.Show = true;
                Call(window, "TryRerollFlame");
                window.Hide();
                Assert.IsTrue(window.Show, flame + ": still open");
                Assert.IsNotNull(Get<EnhanceFxPlay>(window, "_play"), "the show goes on");
                window.Sync();
                EndShow(window);
                if (flame == RebirthFlame.Black) window.EndChoice(apply: false);
                window.Hide();
                Assert.IsFalse(window.Show, flame + ": closes after the show");
            }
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
