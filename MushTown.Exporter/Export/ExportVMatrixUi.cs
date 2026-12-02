using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The V Matrix window art: UI.wz VMatrixUI.img (main window, node cells, level digits), the V Matrix banner of the skill window
// (UIWindow2.img/Skill/main/BtVMatrix) and one icon per node of the Fire/Poison group (coreGroup 212, the same list as ExportVCore) and its gray copy (_g, the icon of a node at level 0).
// Files are assets/ui/vmatrix_*.png; the names must match MushTown.Client/Panels/HudVMatrix.cs. Run `panel vmatrix` after the window
// art or the node list changes (it also runs in `export`).
// A job or common node has its own icon (Etc VCore.img CoreData/<id>/icon); a boost node has none, so it takes the icon of the first
// skill it connects (Skill/40000.img/skill/<id>/icon). Whether the official window does the same is unverified (the research video shows
// a skill icon on a boost node, not which one).
public static partial class Export
{
    private static readonly string[] ButtonStates = { "normal", "mouseOver", "pressed", "disabled" };
    private static readonly string[] ButtonSuffixes = { "n", "h", "p", "d" };

    private static bool ExportVMatrixUi(WzRoot ui, WzRoot etc, WzRoot skill, WzRoot baseRoot, string outDir)
    {
        string dir = Path.Combine(outDir, "ui");
        Directory.CreateDirectory(dir);
        const string main = "VMatrixUI.img/main";
        const string core = "VMatrixUI.img/core";

        if (!UiPng.Save(ui, $"{main}/backgrnd", Path.Combine(dir, "vmatrix_bg.png"))) return false;
        foreach (var (node, name) in new[]
        {
            ($"{main}/button:close", "vmatrix_close"),
            ($"{main}/button:help", "vmatrix_help"),
            ($"{main}/button:reset", "vmatrix_reset"),
            ($"{main}/button:transform", "vmatrix_transform"),
            ($"{main}/button:specialCoreOpen", "vmatrix_special"),
            ("UIWindow2.img/Skill/main/BtVMatrix", "vmatrix_banner"),
        })
            for (int i = 0; i < ButtonStates.Length; i++)
                if (!UiPng.Save(ui, $"{node}/{ButtonStates[i]}/0", Path.Combine(dir, $"{name}_{ButtonSuffixes[i]}.png"))) return false;

        // the empty box of the special nodes (the window does not make special nodes: it stays a "+" box) and its mouse-over
        if (!UiPng.Save(ui, $"{main}/layer:specialCoreUnregistered", Path.Combine(dir, "vmatrix_box_n.png"))
            || !UiPng.Save(ui, $"{main}/layer:specialCoreUnregisteredMouseOver", Path.Combine(dir, "vmatrix_box_h.png"))) return false;

        foreach (string cell in new[] { "job", "jobLocked", "enforce", "enforceLocked", "common", "commonLocked" })
            if (!UiPng.Save(ui, $"{core}/coreBackground/{cell}", Path.Combine(dir, $"vmatrix_cell_{cell}.png"))) return false;
        if (!UiPng.Save(ui, $"{core}/coreState/mouseOver/0", Path.Combine(dir, "vmatrix_over.png"))) return false; // frame 1 of the pair is the same box 8px wider: not used
        foreach (string digit in new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "slash" })
            if (!UiPng.Save(ui, $"{core}/levelNumber/{digit}", Path.Combine(dir, $"vmatrix_num_{digit}.png"))) return false;

        var group = etc.Find($"VCore.img/vSkill/coreGroup/{VCoreGroup}");
        if (group == null)
        {
            Console.WriteLine($"VCore.img has no coreGroup/{VCoreGroup}");
            return false;
        }
        int nodes = 0;
        foreach (string list in new[] { "skill", "enforce", "common" })
            foreach (Wz_Node entry in group.Nodes[list].Nodes)
            {
                int id = Convert.ToInt32(entry.Value);
                string target = Path.Combine(dir, $"vmatrix_node_{id}.png");
                string iconPath = $"VCore.img/vSkill/CoreData/{id}/icon";
                if (etc.Find(iconPath) != null)
                {
                    if (!UiPng.Save(etc, "Etc", iconPath, target)) return false;
                }
                else
                {
                    int first = Convert.ToInt32(etc.Find($"VCore.img/vSkill/CoreData/{id}/connectSkill")!.Nodes.OrderBy(n => int.Parse(n.Text)).First().Value);
                    string? link = baseRoot.Find($"Skill/{first / 10000}.img/skill/{first}/icon")?.Nodes["_outlink"]?.Value as string;
                    if (link == null || !link.StartsWith("Skill/") || !UiPng.Save(skill, "Skill", link["Skill/".Length..], target))
                    {
                        Console.WriteLine($"node {id}: no icon on the node and none on skill {first}");
                        return false;
                    }
                }
                SaveGray(target, Path.Combine(dir, $"vmatrix_node_{id}_g.png"));
                nodes++;
            }
        Console.WriteLine($"vmatrix ui: {nodes} node icons");
        return true;
    }

    // The gray copy of an icon (vmatrix_node_<id>_g.png): the cell of a node at level 0 shows it (the official locked cell: gray icon, small lock).
    private static void SaveGray(string source, string target)
    {
        using var icon = new System.Drawing.Bitmap(source);
        for (int y = 0; y < icon.Height; y++)
            for (int x = 0; x < icon.Width; x++)
            {
                var c = icon.GetPixel(x, y);
                int gray = (int)Math.Round(c.R * 0.299 + c.G * 0.587 + c.B * 0.114);
                icon.SetPixel(x, y, System.Drawing.Color.FromArgb(c.A, gray, gray, gray));
            }
        icon.Save(target, System.Drawing.Imaging.ImageFormat.Png);
    }
}
