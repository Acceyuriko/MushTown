using System.Text.Json;
using MushTown.Shared;

namespace MushTown.Tests;

// The Bright Cube keep/replace screen (PotentialChoiceData.cs, T-20261208094915): its clock, the cards' fade-in, when the
// rank-up burst plays, the frames of a clip and the sounds it asks for.
[TestClass]
public class PotentialChoiceTests
{
    private static List<EnhanceFxFrame> Frames(int count, int ms = 60) => Enumerable.Range(0, count).Select(_ => new EnhanceFxFrame { DelayMs = ms }).ToList();

    private static PotentialChoicePic Pic(int w, int h) => new() { Stem = "p", W = w, H = h };

    // flip: 3 frames a layer (180 ms); Unique's burst: 2 frames a layer (120 ms), the other grades exist too.
    private static PotentialChoiceData Data() => new()
    {
        GradientAlpha = 128,
        IconScale = 2,
        CardGap = 10,
        CardTop = -120,
        AppearMs = 1000,
        AppearStartAlpha = 120,
        BoxAppearMs = 360,
        Before = Pic(234, 255),
        After = Pic(234, 255),
        Clips =
        {
            ["flip_back"] = Frames(3),
            ["flip_front"] = Frames(3),
            ["rank_unique_back"] = Frames(2),
            ["rank_unique_front"] = Frames(2),
            ["rank_legendary_back"] = Frames(4),
            ["rank_legendary_front"] = Frames(4),
        },
    };

    private static List<EnhanceLine> Lines(int tier) => new()
    {
        new(StatKey.INT, StatValueType.PERCENT, 6, tier),
        new(StatKey.INT, StatValueType.PERCENT, 3, tier - 1),
        new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 1),
    };

    private static PotentialChoiceShow Show(PotentialGrade before = PotentialGrade.Epic, PotentialGrade after = PotentialGrade.Unique) =>
        new(Data(), before, Lines(2), after, Lines(4));

    [TestMethod]
    public void Cards_FadeInFromTheWzAppearAlphaOnceTheFlipReachesTheBox()
    {
        var show = Show();
        show.Pose(0);
        Assert.IsFalse(show.CardsVisible, "the cards are not there while the flip is under 360 ms");
        Assert.AreEqual(0f, show.CardAlpha);
        show.Pose(359);
        Assert.IsFalse(show.CardsVisible);
        show.Pose(360);
        Assert.IsTrue(show.CardsVisible, "WZ flip/appear/boxAppearTiming");
        Assert.AreEqual(120f / 255f, show.CardAlpha, 0.0001f, "the WZ appearStartAlpha, 120");
        show.Pose(360 + 500);
        Assert.IsTrue(show.CardAlpha is > 0.5f and < 1f, "halfway through the 1000 ms fade");
        show.Pose(360 + 1000);
        Assert.AreEqual(1f, show.CardAlpha);
        show.Pose(9999);
        Assert.AreEqual(1f, show.CardAlpha, "and it stays solid");
    }

    // The burst is over the new card only, and only when the grade went up: a Bright roll that stays Epic has no burst.
    [TestMethod]
    public void RankBurst_OnlyWhenTheGradeWentUp_AfterTheFlip()
    {
        var up = Show();
        Assert.IsTrue(up.Ranked);
        Assert.AreEqual("rank_unique", up.RankClip);
        Assert.AreEqual(180, up.FlipMs);
        Assert.AreEqual(120, up.RankMs);
        Assert.AreEqual(300, up.SettleMs);
        up.Pose(179);
        Assert.IsFalse(up.RankPlaying, "the burst starts when the flip ends");
        up.Pose(180);
        Assert.IsTrue(up.RankPlaying);
        up.Pose(299);
        Assert.IsTrue(up.RankPlaying);
        up.Pose(300);
        Assert.IsFalse(up.RankPlaying, "and it is over after its own length");

        var same = Show(PotentialGrade.Epic, PotentialGrade.Epic);
        Assert.IsFalse(same.Ranked);
        Assert.AreEqual(0, same.RankMs);
        Assert.AreEqual(180, same.SettleMs);
        same.Pose(200);
        Assert.IsFalse(same.RankPlaying);
    }

    [TestMethod]
    public void Cues_FlipAtOnce_ThenTheBurstOfTheNewGrade()
    {
        CollectionAssert.AreEqual(new[] { (0, EnhanceSound.ChoiceFlip) }, Show(PotentialGrade.Unique, PotentialGrade.Unique).Cues().ToArray());
        CollectionAssert.AreEqual(
            new[] { (0, EnhanceSound.ChoiceFlip), (180, "ench_pc_rank_unique") },
            Show().Cues().ToArray());
        CollectionAssert.AreEqual(
            new[] { (0, EnhanceSound.ChoiceFlip), (180, "ench_pc_rank_legendary") },
            Show(PotentialGrade.Unique, PotentialGrade.Legendary).Cues().ToArray());
        Assert.AreEqual("ench_pc_rank_epic", EnhanceSound.ChoiceRank(PotentialGrade.Epic));
        Assert.AreEqual("", EnhanceSound.ChoiceRank(PotentialGrade.None), "no grade, no track");
        // The WZ has a burst for Epic and up only: a roll landing on Rare keeps the flip alone (no empty track to play).
        var rare = Show(PotentialGrade.None, PotentialGrade.Rare);
        Assert.IsTrue(rare.Ranked);
        Assert.AreEqual("", EnhanceSound.ChoiceRank(PotentialGrade.Rare));
        CollectionAssert.AreEqual(new[] { (0, EnhanceSound.ChoiceFlip) }, rare.Cues().ToArray());
    }


    // A clip shows its frames by their delays and draws nothing past the last one (the screen stays, the burst ends).
    [TestMethod]
    public void Frame_FollowsTheDelays_ThenShowsNothing()
    {
        var data = Data();
        Assert.AreEqual(0, data.Frame("flip_back", 0)!.Value.Index);
        Assert.AreEqual(0, data.Frame("flip_back", 59)!.Value.Index, "the first frame covers 0..59");
        Assert.AreEqual(1, data.Frame("flip_back", 60)!.Value.Index);
        Assert.AreEqual(2, data.Frame("flip_back", 120)!.Value.Index);
        Assert.IsNull(data.Frame("flip_back", 180), "past the last frame");

        Assert.AreEqual(180, data.LengthMs("flip_front"));
        Assert.AreEqual(120, data.LengthMs("rank_unique_front"));
        Assert.AreEqual(0, data.LengthMs("rank_epic_front"));
    }

    // The Black Rebirth Flame's screen (T-20261208095253) is the same data with no grades: no Title, no rank clip, no line badge, and two cards that are never "ranked".
    [TestMethod]
    public void FlameScreen_HasNoGrades_SoNeverRanked_AndAsksForTheFlipAlone()
    {
        var data = Data();
        data.Dir = "ui/flamechoice/";
        data.BadgeStem = "ui/ench_flameicon_";
        data.BadgeFirst = 0;
        var show = new PotentialChoiceShow(data, PotentialGrade.None, Lines(2), PotentialGrade.None, Lines(3));
        Assert.IsFalse(show.Ranked);
        Assert.IsFalse(show.RankPlaying);
        Assert.AreEqual(show.FlipMs, show.SettleMs);
        CollectionAssert.AreEqual(new[] { (0, EnhanceSound.ChoiceFlip) }, show.Cues());
    }

    // The exported flame screen: the WZ numbers of fullScreen_bonusStat (a taller card than the potential one) and where its pictures are.
    [TestMethod]
    public void ExportedFlameFile_HasTheWzNumbersAndBothCards()
    {
        string? dir = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null && dir == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "flamechoice", "fx.json"))) dir = Path.Combine(d.FullName, "assets", "ui", "flamechoice");
        if (dir == null) { Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- panel enhance)"); return; }
        var data = JsonSerializer.Deserialize<PotentialChoiceData>(File.ReadAllText(Path.Combine(dir, "fx.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.AreEqual("ui/flamechoice/", data.Dir);
        Assert.AreEqual("ui/ench_flameicon_", data.BadgeStem);
        Assert.AreEqual(0, data.BadgeFirst, "the badge of a line is the number square of its tier");
        Assert.AreEqual(128, data.GradientAlpha);
        Assert.AreEqual(2, data.IconScale, "fullScreen_bonusStat/item/itemIconScale");
        Assert.AreEqual(10, data.CardGap, "choiceBox/spaceX");
        Assert.AreEqual(-195, data.CardTop, "choiceBox/posY");
        Assert.AreEqual(360, data.BoxAppearMs, "flip/appear/boxAppearTiming");
        Assert.AreEqual(234, data.CardW);
        Assert.AreEqual(410, data.CardH);
        Assert.AreEqual(0, data.Title.Count, "no grade bar over a flame card");
        Assert.IsTrue(data.LengthMs("flip_front") >= data.BoxAppearMs);
        for (int tier = 1; tier <= 7; tier++) // T1..T7: the squares the lines of the screen can ask for
            Assert.IsTrue(File.Exists(Path.Combine(dir, "..", $"ench_flameicon_{tier - data.BadgeFirst}.png")), $"badge of T{tier}");
        foreach (var pic in new[] { data.Before, data.After, data.Over, data.InfoTop, data.InfoBtm, data.ItemFrame })
            Assert.IsTrue(File.Exists(Path.Combine(dir, pic.Stem + ".png")), pic.Stem);
    }

    // The exported file: the WZ numbers and the pictures the screen reads.
    [TestMethod]
    public void ExportedFile_HasTheWzNumbersAndBothCards()
    {
        string? file = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null && file == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "potchoice", "fx.json"))) file = Path.Combine(d.FullName, "assets", "ui", "potchoice", "fx.json");
        if (file == null) { Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- panel enhance)"); return; }
        var data = JsonSerializer.Deserialize<PotentialChoiceData>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.AreEqual(128, data.GradientAlpha, "the WZ gradient's begin colour alpha");
        Assert.AreEqual(2, data.IconScale);
        Assert.AreEqual(10, data.CardGap, "choiceBox/spaceX");
        Assert.AreEqual(-120, data.CardTop, "choiceBox/posY");
        Assert.AreEqual(1000, data.AppearMs);
        Assert.AreEqual(120, data.AppearStartAlpha, "choiceBox/appearStartAlpha, the ink the cards fade in from");
        Assert.AreEqual(360, data.BoxAppearMs, "flip/appear/boxAppearTiming");
        Assert.AreEqual(234, data.CardW);
        Assert.AreEqual(255, data.CardH);
        for (int grade = 1; grade <= 4; grade++) Assert.IsTrue(data.Title.ContainsKey(grade), $"grade bar of {(PotentialGrade)grade}");
        Assert.IsTrue(data.Clips.ContainsKey("flip_back") && data.Clips.ContainsKey("flip_front"));
        // The flip must last at least as long as boxAppearTiming: the cards only show from that moment, so a shorter flip would leave
        // the settled --fx potchoice pose showing a screen with no card on it.
        Assert.IsTrue(data.LengthMs("flip_front") >= data.BoxAppearMs, "flip_front covers boxAppearTiming (the cards appear inside it)");
        // The burst key the show asks for is the one the exporter wrote (PotentialChoiceShow.RankClip).
        var show = new PotentialChoiceShow(data, PotentialGrade.Epic, new(), PotentialGrade.Legendary, new());
        Assert.IsTrue(data.Clips.ContainsKey(show.RankClip + "_front"), show.RankClip);
        foreach (var grade in new[] { "epic", "unique", "legendary" })
        {
            Assert.IsTrue(data.Clips.ContainsKey($"rank_{grade}_back"), $"rank_{grade}_back");
            Assert.IsTrue(data.Clips.ContainsKey($"rank_{grade}_front"), $"rank_{grade}_front");
        }
    }
}
