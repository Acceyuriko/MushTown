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
