using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Arcane Equipment window art (UIArcaneForce.img/ArcEquip, T-20261114000522; the exp bar and the upgrade show,
// T-20261208224304): the frame with its title "ARCANE EQUIPMENT", the star background of the top area, the content band the
// six symbol cards sit on (it tiles: two rows of three), the bottom cap, one card, the "MAX Lv" plate, the exp bar (its dark
// track and its gold fill), the ENHANCE button in its four states, the top area's stat labels, the two digit sets (the big
// white totals and the small "Lv." row) and the upgrade show. The file names must match
// MushTown.Client/Panels/HudArc.cs.
// Re-run `panel arc` (or `export`) after pulling this change.
public static partial class Export
{
    public static bool ExportArcUi(WzRoot ui, string outDir)
    {
        var files = new List<(string node, string file)>
        {
            ("UIArcaneForce.img/ArcEquip/backgrnd", "arc_bg.png"),      // 189x135: the title and the top area's frame
            ("UIArcaneForce.img/ArcEquip/backgrnd2", "arc_star.png"),   // 176x109: the star field behind the totals
            ("UIArcaneForce.img/ArcEquip/backgrnd3", "arc_band.png"),   // 189x84: one row of cards
            ("UIArcaneForce.img/ArcEquip/backgrnd5", "arc_bottom.png"), // 189x26: the cap that closes the window
            ("UIArcaneForce.img/ArcEquip/box", "arc_slot.png"),         // 48x84: one card (icon frame, level, bar plate)
            ("UIArcaneForce.img/ArcEquip/base2", "arc_max.png"),        // 46x13: the "MAX Lv" plate of a level 20 card
            ("UIArcaneForce.img/ArcEquip/guage/0", "arc_gauge_l.png"),  // the exp bar's left cap (2x11)
            ("UIArcaneForce.img/ArcEquip/guage/1", "arc_gauge_m.png"),  // its 1x11 middle: PanelH stretches it
            ("UIArcaneForce.img/ArcEquip/guage/2", "arc_gauge_r.png"),  // its right cap
            ("UIArcaneForce.img/ArcEquip/base", "arc_base.png"),        // 42x13: the gold fill of the exp bar
        };
        // The upgrade show: one frame of each, played on the upgraded card's icon (the WZ gives it no position node).
        for (int i = 0; i < ArcaneSymbol.FxFrames; i++)
            files.Add(($"UIArcaneForce.img/ArcEquip/effect_enchant/{i}", $"arc_fx_{i}.png"));
        // The ENHANCE button; the client draws the disabled state when the upgrade cannot run.
        foreach ((string state, string suffix) in new[]
        {
            ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"), ("disabled", "_d"),
        })
            files.Add(($"UIArcaneForce.img/ArcEquip/button:enchant/{state}/0", $"arc_btn{suffix}.png"));
        // The top area's label art ("ARC", "STR", "INT") and the big white digits with the "+" of the totals. Only the stats
        // the game's job table can ask for: STR and INT, the latter also the fallback.
        foreach ((string node, string file) in new[]
        {
            ("arcane", "arc_arcane"), ("str", "arc_str"), ("int", "arc_int"), ("+", "arc_plus"),
        })
            files.Add(($"UIArcaneForce.img/ArcEquip/textUp/{node}", $"{file}.png"));
        for (int d = 0; d <= 9; d++)
        {
            files.Add(($"UIArcaneForce.img/ArcEquip/textUp/{d}", $"arc_d{d}.png"));
            files.Add(($"UIArcaneForce.img/ArcEquip/textDown/{d}", $"arc_n{d}.png"));
        }
        files.Add(("UIArcaneForce.img/ArcEquip/textDown/lv", "arc_lv.png")); // the small "Lv." of a card
        // The job row of a symbol's tooltip: one label per first-job class, lit for the character's and dim for the rest
        // (UIWindow.img/ToolTip/Equip/Can and Cannot; those nodes also carry "percent" and "max", which this window does not
        // draw).
        foreach (string job in ArcaneSymbol.JobLabels)
        {
            files.Add(($"UIWindow.img/ToolTip/Equip/Can/{job}", $"arc_job_{job}.png"));
            files.Add(($"UIWindow.img/ToolTip/Equip/Cannot/{job}", $"arc_job_{job}_d.png"));
        }
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        Console.WriteLine($"arc: {files.Count} files");
        return true;
    }
}
