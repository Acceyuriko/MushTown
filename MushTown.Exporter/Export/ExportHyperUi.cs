using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The Hyper Stats window art (UICharacterInfo.img/local/detailStat/HyperStat, T-20261209142849): the 212x479 frame with the title,
// the 17 row names, every row's "Lv." and the bottom PRESETS / POINT strips baked in; the row's plus button and the reset button in
// their four states; the 212x230 level up popup with its plus / minus / MAX buttons, the big Level Up button (T-20261209231854) and
// the close X. The numbers are drawn with the game's own font, so no digit art is exported; the popup's green bar carries no name,
// so the 17 names come from String.wz/Skill.img/<id> into ui/hyper_desc.json, together with each term's description and next-level sentence (the row hover, T-20261209234603). The stat window's way in (hyper_btn_*) rides with
// `panel stat`, since it is the stat window's own button. The file names must match MushTown.Client/Panels/HudHyper.cs.
// Re-run `panel hyper` (or `export`) after pulling this change.
public static partial class Export
{
    public static bool ExportHyperUi(WzRoot ui, WzRoot str, string outDir)
    {
        var files = new List<(string node, string file)>
        {
            ("UICharacterInfo.img/local/detailStat/HyperStat/Window/backgrnd", "hyper_bg.png"), // 212x479: the frame, the row names and the strips
            ("UICharacterInfo.img/local/detailStat/HyperStat/popUp/backgrnd", "hyper_pop.png"),  // 212x230: the level up popup
            ("UICharacterInfo.img/local/detailStat/HyperStat/popUp/button:close/normal/0", "hyper_x.png"),
        };
        // A row's plus button (16x16), the reset button (66x24), the popup's Level Up (194x36), its plus (45x20), minus (45x20) and MAX (92x20).
        foreach ((string node, string file) in new[]
        {
            ("Window/button:LVup", "hyper_plus"),
            ("Window/button:reset", "hyper_reset"),
            ("popUp/button:lvUP", "hyper_pop_lvup"),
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
        if (!ExportHyperDesc(str, outDir)) return false;
        Console.WriteLine($"hyper: {files.Count} files");
        return true;
    }

    // The 17 terms' texts (String.wz/Skill.img/<id>), in the row order of HyperStat.Terms: name, desc lines and the next-level
    // sentence (the 6 terms with h1..h15 keep their 15 sentences, the 11 with only h keep that template and its #placeholders; the
    // numbers are HyperStat.Value's). The popup's green bar and the row hover both read it. Writes assets/ui/hyper_desc.json.
    private static bool ExportHyperDesc(WzRoot str, string outDir)
    {
        var data = new HyperDescData();
        foreach (int id in HyperStat.Terms)
        {
            var node = str.Find($"Skill.img/{id}");
            if (node?.Nodes["name"]?.Value is not string name || node.Nodes["desc"]?.Value is not string desc)
            {
                Console.WriteLine($"node not found: String.wz/Skill.img/{id} name/desc");
                return false;
            }
            // The WZ desc carries the two characters backslash-n as a line break and #c marks (same cleaning as the stat rows).
            var row = new HyperDescRow
            {
                Id = id,
                Name = name,
                Short = ShortNames.GetValueOrDefault(id, name),
                MaxLevel = HyperStat.MaxLevel,
                Desc = desc.Replace(@"\r\n", "\n").Replace(@"\n", "\n").Replace("\r\n", "\n")
                    .Replace("#c", "").Replace("#", "").Split('\n').Select(l => l.Trim()).ToList(),
            };
            if (node.Nodes["h"]?.Value is string template) row.Next.Add(template);
            else
                for (int level = 1; level <= HyperStat.MaxLevel; level++)
                {
                    if (node.Nodes[$"h{level}"]?.Value is not string sentence)
                    {
                        Console.WriteLine($"node not found: String.wz/Skill.img/{id}/h{level}");
                        return false;
                    }
                    row.Next.Add(sentence);
                }
            data.Rows.Add(row);
        }
        WriteJson(Path.Combine(outDir, "ui", "hyper_desc.json"), data);
        return true;
    }

    // Four WZ names are longer than the name burned into the row they belong to, and the green bar draws over that same row, so the
    // bar would read a different word than the row under it (and Text.Fit would cut the long ones to ".."). Those four use the
    // frame's own short name (the reviewer's call, T-20261209231854); the other 13 already match.
    private static readonly Dictionary<int, string> ShortNames = new()
    {
        [80000414] = "Boss Damage",
        [80000422] = "Normal Damage",
        [80000416] = "Status Resistance",
        [80000420] = "EXP Obtained",
    };
}
