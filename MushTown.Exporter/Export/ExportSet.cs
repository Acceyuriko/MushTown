using MushTown.Shared;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Equipment sets: Etc.wz SetItemInfo.img/<id> of every set an exported gear
// belongs to (info/setItemID), written to assets/set/<id>.json. The effect
// lines are only displayed; the effect fields stay the WZ names.
public static partial class Export
{
    // The sets the tooltip supports. Another set has other effect fields and
    // Option nodes (the Frost Fiend and Challenger sets), so its pieces keep
    // SetId 0 and show no set pane until it is added here and in SetRules.
    private static readonly int[] SetIds = { 448, 1116, BossAccessorySet, 315, 316, 317, 318, 247, 248, 249, 250, 251, CygnusData.Set26Id, PrincessNoData.SengokuSetId, PinkBeanData.Set119Id }; // 8th Magician, Red Beryl Totem, Boss Accessory, Gollux Cracked/Solid/Reinforced/Superior, Root Abyss 247..251, Cygnus Dragon Tail 26, Sengoku Treasure 473, Chaos Pink Bean 119

    // Boss Accessory Set (the Chaos Zakum face, eye and belt drops). Its parts are not its slots: the pieces of one name are one part
    // (36 item ids make its completeCount of 19 parts), and two parts may share a slot.
    private const int BossAccessorySet = 462;

    // The Character.wz folders that hold equipment (the Eqp.img shelf has the same name).
    private static readonly string[] EquipDirs = { "Accessory", "Cap", "Cape", "Coat", "Glove", "Longcoat", "Pants", "Ring", "Shield", "Shoes", "Totem", "Weapon" };

    // The Eqp.img name shelf of a Character folder: the same name, except the totems, whose names sit on the Accessory shelf (there is no Totem shelf).
    private static string NameShelf(string dir) => dir == "Totem" ? "Accessory" : dir;

    private static string? EquipDir(WzRoot chara, int id) =>
        EquipDirs.FirstOrDefault(d => chara.Find($@"{d}\{id:D8}.img") != null);

    private static bool ExportSets(WzRoot etc, WzRoot item, WzRoot str, WzRoot chara, string outDir)
    {
        foreach (int id in SetIds)
        {
            var node = etc.Find($"SetItemInfo.img/{id}");
            if (node == null)
            {
                Console.WriteLine($"set {id} not found in SetItemInfo.img");
                return false;
            }
            var data = new SetData { Id = id, Name = Str(node, "setItemName") };
            if (data.Name == "")
            {
                Console.WriteLine($"set {id} has no name");
                return false;
            }
            // The parts: the ItemID children in key order, grouped by slot. A totem is never grouped: the three totem slots each take their own piece,
            // so each totem is a part of its own (the client counts a part by item id).
            var ids = node.Nodes["ItemID"];
            if (ids == null)
            {
                Console.WriteLine($"set {id} has no ItemID");
                return false;
            }
            foreach (var child in ids.Nodes.OrderBy(n => int.Parse(n.Text)))
            {
                int itemId = Convert.ToInt32(child.Value);
                string? dir = EquipDir(chara, itemId);
                if (dir == null)
                {
                    Console.WriteLine($"set {id} item {itemId} is in no Character folder of EquipDirs");
                    return false;
                }
                string slot = EquipSlots.SlotOf(itemId, Str(chara.Find($@"{dir}\{itemId:D8}.img\info"), "islot"));
                if (!ItemCategory.Slots.TryGetValue(slot, out string? label))
                {
                    Console.WriteLine($"set {id} item {itemId} has slot '{slot}', which ItemCategory does not name");
                    return false;
                }
                string name = id == BossAccessorySet ? str.Find($@"Eqp.img\Eqp\{NameShelf(dir)}\{itemId}\name")?.GetValueEx<string>("") ?? "" : "";
                var part = id == BossAccessorySet ? data.Parts.FirstOrDefault(p => p.Name == name)
                    : slot == "To" ? null : data.Parts.FirstOrDefault(p => p.Slot == slot);
                if (part == null)
                    data.Parts.Add(part = new SetPart { Slot = slot, Label = label, Name = name });
                part.Ids.Add(itemId);
            }
            foreach (var part in data.Parts)
            {
                if (part.Name != "") continue; // already named (BossAccessorySet)
                if (part.Ids.Count == 1 || (part.Slot != "Wp" && id is >= 247 and <= 251))
                {
                    int itemId = part.Ids[0];
                    part.Name = str.Find($@"Eqp.img\Eqp\{NameShelf(EquipDir(chara, itemId)!)}\{itemId}\name")?.GetValueEx<string>("") ?? "";
                }
                else
                {
                    part.Name = part.Slot == "Wp" ? Str(node.Nodes["Desc"], "weapon") : ""; // the weapon part is the only choose-one part: its name is the WZ Desc line
                }
                if (part.Name == "")
                {
                    Console.WriteLine($"set {id} part {part.Slot} has no name");
                    return false;
                }
            }
            bool sengoku3Of4 = id == PrincessNoData.SengokuSetId && data.Parts.Count == 3 && Int(node, "completeCount") == 4;
            if (data.Parts.Count != Int(node, "completeCount") && !sengoku3Of4)
            {
                Console.WriteLine($"set {id} has {data.Parts.Count} parts but completeCount {Int(node, "completeCount")}");
                return false;
            }
            // The tiers: Effect/<pieces>. Option children point into ItemOption.img.
            var effect = node.Nodes["Effect"];
            if (effect == null)
            {
                Console.WriteLine($"set {id} has no Effect");
                return false;
            }
            foreach (var tierNode in effect.Nodes.OrderBy(n => int.Parse(n.Text)))
            {
                var tier = new SetTier { Count = int.Parse(tierNode.Text) };
                foreach (var field in tierNode.Nodes)
                {
                    if (field.Text == "Option")
                    {
                        foreach (var opt in field.Nodes)
                            if (!AddSetOption(item, id, tier, Int(opt, "option"), Int(opt, "level")))
                                return false;
                        continue;
                    }
                    tier.Effects.Add(new SetEffect { Key = field.Text, Value = Convert.ToInt32(field.Value) });
                }
                if (tier.Count > data.Parts.Count || tier.Effects.Any(e => !SetRules.IsKnown(e.Key)))
                {
                    Console.WriteLine($"set {id} tier {tier.Count} has a piece count or effect field the tooltip does not know: " +
                        string.Join(" ", tier.Effects.Where(e => !SetRules.IsKnown(e.Key)).Select(e => e.Key)));
                    return false;
                }
                data.Tiers.Add(tier);
            }
            WriteJson(Path.Combine(outDir, "set", $"{id}.json"), data);
            Console.WriteLine($"set {id}: {data.Name}, {data.Parts.Count} parts, tiers {string.Join(" ", data.Tiers.Select(t => t.Count))}");
        }
        return true;
    }

    // One potential option of a set tier: ignoreTargetDEF, and incDAMr with boss=1 (boss damage, kept as bdR), are supported
    // (fixedGrade, which sits beside them, is not shown).
    private static bool AddSetOption(WzRoot item, int setId, SetTier tier, int option, int level)
    {
        var lv = item.Find($"ItemOption.img/{option:D6}/level/{level}");
        if (lv == null)
        {
            Console.WriteLine($"set {setId} option {option} level {level} not found in ItemOption.img");
            return false;
        }
        // Cracked/Solid Gollux 4-set Option 10241 (Freeze proc): MobStatusKind.Freeze has no combat implementation yet,
        // so keep it as display-only tooltip text per gollux-rulings-20261226 #9.
        if (option == 10241)
        {
            string fmt = item.Find($"ItemOption.img/{option:D6}/info/string")?.GetValueEx<string>("") ?? "";
            string text = fmt
                .Replace("#prop", Int(lv, "prop").ToString())
                .Replace("#level", Int(lv, "level").ToString());
            if (text == "")
            {
                Console.WriteLine($"set {setId} option {option} has no info/string");
                return false;
            }
            tier.Effects.Add(new SetEffect { Key = "text", Text = $"{text} (not active)" });
            return true;
        }
        bool boss = Int(lv, "boss") == 1;
        foreach (var f in lv.Nodes)
        {
            if (f.Text == "fixedGrade" || (boss && f.Text == "boss")) continue;
            string key = boss && f.Text == "incDAMr" ? "bdR" : f.Text;
            if (key is not ("ignoreTargetDEF" or "bdR" or "incDAMr" or "incAsrR"))
            {
                Console.WriteLine($"set {setId} option {option} has unsupported field {f.Text}");
                return false;
            }
            tier.Effects.Add(new SetEffect { Key = key, Value = Convert.ToInt32(f.Value) });
        }
        return true;
    }
}
