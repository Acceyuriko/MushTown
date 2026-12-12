using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

public static partial class Export
{
    private static readonly (int Pet, int Equip)[] PetArtPairs =
    [
        (5002197, 1802771), (5002198, 1802771), (5002199, 1802772),
        (5002561, 1802969), (5002562, 1802970), (5002563, 1802971),
        (5002665, 1803035), (5002666, 1803035), (5002667, 1803035),
    ];
    private static readonly string[] PetArtActions = ["stand0", "stand1", "move", "jump", "hang"];

    public static bool RunPetArt(string outDir) => ExportPetArt(
        WzRoot.LoadCategory(ExporterPaths.DataDir, "Item"),
        WzRoot.LoadCategory(ExporterPaths.DataDir, "Character"), outDir);

    public static bool ExportPetArt(WzRoot item, WzRoot character, string outDir)
    {
        foreach (var (pet, equip) in PetArtPairs)
        {
            if (!ExportPetArtItem(item, "Item", pet, 0, outDir)
                || !ExportPetArtItem(character, "Character", pet, equip, outDir)
                || !ExportPetArtItem(character, "Character", pet, 1802653, outDir)) return false;
        }
        return true;
    }

    private static bool ExportPetArtItem(WzRoot root, string category, int pet, int equip, string outDir)
    {
        string nodePath = equip == 0 ? $"Pet/{pet}.img" : $"PetEquip/{equip:D8}.img/{pet}";
        string directory = equip == 0 ? $"pet/{pet}" : $"pet/equip/{equip}/{pet}";
        var data = new PetArt { PetId = pet, EquipId = equip };
        foreach (string action in PetArtActions)
        {
            var node = WzNodeUtil.ResolveUol(root.Find($"{nodePath}/{action}"));
            if (node == null) { Console.WriteLine($"missing {nodePath}/{action}"); return false; }
            var frames = node.Nodes.Cast<Wz_Node>().Where(n => int.TryParse(n.Text, out _))
                .OrderBy(n => int.Parse(n.Text)).ToArray();
            if (frames.Length == 0) { Console.WriteLine($"no frames in {nodePath}/{action}"); return false; }
            var output = new List<PetArtFrame>();
            foreach (var frame in frames)
            {
                var source = WzNodeUtil.ResolveUol(frame)!;
                if (!UiPng.TryRead(root, category, source, out var png, out var origin) || origin == null)
                {
                    Console.WriteLine($"missing png or origin at {nodePath}/{action}/{frame.Text}");
                    return false;
                }
                string image = $"{directory}/{action}/{frame.Text}.png";
                WzNodeUtil.SavePng(png, Path.Combine(outDir, image));
                output.Add(new PetArtFrame
                {
                    Image = image,
                    OriginX = origin.X,
                    OriginY = origin.Y,
                    Delay = source.Nodes["delay"]?.GetValueEx<int>(0)
                });
            }
            data.Actions.Add(action, output);
        }
        WriteJson(Path.Combine(outDir, directory, "art.json"), data);
        return true;
    }
}
