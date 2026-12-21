using System.Text.Json;
using static MushTown.Shared.LayoutJson;

namespace MushTown.Shared;

// layouts/boss-loading.json: Boss room Spine preload progress bar geometry in
// 1366x768 space. Missing keys keep their current values.
public static class BossLoadingLayout
{
    public static int BarW = 520;
    public static int BarH = 18;
    public static int BarY = 560; // bar top
    public static int Border = 2; // black frame outside the bar box
    public static int TextGap = 12; // "Loading... n%" sits this far above the bar box

    public static void Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        // All or nothing: a bad value throws before any field changes.
        var barW = GetInt(root, "barW", BarW);
        var barH = GetInt(root, "barH", BarH);
        var barY = GetInt(root, "barY", BarY);
        var border = GetInt(root, "border", Border);
        var textGap = GetInt(root, "textGap", TextGap);
        if (barW <= 0) throw new JsonException("bad barW");
        if (barH <= 0) throw new JsonException("bad barH");
        if (border < 0) throw new JsonException("bad border");
        if (textGap < 0) throw new JsonException("bad textGap");
        BarW = barW;
        BarH = barH;
        BarY = barY;
        Border = border;
        TextGap = textGap;
    }
}
