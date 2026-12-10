namespace MushTown.Shared;

// The result show of one Star Force attempt inside the enhancement window (Enchant.img/effect/starForce), as the Exporter writes it
// (assets/ui/enchfx/fx.json; the frames are assets/ui/enchfx/b<band>_<action>_<layer>_<i>.png). Band 0-5 is the look: the star the attempt
// starts from picks the band (Normal). A band has an action per result (try, success, fail, destroy, protected, meltDown) and an action has
// three layers that play one frame after the other: the light around the item (Item), the burst on the star strip (Summary: success and try only)
// and the big banner word (Text: SUCCESS! / FAILED / DESTROYED / PROTECTED). A layer that the WZ has not drawn is empty.
public sealed class EnhanceFxData
{
    public const int Bands = 6;
    public static readonly string[] Actions = { "try", "success", "fail", "destroy", "protected", "meltDown" };

    public int[] Normal { get; set; } = Array.Empty<int>(); // band by the stars the attempt starts from (0..30)
    public List<Dictionary<string, EnhanceFxAction>> Band { get; set; } = new(); // [band][action]
    // The light around the item of a Flame reroll (T-20261208094042), by flame (eternal, black): Enchant.img/effect/bonusStat/<flame>/try/itemIcon/front, the
    // files ui/enchfx/f_<flame>_item_<i>.png. The banner word of a flame show is the Star Force success one of band BannerBand (the bonusStat one has its own copy that has not been compared;
    // of the potential banners only the Rare one points at it).
    // BannerBand is also the band the Potential shows name for their sound level (EnhanceSound.Level 3, the common banner word sound).
    public Dictionary<string, List<EnhanceFxFrame>> Flame { get; set; } = new();
    public const int BannerBand = 5;
    // The lights and the banner words of a Potential reroll (T-20261208094043), by the grade the piece had before it (rare, epic, unique, legendary): Enchant.img/effect/potential/<grade>.
    // Each grade has its own colour of the SUCCESS! word (the WZ points them at other effects' pictures: Rare blue, Epic purple, Unique yellow, Legendary green, as the exported pictures show);
    // a reroll that lifts the grade has the word of the grade it reaches.
    public Dictionary<string, EnhanceFxPotential> Potential { get; set; } = new();

    public int BandFor(int stars) => Normal[stars];

    // The action that shows an attempt: unguarded is what the roll gives without Safeguard (StarForce.Roll with safeguard false), guard = Safeguard was on and allowed.
    // A roll that would destroy the piece shows protected when Safeguard was on, destroy when not.
    public static string ActionFor(StarForceOutcome unguarded, bool guard) => unguarded switch
    {
        StarForceOutcome.Success => "success",
        StarForceOutcome.Fail => "fail",
        _ => guard ? "protected" : "destroy",
    };
}

// The layers of one grade's Potential reroll: three lights on the item, the try (the charge), the success one (success/0) and the rank-up one (success/2; Legendary has none, it cannot go up),
// and the banner word of the success and of the rank-up. The files are ui/enchfx/p_<grade>_<try|succ|rank>_<item|text>_<i>.png. success/1 (the WZ does not say what it is) is not exported: nothing plays it.
public sealed class EnhanceFxPotential
{
    public List<EnhanceFxFrame> Try { get; set; } = new();
    public List<EnhanceFxFrame> Success { get; set; } = new();
    public List<EnhanceFxFrame> Rank { get; set; } = new();
    public List<EnhanceFxFrame> SuccessText { get; set; } = new();
    public List<EnhanceFxFrame> RankText { get; set; } = new();
}

public sealed class EnhanceFxAction
{
    public List<EnhanceFxFrame> Item { get; set; } = new();
    public List<EnhanceFxFrame> Summary { get; set; } = new();
    public List<EnhanceFxFrame> Text { get; set; } = new();
}

// One frame: the picture's origin (the spot of the picture that sits on the layer's anchor), how long it shows, and Blank = a frame with
// no picture (the layer is dark for that time).
public sealed class EnhanceFxFrame
{
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int DelayMs { get; set; }
    public bool Blank { get; set; }
}

// One layer on the timeline: when it starts (ms from the start of the show) and its frames. Frame(at) is the frame showing at that time of the show,
// null before the layer starts, after it ends, or on a blank frame.
public sealed class EnhanceFxClip
{
    public readonly string Stem; // file stem of the frames: ui/enchfx/<Stem>_<i>.png
    public readonly int StartMs;
    public readonly List<EnhanceFxFrame> Frames;

    public EnhanceFxClip(string stem, int startMs, List<EnhanceFxFrame> frames)
    {
        Stem = stem;
        StartMs = startMs;
        Frames = frames;
    }

    public int LengthMs => Frames.Sum(f => f.DelayMs);

    public int EndMs => Frames.Count == 0 ? 0 : StartMs + LengthMs;

    public (int Index, EnhanceFxFrame Frame)? Frame(int atMs)
    {
        int t = atMs - StartMs;
        if (t < 0) return null;
        for (int i = 0; i < Frames.Count; i++)
        {
            if (t < Frames[i].DelayMs) return Frames[i].Blank ? null : (i, Frames[i]);
            t -= Frames[i].DelayMs;
        }
        return null;
    }
}

// The show of one attempt: the three layers of one action of one band, set on a timeline. The banner starts textMs after the item light; on
// success the star strip bursts summaryGapMs after the banner ends; the show ends holdMs after the last frame. (The WZ gives each layer's
// frames only; how the real client spaces the layers is 未核实, the numbers come from the layout file.)
public sealed class EnhanceFxShow
{
    public readonly EnhanceFxClip Item, Summary, Text;
    public readonly int Band; // the look this show uses (EnhanceFxData.BandFor of the stars)
    public readonly string Action; // the result: success, fail, destroy or protected
    public readonly int TotalMs;

    public EnhanceFxShow(EnhanceFxData data, int stars, string action, int textMs, int summaryGapMs, int holdMs)
    {
        int band = data.BandFor(stars);
        Band = band;
        Action = action;
        var a = data.Band[band][action];
        string stem = $"b{band}_{action}";
        Item = new EnhanceFxClip(stem + "_item", 0, a.Item);
        Text = new EnhanceFxClip(stem + "_text", textMs, a.Text);
        Summary = new EnhanceFxClip(stem + "_summary", Text.EndMs + summaryGapMs, a.Summary);
        TotalMs = new[] { Item.EndMs, Text.EndMs, Summary.EndMs }.Max() + holdMs;
    }

    // The show of one Flame reroll: the flame's item light, then the Star Force success banner textMs after the light starts; no burst on the star strip. The show ends holdMs after the banner.
    public EnhanceFxShow(EnhanceFxData data, RebirthFlame flame, int textMs, int holdMs)
    {
        string key = flame.ToString().ToLowerInvariant();
        Band = EnhanceFxData.BannerBand;
        Action = "success";
        Item = new EnhanceFxClip($"f_{key}_item", 0, data.Flame[key]);
        Text = new EnhanceFxClip($"b{Band}_success_text", textMs, data.Band[Band]["success"].Text);
        Summary = new EnhanceFxClip("", 0, new List<EnhanceFxFrame>());
        TotalMs = Math.Max(Item.EndMs, Text.EndMs) + holdMs;
    }

    // The show of one Potential reroll from a piece of that grade: the try light, then the success light and the banner word together textMs after it starts (a reroll that lifts
    // the grade shows the rank-up light and its own word). Both lights sit on the item, so the success one takes the Summary slot and the window anchors it there (SummaryOnItem).
    // The show ends holdMs after the last frame.
    public EnhanceFxShow(EnhanceFxData data, PotentialGrade grade, bool rankUp, int textMs, int holdMs)
    {
        string key = grade.ToString().ToLowerInvariant();
        var p = data.Potential[key];
        Band = EnhanceFxData.BannerBand;
        Action = "success";
        Grade = grade;
        RankUp = rankUp;
        SummaryOnItem = true;
        Item = new EnhanceFxClip($"p_{key}_try_item", 0, p.Try);
        Summary = rankUp ? new EnhanceFxClip($"p_{key}_rank_item", textMs, p.Rank) : new EnhanceFxClip($"p_{key}_succ_item", textMs, p.Success);
        Text = rankUp ? new EnhanceFxClip($"p_{key}_rank_text", textMs, p.RankText) : new EnhanceFxClip($"p_{key}_succ_text", textMs, p.SuccessText);
        TotalMs = new[] { Item.EndMs, Summary.EndMs, Text.EndMs }.Max() + holdMs;
    }

    public readonly PotentialGrade Grade; // a Potential show: the grade the piece had (None for the others)
    public readonly bool RankUp; // a Potential show: the reroll lifted the grade
    public readonly bool SummaryOnItem; // the Summary light sits on the item, not on the star strip

    public IEnumerable<EnhanceFxClip> Clips => new[] { Item, Summary, Text };
}
