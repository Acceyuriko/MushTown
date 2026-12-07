using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The full-screen result show of a high-star attempt: Enchant.img/fullScreen_starForce (wait, success, destroy: a background disc, the bottom info bar and
// the 1368x768 screen effects) to assets/ui/enchfull/ with its fx.json (MushTown.Shared/Data/EnhanceFullData.cs). The effect frames are cut to the box that
// holds their pixels (the origin moves with the cut; a frame with no pixel is written Blank, so its time still counts): about 250 full-screen pictures would
// otherwise be 1 GB of textures. The three post-process shaders (blurX, blurY, the full-screen gradient) are not exported as shaders: only the gradient's
// alpha (its two colours are the same, B2000000) goes to fx.json, the client draws it as a black layer and does no blur.
// The destroy bars the WZ bakes name the star of a kept trace (12, 15, 17, 19, 20), which this game never has (a destroyed piece is gone), so no baked destroy
// bar is used: destroy_info_blank.png is the baked bar of 20 with its text rows filled in from the rows above and below, and the client draws the words on it.
public static partial class Export
{
    private static bool ExportEnchantFull(WzRoot ui, string outDir)
    {
        const string root = "Enchant.img/fullScreen_starForce";
        string dir = Path.Combine(outDir, "ui", "enchfull");
        Directory.CreateDirectory(dir);
        var top = UiPng.Node(ui, root);
        if (top == null) { Console.WriteLine($"node not found: {root}"); return false; }
        var icon = top.Nodes["iconRaw"]?.Value as Wz_Vector;
        string color = (string)top.Nodes["postprocess:gradient"]!.Nodes["shader"]!.Nodes["constant"]!.Nodes["begin_color"]!.Value!;
        var data = new EnhanceFullData
        {
            IconX = icon?.X ?? 0,
            IconY = icon?.Y ?? 0,
            IconScale = Int(top, "iconScale", 1),
            GradientAlpha = Convert.ToInt32(color[..2], 16),
        };
        int pictures = 0;
        foreach (string name in new[] { EnhanceFullData.Wait, EnhanceFullData.Success, EnhanceFullData.Destroy })
        {
            var set = new EnhanceFullSet { Background = FullPic(ui, $"{root}/{name}/backgrnd", dir, $"{name}_bg") };
            pictures++;
            var info = UiPng.Node(ui, $"{root}/{name}/infoBtm")!;
            var numbered = info.Nodes.Where(n => int.TryParse(n.Text, out _)).ToList();
            if (numbered.Count == 0) set.Info[0] = FullPic(ui, $"{root}/{name}/infoBtm", dir, $"{name}_info_0");
            foreach (var n in numbered) set.Info[int.Parse(n.Text)] = FullPic(ui, $"{root}/{name}/infoBtm/{n.Text}", dir, $"{name}_info_{n.Text}");
            pictures += Math.Max(1, numbered.Count);
            foreach (var stage in UiPng.Node(ui, $"{root}/{name}/screenEff")!.Nodes)
                foreach (var layer in stage.Nodes)
                    set.Clips[$"{stage.Text}_{layer.Text}"] = FullFrames(ui, $"{root}/{name}/screenEff/{stage.Text}/{layer.Text}", Path.Combine(dir, $"{name}_{stage.Text}_{layer.Text}"), ref pictures);
            if (name == EnhanceFullData.Destroy)
            {
                set.InfoBlank = BlankBar(ui, $"{root}/destroy/infoBtm/20", dir);
                pictures++;
            }
            data.Set[name] = set;
        }
        WriteJson(Path.Combine(dir, "fx.json"), data);
        Console.WriteLine($"enchant full-screen show: {pictures} pictures in {dir}");
        return true;
    }

    // A picture saved as it is.
    private static EnhanceFullPic FullPic(WzRoot ui, string nodePath, string dir, string stem)
    {
        if (!UiPng.TryRead(ui, "UI", nodePath, out var png, out var origin)) throw new InvalidDataException($"no picture at {nodePath}");
        WzNodeUtil.SavePng(png, Path.Combine(dir, stem + ".png"));
        return new EnhanceFullPic { Stem = stem, OriginX = origin?.X ?? 0, OriginY = origin?.Y ?? 0 };
    }

    // The numbered frames of one screen-effect layer, each cut to its pixels.
    private static List<EnhanceFxFrame> FullFrames(WzRoot ui, string nodePath, string stemPath, ref int pictures)
    {
        var frames = new List<EnhanceFxFrame>();
        var layer = UiPng.Node(ui, nodePath)!;
        foreach (var node in layer.Nodes.Where(n => int.TryParse(n.Text, out _)).OrderBy(n => int.Parse(n.Text)))
        {
            var frame = new EnhanceFxFrame { DelayMs = Int(node, "delay", 60) };
            if (!UiPng.TryRead(ui, "UI", $"{nodePath}/{node.Text}", out var png, out var origin)) throw new InvalidDataException($"no picture at {nodePath}/{node.Text}");
            using var bitmap = png.ExtractPng();
            var box = PixelBox(bitmap);
            if (box.IsEmpty) frame.Blank = true;
            else
            {
                using var cut = bitmap.Clone(box, PixelFormat.Format32bppArgb);
                cut.Save($"{stemPath}_{node.Text}.png", ImageFormat.Png);
                frame.OriginX = (origin?.X ?? 0) - box.X;
                frame.OriginY = (origin?.Y ?? 0) - box.Y;
                pictures++;
            }
            frames.Add(frame);
        }
        return frames;
    }

    // The smallest box that holds every pixel with alpha (empty when there is none).
    private static Rectangle PixelBox(Bitmap bitmap)
    {
        int w = bitmap.Width, h = bitmap.Height;
        var bits = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var bytes = new byte[bits.Stride * h];
        Marshal.Copy(bits.Scan0, bytes, 0, bytes.Length);
        bitmap.UnlockBits(bits);
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (bytes[y * bits.Stride + x * 4 + 3] != 0)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    maxY = y;
                }
        return maxX < 0 ? Rectangle.Empty : new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    // The text rows (BlankFrom..BlankTo of the 40 rows, glow included) of the baked bar, each column drawn again as a straight blend of the row above
    // them and the row below them, alpha too.
    private const int BlankFrom = 8, BlankTo = 32;

    private static EnhanceFullPic BlankBar(WzRoot ui, string nodePath, string dir)
    {
        if (!UiPng.TryRead(ui, "UI", nodePath, out var png, out var origin)) throw new InvalidDataException($"no picture at {nodePath}");
        using var bitmap = png.ExtractPng();
        for (int x = 0; x < bitmap.Width; x++)
        {
            var above = bitmap.GetPixel(x, BlankFrom - 1);
            var below = bitmap.GetPixel(x, BlankTo + 1);
            for (int y = BlankFrom; y <= BlankTo; y++)
            {
                double t = (y - (BlankFrom - 1)) / (double)(BlankTo + 1 - (BlankFrom - 1));
                int Mix(int a, int b) => (int)Math.Round(a + (b - a) * t);
                bitmap.SetPixel(x, y, Color.FromArgb(Mix(above.A, below.A), Mix(above.R, below.R), Mix(above.G, below.G), Mix(above.B, below.B)));
            }
        }
        bitmap.Save(Path.Combine(dir, "destroy_info_blank.png"), ImageFormat.Png);
        return new EnhanceFullPic { Stem = "destroy_info_blank", OriginX = origin?.X ?? 0, OriginY = origin?.Y ?? 0 };
    }
}
