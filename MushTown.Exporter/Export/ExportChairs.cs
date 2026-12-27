using System.Text.RegularExpressions;
using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Exports character "sit" action (all 43 skins) and whitelisted chairs from Export/lists/chairs.json (T-20261227160006).
// CRA chairs omit per-frame delay; DefaultChairDelayMs = 150 ms is [未核实].
public static partial class Export
{
    internal const string SitAction = "sit";
    internal const int DefaultChairDelayMs = 150;
    private static readonly Regex ChairLayerName = new(@"^effect\d*$", RegexOptions.CultureInvariant);

    public static bool RunChairs(string outDir)
    {
        var baseRoot = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var chara = WzRoot.LoadCategory(ExporterPaths.DataDir, "Character");
        var item = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        var str = WzRoot.LoadCategory(ExporterPaths.DataDir, "String");
        var saved = new HashSet<string>();
        return ExportSitAction(baseRoot, chara, outDir)
            && ExportChairs(baseRoot, item, str, outDir, saved);
    }

    private static bool ExportSitAction(WzRoot baseRoot, WzRoot chara, string outDir)
    {
        for (int skin = 0; skin < CharaSlot.SkinCount; skin++)
        {
            if (!ExportCharacter(baseRoot, chara, outDir, SitAction, skin))
                return false;
        }
        return true;
    }

    private static bool ExportChairs(WzRoot baseRoot, WzRoot item, WzRoot str, string outDir, HashSet<string> saved)
    {
        int[] ids = ExportList.Load("chairs");
        foreach (int id in ids)
        {
            if (!ItemData.IsChairId(id))
            {
                Console.WriteLine($"chair {id}: not a 0301xxxx chair id");
                return false;
            }
            string key = id.ToString("D8");
            string path = $"Install/{key[..5]}.img/{key}";
            var node = item.Find(path) ?? item.Find($"Install/{key[..4]}.img/{key}");
            if (node == null)
            {
                Console.WriteLine($"chair {id}: missing node {path}");
                return false;
            }
            var info = node.Nodes["info"];
            if (info == null)
            {
                Console.WriteLine($"chair {id}: missing info node");
                return false;
            }
            string name = str.Find($@"Ins.img\{id}\name")?.GetValueEx<string>("") ?? "";
            string desc = CleanDesc(str.Find($@"Ins.img\{id}\desc")?.GetValueEx<string>("") ?? "", "");
            int iconW = UiPng.Width(item, "Item", $"{path}/info/icon");
            if (name == "" || iconW <= 0)
            {
                Console.WriteLine($"chair {id}: missing name or icon");
                return false;
            }
            string iconRel = $"item/{id}.png";
            if (!UiPng.Save(item, "Item", $"{path}/info/icon", Path.Combine(outDir, iconRel)))
                return false;

            var relVec = info.Nodes["bodyRelMove"]?.Value as Wz_Vector;
            var chair = new ChairData
            {
                ItemId = id,
                BodyRelMoveX = relVec?.X ?? 0,
                BodyRelMoveY = relVec?.Y ?? 0,
                RecoveryHp = Int(info, "recoveryHP", 0),
                RecoveryMp = Int(info, "recoveryMP", 0),
            };

            var layerNodes = node.Nodes
                .Where(n => ChairLayerName.IsMatch(n.Text))
                .OrderBy(n => n.Text == "effect" ? 1 : int.TryParse(n.Text[6..], out int num) ? num : int.MaxValue)
                .ToList();
            if (layerNodes.Count == 0)
            {
                Console.WriteLine($"chair {id}: no effect layers found");
                return false;
            }

            foreach (var layerNode in layerNodes)
            {
                var layer = new ChairLayer
                {
                    Name = layerNode.Text,
                    Z = Int(layerNode, "z", -1),
                };
                var frameNodes = layerNode.Nodes
                    .Where(n => int.TryParse(n.Text, out _))
                    .OrderBy(n => int.Parse(n.Text))
                    .ToList();
                if (frameNodes.Count == 0)
                {
                    Console.WriteLine($"chair {id} {layerNode.Text}: no frames found");
                    return false;
                }
                foreach (var rawFrame in frameNodes)
                {
                    var frameNode = WzNodeUtil.ResolveUol(rawFrame);
                    if (frameNode == null)
                    {
                        Console.WriteLine($"chair {id} {layerNode.Text}/{rawFrame.Text}: dangling uol");
                        return false;
                    }
                    var (png, origin) = WzNodeUtil.ReadCanvas(baseRoot, frameNode);
                    if (png == null || origin == null)
                    {
                        Console.WriteLine($"chair {id} {layerNode.Text}/{rawFrame.Text}: missing canvas or origin");
                        return false;
                    }
                    string relImg = $"chair/{id}/{layerNode.Text}_{rawFrame.Text}.png";
                    if (saved.Add(relImg))
                        WzNodeUtil.SavePng(png, Path.Combine(outDir, relImg));
                    int delay = Int(frameNode, "delay", 0);
                    layer.Frames.Add(new ChairFrame
                    {
                        Image = relImg,
                        Ox = origin.X,
                        Oy = origin.Y,
                        Delay = delay > 0 ? delay : DefaultChairDelayMs,
                    });
                }
                chair.Layers.Add(layer);
            }

            var itemData = new ItemData
            {
                ItemId = id,
                Name = name,
                Desc = desc,
                Price = Int(info, "price", 0),
                Image = iconRel,
                IconW = iconW,
                Chair = true,
            };
            WriteJson(Path.Combine(outDir, "item", $"{id}.json"), itemData);
            WriteJson(Path.Combine(outDir, "chair", $"{id}.json"), chair);
            Console.WriteLine($"chair {id} ({name}): bodyRelMove=({chair.BodyRelMoveX},{chair.BodyRelMoveY}), hp={chair.RecoveryHp}, mp={chair.RecoveryMp}, layers=[{string.Join(", ", chair.Layers.Select(l => $"{l.Name}(z={l.Z},{l.Frames.Count}f)"))}]");
        }
        return true;
    }
}
