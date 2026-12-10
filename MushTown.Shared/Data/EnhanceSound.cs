namespace MushTown.Shared;

// The sound of one Star Force attempt inside the enhancement window (Enchant.img/sound/starForce). The WZ gives one sound per
// layer of the result show (EnhanceFxData): the try (the charge), the light around the item, the banner word and the star-strip
// burst. The band the attempt starts from picks the level of the layered sounds; bands 0..4 are Level 1..5 and the blue band 5
// reuses Level 3. fail / destroy / protected have one file each and no level. The files are assets/sound/ench_sf_*.wav, written
// by the exporter's `sound` command (see SoundExport.cs).
public static class EnhanceSound
{
    public static int Level(int band) => band == 5 ? 3 : band + 1;

    public static string Try(int band) => $"ench_sf_try_{Level(band)}";
    public static string Summary(int band) => $"ench_sf_succ_sum_{Level(band)}";

    public static string Item(int band, string action) => action switch
    {
        "success" => $"ench_sf_succ_item_{Level(band)}",
        "fail" => "ench_sf_fail_item",
        "destroy" => "ench_sf_dest_item",
        "protected" => "ench_sf_prot_item",
        _ => "",
    };

    public static string Text(int band, string action) => action switch
    {
        "success" => $"ench_sf_succ_text_{Level(band)}",
        "fail" => "ench_sf_fail_text",
        "destroy" => "ench_sf_dest_text",
        "protected" => "ench_sf_prot_text",
        _ => "",
    };

    // The window-in cues of an attempt, at the show's clock: the try (the charge) at the click, then each result layer where it
    // starts. The client builds the window show only for a window attempt; a full-screen attempt (EnhanceFullData.Applies) has
    // no window show here and so plays nothing (T-20261207174532 owns the full-screen sound).
    public static List<(int Ms, string Key)> Cues(EnhanceFxShow show)
    {
        var cues = new List<(int Ms, string Key)> { (0, Try(show.Band)) };
        string item = Item(show.Band, show.Action);
        if (item != "" && show.Item.Frames.Count > 0) cues.Add((show.Item.StartMs, item));
        string text = Text(show.Band, show.Action);
        if (text != "" && show.Text.Frames.Count > 0) cues.Add((show.Text.StartMs, text));
        if (show.Summary.Frames.Count > 0) cues.Add((show.Summary.StartMs, Summary(show.Band)));
        return cues;
    }

    // The sounds of a Flame reroll (T-20261208094042, Enchant.img/sound/bonusStat/<flame>): the flame's own try at the click, then the success light and the banner word
    // where the banner starts. The WZ's success light of both flames is Level 3 of the common one, and the banner word the common one.
    private static string FlameTry(RebirthFlame flame) => $"ench_bs_try_{flame.ToString().ToLowerInvariant()}";

    public static List<(int Ms, string Key)> FlameCues(EnhanceFxShow show, RebirthFlame flame) => new()
    {
        (0, FlameTry(flame)),
        (show.Text.StartMs, Item(show.Band, show.Action)),
        (show.Text.StartMs, Text(show.Band, show.Action)),
    };

    // The sounds of a Potential reroll (T-20261208094043, Enchant.img/sound/potential/<grade>, the grade the piece had): the grade's try at the click, then at the success layers the
    // success light (the common Level 1..4 for Rare..Legendary; for a reroll that lifts the grade the rank-up one of the grade it reaches, which takes that light's place) and the
    // banner word (the common one). The WZ's success/1 variant is not played (the ticket: no good/bad split yet).
    public static List<(int Ms, string Key)> PotentialCues(EnhanceFxShow show)
    {
        string item = show.RankUp ? $"ench_pt_rank_{(PotentialGrade)((int)show.Grade + 1)}".ToLowerInvariant() : $"ench_sf_succ_item_{(int)show.Grade}";
        return new()
        {
            (0, $"ench_pt_try_{show.Grade}".ToLowerInvariant()),
            (show.Summary.StartMs, item),
            (show.Text.StartMs, Text(show.Band, show.Action)),
        };
    }

    // The full-screen high-star show (EnhanceFullShow, T-20261207174532): one one-shot intro per phase and one looped track per phase. The
    // wait phase has two loop tracks; the window picks one at random when the show starts (the official rule is 未核实; the user chose
    // random on 2026-12-07). fail / protected never reach this show, so only success and destroy have result pairs.
    public const string FullWaitStart = "ench_fs_wait_start";
    public static string FullWaitLoop(int index) => $"ench_fs_wait_loop_{index}";
    public static string FullResultEnd(string result) => result == EnhanceFullData.Success ? "ench_fs_succ_end" : "ench_fs_dest_end";
    public static string FullResultLoop(string result) => result == EnhanceFullData.Success ? "ench_fs_succ_loop" : "ench_fs_dest_loop";

    // The full-screen keep/replace screen of a Bright Cube reset (PotentialChoiceShow, T-20261208094915): the flip when the cards
    // come in and, when the grade went up, the burst the new card plays. The WZ has rank-up bursts for Epic and up only, so a roll
    // that lands on Rare plays the flip and no burst (the empty key).
    public const string ChoiceFlip = "ench_pc_flip";
    public static string ChoiceRank(PotentialGrade grade) => grade switch
    {
        PotentialGrade.Epic => "ench_pc_rank_epic",
        PotentialGrade.Unique => "ench_pc_rank_unique",
        PotentialGrade.Legendary => "ench_pc_rank_legendary",
        _ => "",
    };
}

// Fires a cue list on a clock: each cue once, the first tick the clock reaches it. The show layer feeds it the show's clock and
// plays what comes out (the tests pass a fake play).
public sealed class EnhanceSfx
{
    private readonly List<(int Ms, string Key)> _cues;
    private int _next;

    public EnhanceSfx(IEnumerable<(int Ms, string Key)> cues) => _cues = cues.OrderBy(c => c.Ms).ToList();

    public void Tick(float ms, Action<string> play)
    {
        while (_next < _cues.Count && ms >= _cues[_next].Ms) play(_cues[_next++].Key);
    }
}

// Plays one full-screen show's sounds on the show's own phase changes: the wait intro and one wait loop when it starts; at the first click
// (Wait -> Result) the wait loop stops, the result end one-shot plays and the result loop starts; at the finish (End, the second click or a
// closed window) the loop stops and is released. The loops are loaded only here and dropped at the end, so the 52-59 s tracks live only
// during the show. The wait loop track (0 or 1) is picked once at the start by the injected picker.
public sealed class EnhanceFullSfx
{
    private readonly EnhanceFullShow _show;
    private readonly Action<string> _play;
    private readonly Action<string> _startLoop;
    private readonly Action _stopLoop;
    private readonly Func<int> _pickWaitLoop;
    private readonly string _result;
    private EnhanceFullPhase _seen;
    private bool _active;

    public EnhanceFullSfx(EnhanceFullShow show, Action<string> play, Action<string> startLoop, Action stopLoop, Func<int> pickWaitLoop)
    {
        _show = show;
        _play = play;
        _startLoop = startLoop;
        _stopLoop = stopLoop;
        _pickWaitLoop = pickWaitLoop;
        _result = show.Result;
    }

    public void Begin()
    {
        _active = true;
        _seen = EnhanceFullPhase.Wait;
        _play(EnhanceSound.FullWaitStart);
        _startLoop(EnhanceSound.FullWaitLoop(_pickWaitLoop()));
    }

    // Called each frame after the show advanced: a click moved the phase on, so switch the sound once.
    public void Tick()
    {
        if (!_active || _show.Phase == _seen) return;
        if (_show.Phase == EnhanceFullPhase.Result)
        {
            _stopLoop();
            _play(EnhanceSound.FullResultEnd(_result));
            _startLoop(EnhanceSound.FullResultLoop(_result));
        }
        else
        {
            _stopLoop();
            _active = false;
        }
        _seen = _show.Phase;
    }

    // The show is over (the second click or a closed window): stop and release the loop.
    public void End()
    {
        if (!_active) return;
        _stopLoop();
        _active = false;
    }
}
