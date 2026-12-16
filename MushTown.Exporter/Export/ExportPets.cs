using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

public static partial class Export
{
    // The catalog selects the pets; Item/Pet and Character/PetEquip are their WZ sources, not Item/Cash.
    private static bool ExportPetShopItem(CashShopItem entry, WzRoot item, WzRoot chara, WzRoot str, string outDir)
    {
        bool pet = entry.Tab == "Pets";
        var root = pet ? item : chara;
        string category = pet ? "Item" : "Character";
        string nodePath = pet ? $"Pet/{entry.Id}.img" : $"PetEquip/{entry.Id:D8}.img";
        var node = root.Find(nodePath);
        var info = node?.Nodes["info"];
        string stringPath = pet ? $@"Pet.img\{entry.Id}" : $@"Eqp.img\Eqp\PetEquip\{entry.Id}";
        string name = str.Find(stringPath + @"\name")?.GetValueEx<string>("") ?? "";
        if (node == null || info == null || name == "")
        {
            Console.WriteLine($"cashshop pet item {entry.Id} has no WZ node, info or name");
            return false;
        }
        string iconPath = nodePath + "/info/icon";
        var data = new ItemData
        {
            ItemId = entry.Id,
            Name = name,
            Desc = CleanDesc(str.Find(stringPath + @"\desc")?.GetValueEx<string>("") ?? "", "").Replace("\\r", "").Trim()
                + (pet ? "\nDifferent pets of one set give you Attack and Magic Attack while they are summoned: 1 pet +8, 2 pets +18, 3 pets +36. Other players see your pets. They do not get the Attack bonus."
                    : "\nPet equipment goes on a pet and shows on it, and other players see it. While the pet is summoned it adds its Attack and Magic Attack to you. Only you get the Attack bonus."),
            Image = $"cashitem/{entry.Id}.png",
            IconW = UiPng.Width(root, category, iconPath),
            Cash = Int(info, "cash") != 0,
            Price = entry.Price,
            Atk = Int(info, "incPAD"),
            Mad = Int(info, "incMAD"),
            ReqLevel = Int(info, "reqLevel"),
            PetSetId = Int(info, "setItemID"),
            PetNameTag = Int(info, "nameTag"),
            PetChatBalloon = Int(info, "chatBalloon"),
            PetUpgradeSlots = Int(info, "tuc"),
            PetitEquip = Int(info, "petitEqp") != 0,
            NoPetEquipStatMove = Int(info, "noPetEquipStatMoveItem") != 0,
            PetWonderGrade = Int(info, "wonderGrade"),
            PetSweepForDrop = Int(info, "sweepForDrop") != 0,
            PetPickupItem = Int(info, "pickupItem") != 0,
            PetMultiPet = Int(info, "multiPet") != 0,
            PetAutoBuff = Int(info, "autoBuff") != 0,
            CompatiblePets = pet ? null : node.Nodes.Cast<Wz_Node>()
                .Select(n => int.TryParse(n.Text, out int id) ? id : 0)
                .Where(id => id / 10000 == 500).OrderBy(id => id).ToList(),
        };
        if (!data.Cash || data.IconW <= 0 || (!pet && data.CompatiblePets!.Count == 0))
        {
            Console.WriteLine($"cashshop pet item {entry.Id} has no cash flag, icon or compatible pets");
            return false;
        }
        if (!UiPng.Save(root, category, iconPath, Path.Combine(outDir, data.Image))) return false;
        WriteJson(Path.Combine(outDir, "cashitem", $"{entry.Id}.json"), data);
        return true;
    }
}
