using System.Text.Json.Serialization;

namespace MushTown.Shared;

// The full-screen keep/replace screen of a Bright Cube reset (Enchant.img/fullScreen_potential), as the Exporter writes it
// (assets/ui/potchoice/fx.json; the pictures sit beside it, T-20261208094915). Two cards side by side: the potential the piece
// has (Before) and the one the cube rolled (After). The card art carries its own BEFORE/AFTER word and the "Combat Power
// Change" box; the grade bar, the item icon, the three lines and the numbers are drawn over it. Both cards flip in under a
// light burst (the clips "flip_front"/"flip_back"); a grade that went up plays its own burst over the new card (the clips
// "rank_<grade>_front"/"rank_<grade>_back"). Every effect frame is cut to its pixels, so its origin is the spot of it that
// sits on the anchor (the origin is adjusted by the cut).
//
// The Black Rebirth Flame's keep/replace screen (T-20261208095253, Enchant.img/fullScreen_bonusStat, assets/ui/flamechoice) is the same shape of data: Dir says where its
// pictures are, the badge before a line is the number square of the flame's tier (BadgeStem, BadgeFirst), and it has no grade bars (Title) and no rank-up clips; its two cards
// show the piece's old four lines (Before) and the new four (After) with no grade (PotentialGrade.None on both sides, so Ranked is false).
public sealed class PotentialChoiceData
{
    public string Dir { get; set; } = "ui/potchoice/"; // where the pictures are (an assets/ written before the flame screen has no Dir: the potential one)
    public string BadgeStem { get; set; } = "ui/ench_gradeicon_"; // the small badge before a line: <BadgeStem><the line's Tier - BadgeFirst>.png (the potential grade letters; the flame's tier numbers)
    public int BadgeFirst { get; set; } = 1;
    public int GradientAlpha { get; set; } // the black layer under the screen (the WZ gradient shader's begin colour alpha)
    public int IconScale { get; set; } // the piece's icon over the item frame (WZ fullScreen_potential/item/itemIconScale)
    public int CardGap { get; set; } // WZ choiceBox/spaceX: the space between the two cards
    public int CardTop { get; set; } // WZ choiceBox/posY: the card top from the screen centre (negative is above it)
    public int AppearMs { get; set; } // WZ choiceBox/appearDuration: the cards fade in over this long
    public int AppearStartAlpha { get; set; } // WZ choiceBox/appearStartAlpha: the ink they start the fade at (0..255)
    public int BoxAppearMs { get; set; } // the cards show this long into the flip (WZ flip/appear/boxAppearTiming)
    public int RowLeft { get; set; } // WZ choiceBox/detail vector:detailLT: the first line's box inside the card
    public int RowTop { get; set; }
    public int RowStep { get; set; } // WZ choiceBox/detail/lineHeight: from one line's top to the next
    public int DiffX { get; set; } // WZ choiceBox/atkPow/imgFont vector:diff: where the Combat Power number sits inside the card
    public int DiffY { get; set; }
    public PotentialChoicePic Before { get; set; } = new(); // the card of the potential the piece has
    public PotentialChoicePic After { get; set; } = new(); // the card of the one the cube rolled
    public PotentialChoicePic Over { get; set; } = new(); // the outline of the card under the mouse
    public PotentialChoicePic InfoTop { get; set; } = new(); // "Select which Potential stats to use."
    public PotentialChoicePic InfoBtm { get; set; } = new(); // the line under the cards
    public PotentialChoicePic ItemFrame { get; set; } = new(); // the square frame over the piece icon
    public Dictionary<int, PotentialChoicePic> Title { get; set; } = new(); // the grade bar over a card, by PotentialGrade (1..4)
    public Dictionary<string, List<EnhanceFxFrame>> Clips { get; set; } = new(); // flip_front/back, rank_<grade>_front/back

    [JsonIgnore] public int CardW => Before.W; // the card art's own size is the box the two cards sit in
    [JsonIgnore] public int CardH => Before.H;

    // The frames of one clip that show at ms of it, back layer handled by the caller.
    public (int Index, EnhanceFxFrame Frame)? Frame(string clip, int ms)
    {
        var frames = Clips[clip];
        for (int i = 0; i < frames.Count; i++)
        {
            if (ms < frames[i].DelayMs) return frames[i].Blank ? null : (i, frames[i]);
            ms -= frames[i].DelayMs;
        }
        return null;
    }

    public int LengthMs(string clip) => Clips.TryGetValue(clip, out var frames) ? frames.Sum(f => f.DelayMs) : 0;
}

// One picture of the screen: its file stem (<Dir><Stem>.png), its size and the spot of it that sits on the given
// anchor (a card's top left for the cards, the screen centre for the bars and the frame).
public sealed class PotentialChoicePic
{
    public string Stem { get; set; } = "";
    public int W { get; set; }
    public int H { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
}

// One Bright Cube keep/replace screen on its clock (T-20261208094915). The cards flip in first (the flip clip plays once, the
// cards show BoxAppearMs into it and fade from the WZ appear alpha to solid); a grade that went up then plays its burst over
// the new card. Which card the player picks is the window's business: this only says what to draw when.
public sealed class PotentialChoiceShow
{
    public readonly PotentialChoiceData Data;
    public readonly PotentialGrade Before;
    public readonly PotentialGrade After;
    public readonly List<EnhanceLine> BeforeLines;
    public readonly List<EnhanceLine> AfterLines;
    public long CombatPowerChange; // what the new lines would do to the character's Combat Power (the window reads it, the new card writes it)
    public float Ms { get; private set; }

    public PotentialChoiceShow(PotentialChoiceData data, PotentialGrade before, List<EnhanceLine> beforeLines,
        PotentialGrade after, List<EnhanceLine> afterLines)
    {
        Data = data;
        Before = before;
        After = after;
        BeforeLines = beforeLines;
        AfterLines = afterLines;
    }

    // The grade went up: the new card plays its rank-up burst.
    public bool Ranked => After > Before;

    public string RankClip => "rank_" + After.ToString().ToLowerInvariant();

    public int FlipMs => Data.LengthMs("flip_front");

    public int RankMs => Ranked ? Data.LengthMs(RankClip + "_front") : 0;

    // The moment the screen has shown everything (the shot poses this).
    public int SettleMs => FlipMs + RankMs;

    // The cards are on screen: the flip has reached the WZ boxAppearTiming, and the fade-in has run its course after AppearMs.
    public bool CardsVisible => Ms >= Data.BoxAppearMs;

    // The WZ appearStartAlpha to solid over appearDuration, then solid.
    public float CardAlpha => !CardsVisible ? 0f
        : Math.Min(1f, (Data.AppearStartAlpha + (255 - Data.AppearStartAlpha) * (Ms - Data.BoxAppearMs) / Data.AppearMs) / 255f);

    // The rank-up burst is on screen now (its clip runs from the end of the flip).
    public bool RankPlaying => Ranked && Ms >= FlipMs && Ms < FlipMs + RankMs;

    // The screen's sounds on its own clock: the flip at once, the rank-up burst where it starts (EnhanceSound, T-20261208094915).
    // Only a grade the WZ has a burst for gets one: a roll that lands on Rare plays the flip alone.
    public List<(int Ms, string Key)> Cues()
    {
        var cues = new List<(int Ms, string Key)> { (0, EnhanceSound.ChoiceFlip) };
        if (Ranked && EnhanceSound.ChoiceRank(After) is { Length: > 0 } rank) cues.Add((FlipMs, rank));
        return cues;
    }

    public void Advance(float dt) => Ms += dt * 1000f;

    // A shot poses a moment of the screen.
    public void Pose(float ms) => Ms = ms;
}
