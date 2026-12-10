using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The full-screen keep/replace screen of a Bright Cube reset (T-20261208094915): Enchant.img/fullScreen_potential (the two
// potential cards, the grade bars, the item frame, the two info bars and the flip/rank-up effects) to assets/ui/potchoice/ with
// its fx.json (MushTown.Shared/Data/PotentialChoiceData.cs). The card art and the bars are saved as they are; every effect frame
// is cut to its pixels like the star-force full screen (a frame with no pixel is written Blank, so its time still counts).
// The post-process shaders (blurX, blurY, gradient) are not exported as shaders: only the gradient's alpha goes to fx.json, and
// the client draws it as a plain black layer with no blur.
// The Black Rebirth Flame's screen (T-20261208095253): Enchant.img/fullScreen_bonusStat to assets/ui/flamechoice/, the same shape of node, so it goes through the
// same function: the two cards, the outline, the two bars, the item frame and the flip effect; it has no grade bar over a card and no rank-up burst (grades = false),
// and the small badge before a line is the flame's statIcon (Enchant.img/bonusStat/statIcon/0..9, the 10x10 green squares with a digit; choiceBox/detail/icon points at them, origin 0,-2),
// saved by ExportEnchantUi as ui/ench_flameicon_<0..9>.png; the digit is taken to be the line's tier (BadgeStem / BadgeFirst in fx.json; 未核实: the WZ does not say which line takes which). Its confirmBox is the official "Reset x1" bar (a reroll button), which this game does not use.
public static partial class Export
{
    private static bool ExportEnchantChoice(WzRoot ui, string outDir) =>
        ExportChoiceScreen(ui, outDir, "Enchant.img/fullScreen_potential", "potchoice", grades: true) &&
        ExportChoiceScreen(ui, outDir, "Enchant.img/fullScreen_bonusStat", "flamechoice", grades: false);

    private static bool ExportChoiceScreen(WzRoot ui, string outDir, string root, string dirName, bool grades)
    {
        string dir = Path.Combine(outDir, "ui", dirName);
        Directory.CreateDirectory(dir);
        var top = UiPng.Node(ui, root);
        if (top == null) { Console.WriteLine($"node not found: {root}"); return false; }
        var choice = top.Nodes["choiceBox"]!;
        var detail = choice.Nodes["detail"]!;
        var lt = detail.Nodes["vector:detailLT"]?.Value as Wz_Vector;
        var diff = choice.Nodes["atkPow"]?.Nodes["imgFont"]?.Nodes["vector:diff"]?.Value as Wz_Vector;
        string color = (string)top.Nodes["postprocess:gradient"]!.Nodes["shader"]!.Nodes["constant"]!.Nodes["begin_color"]!.Value!;
        var data = new PotentialChoiceData
        {
            Dir = $"ui/{dirName}/",
            BadgeStem = grades ? "ui/ench_gradeicon_" : "ui/ench_flameicon_",
            BadgeFirst = grades ? 1 : 0,
            GradientAlpha = Convert.ToInt32(color[..2], 16),
            IconScale = Int(top.Nodes["item"]!, "itemIconScale", 1),
            CardGap = Int(choice, "spaceX", 0),
            CardTop = Int(choice, "posY", 0),
            AppearMs = Int(choice, "appearDuration", 0),
            AppearStartAlpha = Int(choice, "appearStartAlpha", 0),
            BoxAppearMs = Int(choice.Nodes["eff"]!.Nodes["flip"]!.Nodes["appear"]!, "boxAppearTiming", 0),
            RowLeft = lt?.X ?? 0,
            RowTop = lt?.Y ?? 0,
            RowStep = Int(detail, "lineHeight", 0),
            DiffX = diff?.X ?? 0,
            DiffY = diff?.Y ?? 0,
            Before = ChoicePic(ui, $"{root}/choiceBox/canvas:baseBefore", dir, "card_before"),
            After = ChoicePic(ui, $"{root}/choiceBox/canvas:baseAfter", dir, "card_after"),
            Over = ChoicePic(ui, $"{root}/choiceBox/layer:mouseOver", dir, "card_over"),
            InfoTop = ChoicePic(ui, $"{root}/canvas:infoTop", dir, "info_top"),
            InfoBtm = ChoicePic(ui, $"{root}/canvas:infoBtm", dir, "info_btm"),
            ItemFrame = ChoicePic(ui, $"{root}/canvas:itemIcon", dir, "item_frame"),
        };
        int pictures = 6; // the two cards, the outline, the two bars, the item frame
        foreach (string layer in new[] { "front", "back" })
            data.Clips["flip_" + layer] = FullFrames(ui, $"{root}/choiceBox/eff/flip/appear/{layer}", Path.Combine(dir, "flip_" + layer), ref pictures);
        if (grades)
        {
            foreach ((string grade, int key) in new[] { ("rare", 1), ("epic", 2), ("unique", 3), ("legendary", 4) })
            {
                data.Title[key] = ChoicePic(ui, $"{root}/choiceBox/title/canvas:title_{grade}", dir, $"title_{grade}");
                pictures++;
            }
            foreach ((string grade, int key) in new[] { ("epic", 2), ("unique", 3), ("legendary", 4) })
                foreach (string layer in new[] { "front", "back" })
                    data.Clips[$"rank_{grade}_{layer}"] = FullFrames(ui, $"{root}/choiceBox/eff/rankUp/{grade}/{layer}", Path.Combine(dir, $"rank_{grade}_{layer}"), ref pictures);
        }
        WriteJson(Path.Combine(dir, "fx.json"), data);
        Console.WriteLine($"{dirName} keep/replace screen: {pictures} pictures in {dir}");
        return true;
    }

    // A picture of the screen, saved as it is, with its own size and origin.
    private static PotentialChoicePic ChoicePic(WzRoot ui, string nodePath, string dir, string stem)
    {
        if (!UiPng.TryRead(ui, "UI", nodePath, out var png, out var origin)) throw new InvalidDataException($"no picture at {nodePath}");
        WzNodeUtil.SavePng(png, Path.Combine(dir, stem + ".png"));
        return new PotentialChoicePic { Stem = stem, W = png.Width, H = png.Height, OriginX = origin?.X ?? 0, OriginY = origin?.Y ?? 0 };
    }
}
