namespace MushTown.Shared;

// The items the equipment window draws: the worn gear on the Equipment page
// and the worn cash items on the Outfits page. The slot name picks the box.
public static class EquipSlots
{
    // The window boxes one gear WZ slot fills. Add a row here and its label
    // art; DecoBoxes reuses this table and only adds its own hair/face/skin
    // boxes. The codes are the WZ islot values: "Cp" hat, "Gv" gloves, "Sr"
    // cape, "Si" shield, "Af" face accessory, "Ay" eye accessory, "Ae"
    // earring, "Ri" ring, "Pe" pendant, "Be" belt, "Sh" shoulder, "Me" medal,
    // "Po" pocket, "Ba" badge. "Em" emblem, "Hc" heart and "To" totem are not islots: the
    // id prefix picks them (see SlotPrefixes below). A multi-slot piece (ring, pendant, totem) fills one of its boxes: the piece says which (EquipPiece.SlotBox). "Ma" is a top, "Pn" is
    // pants, "MaPn" is an overall: it shows in Top and locks Bottom.
    private static readonly Dictionary<string, string[]> Boxes = new()
    {
        ["Wp"] = new[] { "weapon" },
        ["Ma"] = new[] { "top" },
        ["MaPn"] = new[] { "top" },
        ["Pn"] = new[] { "bottom" },
        ["So"] = new[] { "shoes" },
        ["Cp"] = new[] { "hat" },
        ["Gv"] = new[] { "gloves" },
        ["Sr"] = new[] { "cape" },
        ["Si"] = new[] { "secondary" },
        ["Af"] = new[] { "face_acc" },
        ["Ay"] = new[] { "eye_acc" },
        ["Ae"] = new[] { "earrings" },
        ["Ri"] = new[] { "ring1", "ring2", "ring3", "ring4" },
        ["Pe"] = new[] { "pendant1", "pendant2" },
        ["Be"] = new[] { "belt" },
        ["Sh"] = new[] { "shoulder" },
        ["Me"] = new[] { "medal" },
        ["Po"] = new[] { "pocket" },
        ["Ba"] = new[] { "badge" },
        ["Em"] = new[] { "emblem" },
        ["Hc"] = new[] { "heart" },
        ["To"] = new[] { "totem1", "totem2", "totem3" },
    };

    // The three boxes of the totem window, in order: a worn totem's SlotBox (1 to 3) names one of them.
    public static IReadOnlyList<string> TotemBoxes => Boxes["To"];

    // The number (1 to 3) of a totem box, 0 for any other box.
    public static int TotemNumber(string box) => BoxNumber("To", box);

    // Table-driven multi-slot helpers (ring1..4, pendant1..2, totem1..3).
    public static IReadOnlyList<string> BoxesOf(string? slot) =>
        slot != null && Boxes.TryGetValue(slot, out var boxes) ? boxes : Array.Empty<string>();

    public static bool IsMultiSlot(string? slot) =>
        slot != null && Boxes.TryGetValue(slot, out var boxes) && boxes.Length > 1;

    public static int BoxCount(string? slot) =>
        slot != null && Boxes.TryGetValue(slot, out var boxes) ? boxes.Length : 0;

    public static int BoxNumber(string? slot, string box) =>
        slot != null && Boxes.TryGetValue(slot, out var boxes) ? Array.IndexOf(boxes, box) + 1 : 0;

    public static (string? Slot, int Number) MultiBoxInfo(string box)
    {
        foreach (var (slot, boxes) in Boxes)
        {
            if (boxes.Length <= 1) continue;
            int idx = Array.IndexOf(boxes, box);
            if (idx >= 0) return (slot, idx + 1);
        }
        return (null, 0);
    }

    // The id prefixes whose items wear another slot than the WZ islot says: the field is shared, so a
    // prefix is the only way to tell them apart (T-20261208115319). "0119" emblems say Si like a shield,
    // "0167" hearts say Tm like an android, "0120" totems say Po like a pocket (T-20261208121122). The prefix is the id's first four digits (id / 10000).
    private static readonly (int Prefix, string Slot)[] SlotPrefixes =
    {
        (119, "Em"),
        (167, "Hc"),
        (120, "To"),
    };

    // A totem by its id alone (no item table needed): the prefix table's answer.
    public static bool IsTotem(int id) => SlotOf(id, "") == "To";

    // The real slot of a worn/bagged piece (prefix first, then WZ item table).
    public static string? SlotOfPiece(EquipPiece piece, IReadOnlyDictionary<int, ItemData> defs) =>
        IsTotem(piece.ItemId) ? "To" : (defs.TryGetValue(piece.ItemId, out var data) ? data.Slot : null);

    // The totems of a freshly dressed kit sit in boxes 1, 2, 3, in the order they are listed (a worn totem must say its box: WornPieces reads it).
    public static void SeatTotems(IEnumerable<EquipPiece> gear)
    {
        int box = 0;
        foreach (var piece in gear.Where(p => IsTotem(p.ItemId))) piece.SlotBox = ++box;
    }

    // Pure view of effective 1-based boxes for one multi-slot group without mutating gear:
    // valid unique SlotBox values keep their slot; zero/out-of-range/duplicate pieces auto-seat into the first free box.
    public static Dictionary<EquipPiece, int> EffectiveMultiBoxes(
        IReadOnlyList<EquipPiece> gear, string slot, IReadOnlyDictionary<int, ItemData> defs)
    {
        var result = new Dictionary<EquipPiece, int>();
        int count = BoxCount(slot);
        if (count <= 1) return result;
        var taken = new HashSet<int>();
        var pending = new List<EquipPiece>();
        foreach (var piece in gear)
        {
            if (SlotOfPiece(piece, defs) != slot) continue;
            if (piece.SlotBox >= 1 && piece.SlotBox <= count && taken.Add(piece.SlotBox))
                result[piece] = piece.SlotBox;
            else
                pending.Add(piece);
        }
        int next = 1;
        foreach (var piece in pending)
        {
            while (next <= count && taken.Contains(next)) next++;
            if (next > count) break; // corrupted save carrying more pieces than boxes: skip cleanly
            taken.Add(next);
            result[piece] = next;
        }
        return result;
    }

    // Repairs invalid (<=0, >count) or duplicate SlotBox values in-place across all multi-slot groups.
    public static void SeatMultiSlots(IReadOnlyList<EquipPiece>? gear, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (gear == null || gear.Count == 0) return;
        foreach (var (slot, boxes) in Boxes)
        {
            if (boxes.Length <= 1) continue;
            var map = EffectiveMultiBoxes(gear, slot, defs);
            foreach (var (piece, box) in map)
                piece.SlotBox = box;
        }
    }

    // The real slot of an equip: the id prefix first, the WZ islot for everything else.
    public static string SlotOf(int id, string islot)
    {
        foreach (var (prefix, slot) in SlotPrefixes)
            if (id / 10_000 == prefix) return slot;
        // WpSi cash weapons (e.g. Universal Transparent Weapon 1702585) occupy only Wp and leave Si visible.
        return islot == "WpSi" ? "Wp" : islot;
    }

    // The one slot table: item validation and the exporter use these keys.
    // Equipment-window display does not hardcode Wp/Ma; attack and nametag
    // logic still have their own special cases.
    public static IReadOnlySet<string> KnownSlots { get; } = new HashSet<string>(Boxes.Keys);

    // A gear item can be dropped on this window box. An overall fills Top
    // only, so it cannot be dropped on Bottom.
    public static bool Accepts(string box, int id, IReadOnlyDictionary<int, ItemData> defs) =>
        defs.TryGetValue(id, out var data)
        && data.Slot != null
        && Boxes.TryGetValue(data.Slot, out var boxes)
        && Array.IndexOf(boxes, box) >= 0;

    // The deco box an item from the bag fills: a coupon goes to its hair or
    // face box, a fashion to the first box of its gear slot. Null when the
    // item fits no deco box.
    public static string? CashBox(int id, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (!defs.TryGetValue(id, out var data)) return null;
        if (data.Cosmetic != 0) return Progression.CouponSlot(id);
        return data.Slot != null && Boxes.TryGetValue(data.Slot, out var boxes) ? boxes[0] : null;
    }

    // The worn gear: every known slot fills its box; an overall fills Top and
    // locks Bottom so no pants can be worn under it.
    public static List<(string Slot, int Id)> Worn(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs) =>
        WornPieces(chara, defs).Select(x => (x.Slot, x.Piece.ItemId)).ToList();

    // The same list with the piece in each box, for the callers that must name the piece (pick it up, take it off).
    // Multi-slot pieces (ring, pendant, totem) are guarded against out-of-range, zero, or duplicate SlotBox values.
    public static List<(string Slot, EquipPiece Piece)> WornPieces(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs)
    {
        var list = new List<(string, EquipPiece)>();
        var gear = chara.Gear;
        if (gear == null || gear.Count == 0) return list;
        SeatMultiSlots(gear, defs);
        var emitted = new Dictionary<string, HashSet<int>>();
        foreach (var piece in gear)
        {
            string? slot = SlotOfPiece(piece, defs);
            if (slot != null && IsMultiSlot(slot))
            {
                var boxes = Boxes[slot];
                if (piece.SlotBox < 1 || piece.SlotBox > boxes.Length) continue;
                if (!emitted.TryGetValue(slot, out var used))
                    emitted[slot] = used = new HashSet<int>();
                if (!used.Add(piece.SlotBox)) continue;
                list.Add((boxes[piece.SlotBox - 1], piece));
                continue;
            }
            var one = new List<(string Slot, int Id)>();
            Add(one, chara, piece.ItemId, defs, cash: false);
            foreach (var (box, _) in one) list.Add((box, piece));
        }
        return list;
    }

    // The worn cash items: the current hair and face coupons fill Hair and
    // Face, a weapon fills Weapon, an overall fills Top and locks Bottom.
    public static List<(string Slot, int Id)> Cash(CharaSlot chara, IReadOnlyDictionary<int, ItemData> defs)
    {
        var list = new List<(string, int)>();
        foreach (int id in chara.CashWorn ?? new List<int>())
            Add(list, chara, id, defs, cash: true);
        return list;
    }

    // An overall leaves the Bottom box unusable: the window draws it red.
    public static bool BottomLocked(List<int>? worn, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (worn == null) return false;
        foreach (int id in worn)
            if (defs.TryGetValue(id, out var data) && data.Slot == "MaPn")
                return true;
        return false;
    }

    private static void Add(List<(string, int)> list, CharaSlot chara, int id, IReadOnlyDictionary<int, ItemData> defs, bool cash)
    {
        if (!defs.TryGetValue(id, out var data)) return; // a save may carry an item this build does not export
        if (cash && data.Cosmetic != 0)
        {
            if (data.Cosmetic == chara.Hair) list.Add(("hair", id));
            else if (data.Cosmetic == chara.Face) list.Add(("face", id));
            else if (id == ItemData.SkinItem(chara.Skin)) list.Add(("skin", id));
            return;
        }
        var slot = data.Slot;
        if (slot == null || !Boxes.TryGetValue(slot, out var boxes)) return;
        list.Add((boxes[0], id));
    }
}
