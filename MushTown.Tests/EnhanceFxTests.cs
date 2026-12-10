using MushTown.Shared;

namespace MushTown.Tests;

// The result show of a Star Force attempt (EnhanceFxData.cs): which band a star count picks, which frame shows when, and where the three layers sit on the timeline.
[TestClass]
public class EnhanceFxTests
{
    // The WZ type/normal table: 0-9 band 0, 10-14 band 1, 15-19 band 2, 20-24 band 3, 25-30 band 4.
    private static int[] Normal() => Enumerable.Range(0, 31).Select(s => s < 10 ? 0 : s < 15 ? 1 : s < 20 ? 2 : s < 25 ? 3 : 4).ToArray();

    private static List<EnhanceFxFrame> Frames(params int[] delays) => delays.Select(d => new EnhanceFxFrame { DelayMs = Math.Abs(d), Blank = d < 0 }).ToList();

    [TestMethod]
    public void BandFor_TheStarsTheAttemptStartsFrom_PicksTheBand()
    {
        var data = new EnhanceFxData { Normal = Normal() };
        Assert.AreEqual(0, data.BandFor(9));
        Assert.AreEqual(1, data.BandFor(10));
        Assert.AreEqual(1, data.BandFor(14));
        Assert.AreEqual(2, data.BandFor(15));
        Assert.AreEqual(2, data.BandFor(19));
        Assert.AreEqual(3, data.BandFor(20));
        Assert.AreEqual(4, data.BandFor(25));
        Assert.AreEqual(4, data.BandFor(30));
    }

    [TestMethod]
    public void Clip_Frame_FollowsTheDelays_AndIsNullBeforeAfterAndOnABlank()
    {
        var clip = new EnhanceFxClip("c", 1000, Frames(60, -60, 120));
        Assert.IsNull(clip.Frame(999));
        Assert.AreEqual(0, clip.Frame(1000)!.Value.Index);
        Assert.AreEqual(0, clip.Frame(1059)!.Value.Index);
        Assert.IsNull(clip.Frame(1060)); // the blank frame
        Assert.AreEqual(2, clip.Frame(1120)!.Value.Index);
        Assert.AreEqual(2, clip.Frame(1239)!.Value.Index);
        Assert.IsNull(clip.Frame(1240));
        Assert.AreEqual(240, clip.LengthMs);
        Assert.AreEqual(1240, clip.EndMs);
    }

    // Safeguard on and the roll would destroy: protected. Safeguard on and the roll only fails: fail. Safeguard off: a destroy roll shows destroy.
    [TestMethod]
    public void ActionFor_TurnsTheRollAndTheSafeguardIntoTheShown()
    {
        Assert.AreEqual("protected", EnhanceFxData.ActionFor(StarForceOutcome.Destroy, guard: true));
        Assert.AreEqual("fail", EnhanceFxData.ActionFor(StarForceOutcome.Fail, guard: true));
        Assert.AreEqual("destroy", EnhanceFxData.ActionFor(StarForceOutcome.Destroy, guard: false));
        Assert.AreEqual("fail", EnhanceFxData.ActionFor(StarForceOutcome.Fail, guard: false));
        Assert.AreEqual("success", EnhanceFxData.ActionFor(StarForceOutcome.Success, guard: true));
        Assert.AreEqual("success", EnhanceFxData.ActionFor(StarForceOutcome.Success, guard: false));
    }

    // Clone shares nothing with the original: the stars, the grade and the line lists are copied.
    [TestMethod]
    public void EquipEnhance_Clone_SharesNothing()
    {
        var a = new EquipEnhance
        {
            Stars = 17,
            Grade = PotentialGrade.Epic,
            Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4) },
            Potential = new List<EnhanceLine> { new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 2) },
        };
        var b = a.Clone();
        a.Stars = 18;
        a.Flame.Clear();
        a.Potential.Add(new EnhanceLine(StatKey.INT, StatValueType.PERCENT, 6, 2));
        Assert.AreEqual(17, b.Stars);
        Assert.AreEqual(PotentialGrade.Epic, b.Grade);
        Assert.AreEqual(1, b.Flame.Count);
        Assert.AreEqual(1, b.Potential.Count);
    }

    private static EnhanceFxData Data() => new()
    {
        Normal = Normal(),
        Band = Enumerable.Range(0, EnhanceFxData.Bands).Select(_ => new Dictionary<string, EnhanceFxAction>
        {
            ["success"] = new() { Item = Frames(60, 60), Summary = Frames(60, 60, 60), Text = Frames(60, 60, 60, 60) },
            ["fail"] = new() { Item = Frames(60), Text = Frames(60, 60) },
        }).ToList(),
    };

    // The banner starts textMs after the item light; the star strip bursts summaryGapMs after the banner ends; the show ends holdMs after its last frame.
    [TestMethod]
    public void Show_PutsTheLayersOnTheTimeline()
    {
        var show = new EnhanceFxShow(Data(), 16, "success", textMs: 1500, summaryGapMs: 100, holdMs: 400);
        Assert.AreEqual(0, show.Item.StartMs);
        Assert.AreEqual(1500, show.Text.StartMs);
        Assert.AreEqual(1500 + 240 + 100, show.Summary.StartMs);
        Assert.AreEqual(1840 + 180 + 400, show.TotalMs);
        Assert.AreEqual("b2_success_item", show.Item.Stem); // 16 stars = band 2
        Assert.AreEqual("b0_success_text", new EnhanceFxShow(Data(), 3, "success", 1500, 100, 400).Text.Stem);
    }

    // A result with no burst layer (fail) ends with its banner.
    [TestMethod]
    public void Show_WithoutASummaryLayer_EndsWithTheBanner()
    {
        var show = new EnhanceFxShow(Data(), 3, "fail", 1500, 100, 400);
        Assert.AreEqual(0, show.Summary.EndMs);
        Assert.AreEqual(1500 + 120 + 400, show.TotalMs);
    }

    // T-20261208093339, the show of a Trace Restoration transfer (keep): the item light (18 frames of 60 ms, 1080 ms) from the click and the Star Force band 2 success word (15 frames of 60 ms, 900 ms) textMs
    // later, ending holdMs after the last frame (about 1.8 s); the sounds are the light's charge at the click and the common banner word sound where the word starts.
    [TestMethod]
    public void TransferShow_LightThenTheBannerWord_WithTheTwoSounds()
    {
        var data = Data();
        data.TraceKeep = Frames(Enumerable.Repeat(60, 18).ToArray());
        data.Band[EnhanceFxData.TraceTextBand]["success"].Text = Frames(Enumerable.Repeat(60, 15).ToArray());
        var show = new EnhanceFxShow(data, 540, 400);
        Assert.AreEqual("t_keep_item", show.Item.Stem);
        Assert.AreEqual(0, show.Item.StartMs);
        Assert.AreEqual(1080, show.Item.EndMs);
        Assert.AreEqual("b2_success_text", show.Text.Stem, "the Star Force band 2 success word, not exported again");
        Assert.AreEqual(540, show.Text.StartMs);
        Assert.AreEqual(0, show.Summary.Frames.Count);
        Assert.AreEqual(540 + 900 + 400, show.TotalMs);
        Assert.IsTrue(show.TotalMs is >= 1000 and <= 2000, "about 1 to 2 seconds");

        var cues = EnhanceSound.TraceCues(show);
        CollectionAssert.AreEqual(new[] { (0, "ench_tt_item_keep"), (540, "ench_sf_succ_text_3") }, cues);
    }

    // T-20261209163457, the show of a Flame reroll: the flame's own light (12 frames of 60 ms) and nothing else; it ends with the light, and the only sound is the flame's try at the click.
    [TestMethod]
    public void FlameShow_IsTheTryLightOnly_WithTheTryAsItsOnlySound()
    {
        var data = Data();
        data.Flame["eternal"] = Frames(Enumerable.Repeat(60, 12).ToArray());
        data.Flame["black"] = Frames(Enumerable.Repeat(60, 12).ToArray());
        foreach (var flame in new[] { RebirthFlame.Eternal, RebirthFlame.Black })
        {
            var show = new EnhanceFxShow(data, flame);
            string key = flame == RebirthFlame.Eternal ? "eternal" : "black";
            Assert.AreEqual($"f_{key}_item", show.Item.Stem);
            Assert.AreEqual(0, show.Item.StartMs);
            Assert.AreEqual(0, show.Text.Frames.Count, "no SUCCESS word");
            Assert.AreEqual(0, show.Summary.Frames.Count, "no second light");
            Assert.AreEqual(720, show.TotalMs, "it ends with the light");
            var played = new List<string>();
            new EnhanceSfx(EnhanceSound.FlameCues(flame)).Tick(1_000_000f, played.Add);
            CollectionAssert.AreEqual(new[] { $"ench_bs_try_{key}" }, played);
            Assert.AreEqual(0, EnhanceSound.FlameCues(flame)[0].Ms, "the try is at the click");
        }
    }

    // T-20261209163457, the show of a Potential reroll: a plain one is the grade's try light and its try sound only; one that lifts the grade goes on with the rank-up light and its banner
    // word at textMs (on the item), the rank-up sound of the grade it reaches and the common banner sound, and ends holdMs after the last frame.
    [TestMethod]
    public void PotentialShow_PlainIsTheTryOnly_RankUpAddsItsLightWordAndSounds()
    {
        var data = Data();
        data.Potential["epic"] = new EnhanceFxPotential
        {
            Try = Frames(Enumerable.Repeat(60, 12).ToArray()),
            Rank = Frames(Enumerable.Repeat(60, 12).ToArray()),
            RankText = Frames(Enumerable.Repeat(60, 10).ToArray()),
        };
        var plain = new EnhanceFxShow(data, PotentialGrade.Epic, rankUp: false, textMs: 720, holdMs: 400);
        Assert.AreEqual("p_epic_try_item", plain.Item.Stem);
        Assert.AreEqual(0, plain.Summary.Frames.Count + plain.Text.Frames.Count, "no success light, no word");
        Assert.AreEqual(720, plain.TotalMs);
        var played = new List<string>();
        new EnhanceSfx(EnhanceSound.PotentialCues(plain)).Tick(1_000_000f, played.Add);
        CollectionAssert.AreEqual(new[] { "ench_pt_try_epic" }, played);

        var rank = new EnhanceFxShow(data, PotentialGrade.Epic, rankUp: true, textMs: 720, holdMs: 400);
        Assert.AreEqual("p_epic_rank_item", rank.Summary.Stem);
        Assert.AreEqual("p_epic_rank_text", rank.Text.Stem);
        Assert.AreEqual(720, rank.Summary.StartMs);
        Assert.AreEqual(720, rank.Text.StartMs);
        Assert.IsTrue(rank.SummaryOnItem);
        Assert.AreEqual(720 + 720 + 400, rank.TotalMs, "the rank-up light is the longest layer");
        played.Clear();
        new EnhanceSfx(EnhanceSound.PotentialCues(rank)).Tick(1_000_000f, played.Add);
        CollectionAssert.AreEqual(new[] { "ench_pt_try_epic", "ench_pt_rank_unique", "ench_sf_succ_text_3" }, played);
    }
}
