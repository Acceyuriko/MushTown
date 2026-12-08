using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Arcane Equipment window art (UIArcaneForce.img/ArcEquip, T-20261114000522): the frame with its title "ARCANE
// EQUIPMENT", the star background of the top area, the content band the six symbol cards sit on (it tiles: two rows of
// three), the bottom cap, one card and the "MAX Lv" plate, the ENHANCE button in its four states, the top area's stat labels
// and the two digit sets (the big white totals and the small "Lv." row). The file names must match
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
        };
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
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        Console.WriteLine($"arc: {files.Count} files");
        return true;
    }
}
