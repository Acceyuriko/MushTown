using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The V Matrix window art: UI.wz VMatrixUI.img (main window, node cells, level digits), the V Matrix banner of the skill window
// (UIWindow2.img/Skill/main/BtVMatrix) and one icon per node of the Fire/Poison group (coreGroup 212, the same list as ExportVCore) and its gray copy (_g, the icon of a node at level 0).
// Files are assets/ui/vmatrix_*.png; the names must match MushTown.Client/Panels/HudVMatrix.cs. Run `panel vmatrix` after the window
// art or the node list changes (it also runs in `export`).
// export (or panel vmatrix) - C2: assets/ui/vtransform_bg.png + vtransform_confirm/close/up/down/max_*.png; the client stops when one is missing.
// A job or common node has its own icon (Etc VCore.img CoreData/<id>/icon); a boost node has none, so its picture is made of the icons of all the skills it connects
// (Skill/40000.img/skill/<id>/icon): see ComposeIcons. The upgrade box, the result box, their buttons and the burst frames (vSkillUpgradePopUp) are exported too, and the Use Nodestones boxes (coreGemStoneOpen) with the 4 gem open animations (ExportGemFx).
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
        const string alert = "VMatrixUI.img/vSkillUpgradePopUp/enforcementAlert"; // the upgrade box
        const string result = "VMatrixUI.img/vSkillUpgradePopUp/enforcementResult"; // the box after it
        const string gemOpen = "VMatrixUI.img/coreGemStoneOpen/open"; // the Use Nodestones box (a V point item double-clicked)
        const string gemResult = "VMatrixUI.img/coreGemStoneOpen/result"; // the "You got V Points!" box
        const string transform = "VMatrixUI.img/vPointTransform"; // the Convert box (V points to Nodestones)

        if (!UiPng.Save(ui, $"{main}/backgrnd", Path.Combine(dir, "vmatrix_bg.png"))) return false;
        foreach (var (node, name) in new[]
        {
            ($"{main}/button:close", "vmatrix_close"),
            ($"{main}/button:help", "vmatrix_help"),
            ($"{main}/button:reset", "vmatrix_reset"),
            ($"{main}/button:transform", "vmatrix_transform"),
            ($"{main}/button:specialCoreOpen", "vmatrix_special"),
            ("UIWindow2.img/Skill/main/BtVMatrix", "vmatrix_banner"),
            ($"{alert}/button:levelPlus", "vmatrix_plus"),
            ($"{alert}/button:selectAll", "vmatrix_max"),
            ($"{alert}/button:initialize", "vmatrix_init"),
            ($"{alert}/button:confirm", "vmatrix_enhance"),
            ($"{alert}/button:cancel", "vmatrix_cancel"),
            ($"{result}/button:cancel", "vmatrix_done"),
            ($"{gemOpen}/button:Confirm", "vgem_confirm"),
            ($"{gemOpen}/button:Cancel", "vgem_cancel"),
            ($"{gemOpen}/button:UP", "vgem_up"),
            ($"{gemOpen}/button:Down", "vgem_down"),
            ($"{gemOpen}/button:All", "vgem_max"),
            ($"{gemResult}/button:Confirm", "vgem_done"),
            ($"{transform}/button:confirm", "vtransform_confirm"),
            ($"{transform}/button:close", "vtransform_close"),
            ($"{transform}/button:transformCountMax", "vtransform_max"),
            ($"{transform}/button:transformCountUP", "vtransform_up"),
            ($"{transform}/button:transformCountDown", "vtransform_down"),
        })
            for (int i = 0; i < ButtonStates.Length; i++)
                if (!UiPng.Save(ui, $"{node}/{ButtonStates[i]}/0", Path.Combine(dir, $"{name}_{ButtonSuffixes[i]}.png"))) return false;

        // the empty box of the special nodes (the window does not make special nodes: it stays a "+" box) and its mouse-over
        if (!UiPng.Save(ui, $"{main}/layer:specialCoreUnregistered", Path.Combine(dir, "vmatrix_box_n.png"))
            || !UiPng.Save(ui, $"{main}/layer:specialCoreUnregisteredMouseOver", Path.Combine(dir, "vmatrix_box_h.png"))) return false;

        foreach (var (node, name) in new[]
        {
            ($"{alert}/backgrnd", "vmatrix_pop_bg"),
            ($"{alert}/layer:coreCover", "vmatrix_pop_cover"),
            ($"{result}/backgrnd", "vmatrix_res_bg"),
            ($"{gemOpen}/backgrnd", "vgem_open_bg"),
            ($"{gemResult}/backgrnd", "vgem_res_bg"),
            ($"{gemResult}/layer:getVPoint", "vgem_res_text"),
            ($"{gemResult}/layer:vPointIcon", "vgem_res_icon"),
            ($"{gemResult}/layer:openSkillCore", "vgem_res_unlock"),
            ($"{gemResult}/layer:coreCover", "vgem_res_cover"),
            ($"{transform}/backgrnd", "vtransform_bg"),
        })
            if (!UiPng.Save(ui, node, Path.Combine(dir, $"{name}.png"))) return false;
        CoverTransformWeekText(Path.Combine(dir, "vtransform_bg.png"));
        for (int i = 0; i < VMatrixData.FxFrames; i++) // the burst of the Enhance click: 10 frames, 60 ms each (WZ delay). The frames differ in size and origin, so each goes on one canvas (VMatrixData.FxW x FxH, the largest left/top/right/bottom parts of the 10 frames), the origin at (FxAnchorX, FxAnchorY)
        {
            if (!UiPng.TryRead(ui, "UI", $"{alert}/enforcementEffect/{i}", out var fx, out var fxOrigin)) return false;
            using var frame = fx.ExtractPng();
            using var canvas = new System.Drawing.Bitmap(VMatrixData.FxW, VMatrixData.FxH);
            using (var g = System.Drawing.Graphics.FromImage(canvas)) g.DrawImage(frame, VMatrixData.FxAnchorX - fxOrigin!.X, VMatrixData.FxAnchorY - fxOrigin.Y, frame.Width, frame.Height);
            canvas.Save(Path.Combine(dir, $"vmatrix_fx_{i}.png"), System.Drawing.Imaging.ImageFormat.Png);
        }

        if (!ExportGemFx(ui, dir, gemOpen)) return false;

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
                else // a boost node has no icon of its own: one picture of all the skills it raises
                {
                    var icons = new List<System.Drawing.Bitmap>();
                    foreach (Wz_Node connect in etc.Find($"VCore.img/vSkill/CoreData/{id}/connectSkill")!.Nodes.OrderBy(n => int.Parse(n.Text)))
                    {
                        int skillId = Convert.ToInt32(connect.Value);
                        string? link = baseRoot.Find($"Skill/{skillId / 10000}.img/skill/{skillId}/icon")?.Nodes["_outlink"]?.Value as string;
                        if (link == null || !link.StartsWith("Skill/") || !UiPng.TryRead(skill, "Skill", link["Skill/".Length..], out var png, out _))
                        {
                            Console.WriteLine($"node {id}: no icon on skill {skillId}");
                            return false;
                        }
                        icons.Add(png.ExtractPng());
                    }
                    using var composite = ComposeIcons(icons);
                    composite.Save(target, System.Drawing.Imaging.ImageFormat.Png);
                    foreach (var icon in icons) icon.Dispose();
                    Console.WriteLine($"{target}: {icons.Count} skill icons");
                }
                SaveGray(target, Path.Combine(dir, $"vmatrix_node_{id}_g.png"));
                nodes++;
            }
        Console.WriteLine($"vmatrix ui: {nodes} node icons");
        return true;
    }

    // The Convert box's WZ background has the line "Items created by converting V Points are tradable within your account and can be used for 1 week."
    // baked in. The 7 day expiry is not implemented, so the false "...and can be used for 1 week." tail is painted out with the panel's own colour,
    // leaving the true first part ("...within your account"). The user approved covering this bit of the official art (2026-12-04). Each row's colour is
    // copied from the clean right margin, so the panel's shading stays smooth.
    private static void CoverTransformWeekText(string path)
    {
        System.Drawing.Bitmap bg;
        using (var src = new System.Drawing.Bitmap(path)) bg = new System.Drawing.Bitmap(src);
        for (int y = 355; y <= 371; y++)
        {
            var fill = bg.GetPixel(325, y);
            for (int x = 160; x <= 314; x++) bg.SetPixel(x, y, fill);
        }
        bg.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        bg.Dispose();
    }

    // The open animations of the gemstones (coreGemStoneOpen/open/ani, ani1, ani2, ani3: 25 frames each, no delay in the WZ). The frames differ in size and origin, so each goes on one canvas
    // (VMatrixData.GemFxW x GemFxH, the largest left/top/right/bottom parts of all 100 frames), the origin at (GemFxAnchorX, GemFxAnchorY). The constants must match what the frames need.
    private static bool ExportGemFx(WzRoot ui, string dir, string gemOpen)
    {
        var frames = new List<(int Anim, int Index, System.Drawing.Bitmap Png, System.Drawing.Point Origin)>();
        for (int anim = 0; anim < VMatrixData.GemFxAnims; anim++)
            for (int i = 0; i < VMatrixData.GemFxFrames; i++)
            {
                if (!UiPng.TryRead(ui, "UI", $"{gemOpen}/ani{(anim == 0 ? "" : anim)}/{i}", out var wz, out var origin)) return false;
                frames.Add((anim, i, wz.ExtractPng(), new System.Drawing.Point(origin!.X, origin.Y)));
            }
        int left = frames.Max(f => f.Origin.X), top = frames.Max(f => f.Origin.Y);
        int w = left + frames.Max(f => f.Png.Width - f.Origin.X), h = top + frames.Max(f => f.Png.Height - f.Origin.Y);
        if (w != VMatrixData.GemFxW || h != VMatrixData.GemFxH || left != VMatrixData.GemFxAnchorX || top != VMatrixData.GemFxAnchorY)
        {
            Console.WriteLine($"the gem animation frames need GemFxW {w}, GemFxH {h}, GemFxAnchorX {left}, GemFxAnchorY {top} (VMatrixData)");
            return false;
        }
        foreach (var (anim, i, png, origin) in frames)
        {
            using var canvas = new System.Drawing.Bitmap(w, h);
            using (var g = System.Drawing.Graphics.FromImage(canvas)) g.DrawImage(png, left - origin.X, top - origin.Y, png.Width, png.Height);
            canvas.Save(Path.Combine(dir, $"vgem_fx{anim}_{i}.png"), System.Drawing.Imaging.ImageFormat.Png);
            png.Dispose();
        }
        return true;
    }

    // One picture of the icons of a boost node (1 to 3, in the order of connectSkill): one icon alone; two cut along the diagonal from the top left to the bottom right (the first
    // in the bottom left triangle, the second in the top right one); three in sectors of 120 degrees around the middle (the first on the bottom left, the second on top, the third
    // on the bottom right). The cuts are a 1 pixel dark line. Unverified: the line color (the research video is too blurry to tell a dark line from a white one), the order of the skills and the angle of three (read off the video
    // frames against the skill icons of the Demon Slayer boost nodes).
    private static System.Drawing.Bitmap ComposeIcons(List<System.Drawing.Bitmap> icons)
    {
        var line = System.Drawing.Color.FromArgb(255, 20, 20, 28);
        var result = new System.Drawing.Bitmap(icons[0]);
        if (icons.Count == 1) return result;
        double mid = icons[0].Width / 2.0;
        for (int y = 0; y < result.Height; y++)
            for (int x = 0; x < result.Width; x++)
            {
                double dx = x + 0.5 - mid, dy = mid - (y + 0.5); // up is positive
                double angle = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
                int which;
                bool onLine;
                if (icons.Count == 2)
                {
                    which = dx + dy < 0 ? 0 : 1; // bottom left of the diagonal from the top left to the bottom right, or top right of it
                    onLine = Math.Abs(dx + dy) / Math.Sqrt(2) < 0.71;
                }
                else
                {
                    which = angle is >= 150 and < 270 ? 0 : angle is >= 30 and < 150 ? 1 : 2;
                    onLine = new[] { 30.0, 150.0, 270.0 }.Any(cut =>
                    {
                        double ux = Math.Cos(cut * Math.PI / 180), uy = Math.Sin(cut * Math.PI / 180);
                        double side = dx * uy - dy * ux;
                        return dx * ux + dy * uy > 0 && side >= -0.5 && side < 0.5; // 1 pixel wide on the ray from the middle, not on its other side
                    });
                }
                var pixel = icons[which].GetPixel(x, y);
                result.SetPixel(x, y, onLine && pixel.A > 0 ? line : pixel);
            }
        return result;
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
