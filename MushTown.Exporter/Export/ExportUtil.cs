using System.Text.Json;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Shared export helpers: json writes, png dedupe, WZ value readers.
public static partial class Export
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    // ---------- helpers ----------

    private static void SaveOnce(Wz_Png png, string filePath, HashSet<string> saved)
    {
        if (!saved.Add(filePath)) return;
        WzNodeUtil.SavePng(png, filePath);
    }

    private static void WriteJson(string path, object data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(data, JsonOpts));
    }

    private static int Int(Wz_Node? node, string name, int defaultValue = 0) =>
        node?.Nodes[name]?.GetValueEx<int>(defaultValue) ?? defaultValue;

    private static long Long(Wz_Node? node, string name, long defaultValue = 0)
    {
        var child = node?.Nodes[name];
        if (child?.Value == null) return defaultValue;
        return child.Value switch
        {
            long l => l,
            int i => i,
            short s => s,
            byte b => b,
            string str when long.TryParse(str, out long parsed) => parsed,
            _ => child.GetValueEx<long>(defaultValue),
        };
    }

    private static bool Flag(Wz_Node? node, string name)
    {
        var child = node?.Nodes[name];
        if (child?.Value == null) return false;
        return child.Value switch
        {
            bool b => b,
            string s => s.Length > 0 && s != "0",
            _ => Long(node, name, 0) != 0,
        };
    }

    private static Wz_Vector? Vec(Wz_Node? node, string name) =>
        node?.Nodes[name]?.Value as Wz_Vector;

    // The WZ price of an info node: null when it has no price node (nothing was read: not a price of 0), 0 when it says 0 (a free piece).
    public static long? PriceOf(Wz_Node? info) =>
        info?.Nodes["price"] is { } node ? node.GetValueEx<int>(0) : null;

    // The export fails when the info node has no price node (not a price of 0), unless the piece is cash gear (priced by the cash shop
    // catalog) or its row says it has no price node on purpose (noPriceNode).
    public static bool PriceMissing(long? price, bool cash, bool noPriceNode) => price == null && !cash && !noPriceNode;

    private static string Str(Wz_Node? node, string name) =>
        node?.Nodes[name]?.GetValueEx<string>("") ?? "";
}
