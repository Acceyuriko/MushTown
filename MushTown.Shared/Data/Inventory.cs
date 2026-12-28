namespace MushTown.Shared;

// Bag slots: the dictionaries keep itemId -> count, the order lists keep
// one item id per visible cell. Both stay in step through this class.
// The EQUIP tab is the exception: it has no dictionary and no order list. It is 128 cells of EquipPiece (CharaSlot.GearBag), every copy its own piece
// with its own Uid and enhancement, and it never stacks. The functions below take the item id (SlotId, Count, Add, Remove) so the callers
// that only know the kind keep working; the ones that must name one piece take its Uid (PieceAt, FindBagPiece, AddPiece, RemovePiece).
// CASH keeps its ordinary stacks in CashBag; individual pets and pet equipment share CashOrder with the stacks and are recorded in CashPieces.
// An ETC item that carries its own sell price (Intense Power Crystal) is not in EtcBag: PricedStacks holds one cell for each (item, price), with no
// stack limit (the user's rule, T-20261220213451; WZ slotMax 1 is not followed).
public static class Inventory
{
    public const int Capacity = 128;

    // Item families: pets (500xxxx) and pet equipment (180xxxx) each occupy their own CASH cell.
    public static bool IsCashPiece(int id) => id / 10000 is 500 or 180;

    public static CashPiece? CashPieceAt(CharaSlot chara, int cell) => chara.CashPieces?.FirstOrDefault(p => p.Cell == cell);

    public static CashPiece? FindCashPiece(CharaSlot chara, int uid) => chara.CashPieces?.FirstOrDefault(p => p.Uid == uid);

    // Restore this character's piece after a local drop or a buy-back, without changing its identity.
    public static bool AddCashPiece(CharaSlot chara, CashPiece piece)
    {
        EnsureTab(chara, "cash");
        return PutCashPieceAt(chara, piece, Order(chara, "cash").IndexOf(0));
    }

    // Puts a piece in that exact cell (false: the tab is full or the cell is taken).
    public static bool PutCashPieceAt(CharaSlot chara, CashPiece piece, int cell)
    {
        EnsureTab(chara, "cash");
        var order = Order(chara, "cash");
        if (cell < 0 || cell >= Capacity || order[cell] != 0) return false;
        piece.Cell = cell;
        order[cell] = piece.ItemId;
        (chara.CashPieces ??= new List<CashPiece>()).Add(piece);
        return true;
    }

    // The empty cells a new piece can take.
    public static int FreeCells(CharaSlot chara) => Order(chara, "cash").Count(id => id == 0);

    public static bool RemoveCashPiece(CharaSlot chara, int uid)
    {
        if (chara.CashPieces?.FirstOrDefault(p => p.Uid == uid) is not { } piece) return false;
        chara.CashOrder![piece.Cell] = 0;
        chara.CashPieces.Remove(piece);
        return true;
    }

    public static PricedStack? PricedAt(CharaSlot chara, string tab, int cell) =>
        tab == "etc" ? chara.PricedStacks?.FirstOrDefault(s => s.Cell == cell) : null;

    public static PricedStack? FindPriced(CharaSlot chara, int id, long price) =>
        chara.PricedStacks?.FirstOrDefault(s => s.ItemId == id && s.Price == price);

    // Joins the stack of the same price, else takes the first empty ETC cell. False when the tab has no room.
    public static bool AddPriced(CharaSlot chara, int id, long price, int count)
    {
        if (!CanAdd(chara, "etc", id, count, price)) return false;
        if (FindPriced(chara, id, price) is { } stack)
        {
            stack.Count += count;
            return true;
        }
        var order = Order(chara, "etc");
        int cell = order.IndexOf(0);
        order[cell] = id;
        (chara.PricedStacks ??= new List<PricedStack>()).Add(new PricedStack { Cell = cell, ItemId = id, Price = price, Count = count });
        return true;
    }

    public static bool RemovePriced(CharaSlot chara, int id, long price, int count)
    {
        if (FindPriced(chara, id, price) is not { } stack || stack.Count < count) return false;
        stack.Count -= count;
        if (stack.Count == 0)
        {
            chara.EtcOrder![stack.Cell] = 0;
            chara.PricedStacks!.Remove(stack);
        }
        return true;
    }

    private static readonly string[] Tabs = { "use", "equip", "cash", "dec", "etc", "setup" };

    // Starts a new character's bags and order lists.
    public static void Ensure(CharaSlot chara)
    {
        foreach (string tab in Tabs) EnsureTab(chara, tab);
    }

    // The initial skin, hair and face start worn. The spare hair and face go to DEC.
    public static void GiveCashDefaults(CharaSlot chara)
    {
        chara.CashWorn = new List<int> { ItemData.HairCoupon, ItemData.FaceCoupon, ItemData.SkinItem(chara.Skin) };
        chara.DecBag = new Dictionary<int, int> { [ItemData.HairCouponAlt] = 1, [ItemData.FaceCouponAlt] = 1 };
        chara.Hair = ItemData.DefaultHair;
        chara.Face = ItemData.DefaultFace;
    }

    private static Dictionary<int, int> Bag(CharaSlot chara, string tab) => tab switch
    {
        "use" => chara.Use ??= new Dictionary<int, int>(),
        "equip" => throw new ArgumentException("the equip tab has no bag dictionary (CharaSlot.GearBag)"),
        "cash" => chara.CashBag ??= new Dictionary<int, int>(),
        "dec" => chara.DecBag ??= new Dictionary<int, int>(),
        "etc" => chara.EtcBag ??= new Dictionary<int, int>(),
        "setup" => chara.SetupBag ??= new Dictionary<int, int>(),
        _ => throw new ArgumentOutOfRangeException(nameof(tab)),
    };

    private static List<int> Order(CharaSlot chara, string tab) => tab switch
    {
        "use" => chara.UseOrder ??= new List<int>(),
        "equip" => throw new ArgumentException("the equip tab has no order list (CharaSlot.GearBag)"),
        "cash" => chara.CashOrder ??= new List<int>(),
        "dec" => chara.DecOrder ??= new List<int>(),
        "etc" => chara.EtcOrder ??= new List<int>(),
        "setup" => chara.SetupOrder ??= new List<int>(),
        _ => throw new ArgumentOutOfRangeException(nameof(tab)),
    };

    // The 128 cells of the EQUIP tab (padded on first use).
    private static List<EquipPiece?> Cells(CharaSlot chara)
    {
        var cells = chara.GearBag ??= new List<EquipPiece?>();
        while (cells.Count < Capacity) cells.Add(null);
        return cells;
    }

    // The item id in a cell (0 = empty); in the EQUIP tab the item id of the piece there.
    public static int SlotId(CharaSlot chara, string tab, int cell) =>
        tab == "equip" ? Cells(chara)[cell]?.ItemId ?? 0 : Order(chara, tab)[cell];

    // The piece in a cell of the EQUIP tab (null = empty).
    public static EquipPiece? PieceAt(CharaSlot chara, int cell) => Cells(chara)[cell];

    // The piece with this Uid that is in the EQUIP tab (not the worn ones: CharaSlot.FindPiece looks in both).
    public static EquipPiece? FindBagPiece(CharaSlot chara, int uid) => Cells(chara).FirstOrDefault(p => p?.Uid == uid);

    // How many are in the tab; in the EQUIP tab the pieces of that item id.
    public static int Count(CharaSlot chara, string tab, int id) =>
        tab == "equip" ? Cells(chara).Count(p => p?.ItemId == id)
        : tab == "cash" && IsCashPiece(id) ? chara.CashPieces?.Count(p => p.ItemId == id) ?? 0
        : Bag(chara, tab).GetValueOrDefault(id) + (tab == "etc" ? chara.PricedStacks?.Where(s => s.ItemId == id).Sum(s => s.Count) ?? 0 : 0);

    // How many are in that cell (a priced stack has its own count).
    public static int CountAt(CharaSlot chara, string tab, int cell) =>
        PricedAt(chara, tab, cell)?.Count ?? Count(chara, tab, SlotId(chara, tab, cell));

    // Occupied cells of one tab, for the used/total line.
    public static int Used(CharaSlot chara, string tab) =>
        tab == "equip" ? Cells(chara).Count(p => p != null) : Order(chara, tab).Count(id => id > 0);

    // Puts a piece that already exists (taken off, or worn out of another cell) into the first empty cell. False when the tab is full.
    public static bool AddPiece(CharaSlot chara, EquipPiece piece)
    {
        var cells = Cells(chara);
        int empty = cells.IndexOf(null);
        if (empty < 0) return false;
        cells[empty] = piece;
        MedalCollection.RecordById(chara, piece.ItemId);
        return true;
    }

    // Puts a piece that already exists into that exact EQUIP cell. False when the cell is out of range or taken.
    public static bool PutPieceAt(CharaSlot chara, EquipPiece piece, int cell)
    {
        var cells = Cells(chara);
        if (cell < 0 || cell >= Capacity || cells[cell] != null) return false;
        cells[cell] = piece;
        MedalCollection.RecordById(chara, piece.ItemId);
        return true;
    }

    // Takes this piece out of its cell. False when no cell holds it.
    public static bool RemovePiece(CharaSlot chara, int uid)
    {
        var cells = Cells(chara);
        int cell = cells.FindIndex(p => p?.Uid == uid);
        if (cell < 0) return false;
        cells[cell] = null;
        return true;
    }

    // Adds a count to one bag. CASH pets and pet equipment each take a cell. False when the tab has no room; a stackable
    // item already in the bag takes no new cell.
    // In the EQUIP tab this makes count new pieces of that item (CharaSlot.NewPiece), each in its own cell; with the item defs
    // and a random they carry the default potential and flame (EquipDefaults), like every other new piece.
    public static bool Add(CharaSlot chara, string tab, int id, int count, IReadOnlyDictionary<int, ItemData>? items = null, Random? rng = null)
    {
        if (tab == "equip")
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(rng);
            if (Used(chara, tab) + count > Capacity) return false;
            for (int n = 0; n < count; n++) AddPiece(chara, chara.NewPiece(id, items, rng));
            return true;
        }
        EnsureTab(chara, tab);
        if (tab == "cash" && IsCashPiece(id))
        {
            if (Used(chara, tab) + count > Capacity) return false;
            var pieces = chara.CashPieces ??= new List<CashPiece>();
            var cashOrder = Order(chara, tab);
            for (int n = 0; n < count; n++)
            {
                int cell = cashOrder.IndexOf(0);
                cashOrder[cell] = id;
                pieces.Add(new CashPiece { Uid = chara.NextCashUid++, ItemId = id, Cell = cell });
            }
            return true;
        }
        var bag = Bag(chara, tab);
        int cells = bag.GetValueOrDefault(id) > 0 ? 0 : 1;
        if (Used(chara, tab) + cells > Capacity) return false;
        bag[id] = bag.GetValueOrDefault(id) + count;
        var order = Order(chara, tab);
        if (cells > 0) order[order.IndexOf(0)] = id;
        return true;
    }

    // A picked-up ground drop goes into the bag: the piece it carries goes back as it was (same Uid, same enhancement); a piece that came over the wire has
    // Uid 0 (a Uid means something inside one character only): this character makes it a piece of its own with the same enhancement, so no default roll is
    // made for it (the sender's record would overwrite the roll at once). A drop that carries no piece (a monster drop) is made new, with the default
    // potential and flame when the defs are at hand. False when the tab has no room.
    // price above 0 is the sell price the drop carries (AddPriced).
    public static bool TakeIn(CharaSlot chara, string tab, int id, int count, EquipPiece? piece, IReadOnlyDictionary<int, ItemData>? items = null, Random? rng = null, long price = 0)
    {
        if (price > 0) return AddPriced(chara, id, price, count);
        if (piece == null) return Add(chara, tab, id, count, items, rng);
        if (piece.Uid != 0) return AddPiece(chara, piece);
        if (!CanAdd(chara, tab, id, 1)) return false;
        var own = chara.NewPlainPiece(id); // no defaults here: the next line writes the sender's record over them
        own.Enhance = piece.Enhance; // the taker keeps the record the sender had, a plain piece stays plain
        return AddPiece(chara, own);
    }

    // Checks room before a caller charges money or takes a drop.
    public static bool CanAdd(CharaSlot chara, string tab, int id, int count, long price = 0)
    {
        if (tab == "equip") return Used(chara, tab) + count <= Capacity;
        EnsureTab(chara, tab);
        int cells = price > 0 ? FindPriced(chara, id, price) != null ? 0 : 1
            : tab == "cash" && IsCashPiece(id) ? count : Bag(chara, tab).GetValueOrDefault(id) > 0 ? 0 : 1;
        return Used(chara, tab) + cells <= Capacity;
    }

    // Checks a whole reward list in one pass: distinct new stack ids need one
    // cell each, equipment copies need one cell each.
    public static bool CanAddAll(CharaSlot chara, string tab, IReadOnlyList<(int Id, int Count)> items)
    {
        if (tab == "equip") return Used(chara, tab) + items.Sum(i => i.Count) <= Capacity;
        EnsureTab(chara, tab);
        var bag = Bag(chara, tab);
        int pieces = tab == "cash" ? items.Where(i => IsCashPiece(i.Id)).Sum(i => i.Count) : 0;
        int cells = pieces + items.Where(i => !(tab == "cash" && IsCashPiece(i.Id)) && bag.GetValueOrDefault(i.Id) <= 0).Select(i => i.Id).Distinct().Count();
        return Used(chara, tab) + cells <= Capacity;
    }

    // Empty target moves, same id joins, different id swaps the two cells.
    // Equipment never joins: two pieces of one item are two pieces, so they swap like any two.
    public static bool Move(CharaSlot chara, string tab, int from, int to)
    {
        if (from == to) return false;
        if (tab == "equip")
        {
            var cells = Cells(chara);
            if (cells[from] == null) return false;
            (cells[from], cells[to]) = (cells[to], cells[from]);
            return true;
        }
        var order = Order(chara, tab);
        if (tab == "cash")
        {
            var fromPiece = CashPieceAt(chara, from);
            var toPiece = CashPieceAt(chara, to);
            if (fromPiece != null || toPiece != null)
            {
                if (order[from] == 0) return false;
                (order[from], order[to]) = (order[to], order[from]);
                if (fromPiece != null) fromPiece.Cell = to;
                if (toPiece != null) toPiece.Cell = from;
                return true;
            }
        }
        if (tab == "etc")
        {
            var fromStack = PricedAt(chara, tab, from);
            var toStack = PricedAt(chara, tab, to);
            if (fromStack != null || toStack != null)
            {
                if (order[from] == 0) return false;
                (order[from], order[to]) = (order[to], order[from]);
                if (fromStack != null) fromStack.Cell = to;
                if (toStack != null) toStack.Cell = from;
                return true;
            }
        }
        int fromId = order[from];
        int toId = order[to];
        if (fromId == 0) return false;
        if (toId == 0)
        {
            order[to] = fromId;
            order[from] = 0;
        }
        else if (toId == fromId)
        {
            order[from] = 0;
        }
        else
        {
            order[from] = toId;
            order[to] = fromId;
        }
        return true;
    }

    // Sort the current tab by type, then item id, from the first cell.
    // A stackable item fills one cell; every equipment or CASH piece fills its own (the same item by Uid).
    public static void Sort(CharaSlot chara, string tab, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (tab == "equip")
        {
            var cells = Cells(chara);
            var pieces = cells.Where(p => p != null).OrderBy(p => TypeRank(defs, p!.ItemId)).ThenBy(p => p!.ItemId).ThenBy(p => p!.Uid).ToList();
            for (int i = 0; i < Capacity; i++) cells[i] = i < pieces.Count ? pieces[i] : null;
            return;
        }
        EnsureTab(chara, tab);
        var bag = Bag(chara, tab);
        var order = Order(chara, tab);
        if (tab == "cash")
        {
            var entries = bag.Keys.Select(id => (Id: id, Piece: (CashPiece?)null))
                .Concat((chara.CashPieces ?? new List<CashPiece>()).Select(p => (Id: p.ItemId, Piece: (CashPiece?)p)))
                .OrderBy(e => TypeRank(defs, e.Id)).ThenBy(e => e.Id).ThenBy(e => e.Piece?.Uid ?? 0).ToList();
            for (int i = 0; i < Capacity; i++)
            {
                order[i] = i < entries.Count ? entries[i].Id : 0;
                if (i < entries.Count && entries[i].Piece is { } piece) piece.Cell = i;
            }
            return;
        }
        if (tab == "etc")
        {
            var entries = bag.Keys.Select(id => (Id: id, Stack: (PricedStack?)null))
                .Concat((chara.PricedStacks ?? new List<PricedStack>()).Select(s => (Id: s.ItemId, Stack: (PricedStack?)s)))
                .OrderBy(e => TypeRank(defs, e.Id)).ThenBy(e => e.Id).ThenBy(e => e.Stack?.Price ?? 0).ToList();
            for (int i = 0; i < Capacity; i++)
            {
                order[i] = i < entries.Count ? entries[i].Id : 0;
                if (i < entries.Count && entries[i].Stack is { } stack) stack.Cell = i;
            }
            return;
        }
        var ids = new List<int>();
        foreach (int id in bag.Keys)
            if (ids.Count < Capacity) ids.Add(id);
        ids.Sort((a, b) =>
        {
            int ta = TypeRank(defs, a);
            int tb = TypeRank(defs, b);
            return ta != tb ? ta.CompareTo(tb) : a.CompareTo(b);
        });
        for (int i = 0; i < Capacity; i++) order[i] = i < ids.Count ? ids[i] : 0;
    }

    // Remove a count from one bag; a stackable cell goes at zero. CASH pieces can also be removed by Uid. The EQUIP tab takes a piece by Uid (RemovePiece).
    public static bool Remove(CharaSlot chara, string tab, int id, int count)
    {
        if (tab == "equip") throw new ArgumentException("the equip tab removes one piece by its Uid (RemovePiece)");
        EnsureTab(chara, tab);
        if (tab == "cash" && IsCashPiece(id))
        {
            var pieces = chara.CashPieces?.Where(p => p.ItemId == id).Take(count).ToArray() ?? Array.Empty<CashPiece>();
            if (pieces.Length < count) return false;
            foreach (var piece in pieces) RemoveCashPiece(chara, piece.Uid);
            return true;
        }
        var bag = Bag(chara, tab);
        if (!bag.TryGetValue(id, out int have) || have < count) return false;
        if (have == count) bag.Remove(id);
        else bag[id] = have - count;
        var order = Order(chara, tab);
        if (!bag.ContainsKey(id))
        {
            for (int i = 0; i < order.Count; i++)
                if (order[i] == id) order[i] = 0;
        }
        return true;
    }

    private static int TypeRank(IReadOnlyDictionary<int, ItemData> defs, int id)
    {
        if (!defs.TryGetValue(id, out var data)) return 0;
        return data.Slot switch
        {
            "Wp" => 0,
            "Ma" => 1,
            _ => 2,
        };
    }

    // Pad the order to 128 cells and give every bag item its cell. A tab
    // that already has the cells keeps them.
    private static void EnsureTab(CharaSlot chara, string tab)
    {
        if (tab == "equip") { Cells(chara); return; }
        var order = Order(chara, tab);
        var bag = Bag(chara, tab);
        while (order.Count < Capacity) order.Add(0);
        if (order.Count > Capacity) order.RemoveRange(Capacity, order.Count - Capacity);
        for (int i = 0; i < order.Count; i++)
        {
            if (tab == "cash" && CashPieceAt(chara, i) is { } piece) order[i] = piece.ItemId;
            else if (PricedAt(chara, tab, i) is { } stack) order[i] = stack.ItemId;
            else if (order[i] > 0 && bag.GetValueOrDefault(order[i]) <= 0) order[i] = 0;
        }
        foreach (var (id, count) in bag)
        {
            if (count <= 0 || order.Contains(id)) continue;
            int empty = order.IndexOf(0);
            if (empty >= 0) order[empty] = id;
        }
    }

}

// One ETC cell of an item that carries its own sell price (Inventory.AddPriced).
public sealed class PricedStack
{
    public int Cell { get; set; }
    public int ItemId { get; set; }
    public long Price { get; set; }
    public int Count { get; set; }
}
