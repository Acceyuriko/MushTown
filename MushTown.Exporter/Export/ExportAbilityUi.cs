using MushTown.Shared;

namespace MushTown.Exporter;

// The Inner Ability page art (UICharacterInfo.img/local/detailStat/ability, T-20261210094713): the 246x191 frame (title, PRESETS strip
// and the Honor EXP label are baked in), the four grade title bars (rare, epic, unique, legendary; "normal" is the page before level 50,
// which a level 200 character never sees), one 220x18 line bar for each grade (the three line positions use the same picture: checked
// by pixels; only their origins differ), the Reset button in four states and the close X in three. The line words and the Honor EXP are
// drawn with the game's own font. The preset buttons are not exported (not built). The file names must match
// MushTown.Client/Panels/HudAbility.cs. The stat window's way in (ability_btn_*, never greyed at level 50+, so three states) rides with `panel stat`.
// Re-run `panel ability` (or `export`) after pulling this change.
public static partial class Export
{
    public static bool ExportAbilityUi(WzRoot ui, string outDir)
    {
        const string root = "UICharacterInfo.img/local/detailStat/ability";
        var files = new List<(string node, string file)> { ($"{root}/backgrnd", "ability_bg.png") };
        foreach (var grade in new[] { PotentialGrade.Rare, PotentialGrade.Epic, PotentialGrade.Unique, PotentialGrade.Legendary })
        {
            string name = grade.ToString().ToLowerInvariant();
            files.Add(($"{root}/abilityTitle/{name}/0", $"ability_title_{name}.png"));
            files.Add(($"{root}/metierLine/activated/0/{name}/0", $"ability_line_{name}.png"));
        }
        foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"), ("disabled", "_d") })
            files.Add(($"{root}/button:reset/{state}/0", $"ability_reset{suffix}.png"));
        foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p") })
            files.Add(($"{root}/button:close/{state}/0", $"ability_x{suffix}.png"));
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        Console.WriteLine($"ability: {files.Count} files");
        return true;
    }
}
