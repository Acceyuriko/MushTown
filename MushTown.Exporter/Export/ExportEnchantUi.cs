using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The equipment enhancement window art (Enchant.img): the 565x720 frame with its left type list, one 418x720 page per
// tab (Star Force / Bonus Stats = flame / Potential), the tab art of those three, the boxes the pages write in, the
// star and the tier badge pictures, the Safeguard toggle and the three page buttons. The file names match
// MushTown.Client/Panels/HudEnhance.cs. The result show of an attempt (Enchant.img/effect/starForce: 6 bands x 6 actions x item/summary/text
// frames) goes to assets/ui/enchfx/ with its fx.json (MushTown.Shared/Data/EnhanceFxData.cs); see ExportEnchantFx. The full-screen show of 20+ stars
// (Enchant.img/fullScreen_starForce) goes to assets/ui/enchfull/; see ExportEnchantFull.cs. The full-screen keep/replace screen of a Bright
// Cube reset (Enchant.img/fullScreen_potential) goes to assets/ui/potchoice/; see ExportEnchantChoice.cs.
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
            ("Enchant.img/traceTransfer/backgrnd", "ench_trace_bg.png"), // the Trace Restoration page: the blank 418x720 frame, TRACE TRANSFER baked
            ("Enchant.img/common/commonButton/button:close/normal/0", "ench_close.png"),
            // The boxes the pages write their rows in (a page's box art is drawn at -origin).
            ("Enchant.img/starForce/layer:summaryBox", "ench_star_summary.png"),
            ("Enchant.img/starForce/layer:diffBox", "ench_star_diff.png"),
            ("Enchant.img/starForce/layer:statBox", "ench_star_stat.png"),
            ("Enchant.img/starForce/layer:probBox", "ench_star_prob.png"),
            ("Enchant.img/starForce/layer:costMesoBox", "ench_star_cost.png"),
            ("Enchant.img/bonusStat/layer:statBox", "ench_flame_stat.png"),
            ("Enchant.img/bonusStat/layer:atkPowBox", "ench_flame_atkpow.png"), // the Combat Power row's box
            ("Enchant.img/bonusStat/costItem/layer:costItemBox", "ench_flame_cost.png"),
            ("Enchant.img/potential/layer:statBox", "ench_pot_stat.png"),
            ("Enchant.img/potential/layer:atkPowBox", "ench_pot_atkpow.png"), // the Combat Power row's box
            ("Enchant.img/potential/costItem/layer:costItemBox", "ench_pot_costitem.png"), // the Material Cost panel the cubes sit in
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
            ("traceTransfer", "ench_tab_trace"),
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
            ("traceTransfer", "ench_trace_btn"),
        })
        {
            files.Add(($"Enchant.img/{page}/button:confirm/normal/0", $"{prefix}_n.png"));
            files.Add(($"Enchant.img/{page}/button:confirm/mouseOver/0", $"{prefix}_h.png"));
            files.Add(($"Enchant.img/{page}/button:confirm/pressed/0", $"{prefix}_p.png"));
            files.Add(($"Enchant.img/{page}/button:confirm/disabled/0", $"{prefix}_d.png"));
        }
        for (int i = 0; i < 10; i++)
            files.Add(($"Enchant.img/bonusStat/statIcon/{i}", $"ench_flameicon_{i}.png")); // the flame's tier number squares (the Black flame's screen draws them before its lines)
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        // The two Rebirth Flames the Flame page's Material Cost row shows (their item icons, rainbow Eternal 2048717 and Black 2048753): read from
        // Item.wz/Consume/0204.img (T-20261114000514, T-20261208094042). 2048718, which the ticket named, is the Critical Adventure Ring flame; three items are named
        // Black Rebirth Flame (2048753, 2048755, 2048767) and carry the same grade weights, 2048753 is the one that is not account-sharable. A missing icon stops the client on that page.
        // The two cubes the Potential page shows: Bright is Karma Bright Cube 2710054. The Karma Glowing Cube item node (2710061)
        // is not in this WZ (String has its name, Item/Consume/0271.img has no 02710061): its own official picture is the art of
        // the Glowing Cube Coupon 2434563, which is the same cyan cube, so that is what the slot shows (T-20261114000515).
        var items = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        if (!UiPng.Save(items, "Item", "Consume/0204.img/02048717/info/icon", Path.Combine(outDir, "ui", "ench_flame_rainbow.png")) ||
            !UiPng.Save(items, "Item", "Consume/0204.img/02048753/info/icon", Path.Combine(outDir, "ui", "ench_flame_black.png")) ||
            !UiPng.Save(items, "Item", "Consume/0243.img/02434563/info/icon", Path.Combine(outDir, "ui", "ench_cube_glowing.png")) ||
            !UiPng.Save(items, "Item", "Consume/0271.img/02710054/info/icon", Path.Combine(outDir, "ui", "ench_cube_bright.png")))
            return false;
        // The blue dashed slot the Trace Restoration page draws: the page backgrnd is blank, so cut one slot out of the traceTransfer
        // page's onEquip overlay (its Trace and Final slots side by side). Native pixels, no scaling; see layouts/panel-enhance.json.
        if (!UiPng.TryRead(ui, "UI", "Enchant.img/traceTransfer/layer:onEquip", out var slotPng, out _)) return false;
        WzNodeUtil.SavePng(slotPng!, Path.Combine(outDir, "ui", "ench_trace_slot.png"), new System.Drawing.Rectangle(54, 18, 122, 122));
        Console.WriteLine($"enchant window: {files.Count + 1} files");
        return ExportEnchantFx(ui, outDir) && ExportEnchantFull(ui, outDir) && ExportEnchantChoice(ui, outDir);
    }

    // The whole Enchant.img/effect/starForce: the star-to-band table (type/normal; superior and blue equipment have no use here) and, per band and
    // action, the frames of itemIcon/front (the light around the item), summaryIcon (the burst on the star strip) and textScreen (the banner word).
    // itemIcon/back is only delays, with no pictures: not exported. A frame node with no picture (protected's front has some) is written Blank, so its time
    // still counts. Each picture is saved as it is (its own size) as b<band>_<action>_<layer>_<i>.png; the origin and delay go to fx.json.
    // The Flame rerolls' light around the item (effect/bonusStat/<eternal|black>/try/itemIcon/front, 12 frames each, f_<flame>_item_<i>.png) goes into the same fx.json (T-20261208094042).
    private static bool ExportEnchantFx(WzRoot ui, string outDir)
    {
        const string root = "Enchant.img/effect/starForce";
        string dir = Path.Combine(outDir, "ui", "enchfx");
        Directory.CreateDirectory(dir);
        var data = new EnhanceFxData();
        var normal = UiPng.Node(ui, $"{root}/type/normal");
        if (normal == null) { Console.WriteLine($"node not found: {root}/type/normal"); return false; }
        data.Normal = normal.Nodes.OrderBy(n => int.Parse(n.Text)).Select(n => n.GetValueEx<int>(0)).ToArray();
        int pictures = 0;
        for (int band = 0; band < EnhanceFxData.Bands; band++)
        {
            var actions = new Dictionary<string, EnhanceFxAction>();
            foreach (string action in EnhanceFxData.Actions)
            {
                string path = $"{root}/{band}/{action}";
                var a = new EnhanceFxAction
                {
                    Item = FxFrames(ui, $"{path}/itemIcon/front", Path.Combine(dir, $"b{band}_{action}_item"), ref pictures),
                    Summary = FxFrames(ui, $"{path}/summaryIcon", Path.Combine(dir, $"b{band}_{action}_summary"), ref pictures),
                    Text = FxFrames(ui, $"{path}/textScreen", Path.Combine(dir, $"b{band}_{action}_text"), ref pictures),
                };
                actions[action] = a;
            }
            data.Band.Add(actions);
        }
        foreach (string flame in new[] { "eternal", "black" })
            data.Flame[flame] = FxFrames(ui, $"Enchant.img/effect/bonusStat/{flame}/try/itemIcon/front", Path.Combine(dir, $"f_{flame}_item"), ref pictures);
        // The Trace Restoration transfer's light around the item (effect/traceTransfer/keep/itemIcon, 18 frames, t_keep_item_<i>.png, T-20261208093339); its banner word is the band 2 success word above.
        data.TraceKeep = FxFrames(ui, "Enchant.img/effect/traceTransfer/keep/itemIcon", Path.Combine(dir, "t_keep_item"), ref pictures);
        // The Potential rerolls' lights (effect/potential/<grade>: try and success/2, each itemIcon/front, 12 frames, p_<grade>_<try|rank>_item_<i>.png) and the rank-up banner word (success/2/textScreen, 10 frames,
        // p_<grade>_rank_text_<i>.png: the grades have their own colours of the word). Legendary has no success/2. success/0 and success/1 are not exported: a plain reroll plays only the try (T-20261209163457).
        foreach (string grade in new[] { "rare", "epic", "unique", "legendary" })
        {
            string g = $"Enchant.img/effect/potential/{grade}";
            data.Potential[grade] = new EnhanceFxPotential
            {
                Try = FxFrames(ui, $"{g}/try/itemIcon/front", Path.Combine(dir, $"p_{grade}_try_item"), ref pictures),
                Rank = FxFrames(ui, $"{g}/success/2/itemIcon/front", Path.Combine(dir, $"p_{grade}_rank_item"), ref pictures),
                RankText = FxFrames(ui, $"{g}/success/2/textScreen", Path.Combine(dir, $"p_{grade}_rank_text"), ref pictures),
            };
        }
        if (pictures == 0) return false;
        WriteJson(Path.Combine(dir, "fx.json"), data);
        Console.WriteLine($"enchant result show: {pictures} pictures in {dir}");
        return true;
    }

    // The numbered frames of one layer (none when the layer is not there). stemPath is the file path without "_<i>.png".
    private static List<EnhanceFxFrame> FxFrames(WzRoot ui, string nodePath, string stemPath, ref int pictures)
    {
        var frames = new List<EnhanceFxFrame>();
        var layer = UiPng.Node(ui, nodePath);
        if (layer == null) return frames;
        foreach (var node in layer.Nodes.Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)))
        {
            var frame = new EnhanceFxFrame { DelayMs = Int(node, "delay", 60) };
            if (node.Nodes["origin"] == null)
                frame.Blank = true;
            else
            {
                if (!UiPng.TryRead(ui, "UI", $"{nodePath}/{node.Text}", out var png, out var origin)) throw new InvalidDataException($"no picture at {nodePath}/{node.Text}");
                WzNodeUtil.SavePng(png, $"{stemPath}_{node.Text}.png");
                frame.OriginX = origin?.X ?? 0;
                frame.OriginY = origin?.Y ?? 0;
                pictures++;
            }
            frames.Add(frame);
        }
        return frames;
    }
}
