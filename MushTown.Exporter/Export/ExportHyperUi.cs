using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Hyper Stats window art (UICharacterInfo.img/local/detailStat/HyperStat, T-20261209142849): the 212x479 frame with the title,
// the 17 row names, every row's "Lv." and the bottom PRESETS / POINT strips baked in; the row's plus button and the reset button in
// their four states; the 212x230 level up popup with its plus / minus / MAX buttons and the close X. The numbers are drawn with the
// game's own font, so no digit art is exported. The stat window's way in (hyper_btn_*) rides with `panel stat`, since it is the
// stat window's own button. The file names must match MushTown.Client/Panels/HudHyper.cs.
// Re-run `panel hyper` (or `export`) after pulling this change.
public static partial class Export
{
    public static bool ExportHyperUi(WzRoot ui, string outDir)
    {
        var files = new List<(string node, string file)>
        {
            ("UICharacterInfo.img/local/detailStat/HyperStat/Window/backgrnd", "hyper_bg.png"), // 212x479: the frame, the row names and the strips
            ("UICharacterInfo.img/local/detailStat/HyperStat/popUp/backgrnd", "hyper_pop.png"),  // 212x230: the level up popup
            ("UICharacterInfo.img/local/detailStat/HyperStat/popUp/button:close/normal/0", "hyper_x.png"),
        };
        // A row's plus button (16x16), the reset button (66x24), and the popup's plus (45x20), minus (45x20) and MAX (92x20).
        foreach ((string node, string file) in new[]
        {
            ("Window/button:LVup", "hyper_plus"),
            ("Window/button:reset", "hyper_reset"),
            ("popUp/button:lvPlus", "hyper_pop_plus"),
            ("popUp/button:lvMinus", "hyper_pop_minus"),
            ("popUp/button:lvMax", "hyper_pop_max"),
        })
            foreach ((string state, string suffix) in new[]
            {
                ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"), ("disabled", "_d"),
            })
                files.Add(($"UICharacterInfo.img/local/detailStat/HyperStat/{node}/{state}/0", $"{file}{suffix}.png"));
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        Console.WriteLine($"hyper: {files.Count} files");
        return true;
    }
}
