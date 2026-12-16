using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The pet sets' Buff bar art (T-20261216115107): for each of the three pet sets, its name (Etc.wz SetItemInfo.img/<id>/setItemName)
// and the three hidden set skills of Effect/1..3/activeSkill/0/id (800006.img, one skill for 1, 2 and 3 different pets). Their 32x32
// icons are saved as assets/pet/set/<skill id>.png and the list as assets/pet/set/sets.json.
// Run `panel petset` after pulling this change: the client reads them at start-up for the top right Buff bar.
public static partial class Export
{
    // The sets of the pets the game sells (ItemData.PetSetId): Lil Glowy Butterfly, Lil Time, Lil Flora. The export fails when a pet of the
    // cash shop catalog belongs to another set (or none): a new pet set must be added here before its pets can show a Buff icon.
    private static readonly int[] PetSetIds = { 812, 940, 985 };

    internal static bool ExportPetSets(WzRoot baseRoot, WzRoot skill, WzRoot etc, WzRoot item, string outDir)
    {
        foreach (var pet in ExportList.LoadCashShop().Items.Where(i => i.Group == "Utility" && i.Tab == "Pets"))
        {
            int set = Int(item.Find($"Pet/{pet.Id}.img/info"), "setItemID");
            if (!PetSetIds.Contains(set))
            {
                Console.WriteLine($"pet set: shop pet {pet.Id} is in set {set}, which is not in PetSetIds: add it in ExportPetSets.cs");
                return false;
            }
        }
        var data = new PetSetsData();
        foreach (int id in PetSetIds)
        {
            var node = etc.Find($"SetItemInfo.img/{id}") ?? throw new InvalidDataException($"pet set {id} not found in SetItemInfo.img");
            var entry = new PetSetEntry { Id = id, Name = Str(node, "setItemName") };
            for (int count = 1; count <= 3; count++)
            {
                int skillId = Int(node.Nodes["Effect"]?.Nodes[count.ToString()]?.Nodes["activeSkill"]?.Nodes["0"], "id");
                if (skillId == 0) throw new InvalidDataException($"pet set {id} has no set skill for {count} pets");
                if (!SavePassiveIcon(baseRoot, skill, skillId, Path.Combine(outDir, "pet", "set", $"{skillId}.png"))) return false;
                entry.Skills.Add(skillId);
            }
            data.Sets.Add(entry);
            Console.WriteLine($"pet set {id} {entry.Name}: skills {string.Join(", ", entry.Skills)}");
        }
        WriteJson(Path.Combine(outDir, "pet", "set", "sets.json"), data);
        return true;
    }
}
