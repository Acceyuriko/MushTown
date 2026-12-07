namespace MushTown.Shared;

// The full-screen result show of a high-star attempt (Enchant.img/fullScreen_starForce), as the Exporter writes it
// (assets/ui/enchfull/fx.json; the pictures sit beside it). Three sets: wait (the show before the result), success and destroy.
// A set has a background disc (Background), the bottom info bar (Info: the baked frames by the star they are for; wait has one, key 0)
// and the screen effects (Clips: "<stage>_<layer>", stage start|end|loop, layer back|front; a clip is a list of 60 ms frames).
// Every effect frame is cut to what it draws (the 1368x768 frames are mostly empty): its origin is the spot of the picture that sits on the
// screen centre. The three post-process shaders of the WZ (blurX, blurY, a full-screen black gradient) are not done: the client draws the
// gradient as a plain black layer (GradientAlpha, the begin and end colour of the shader are the same) and no blur.
public sealed class EnhanceFullData
{
    public const string Wait = "wait", Success = "success", Destroy = "destroy";

    public int IconX { get; set; } // WZ iconRaw: where the origin (bottom left) of the item icon sits, from the screen centre
    public int IconY { get; set; }
    public int IconScale { get; set; } // WZ iconScale: 3
    public int GradientAlpha { get; set; } // the alpha of the black gradient shader (B2000000 = 178)
    public Dictionary<string, EnhanceFullSet> Set { get; set; } = new();

    // Which attempts play the full-screen show: a success or a destroy that goes to a star of at least fromTarget (the WZ has no fail or
    // protected set; the ticket sets the line at 20 stars, see layouts/panel-enhance.json fullFromStars). Lower stars use the window show.
    public static bool Applies(string action, int stars, int fromTarget) => action is Success or Destroy && stars + 1 >= fromTarget;
}

public sealed class EnhanceFullSet
{
    public EnhanceFullPic Background { get; set; } = new();
    public Dictionary<int, EnhanceFullPic> Info { get; set; } = new();
    public Dictionary<string, List<EnhanceFxFrame>> Clips { get; set; } = new();
    public EnhanceFullPic? InfoBlank { get; set; } // destroy only: the info bar with its text taken out, for the star counts the WZ has no baked bar for

    // The baked info bar for a star count, or null when the WZ has none (the destroy branch uses InfoForNearest(RestoreStars) to pick a baked frame).
    public EnhanceFullPic? InfoFor(int stars) => Info.TryGetValue(stars, out var pic) ? pic : null;

    // The baked info bar nearest a star count (the destroy set has only 12/15/17/19/20; the restore-star table gives one of exactly those).
    public EnhanceFullPic? InfoForNearest(int stars) =>
        Info.TryGetValue(stars, out var pic) ? pic
        : Info.Count == 0 ? null : Info.OrderBy(kv => Math.Abs(kv.Key - stars)).First().Value;

    // The pictures of one stage that run on the clock ms of the stage, back layer first: the clips named "<stage>_back" / "<stage>_front",
    // the frame each shows at ms (a clip past its last frame shows nothing, a looping stage wraps).
    public List<(string Clip, int Index, EnhanceFxFrame Frame)> Layers(string stage, int ms, bool loop)
    {
        var shown = new List<(string, int, EnhanceFxFrame)>();
        foreach (string layer in new[] { "back", "front" })
        {
            if (!Clips.TryGetValue(stage + "_" + layer, out var frames) || frames.Count == 0) continue;
            int length = frames.Sum(f => f.DelayMs);
            int t = loop ? ms % length : ms;
            for (int i = 0; i < frames.Count; i++)
            {
                if (t < frames[i].DelayMs)
                {
                    if (!frames[i].Blank) shown.Add(($"{stage}_{layer}", i, frames[i]));
                    break;
                }
                t -= frames[i].DelayMs;
            }
        }
        return shown;
    }

    // How long a stage plays once: its longest clip.
    public int LengthMs(string stage) => Clips.Where(c => c.Key.StartsWith(stage + "_")).Select(c => c.Value.Sum(f => f.DelayMs)).DefaultIfEmpty(0).Max();
}

// A picture of the show: its file stem (ui/enchfull/<Stem>.png) and the spot of it that sits on the screen centre.
public sealed class EnhanceFullPic
{
    public string Stem { get; set; } = "";
    public int OriginX { get; set; }
    public int OriginY { get; set; }
}

public enum EnhanceFullPhase { Wait, Result, Closed }

// One full-screen show on its clock. Wait plays the wait set (start once, then loop) until a click; the click starts the result set
// (success: end once then loop; destroy: the same with its own clips) which loops until a second click closes the show. A click
// counts only after the first stage of its phase has played once (a double click on the Enhance button then cannot skip a phase).
// The result is not decided here: the attempt was judged and paid at the Enhance click, Result is only what to draw.
public sealed class EnhanceFullShow
{
    public readonly EnhanceFullData Data;
    public readonly string Result; // EnhanceFullData.Success or Destroy
    public readonly int From; // the stars the attempt started from
    public int ItemId; // the piece's item id (its icon is drawn 3x)
    public EnhanceFullPhase Phase { get; private set; } = EnhanceFullPhase.Wait;
    public float Ms { get; private set; } // the clock of the phase

    public EnhanceFullShow(EnhanceFullData data, string result, int from, int itemId)
    {
        Data = data;
        Result = result;
        From = from;
        ItemId = itemId;
    }

    // The set on show: wait before the click, then the result's own.
    public string SetName => Phase == EnhanceFullPhase.Wait ? EnhanceFullData.Wait : Result;

    public EnhanceFullSet Set => Data.Set[SetName];

    public string FirstStage => Phase == EnhanceFullPhase.Wait ? "start" : "end";

    // The clips on screen now, back layer first, then the front layer.
    public List<(string Clip, int Index, EnhanceFxFrame Frame)> Layers()
    {
        int first = Set.LengthMs(FirstStage);
        var shown = Set.Layers(FirstStage, (int)Ms, false);
        return Ms < first ? shown : Set.Layers("loop", (int)Ms - first, true);
    }

    // The info bar picture on screen: wait has its one baked bar; success the baked bar of the target star; destroy the baked bar of the star the trace
    // restores to (EquipTrace.RestoreStars, the WZ destroy set has 12/15/17/19/20). Null = no bar yet.
    public EnhanceFullPic? InfoBar => Phase switch
    {
        EnhanceFullPhase.Wait => Set.InfoFor(0),
        _ when Result == EnhanceFullData.Success => Set.InfoFor(From + 1),
        _ => Set.InfoForNearest(EquipTrace.RestoreStars(From)) ?? Set.InfoBlank,
    };

    public bool CanClick => Phase != EnhanceFullPhase.Closed && Ms >= Set.LengthMs(FirstStage);

    public void Advance(float dt) => Ms += dt * 1000f;

    // Returns false when the click is too early (nothing happens).
    public bool Click()
    {
        if (!CanClick) return false;
        if (Phase == EnhanceFullPhase.Wait) Phase = EnhanceFullPhase.Result;
        else Phase = EnhanceFullPhase.Closed;
        Ms = 0;
        return true;
    }

    // A shot poses a phase at a moment.
    public void Pose(EnhanceFullPhase phase, float ms)
    {
        Phase = phase;
        Ms = ms;
    }
}
