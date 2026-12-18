using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Boss UI art (UIBoss.img, T-20261218142302): the contents window with its title and tab, the
// "Move to Boss" page (the boss list on the left, the detail area on the right, the entry button),
// the boss icons of the list and the difficulty plates. The file names must match
// MushTown.Client/Panels/HudBoss.cs.
// Re-run `panel boss` for this art and the boss table, `export` for the entry map 211042300
// (lists/maps.json) and `sound` for its bgm.
public static partial class Export
{
    public static bool ExportBossUi(WzRoot ui, WzRoot etc, string outDir)
    {
        string dir = Path.Combine(outDir, "ui");
        var files = new List<(string node, string file)>
        {
            ("UIBoss.img/Main/backgrnd", "boss_bg.png"),                   // 616x641: the window frame and title
            ("UIBoss.img/Main/tab:mainTab/selected/0", "boss_tab.png"),     // 284x27: the selected tab, "Move to Boss"
            ("UIBoss.img/Main/Move_wnd/backgrnd", "boss_move_bg.png"),      // 595x522: the list column and the detail area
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
            files.Add(($"UIBoss.img/Main/Move_wnd/button:entry/{state}/0", $"boss_entry{suffix}.png"));
        // The difficulty plates, by the WZ `difficulty` number they stand for.
        foreach ((string node, int n) in new[] { ("easy", 0), ("normal", 1), ("hard", 2), ("chaos", 3), ("extreme", 4) })
            files.Add(($"UIBoss.img/Main/Recruit_wnd/difficulty/{node}", $"boss_diff_{n}.png"));
        foreach (var (node, file) in files)
            if (!UiPng.Save(ui, "UI", node, Path.Combine(dir, file)))
                return false;

        // One icon per family of the boss table: the client loads boss_icon_<id>.png for every family
        // it lists, so a family without an icon fails the export.
        var families = ReadBossParty(etc)?.Families;
        if (families == null || families.Count == 0)
        {
            Console.WriteLine("boss ui: BossParty.img has no boss family to draw");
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
            icons++;
        }
        Console.WriteLine($"boss ui: {files.Count} files, {icons} family icons");
        return true;
    }
}
