using WzComparerR2.WzLib;

namespace MushTown.Exporter;

public static class ExporterPaths
{
    public const string DataDir = @"E:\game\maplestory\appdata\Data";
    public const string OutDir = "assets";
}

// Loads the merged KMST data tree. Base.wz is the container holding all category
// trees (Character/Map/Mob/...). Category .wz files are loaded separately later
// when we need their own content (e.g. equipment images).
public sealed class WzRoot
{
    public Wz_Structure Structure { get; }
    private readonly Wz_Node? _findScope;
    private readonly string? _findCategoryFile;

    private WzRoot(Wz_Structure structure, Wz_Node? findScope = null, string? findCategoryFile = null)
    {
        Structure = structure;
        _findScope = findScope;
        _findCategoryFile = findCategoryFile;
    }

    public static WzRoot LoadBase(string dataDir, bool packs = false)
    {
        var structure = new Wz_Structure();
        structure.LoadKMST1125DataWz(Path.Combine(dataDir, "Base", "Base.wz"));
        // Mob/Skill structure trees are not in the category .wz files; the client keeps
        // them in Data/Packs/*.ms. The official viewer loads them the same way.
        if (packs)
        {
            string dir = Path.Combine(dataDir, "Packs");
            if (!Directory.Exists(dir))
                throw new DirectoryNotFoundException($"{dir} is missing: the Mob and Skill trees live there");
            foreach (string ms in Directory.GetFiles(dir, "*.ms"))
                structure.LoadMsFile(ms);
        }
        return new WzRoot(structure);
    }

    // Loads a category file directly (e.g. Map.wz) - some content lives only there.
    public static WzRoot LoadCategory(string dataDir, string category)
    {
        var structure = new Wz_Structure();
        structure.LoadKMST1125DataWz(Path.Combine(dataDir, category, category + ".wz"));
        return new WzRoot(structure);
    }

    // For find only: some category images are in Packs. Merge just that
    // category's packs in the same order as LoadBase(packs: true).
    internal static WzRoot LoadFindCategory(string dataDir, string category)
    {
        string dir = Path.Combine(dataDir, "Packs");
        if (!Directory.Exists(dir)) return LoadCategory(dataDir, category);

        string prefix = category + "_";
        var packs = Directory.GetFiles(dir, "*.ms").Where(path =>
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && name.Length > prefix.Length && name[prefix.Length..].All(char.IsAsciiDigit);
        }).ToArray();
        if (packs.Length == 0) return LoadCategory(dataDir, category);

        var root = LoadBase(dataDir);
        foreach (string pack in packs) root.Structure.LoadMsFile(pack);
        var scope = root.Structure.WzNode.FindNodeByPath(false, true, category)
            ?? throw new InvalidDataException($"missing {category} in the merged WZ tree");
        return new WzRoot(root.Structure, scope, category + ".wz");
    }

    // Paths may use '/' or '\' as separator.
    public Wz_Node? Find(string path) =>
        Structure.WzNode.FindNodeByPath(true, path.Split('/', '\\'));

    public IEnumerable<Wz_Node> FindAll(string name, bool partial = false) => FindAll(_findScope ?? Structure.WzNode, name, partial);

    internal string FindPath(Wz_Node node)
    {
        string path = node.FullPath;
        if (_findScope == null) return path;

        // Nodes inside an extracted .img have their own relative paths.
        string prefix = _findScope.FullPath + "\\";
        return path.StartsWith(prefix, StringComparison.Ordinal) ? _findCategoryFile + "\\" + path[prefix.Length..] : path;
    }

    // Pre-order search by node name, for trees not wrapped in a WzRoot.
    public static IEnumerable<Wz_Node> FindAll(Wz_Node node, string name, bool partial = false) =>
        Walk(node).Where(n => partial
            ? n.Text.Contains(name, StringComparison.OrdinalIgnoreCase)
            : n.Text == name);

    // Every descendant of node, top-down. Each extracted image is released
    // after its subtree: a full-tree find must not keep every image alive.
    public static IEnumerable<Wz_Node> Walk(Wz_Node node)
    {
        foreach (Wz_Node child in node.Nodes)
        {
            yield return child;
            // the names inside a .img only exist after the image is parsed
            if (child.Value is Wz_Image img)
            {
                img.TryExtract();
                try
                {
                    foreach (Wz_Node sub in Walk(img.Node)) yield return sub;
                }
                finally
                {
                    img.Unextract();
                }
            }
            else
            {
                foreach (Wz_Node sub in Walk(child)) yield return sub;
            }
        }
    }
}
