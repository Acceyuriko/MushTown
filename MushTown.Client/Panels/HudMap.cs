using Microsoft.Xna.Framework;
using MushTown.Shared;

namespace MushTown.Client;

// The map windows: MinimapWindow is in HudMinimap.cs and WorldMapWindow in HudWorldMap.cs. This file keeps what both use (and what other windows use: MapWindowParts).

// The map window data the exporter wrote: assets/ui/mapui.json.
internal static class MapUi
{
    private static MapUiData? _data;
    private static readonly Dictionary<int, MapNameUi> _names = new();
    private static readonly MapNameUi NoName = new();

    // The json loads once. The lookup is a dictionary: the windows ask for a
    // name every frame.
    public static MapUiData Data
    {
        get
        {
            if (_data == null)
            {
                var data = MushTownGame.LoadJson<MapUiData>(Path.Combine(MushTownGame.AssetsDir, "ui", "mapui.json"));
                // Stop at start, at load: a stale mapui.json fails here, not later at first use.
                var missing = data.Maps.Where(m => m.Index == null).Select(m => m.Id).ToList();
                if (missing.Count > 0) throw new InvalidDataException(
                    $"ui/mapui.json has no spawn index for map(s) {string.Join(", ", missing)} (rerun `export` or `panel map`)");
                _data = data;
                foreach (var n in _data.Maps) _names[n.Id] = n;
            }
            return _data;
        }
    }

    // No fallback: a missing index means mapui.json is stale; stop at start like
    // every other missing or old file, instead of reading full maps at runtime.
    public static MapLifeIndex Life(MapNameUi map) =>
        map.Index ?? throw new InvalidDataException(
            $"ui/mapui.json has no spawn index for map {map.Id} (rerun `export` or `panel map`)");

    // The official names of one map (empty when the map is not in the list).
    public static MapNameUi Name(int id)
    {
        _ = Data;
        return _names.GetValueOrDefault(id) ?? NoName;
    }

}

// The parts the map windows have: the title strip that drags the window
// and the X that closes it.
internal static class MapWindowParts
{
    // The strip along the top of the window: holding it moves the window.
    public static GameObject TitleDrag(UiWindow win, Rectangle rect)
    {
        var o = new GameObject();
        o.Add(new Rect(rect));
        o.Add(new Button { OnClick = win.StartDrag });
        return o;
    }

    // The 11x11 X in the corner of a window or a panel: the caller says what it closes.
    public static GameObject Close(Action close, Rectangle rect) => UiWindow.ImageButton(rect, "ui/map_x", close);
}
