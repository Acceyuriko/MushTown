using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Boss UI art (UIBoss.img, T-20261218142302 and T-20261218233933): the contents window with its title and
// tabs, the "Move to Boss" page (the boss list on the left, the detail area on the right, the entry button),
// each boss's big illustration and list row, the difficulty plates, Auto matching, Help and the DAILY/WEEKLY
// box. The Boss Entry window art (UIBossEnter.img, T-20261220103747): the 802x602 frame, the five difficulty
// buttons in four states, the entry/close/help/practice buttons and Zakum's 778x556 illustration. The file
// names must match MushTown.Client/Panels/HudBoss.cs and HudBossEnter.cs.
// Re-run `panel boss` for this art and the boss table, `export` for the boss entry maps and their return maps
// (lists/maps.json) and `sound` for those maps' bgm.
public static partial class Export
{
    public static bool ExportBossUi(WzRoot ui, WzRoot etc, WzRoot str, string outDir)
    {
        string dir = Path.Combine(outDir, "ui");
        var files = new List<(string node, string file)>
        {
            ("UIBoss.img/Main/backgrnd", "boss_bg.png"),                   // 616x641: the window frame and title
            ("UIBoss.img/Main/tab:mainTab/selected/0", "boss_tab.png"),     // 284x27: the selected tab, "Move to Boss"
            ("UIBoss.img/Main/tab:mainTab/normal/0", "boss_tab_move_n.png"),      // 284x27: "Move to Boss" unselected
            ("UIBoss.img/Main/tab:mainTab/normal/1", "boss_tab_recruit_n.png"),   // 284x27: "Recruit Party" unselected
            ("UIBoss.img/Main/tab:mainTab/selected/1", "boss_tab_recruit_s.png"), // 284x27: "Recruit Party" selected
            ("UIBoss.img/Main/Move_wnd/backgrnd", "boss_move_bg.png"),      // 595x522: the list column and the detail area
            ("UIBoss.img/Main/button:Help/normal/0", "boss_help_n.png"),    // 10x13: the help button
        };
        // The window's buttons: normal / hover / pressed, and the entry's disabled state.
        foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p") })
        {
            files.Add(($"UIBoss.img/Main/button:Close/{state}/0", $"boss_close{suffix}.png"));
            files.Add(($"UIBoss.img/Main/Move_wnd/BossList/button:BtArrowUp/{state}/0", $"boss_up{suffix}.png"));
            files.Add(($"UIBoss.img/Main/Move_wnd/BossList/button:BtArrowDown/{state}/0", $"boss_down{suffix}.png"));
        }
        files.Add(("UIBoss.img/Main/Move_wnd/BossList/button:BtArrowUp/disabled/0", "boss_up_d.png"));
        files.Add(("UIBoss.img/Main/Move_wnd/BossList/button:BtArrowDown/disabled/0", "boss_down_d.png"));
        foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"), ("disabled", "_d") })
        {
            files.Add(($"UIBoss.img/Main/Move_wnd/button:entry/{state}/0", $"boss_entry{suffix}.png"));
            files.Add(($"UIBoss.img/Main/button:Match/{state}/0", $"boss_match{suffix}.png")); // Auto matching
        }
        // The difficulty plates, by the WZ `difficulty` number they stand for.
        foreach ((string node, int n) in new[] { ("easy", 0), ("normal", 1), ("hard", 2), ("chaos", 3), ("extreme", 4) })
            files.Add(($"UIBoss.img/Main/Recruit_wnd/difficulty/{node}", $"boss_diff_{n}.png"));
        // The DAILY / WEEKLY box of the Move page: its tops, the difficulty plates inside it (on and off),
        // its bottom, the digits, the clear check and the "-" of a boss with no count.
        foreach ((string node, string file) in new[]
        {
            ("top/day", "boss_enter_top_day.png"),
            ("top/week", "boss_enter_top_week.png"),
            ("top/month", "boss_enter_top_month.png"),
            ("mid/routine/week", "boss_enter_routine_week.png"),
            ("bottom/base", "boss_enter_bottom.png"),
            ("clearcheck/clear", "boss_enter_clear.png"),
            ("noentercount/nocount", "boss_enter_nocount.png"),
        })
            files.Add(($"UIBoss.img/Main/Move_wnd/entercheck/{node}", file));
        foreach ((string node, int n) in new[] { ("easy", 0), ("normal", 1), ("hard", 2), ("chaos", 3), ("extreme", 4) })
        {
            files.Add(($"UIBoss.img/Main/Move_wnd/entercheck/mid/difficulty/{node}", $"boss_enter_diff_{n}.png"));
            files.Add(($"UIBoss.img/Main/Move_wnd/entercheck/mid/difficulty_disabled/{node}", $"boss_enter_diff_off_{n}.png"));
        }
        for (int i = 0; i < 10; i++)
            files.Add(($"UIBoss.img/Main/Move_wnd/entercheck/countcheck/{i}", $"boss_enter_num_{i}.png"));
        // The Boss Entry window: the frame, the five difficulty buttons (normal, hover, disabled, checked), the
        // four-state entry/close/help/practice buttons and Zakum's illustration. Only Zakum is implemented; add
        // its id here and to the client table when another family opens.
        files.Add(("UIBossEnter.img/main/backgrnd", "bossenter_bg.png"));
        string[] diffNodes = { "btEasy", "btNormal", "btHard", "btChaos", "btExtreme" };
        foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("disabled", "_d"), ("checked", "_c") })
            for (int n = 0; n < diffNodes.Length; n++)
                files.Add(($"UIBossEnter.img/main/btDifficulty/{diffNodes[n]}/{state}/0", $"bossenter_diff_{n}{suffix}.png"));
        foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"), ("disabled", "_d") })
        {
            files.Add(($"UIBossEnter.img/main/realMode_wnd/button:entry/{state}/0", $"bossenter_entry{suffix}.png"));
            files.Add(($"UIBossEnter.img/main/realMode_wnd/button:practiceModeIn/{state}/0", $"bossenter_practice{suffix}.png"));
            files.Add(($"UIBossEnter.img/main/realMode_wnd/button:help/{state}/0", $"bossenter_help{suffix}.png"));
            files.Add(($"UIBossEnter.img/main/button:close/{state}/0", $"bossenter_close{suffix}.png"));
        }
        files.Add(("UIBossEnter.img/bossList/1/mob", "bossenter_mob_1.png"));
        foreach (var (node, file) in files)
            if (!UiPng.Save(ui, "UI", node, Path.Combine(dir, file)))
                return false;

        // Per family of the boss table: the big illustration of the detail area and the list row in its three
        // states (normal, checked, hover). The client loads boss_mob_<id>.png and boss_row_<id>_*.png for every
        // family it lists, so a family without them fails the export.
        var families = ReadBossParty(etc, ui, str)?.Families;
        if (families == null || families.Count == 0)
        {
            Console.WriteLine("boss ui: the boss table could not be read or has no boss family to draw");
            return false;
        }
        int icons = 0;
        foreach (var family in families)
        {
            int id = family.Id;
            if (ui.Find($"UIBoss.img/BossList/{id}/Icon/normal/0") == null)
            {
                Console.WriteLine($"boss ui: family {id} has no icon (UIBoss.img/BossList/{id}/Icon/normal/0)");
                return false;
            }
            if (!UiPng.Save(ui, "UI", $"UIBoss.img/BossList/{id}/Icon/normal/0", Path.Combine(dir, $"boss_icon_{id}.png")))
                return false;
            if (!UiPng.Save(ui, "UI", $"UIBoss.img/BossList/{id}/mob", Path.Combine(dir, $"boss_mob_{id}.png")))
                return false;
            foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("checked", "_c"), ("mouseOver", "_h") })
                if (!UiPng.Save(ui, "UI", $"UIBoss.img/BossList/{id}/btBoss/{state}/0", Path.Combine(dir, $"boss_row_{id}{suffix}.png")))
                    return false;
            icons++;
        }
        Console.WriteLine($"boss ui: {files.Count} files, {icons} family icons, {icons} illustrations and {3 * icons} row buttons");
        return true;
    }
}
