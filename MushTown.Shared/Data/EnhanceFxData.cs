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
    // files ui/enchfx/f_<flame>_item_<i>.png. A flame reroll plays only this light (T-20261209163457: a reroll cannot fail, so there is no SUCCESS word).
    public Dictionary<string, List<EnhanceFxFrame>> Flame { get; set; } = new();
    // The light around the item of a Trace Restoration transfer (T-20261208093339): Enchant.img/effect/traceTransfer/keep/itemIcon, 18 frames, the files ui/enchfx/t_keep_item_<i>.png. Only the keep
    // variant is made. Its banner word is the Star Force band 2 success word (the WZ keep/textScreen points at it), so it is not exported again: the show reads Band[2]["success"].Text.
    public List<EnhanceFxFrame> TraceKeep { get; set; } = new();
    public const int TraceTextBand = 2;
    public const int BannerBand = 5; // the band whose sound level a Potential rank-up banner takes (EnhanceSound.Level 3, the common banner word sound)
    // The lights and the banner words of a Potential reroll (T-20261208094043), by the grade the piece had before it (rare, epic, unique, legendary): Enchant.img/effect/potential/<grade>.
    // A plain reroll plays the try light only; a reroll that lifts the grade also plays the rank-up light and word. The word has a colour per grade (the WZ points them at other effects'
    // pictures: Epic purple, Unique yellow, Legendary green, as the exported pictures show); the word of a rank-up is the one of the grade it reaches.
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

// The layers of one grade's Potential reroll: the try light (the charge) on the item, and for a rank-up (success/2; Legendary has none, it cannot go up) its light and banner word.
// The files are ui/enchfx/p_<grade>_<try|rank>_item_<i>.png and p_<grade>_rank_text_<i>.png. success/0 and success/1 (a plain "success") are not exported: nothing plays them.
public sealed class EnhanceFxPotential
{
    public List<EnhanceFxFrame> Try { get; set; } = new();
    public List<EnhanceFxFrame> Rank { get; set; } = new();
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
    public readonly string Action = ""; // the result: success, fail, destroy or protected (a Star Force show only; the Flame and Potential shows have none)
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

    // The show of one Flame reroll: the flame's item light (the try) and nothing else; it ends with the light. A reroll cannot fail, so no result word (T-20261209163457).
    public EnhanceFxShow(EnhanceFxData data, RebirthFlame flame)
    {
        string key = flame.ToString().ToLowerInvariant();
        Item = new EnhanceFxClip($"f_{key}_item", 0, data.Flame[key]);
        Summary = new EnhanceFxClip("", 0, new List<EnhanceFxFrame>());
        Text = new EnhanceFxClip("", 0, new List<EnhanceFxFrame>());
        TotalMs = Item.EndMs;
    }

    // The show of one Potential reroll from a piece of that grade: the try light and nothing else (it ends with the light). A reroll that lifts the grade goes on with the rank-up
    // light and its own banner word together, textMs after the try starts, and ends holdMs after the last frame. Both lights sit on the item, so the rank-up one takes the Summary slot
    // and the window anchors it there (SummaryOnItem).
    public EnhanceFxShow(EnhanceFxData data, PotentialGrade grade, bool rankUp, int textMs, int holdMs)
    {
        string key = grade.ToString().ToLowerInvariant();
        var p = data.Potential[key];
        Band = EnhanceFxData.BannerBand;
        Grade = grade;
        RankUp = rankUp;
        SummaryOnItem = true;
        Item = new EnhanceFxClip($"p_{key}_try_item", 0, p.Try);
        Summary = rankUp ? new EnhanceFxClip($"p_{key}_rank_item", textMs, p.Rank) : new EnhanceFxClip("", 0, new List<EnhanceFxFrame>());
        Text = rankUp ? new EnhanceFxClip($"p_{key}_rank_text", textMs, p.RankText) : new EnhanceFxClip("", 0, new List<EnhanceFxFrame>());
        TotalMs = rankUp ? new[] { Item.EndMs, Summary.EndMs, Text.EndMs }.Max() + holdMs : Item.EndMs;
    }

    // The show of one Trace Restoration transfer (keep variant): the light around the item for 18 frames, and the banner word (the Star Force band 2 success word) textMs after the light starts; it ends
    // holdMs after the last frame. The word's sound is the common banner word one (Band = BannerBand, as for the Potential rank-up).
    public EnhanceFxShow(EnhanceFxData data, int textMs, int holdMs)
    {
        Band = EnhanceFxData.BannerBand;
        Item = new EnhanceFxClip("t_keep_item", 0, data.TraceKeep);
        Summary = new EnhanceFxClip("", 0, new List<EnhanceFxFrame>());
        string stem = $"b{EnhanceFxData.TraceTextBand}_success_text";
        Text = new EnhanceFxClip(stem, textMs, data.Band[EnhanceFxData.TraceTextBand]["success"].Text);
        TotalMs = Math.Max(Item.EndMs, Text.EndMs) + holdMs;
    }

    public readonly PotentialGrade Grade; // a Potential show: the grade the piece had (None for the others)
    public readonly bool RankUp; // a Potential show: the reroll lifted the grade
    public readonly bool SummaryOnItem; // the Summary light sits on the item, not on the star strip

    public IEnumerable<EnhanceFxClip> Clips => new[] { Item, Summary, Text };
}
