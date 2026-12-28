using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The Potential page of the enhancement window (T-20261208094043): the show in the window that plays at the Reset click (the sounds, the clicks held, the real state after
// it, the rank-up show), and the Bright Cube's keep/replace screen: only the new card writes the roll, not picking (the old card, Esc, closing the window) keeps the old lines.
[TestClass]
public class PotentialWindowTests
{
    private const int Glove = 1082609;

    private static object? Call(EnhanceWindow w, string method, params object[] args) =>
        typeof(EnhanceWindow).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(w, args);

    private static T Get<T>(EnhanceWindow w, string field) =>
        (T)typeof(EnhanceWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!;

    private static void Set(EnhanceWindow w, string field, object? value) =>
        typeof(EnhanceWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(w, value);

    private static (MushTownGame Game, EnhanceWindow Window, CharaSlot Chara, EquipPiece Piece) Setup(PotentialCube cube, PotentialGrade grade = PotentialGrade.Epic)
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 100_000_000 };
        var piece = chara.NewPlainPiece(Glove);
        piece.Enhance = new EquipEnhance { Stars = 10, Grade = grade };
        Assert.IsTrue(Inventory.AddPiece(chara, piece));
        var game = TestGame.Loaded("potential-window.png", chara);
        try
        {
            piece.Enhance.Potential = Potential.Roll(game.Items[Glove], grade, cube, new Random(1));
            var window = UiWindow.List.OfType<EnhanceWindow>().Last();
            window.SelectPiece(piece.Uid);
            window.ShowPage(EnhancePage.Potential);
            Set(window, "_potCube", cube);
            return (game, window, chara, piece);
        }
        catch { game.Dispose(); throw; }
    }

    // The first number the grade roll draws decides the lift: a seed under 0.1 lifts (the chance is 12% or more), one over 0.5 does not.
    private static Random Seed(bool lifts)
    {
        for (int seed = 0; ; seed++)
        {
            double first = new Random(seed).NextDouble();
            if (lifts ? first < 0.1 : first > 0.5) return new Random(seed);
        }
    }

    private static void EndShow(EnhanceWindow window)
    {
        window.Sync();
        Nodes(window.Host.Children[0]).Select(o => o.Get<EnhanceFxLayer>()).Single(l => l != null)!.Update(5f);
    }

    // The window cannot be closed while a Potential show plays (Esc, the key, the icon), a rank-up show included; after the show it closes.
    [TestMethod]
    public void Hide_DoesNothingWhileTheShowPlays()
    {
        foreach (bool lifts in new[] { false, true })
        {
            var (game, window, _, _) = Setup(PotentialCube.Glowing);
            using (game)
            {
                Set(window, "_rng", Seed(lifts));
                window.Show = true;
                Call(window, "TryRerollPotential");
                window.Hide();
                Assert.IsTrue(window.Show, "still open, lifts=" + lifts);
                Assert.IsNotNull(Get<EnhanceFxPlay>(window, "_play"), "the show goes on");
                EndShow(window);
                window.Hide();
                Assert.IsFalse(window.Show, "closes after the show, lifts=" + lifts);
            }
        }
    }

    // T-20261208093339: only the flame lines are sorted by name; the potential page and the Bright Cube's screen keep the order of the lines (it means something there).
    [TestMethod]
    public void PotentialPageAndScreen_KeepTheOrderOfTheLines()
    {
        var (game, window, _, piece) = Setup(PotentialCube.Bright);
        using (game)
        {
            var lines = new List<EnhanceLine> { new(StatKey.MAX_HP, StatValueType.PERCENT, 9, 2), new(StatKey.INT, StatValueType.PERCENT, 12, 2), new(StatKey.MATT, StatValueType.PERCENT, 9, 2) };
            piece.Enhance!.Potential = lines.ToList();
            window.Sync();
            window.Sync();
            var texts = new[] { "Max HP +9%", "INT +12%", "Magic ATT +9%" };
            var rows = Nodes(window.Host.Children[0]).Where(o => o.Get<Text>() is { } t && texts.Contains(t.Value())).OrderBy(o => o.Get<Rect>()!.Screen.Y).ToList();
            CollectionAssert.AreEqual(texts, rows.Select(o => o.Get<Text>()!.Value()).ToArray(), "the page lists them as they are (not sorted)");

            var show = (PotentialChoiceShow)Call(window, "StartChoice", piece, PotentialGrade.Epic, lines.AsEnumerable().Reverse().ToList())!;

            CollectionAssert.AreEqual(lines, show.BeforeLines, "the old card in the piece's order");
            CollectionAssert.AreEqual(lines.AsEnumerable().Reverse().ToList(), show.AfterLines, "the new card in the rolled order");
            window.EndChoice(apply: false);
        }
    }

    private static GameObject FullHost(MushTownGame game) => TestGame.Get<GameObject>(game, "_fullHost");

    private static List<GameObject> Nodes(GameObject o)
    {
        var found = new List<GameObject> { o };
        foreach (var child in o.Children) found.AddRange(Nodes(child));
        return found;
    }

    // A Glowing reset plays the show at the click: the grade's try light and its try sound, no SUCCESS (T-20261209163457); it pays, holds the clicks, and the page shows the piece as it
    // was until the show ends, then the new lines.
    [TestMethod]
    public void GlowingReset_PlaysTheShow_AndWritesTheLinesAtTheEnd()
    {
        var (game, window, chara, piece) = Setup(PotentialCube.Glowing);
        using (game)
        {
            Set(window, "_rng", Seed(lifts: false));
            var before = piece.Enhance!.Potential.ToList();
            Call(window, "TryRerollPotential");
            Assert.AreEqual(100_000_000 - 12_000_000, chara.Mesos);
            var play = Get<EnhanceFxPlay>(window, "_play");
            CollectionAssert.AreEqual(before, play.Piece!.Enhance!.Potential, "the page keeps the piece as it was");
            Assert.AreEqual(100_000_000, play.Meso);
            var played = new List<string>();
            new EnhanceSfx(play.Cues).Tick(1_000_000f, played.Add);
            CollectionAssert.AreEqual(new[] { "ench_pt_try_epic" }, played, "the try only: no success light sound, no word sound");
            Assert.AreEqual(0, play.Show!.Summary.Frames.Count + play.Show.Text.Frames.Count, "no success light, no word");
            Assert.IsTrue(play.Show.TotalMs is >= 600 and <= 900, "about 0.7 seconds");
            Assert.IsFalse((bool)Call(window, "CanRerollPotential")!, "no second reset while the show plays");
            window.Sync();
            Assert.IsFalse(window.CanClose, "the window stays open during the show");
            EndShow(window);
            Assert.IsNull(Get<EnhanceFxPlay>(window, "_play"), "the show is over");
            Assert.IsFalse(window.ChoiceOpen, "a Glowing reset has no screen");
            Assert.AreEqual(PotentialGrade.Epic, piece.Enhance.Grade);
            Assert.AreEqual(3, piece.Enhance.Potential.Count);
            window.Sync();
            Assert.IsTrue((bool)Call(window, "CanRerollPotential")!, "Reset is back");
            Assert.IsTrue(window.CanClose, "the window can close after the show");
        }
    }

    // A reset that lifts the grade plays the rank-up show: the rank-up light and its word of the grade reached, and the rank-up sound of that grade in place of the success light's.
    [TestMethod]
    public void ARankUp_PlaysTheRankUpShowAndSound()
    {
        var (game, window, _, piece) = Setup(PotentialCube.Glowing);
        using (game)
        {
            Set(window, "_rng", Seed(lifts: true));
            Call(window, "TryRerollPotential");
            var play = Get<EnhanceFxPlay>(window, "_play");
            Assert.IsTrue(play.Show!.RankUp);
            Assert.AreEqual("p_epic_rank_item", play.Show.Summary.Stem);
            Assert.AreEqual("p_epic_rank_text", play.Show.Text.Stem);
            Assert.IsTrue(play.Show.SummaryOnItem && play.Show.Summary.Frames.Count == 12 && play.Show.Text.Frames.Count == 10);
            var played = new List<string>();
            new EnhanceSfx(play.Cues).Tick(1_000_000f, played.Add);
            CollectionAssert.AreEqual(new[] { "ench_pt_try_epic", "ench_pt_rank_unique", "ench_sf_succ_text_3" }, played);
            EndShow(window);
            Assert.AreEqual(PotentialGrade.Unique, piece.Enhance!.Grade);
        }
    }

    // A Legendary piece cannot go up: its show is the plain one, the Legendary try only.
    [TestMethod]
    public void ALegendaryPiece_PlaysThePlainShow()
    {
        var (game, window, _, _) = Setup(PotentialCube.Glowing, PotentialGrade.Legendary);
        using (game)
        {
            Call(window, "TryRerollPotential");
            var play = Get<EnhanceFxPlay>(window, "_play");
            Assert.IsFalse(play.Show!.RankUp);
            var played = new List<string>();
            new EnhanceSfx(play.Cues).Tick(1_000_000f, played.Add);
            CollectionAssert.AreEqual(new[] { "ench_pt_try_legendary" }, played);
        }
    }

    // Every show of every grade has its 12 try frames (and, for a rank-up, 12 rank-up light frames and 10 banner frames) on disk, and every sound its cues name is exported.
    [TestMethod]
    public void EveryGrade_HasItsFramesAndSounds()
    {
        var (game, window, _, _) = Setup(PotentialCube.Glowing);
        using (game)
        {
            foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
                foreach (bool rank in grade == PotentialGrade.Legendary ? new[] { false } : new[] { false, true })
                {
                    var show = (EnhanceFxShow)Call(window, "BuildPotentialShow", grade, rank)!;
                    Assert.IsTrue(show.Item.Frames.Count == 12 && show.Summary.Frames.Count == (rank ? 12 : 0) && show.Text.Frames.Count == (rank ? 10 : 0), $"{grade} {rank}");
                    foreach (var clip in show.Clips)
                        for (int i = 0; i < clip.Frames.Count; i++)
                            if (!clip.Frames[i].Blank) Assert.IsTrue(File.Exists(Path.Combine(MushTownGame.AssetsDir, "ui", "enchfx", $"{clip.Stem}_{i}.png")), $"{clip.Stem}_{i}");
                    foreach (var (_, key) in EnhanceSound.PotentialCues(show))
                        Assert.IsTrue(File.Exists(Path.Combine(MushTownGame.AssetsDir, "sound", key + ".wav")), key);
                }
        }
    }

    // The Combat Power row is the change the grade and lines make (T-20261209163457): with the piece as it is minus the piece with no potential, signed. While the show plays it is the
    // old change, after it the new one. A bagged piece counts too (it is put in the place of what it would push off).
    [TestMethod]
    public void CombatPower_IsTheSignedChange_OldWhileTheShowPlays_NewAfter()
    {
        var (game, window, chara, piece) = Setup(PotentialCube.Glowing);
        using (game)
        {
            Assert.IsNull(chara.Gear?.FirstOrDefault(p => p.Uid == piece.Uid), "the piece is in the bag");
            Set(window, "_rng", Seed(lifts: false));
            string before = Change(game, piece);
            Assert.IsTrue(before.StartsWith('+'), "the potential adds power even for a bagged piece: " + before);
            Call(window, "TryRerollPotential");
            string after = Change(game, piece);
            Assert.AreNotEqual(before, after);
            window.Sync();
            Assert.IsTrue(HasText(window, before), "the old change while the show plays");
            Assert.IsFalse(HasText(window, after));
            EndShow(window);
            window.Sync();
            Assert.IsTrue(HasText(window, after), "the new change after it");
            var ink = Nodes(window.Host.Children[0]).Select(o => o.Get<Text>()).First(t => t != null && t.Value() == after)!.Ink;
            Assert.IsTrue(after.StartsWith('+') ? ink.G > ink.R : ink.R > ink.G, "green for +, red for -");
        }
    }

    private static bool HasText(EnhanceWindow window, string text) =>
        Nodes(window.Host.Children[0]).Any(o => o.Get<Text>()?.Value() == text);

    // The change of the piece's grade and lines as the window writes it: with them minus without them, the sign first, thousands commas.
    private static string Change(MushTownGame game, EquipPiece piece)
    {
        var without = piece.Enhance!.Clone();
        (without.Grade, without.Potential) = (PotentialGrade.None, new List<EnhanceLine>());
        long change = (long)TestGame.Call(game, "CombatPowerWith", piece, piece.Enhance)! - (long)TestGame.Call(game, "CombatPowerWith", piece, without)!;
        return (change > 0 ? "+" : change < 0 ? "-" : "") + Math.Abs(change).ToString("#,##0");
    }

    // A Bright reset pays at the click and plays the show first; the screen opens after it, and the piece keeps its grade and lines until the new card is picked.
    [TestMethod]
    public void BrightReset_OpensTheScreenAfterTheShow_AndWritesNothingYet()
    {
        var (game, window, chara, piece) = Setup(PotentialCube.Bright);
        using (game)
        {
            Set(window, "_rng", Seed(lifts: false));
            var before = piece.Enhance!.Potential.ToList();
            Call(window, "TryRerollPotential");
            Assert.AreEqual(100_000_000 - 22_000_000, chara.Mesos);
            Assert.IsNotNull(Get<EnhanceFxPlay>(window, "_play"), "the show plays");
            Assert.IsFalse(window.ChoiceOpen, "no screen while the show plays");
            EndShow(window);
            Assert.IsTrue(window.ChoiceOpen);
            Assert.IsTrue(FullHost(game).Enabled);
            CollectionAssert.AreEqual(before, piece.Enhance.Potential, "nothing is written while the screen is up");
        }
    }

    // Only the right (new) card writes the roll; the left card, Esc, closing the window with the screen up and closing it while the show plays keep the old grade and lines.
    [TestMethod]
    public void OnlyTheNewCardWrites_NotPickingKeepsTheOld()
    {
        for (int how = 0; how < 5; how++) // 0 right card, 1 left card, 2 Esc, 3 closed with the screen up, 4 closed during the show
        {
            var (game, window, chara, piece) = Setup(PotentialCube.Bright);
            using (game)
            {
                Set(window, "_rng", Seed(lifts: true));
                var oldLines = piece.Enhance!.Potential.ToList();
                Call(window, "TryRerollPotential");
                if (how < 4) EndShow(window);
                else window.Sync();
                Assert.AreEqual(how < 4, window.ChoiceOpen);
                if (how < 2)
                {
                    var cards = FullHost(game).Children.Single().Children.Where(c => c.Get<Button>() is { Kind: ButtonKind.Click }).OrderBy(c => c.Get<Rect>()!.Offset.X).ToList();
                    cards[how == 0 ? 1 : 0].Get<Button>()!.Press();
                }
                else if (how == 2) window.EndChoice(apply: false);
                else window.OnClosed();
                Assert.IsFalse(window.ChoiceOpen, "case " + how);
                Assert.IsFalse(FullHost(game).Enabled, "no screen is left open, case " + how);
                if (how == 0)
                {
                    Assert.AreEqual(PotentialGrade.Unique, piece.Enhance.Grade, "the new card lifts the grade");
                    Assert.IsFalse(piece.Enhance.Potential.SequenceEqual(oldLines));
                }
                else
                {
                    Assert.AreEqual(PotentialGrade.Epic, piece.Enhance.Grade, "case " + how);
                    CollectionAssert.AreEqual(oldLines, piece.Enhance.Potential, "case " + how);
                }
                Assert.AreEqual(100_000_000 - 22_000_000, chara.Mesos, "paid either way, case " + how);
            }
        }
    }
}
