using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Boss UI art (UIBoss.img, T-20261218142302 and T-20261218233933): the contents window with its title and
// tabs, the "Move to Boss" page (the boss list on the left, the detail area on the right, the entry button),
// each boss's big illustration and list row, the difficulty plates, Auto matching, Help and the DAILY/WEEKLY
// box. The Boss Entry window art (UIBossEnter.img, T-20261220103747): the 802x602 frame, the five difficulty
// buttons in four states, the entry/close/help/practice buttons and Zakum's 778x556 illustration. The boss HP
// bar art (T-20261220213444): UIWindow2.img/MobGage (icon frame, bar ends/middle, the 22 colour strips, the
// pink digits, border caps, GageEffect frames, count plates) and the standard DeathCountInfo box. The boss room's
// timer box and its orange digits (T-20261221183116): Map.wz Obj/etc.img/timer2, not in UI.wz.
// The file names must match MushTown.Client/Panels/HudBoss.cs, HudBossEnter.cs, HudBar.cs (HudFiles) and Ui/Widgets.cs.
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
        files.Add(("UIBossEnter.img/bossList/4/mob", "bossenter_mob_4.png"));
        files.Add(("UIBossEnter.img/bossList/5/mob", "bossenter_mob_5.png"));
        files.Add(("UIBossEnter.img/bossList/6/mob", "bossenter_mob_6.png"));
        files.Add(("UIBossEnter.img/bossList/7/mob", "bossenter_mob_7.png"));
        files.Add(("UIBossEnter.img/bossList/11/mob", "bossenter_mob_11.png"));
        files.Add(("UIBossEnter.img/bossList/12/mob", "bossenter_mob_12.png"));
        files.Add(("UIBossEnter.img/bossList/16/mob", "bossenter_mob_16.png"));
        files.Add(("UIBossEnter.img/bossList/18/mob", "bossenter_mob_18.png"));
        files.Add(("UIBossEnter.img/bossList/22/mob", "bossenter_mob_22.png"));
        // The MobGage boss HP bar (UIWindow2.img/MobGage, T-20261220213444): the icon frame, the bar's left end,
        // 1px middle and right end, both strips of all 22 colour groups, the pink digits, the border caps, the
        // GageEffect light frames and the backgrnd5..14 count plates (backgrnd8 uol-links backgrnd7; UiPng
        // resolves it). Drawing the effect/plates is a child ticket; the bar itself draws in Widgets.BossBar.
        files.Add(("UIWindow2.img/MobGage/backgrnd", "mobgage/frame.png"));   // 35x37 icon frame (outlink to UIPVP art)
        files.Add(("UIWindow2.img/MobGage/backgrnd2", "mobgage/left.png"));   // 3x20 bar left end
        files.Add(("UIWindow2.img/MobGage/backgrnd3", "mobgage/mid.png"));    // 1x20 bar middle, tiled/stretched
        files.Add(("UIWindow2.img/MobGage/backgrnd4", "mobgage/right.png"));  // 5x20 bar right end
        for (int n = 1; n <= 22; n++)
        {
            files.Add(($"UIWindow2.img/MobGage/Gage/{n}/0", $"mobgage/gage_{n}_bg.png"));   // 1x8 background strip
            files.Add(($"UIWindow2.img/MobGage/Gage/{n}/1", $"mobgage/gage_{n}_fill.png")); // 1x10 fill strip
        }
        for (int d = 0; d <= 9; d++)
            files.Add(($"UIWindow2.img/MobGage/number/{d}", $"mobgage/number_{d}.png")); // pink HP digits
        files.Add(("UIWindow2.img/MobGage/border/0", "mobgage/border_0.png"));
        files.Add(("UIWindow2.img/MobGage/border/1", "mobgage/border_1.png"));
        for (int i = 0; i < 8; i++)
            files.Add(($"UIWindow2.img/MobGage/GageEffect/{i}", $"mobgage/effect_{i}.png"));
        for (int n = 5; n <= 14; n++)
            files.Add(($"UIWindow2.img/MobGage/backgrnd{n}", $"mobgage/plate_{n}.png"));
        // The standard death-count box (UIWindow2.img/DeathCountInfo, not inside MobGage): frame and pink digits.
        files.Add(("UIWindow2.img/DeathCountInfo/backgrd", "deathcount/backgrd.png")); // 89x56
        for (int d = 0; d <= 9; d++)
            files.Add(($"UIWindow2.img/DeathCountInfo/number/{d}", $"deathcount/number_{d}.png"));
        // The frame of a prompt in the middle of the screen (the client's FloatNotice): its left end, its middle and its right end.
        for (int i = 0; i < 3; i++)
            files.Add(($"UIWindow.img/FloatNotice/0/{i}", $"floatnotice/{i}.png"));
        foreach (var (node, file) in files)
            if (!UiPng.Save(ui, "UI", node, Path.Combine(dir, file)))
                return false;

        // The timer box "Time Left: .. min .. sec" (216x56) and its digits (17x30) live in Map.wz.
        var map = WzRoot.LoadCategory(ExporterPaths.DataDir, "Map");
        if (!UiPng.Save(map, "Map", "Obj/etc.img/timer2/backgrnd", Path.Combine(dir, "bosstimer/backgrnd.png")))
            return false;
        for (int d = 0; d <= 9; d++)
            if (!UiPng.Save(map, "Map", $"Obj/etc.img/timer2/fontTime/{d}", Path.Combine(dir, $"bosstimer/number_{d}.png")))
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
        Console.WriteLine($"boss ui: {files.Count} files, the timer box, {icons} family icons, {icons} illustrations and {3 * icons} row buttons");
        return true;
    }
}
