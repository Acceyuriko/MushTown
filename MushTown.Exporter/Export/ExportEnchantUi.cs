using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The equipment enhancement window art (Enchant.img): the 565x720 frame with its left type list, one 418x720 page per
// tab (Star Force / Bonus Stats = flame / Potential), the tab art of those three, the boxes the pages write in, the
// star and the tier badge pictures, the Safeguard toggle and the three page buttons. The file names match
// MushTown.Client/Panels/HudEnhance.cs.
public static partial class Export
{
    public static bool ExportEnchantUi(WzRoot ui, string outDir)
    {
        var files = new List<(string node, string file)>
        {
            ("Enchant.img/common/backgrnd", "ench_bg.png"), // the left type list and the meso strip
            ("Enchant.img/starForce/backgrnd", "ench_page_star.png"),
            ("Enchant.img/bonusStat/backgrnd", "ench_page_flame.png"),
            ("Enchant.img/potential/backgrnd", "ench_page_pot.png"),
            ("Enchant.img/common/commonButton/button:close/normal/0", "ench_close.png"),
            // The boxes the pages write their rows in (a page's box art is drawn at -origin).
            ("Enchant.img/starForce/layer:summaryBox", "ench_star_summary.png"),
            ("Enchant.img/starForce/layer:diffBox", "ench_star_diff.png"),
            ("Enchant.img/starForce/layer:statBox", "ench_star_stat.png"),
            ("Enchant.img/starForce/layer:probBox", "ench_star_prob.png"),
            ("Enchant.img/starForce/layer:costMesoBox", "ench_star_cost.png"),
            ("Enchant.img/bonusStat/layer:statBox", "ench_flame_stat.png"),
            ("Enchant.img/bonusStat/costItem/layer:costItemBox", "ench_flame_cost.png"),
            ("Enchant.img/potential/layer:statBox", "ench_pot_stat.png"),
            ("Enchant.img/potential/costMeso/layer:costMesoBox", "ench_pot_cost.png"),
            // The star of a filled and of an empty slot, the flame tier badge digits and the four potential grade bars.
            ("Enchant.img/starForce/summaryStar/normal", "ench_star_n.png"),
            ("Enchant.img/starForce/summaryStar/blue", "ench_star_b.png"),
            ("Enchant.img/starForce/summaryStar/empty", "ench_star_e.png"),
            ("Enchant.img/starForce/button_protectDestroy/unchecked", "ench_guard_n.png"),
            ("Enchant.img/starForce/button_protectDestroy/checked", "ench_guard_c.png"),
            ("Enchant.img/starForce/button_protectDestroy/button/normal/0", "ench_guard_box.png"), // the "Safeguard" label box the toggle sits in
        };
        foreach ((string node, string file) in new[]
        {
            ("potential/summaryBox/layer:summaryRare", "ench_grade_0.png"),
            ("potential/summaryBox/layer:summaryEpic", "ench_grade_1.png"),
            ("potential/summaryBox/layer:summaryUnique", "ench_grade_2.png"),
            ("potential/summaryBox/layer:summaryLegendary", "ench_grade_3.png"),
        })
            files.Add(($"Enchant.img/{node}", file));
        for (int d = 1; d <= 7; d++) // the flame tiers the game has: T1..T7 (the WZ also holds an unused 0, 8 and 9)
            files.Add(($"Enchant.img/bonusStat/statIcon/{d}", $"ench_tier_{d}.png"));
        foreach ((string node, string file) in new[]
        {
            ("potential/statIcon/rare", "ench_gradeicon_0.png"),
            ("potential/statIcon/epic", "ench_gradeicon_1.png"),
            ("potential/statIcon/unique", "ench_gradeicon_2.png"),
            ("potential/statIcon/legendary", "ench_gradeicon_3.png"),
        })
            files.Add(($"Enchant.img/{node}", file));
        foreach ((string page, string prefix) in new[]
        {
            ("starForce", "ench_tab_star"),
            ("bonusStat", "ench_tab_flame"),
            ("potential", "ench_tab_pot"),
        })
        {
            files.Add(($"Enchant.img/{page}/tab/normal/0", $"{prefix}_n.png"));
            files.Add(($"Enchant.img/{page}/tab/checked/0", $"{prefix}_s.png"));
        }
        // The page button: "Enhance" on Star Force, "Reset" on Potential (Bonus Stats has its own).
        foreach ((string page, string prefix) in new[]
        {
            ("starForce", "ench_btn_star"),
            ("bonusStat", "ench_btn_flame"),
            ("potential", "ench_btn_pot"),
        })
        {
            files.Add(($"Enchant.img/{page}/button:confirm/normal/0", $"{prefix}_n.png"));
            files.Add(($"Enchant.img/{page}/button:confirm/mouseOver/0", $"{prefix}_h.png"));
            files.Add(($"Enchant.img/{page}/button:confirm/pressed/0", $"{prefix}_p.png"));
            files.Add(($"Enchant.img/{page}/button:confirm/disabled/0", $"{prefix}_d.png"));
        }
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        Console.WriteLine($"enchant window: {files.Count} files");
        return true;
    }
}
