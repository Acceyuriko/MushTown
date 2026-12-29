namespace MushTown.Shared;

// Leveling and vitals: pure math shared by the client (EXP bar, potions) and
// the server (damage judging). The attack panel lives in DamageChain.
// Auto stat points on level-up: 5 AP a level, all on the main stat of the character's job (.dsh/research/auto-ap-formula.md).
public static class Progression
{
    // CLI/no-save placeholder attack. There is no character or equipment
    // behind this value; 32 is unrelated to any item. Real characters use
    // their worn weapon.
    public const int WeaponAtk = 32;

    // The top level (the official cap). At 300 no EXP is taken (ApplyExp), so its Exp is always 0 and the bar never fills.
    public const int MaxLevel = 300;

    // EXP to climb from this level to the next. From level 200 to 299 it is the official table: MapleStory Wiki,
    // Experience/Leveling Tables (the column "EXP to Next Level"), https://maplestorywiki.net/w/Experience/Leveling_Tables,
    // revision oldid=547329 (last edit 2026-09-11), fetched through the wiki API on 2026-12-01 and copied row by row;
    // the page lists levels 1..300 and "N/A" for level 300. WZ has no EXP table (.dsh/research/drop-tables.md 2.1 has
    // 200..240 of the same numbers). The wiki also has levels 1..199, but the project keeps its own old linear curve
    // there (a no-save or test character at a low level; every real character starts at 200).
    public static long ExpNext(int level) => level switch
    {
        < 200 => 20L * level + 15,
        < MaxLevel => ExpTable200[level - 200],
        _ => long.MaxValue,
    };

    private static readonly long[] ExpTable200 =
    {
        2_207_026_470L, 2_471_869_646L, 2_768_494_003L, 3_100_713_283L, 3_472_798_876L,
        3_889_534_741L, 4_356_278_909L, 4_879_032_378L, 5_464_516_263L, 6_120_258_214L,
        7_344_309_856L, 8_152_183_940L, 9_048_924_173L, 10_044_305_832L, 11_149_179_473L,
        13_379_015_367L, 14_583_126_750L, 15_895_608_157L, 17_326_212_891L, 18_885_572_051L,
        22_662_686_461L, 24_249_074_513L, 25_946_509_728L, 27_762_765_408L, 29_706_158_986L,
        35_647_390_783L, 38_142_708_137L, 40_812_697_706L, 43_669_586_545L, 46_726_457_603L,
        56_071_749_123L, 57_753_901_596L, 59_486_518_643L, 61_271_114_202L, 63_109_247_628L,
        75_731_097_153L, 78_003_030_067L, 80_343_120_969L, 82_753_414_598L, 85_236_017_035L,
        102_283_220_442L, 105_351_717_055L, 108_512_268_566L, 111_767_636_622L, 115_120_665_720L,
        138_144_798_864L, 142_289_142_829L, 146_557_817_113L, 150_954_551_626L, 155_483_188_174L,
        186_579_825_808L, 192_177_220_582L, 197_942_537_199L, 203_880_813_314L, 209_997_237_713L,
        216_297_154_844L, 222_786_069_489L, 229_469_651_573L, 236_353_741_120L, 243_444_353_353L,
        1_731_919_984_062L, 1_749_239_183_902L, 1_766_731_575_741L, 1_784_398_891_498L, 1_802_242_880_412L,
        2_342_915_744_535L, 2_366_344_901_980L, 2_390_008_350_999L, 2_413_908_434_508L, 2_438_047_518_853L,
        5_412_465_491_853L, 5_466_590_146_771L, 5_521_256_048_238L, 5_576_468_608_720L, 5_632_233_294_807L,
        11_377_111_255_510L, 12_514_822_381_061L, 13_766_304_619_167L, 15_142_935_081_083L, 16_657_228_589_191L,
        33_647_601_750_165L, 37_012_361_925_181L, 40_713_598_117_699L, 44_784_957_929_468L, 49_263_453_722_414L,
        99_512_176_519_276L, 109_463_394_171_203L, 120_409_733_588_323L, 132_450_706_947_155L, 145_695_777_641_870L,
        294_305_470_836_577L, 323_736_017_920_234L, 356_109_619_712_257L, 391_720_581_683_483L, 430_892_639_851_831L,
        870_403_132_500_699L, 957_443_445_750_769L, 1_053_187_790_325_845L, 1_158_506_569_358_425L, 1_737_759_854_037_637L,
    };

    // AP a character gets on every level-up (the official rule; the 5 x level part of StartAp).
    public const int ApPerLevel = 5;

    // A new character starts at level 200 with every AP spent on the class's main stat.
    // Total AP follows the v271 4th-job formula 14 + 5 per level (.dsh/research/character-baseline.md).
    public const int StartLevel = 200;
    public const int StartAp = 14 + ApPerLevel * StartLevel;

    public static void GiveStartAp(CharaSlot chara, StatKey main) => AddStat(chara, main, StartAp);

    // The base value of a main stat of a character (the level-up message).
    public static long StatValue(CharaSlot chara, StatKey stat) => stat switch
    {
        StatKey.STR => chara.Str,
        StatKey.DEX => chara.Dex,
        StatKey.INT => chara.Int,
        StatKey.LUK => chara.Luk,
        _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "not a main stat"),
    };

    // The one place that puts AP on a stat (the start AP and the level-up AP).
    private static void AddStat(CharaSlot chara, StatKey stat, int points)
    {
        switch (stat)
        {
            case StatKey.STR: chara.Str += points; break;
            case StatKey.DEX: chara.Dex += points; break;
            case StatKey.INT: chara.Int += points; break;
            case StatKey.LUK: chara.Luk += points; break;
        }
    }

    // A new character is born with full pools. The real max (with passives) lives in the game's stat
    // snapshot, so the save holds this "full" value and the first frame in the game clamps it down.
    public const long FullPool = long.MaxValue;

    // Pools never exceed the max (a skill expiring or a new character's FullPool shrinks them; never heals).
    public static void ClampPools(CharaSlot chara, long maxHp, long maxMp)
    {
        chara.Hp = Math.Min(chara.Hp, maxHp);
        chara.Mp = Math.Min(chara.Mp, maxMp);
    }

    // Infinity's recovery: pct percent of each pool's max, added and capped (the 5 s clock lives in Fighter, the Client pays).
    public static void RestorePercent(CharaSlot chara, long maxHp, long maxMp, int pct)
    {
        chara.Hp = Math.Min(chara.Hp + maxHp * pct / 100, maxHp);
        chara.Mp = Math.Min(chara.Mp + maxMp * pct / 100, maxMp);
    }

    // The base vitals of a job grow per level (the numbers are on the JobProfile); a level-up refills both
    // pools (official does too). A job without a row of its own gets the defaults of JobProfile.
    public static long MaxHp(int level, int jobId = StatTables.FirePoisonMage)
    {
        var job = StatTables.Job(jobId);
        return 50 + job.HpPerLevel * (level - 1L) + job.HpBonus;
    }

    public static long MaxMp(int level, int jobId = StatTables.FirePoisonMage)
    {
        var job = StatTables.Job(jobId);
        return 5 + job.MpPerLevel * (level - 1L) + job.MpBonus;
    }

    // Combat stats the client sends the server (Build message) so damage is
    // judged on the real attacker. Beginner is the default for clients that
    // never sent one (CLI sessions). DmgPct/CritPct fold every
    // skill source client-side (passives and buffs).
    public static readonly Build Beginner = new(4, 4, WeaponAtk, 0, 0);

    // Adds EXP, levels up while the bar is full. Each level: ApPerLevel auto stat points on the main stat of the
    // character's job (a job with no job table row throws), pools refilled to the maxes supplied
    // by the caller. Returns levels gained (0 when the bar is not full yet).
    public static int ApplyExp(CharaSlot chara, long exp, long maxHp, long maxMp)
    {
        if (chara.Level >= MaxLevel) return 0; // the top level takes no EXP: its Exp stays 0
        chara.Exp += exp;
        int ups = 0;
        while (chara.Exp >= ExpNext(chara.Level))
        {
            var main = StatTables.Own(chara.Job).Main; // a job without a row throws here: the EXP is already added, the level, the AP and the pools are not changed
            chara.Exp -= ExpNext(chara.Level);
            chara.Level++;
            AddStat(chara, main, ApPerLevel);
            chara.Hp = maxHp;
            chara.Mp = maxMp;
            ups++;
            if (chara.Level >= MaxLevel)
            {
                chara.Exp = 0; // the EXP left over at the top level is dropped
                break;
            }
        }
        return ups;
    }

    public static bool UsePotion(CharaSlot chara, ItemData item, long maxHp, long maxMp) =>
        UsePotion(chara, item, maxHp, maxMp, healPct: 100);

    public static bool UsePotion(CharaSlot chara, ItemData item, long maxHp, long maxMp, int healPct)
    {
        const long recoveryLimit = 999_999;
        int pct = Math.Clamp(healPct, 0, 100);
        long healHp = (item.Hp + Math.Min(maxHp * item.HpR / 100, recoveryLimit)) * pct / 100;
        long healMp = (item.Mp + Math.Min(maxMp * item.MpR / 100, recoveryLimit)) * pct / 100;
        return UsePotion(chara, item.ItemId, healHp, healMp, maxHp, maxMp);
    }

    // Drinks one potion: needs a bottle in the bag and a pool that is not
    // full. Returns false when nothing happens (empty or already full).
    public static bool UsePotion(CharaSlot chara, int itemId, long healHp, long healMp, long maxHp, long maxMp)
    {
        var use = chara.Use;
        if (use == null || !use.TryGetValue(itemId, out int count) || count <= 0)
            return false;
        bool need = (healHp > 0 && chara.Hp < maxHp) || (healMp > 0 && chara.Mp < maxMp);
        if (!need) return false;
        Inventory.Remove(chara, "use", itemId, 1);
        chara.Hp = Math.Min(chara.Hp + healHp, maxHp);
        chara.Mp = Math.Min(chara.Mp + healMp, maxMp);
        return true;
    }

    // The most V points a character can hold (the Nodestone text: "maximum amount of V Points (x9999)").
    public const int MaxVPoints = 9999;

    // The V points count uses of a V point item give. When the first use unlocks a node (unlocks, VMatrixData.Unlocks) that use gives none.
    public static int VPointsOf(ItemData item, int count, bool unlocks) => (count - (unlocks ? 1 : 0)) * item.VPoints;

    // The most of a V point item (a gemstone) the character can use at once: what the bag has, and what the 9999 cap leaves room for (the unlocking use takes no room).
    public static int MaxVPointUse(CharaSlot chara, ItemData item, bool unlocks = false) =>
        Math.Min(Inventory.Count(chara, "use", item.ItemId), (MaxVPoints - chara.VPoints) / item.VPoints + (unlocks ? 1 : 0));

    // Uses count of a V point item: they leave the USE bag and the character gets VPointsOf of them (and, when unlocks, the node of the item's OpenCore opens).
    // False, and nothing changes, when the bag has fewer or the points would pass MaxVPoints.
    public static bool UseVPointItem(CharaSlot chara, ItemData item, int count = 1, bool unlocks = false)
    {
        int points = VPointsOf(item, count, unlocks);
        if (chara.VPoints + points > MaxVPoints || !Inventory.Remove(chara, "use", item.ItemId, count)) return false;
        chara.VPoints += points;
        if (unlocks) chara.OpenedNodes.Add(item.OpenCore);
        return true;
    }

    // Damage skin storage: the WZ canvas has 7x5 cells; a switch costs
    // 100,000 mesos (Etc/DamageSkinSaveInfo.img change_fee).
    public const int DamageSkinSlots = 35;
    public const long DamageSkinChangeFee = 100_000;

    // Saves the current skin into the storage. False only when a saved cell
    // is needed and all 35 are used; the basic skin and a duplicate need no
    // cell and return true.
    public static bool SaveCurrentDamageSkin(CharaSlot chara)
    {
        if (chara.DamageSkin == 0) return true;
        var skins = chara.DamageSkins ??= new List<int>();
        if (skins.Contains(chara.DamageSkin)) return true;
        if (skins.Count >= DamageSkinSlots) return false;
        skins.Add(chara.DamageSkin);
        return true;
    }

    // Deletes one storage cell. The current skin is separate from the list,
    // so deleting its saved copy leaves the effect in use. False for a bad
    // cell (an old save has no list).
    public static bool DeleteDamageSkin(CharaSlot chara, int index)
    {
        if (chara.DamageSkins is not { } skins || index < 0 || index >= skins.Count) return false;
        skins.RemoveAt(index);
        return true;
    }

    // Uses one damage skin coupon: the old unsaved skin goes to the storage
    // first, then one coupon leaves the USE bag and the new skin takes over.
    // False when the bag has no coupon or the old skin cannot be saved.
    public static bool UseDamageSkinCoupon(CharaSlot chara, ItemData item)
    {
        if (item.DamageSkin == 0 || Inventory.Count(chara, "use", item.ItemId) <= 0) return false;
        if (!SaveCurrentDamageSkin(chara)) return false;
        Inventory.Remove(chara, "use", item.ItemId, 1);
        chara.DamageSkin = item.DamageSkin;
        return true;
    }

    // Switches to a saved skin for 100,000 mesos. The old unsaved skin goes
    // to the storage first. False when the fee is short, the storage is full,
    // or the skin is already current.
    public static bool SwitchDamageSkin(CharaSlot chara, int skin)
    {
        if (skin == 0 || skin == chara.DamageSkin) return false;
        if (chara.Mesos < DamageSkinChangeFee) return false;
        if (!SaveCurrentDamageSkin(chara)) return false;
        chara.Mesos -= DamageSkinChangeFee;
        chara.DamageSkin = skin;
        return true;
    }

    public const string DuplicateEquipText = "You cannot equip more than one of the same item.";
    private static readonly IReadOnlyDictionary<int, ItemData> EmptyDefs = new Dictionary<int, ItemData>();

    // Wears one piece from the EQUIP bag (by its Uid). Same slot replaces same slot; an overall
    // occupies the top and bottom area, so it swaps out a top and pants, and a
    // top or pants swaps out an overall. The very pieces move (their Uid and enhancement stay), the old ones into the bag.
    // True when worn; false when no bag cell holds that Uid, the same ItemId is already worn in another slot, or the old pieces would not fit.
    // totemBox (1 to slot count) is the multi-slot box (ring/pendant/totem) the piece was dropped on; 0 = no box named (a double click): the first free one.
    public static bool WearPiece(CharaSlot chara, int uid, IReadOnlyDictionary<int, ItemData> defs, int totemBox = 0) =>
        TryWearPiece(chara, uid, defs, out _, totemBox);

    public static bool TryWearPiece(CharaSlot chara, int uid, IReadOnlyDictionary<int, ItemData> defs, out string? rejectReason, int totemBox = 0)
    {
        rejectReason = null;
        if (Inventory.FindBagPiece(chara, uid) is not { } piece) return false;
        if (piece.IsTrace) return false; // an equipment trace cannot be worn: only recovered (T-20261207163806)
        var def = defs[piece.ItemId]; // callers only pass loaded equips (client boot proves their slots)
        chara.Gear ??= new List<EquipPiece>();
        EquipSlots.SeatMultiSlots(chara.Gear, defs);
        bool multi = EquipSlots.IsMultiSlot(def.Slot);
        int box = multi ? SlotTarget(chara.Gear, def.Slot!, defs, totemBox) : 0;
        var old = Displaced(chara.Gear, def, defs, box);
        if (chara.Gear.Any(w => !old.Contains(w) && w.ItemId == piece.ItemId))
        {
            rejectReason = DuplicateEquipText;
            return false;
        }
        // Removing the new piece frees one cell; the old pieces need one each.
        if (Inventory.Used(chara, "equip") - 1 + old.Count > Inventory.Capacity) return false;
        Inventory.RemovePiece(chara, uid);
        foreach (var oldPiece in old)
        {
            chara.Gear.Remove(oldPiece);
            oldPiece.SlotBox = 0; // in the bag a multi-slot piece has no box
            Inventory.AddPiece(chara, oldPiece); // the precheck above guarantees room
        }
        piece.SlotBox = box;
        chara.Gear.Add(piece);
        MedalCollection.Record(chara, piece.ItemId, defs);
        return true;
    }

    // The 1-based box a new multi-slot piece (ring/pendant/totem) goes to: the asked one, else the first free one, else box 1.
    public static int SlotTarget(IReadOnlyList<EquipPiece> gear, string slot, IReadOnlyDictionary<int, ItemData> defs, int asked)
    {
        int count = EquipSlots.BoxCount(slot);
        if (count <= 1) return 0;
        if (asked >= 1 && asked <= count) return asked;
        var taken = new HashSet<int>(EquipSlots.EffectiveMultiBoxes(gear, slot, defs).Values);
        for (int box = 1; box <= count; box++)
            if (!taken.Contains(box)) return box;
        return 1;
    }

    // The totem box (1 to 3) a new totem goes to: the asked one, else the first free one, else the first.
    public static int TotemTarget(IReadOnlyList<EquipPiece> gear, int asked) =>
        SlotTarget(gear, "To", EmptyDefs, asked);

    // The worn pieces that wearing an item of this kind takes off (same slot; an overall takes a top and pants, a top or pants takes an overall).
    // A multi-slot piece (ring/pendant/totem) takes off only the piece in its box (totemBox 0 = the first free box, or the first when all are full).
    public static List<EquipPiece> Displaced(IReadOnlyList<EquipPiece> gear, ItemData def, IReadOnlyDictionary<int, ItemData> defs, int totemBox = 0)
    {
        if (def.Slot != null && EquipSlots.IsMultiSlot(def.Slot))
        {
            int box = SlotTarget(gear, def.Slot, defs, totemBox);
            var effective = EquipSlots.EffectiveMultiBoxes(gear, def.Slot, defs);
            return gear.Where(worn => effective.TryGetValue(worn, out int b) && b == box).ToList();
        }
        return gear.Where(worn => defs.TryGetValue(worn.ItemId, out var wd) && SameBodyArea(wd.Slot, def.Slot)).ToList();
    }

    // A worn multi-slot piece (ring, pendant, totem) moves to another box in the same group; the piece sitting there (if any) takes its old box.
    public static bool MoveSlotPiece(CharaSlot chara, int uid, string targetBox, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (chara.Gear?.FirstOrDefault(p => p.Uid == uid) is not { } piece) return false;
        string? slot = EquipSlots.SlotOfPiece(piece, defs);
        if (slot == null || !EquipSlots.IsMultiSlot(slot)) return false;
        int box = EquipSlots.BoxNumber(slot, targetBox);
        if (box == 0) return false;
        EquipSlots.SeatMultiSlots(chara.Gear, defs);
        if (piece.SlotBox == box) return false;
        if (chara.Gear.FirstOrDefault(p => p != piece && EquipSlots.SlotOfPiece(p, defs) == slot && p.SlotBox == box) is { } other)
            other.SlotBox = piece.SlotBox;
        piece.SlotBox = box;
        return true;
    }

    // A worn totem goes to another totem box; the totem that sits there (if any) takes its old box.
    public static bool MoveTotem(CharaSlot chara, int uid, int box) =>
        box is >= 1 and <= 3 && MoveSlotPiece(chara, uid, EquipSlots.TotemBoxes[box - 1], EmptyDefs);

    public static bool SameBodyArea(string? a, string? b) =>
        a == b
        || (b == "MaPn" && a is "Ma" or "Pn")
        || (a == "MaPn" && b is "Ma" or "Pn");

    // Takes one piece off (by its Uid), back to the bag with its enhancement. Unworn pieces do nothing. A hand-made
    // save may wear unknown ids (they draw and grant nothing); the tab draws
    // no cell for them, so they sit stuck but harmless.
    public static bool TakeOffPiece(CharaSlot chara, int uid)
    {
        if (chara.Gear?.FirstOrDefault(p => p.Uid == uid) is not { } piece) return false;
        if (!Inventory.AddPiece(chara, piece)) return false; // bag full: stay worn
        chara.Gear.Remove(piece);
        piece.SlotBox = 0;
        return true;
    }

    // TakeOffPiece into one chosen EQUIP cell: the piece lands there first and leaves the doll only on success (false: the cell is taken
    // or out of range, the piece stays worn).
    public static bool TakeOffPieceTo(CharaSlot chara, int uid, int cell)
    {
        if (chara.Gear?.FirstOrDefault(p => p.Uid == uid) is not { } piece) return false;
        if (!Inventory.PutPieceAt(chara, piece, cell)) return false;
        chara.Gear.Remove(piece);
        piece.SlotBox = 0;
        return true;
    }

    // Wears one decoration from DEC. A fashion swaps out the same body area;
    // a hair, face or skin item swaps out the coupon matching the current look.
    // Returns false when the bag has no copy or there is no room for the old
    // piece that has to come back.
    public static bool WearCash(CharaSlot chara, int id, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (!defs.TryGetValue(id, out var data) || Inventory.Count(chara, "dec", id) <= 0) return false;
        Inventory.Ensure(chara);
        chara.CashWorn ??= new List<int>();
        if (data.Slot != null) return WearCashFashion(chara, chara.CashWorn, id, data, defs);
        if (data.Cosmetic == 0) return false;
        string? coupon = CouponSlot(id);
        if (coupon == null) return false;
        int current = coupon switch
        {
            "hair" => chara.Hair,
            "face" => chara.Face,
            _ => ItemData.SkinItem(chara.Skin),
        };

        int old = 0;
        foreach (int worn in chara.CashWorn)
        {
            if (!defs.TryGetValue(worn, out var wornData) || wornData.Cosmetic == 0) continue;
            if (wornData.Cosmetic == current)
            {
                old = worn;
                break;
            }
        }
        int freed = Inventory.Count(chara, "dec", id) == 1 ? 1 : 0;
        int addCells = old != 0 && Inventory.Count(chara, "dec", old) == 0 ? 1 : 0;
        if (Inventory.Used(chara, "dec") - freed + addCells > Inventory.Capacity) return false;
        if (!Inventory.Remove(chara, "dec", id, 1)) return false;
        if (old != 0)
        {
            chara.CashWorn.Remove(old);
            Inventory.Add(chara, "dec", old, 1); // the precheck above guarantees room
        }
        chara.CashWorn.Add(id);
        if (coupon == "hair") chara.Hair = data.Cosmetic;
        else if (coupon == "face") chara.Face = data.Cosmetic;
        else chara.Skin = id - ItemData.DefaultSkinItem;
        return true;
    }

    private static bool WearCashFashion(CharaSlot chara, List<int> cashWorn, int id, ItemData data, IReadOnlyDictionary<int, ItemData> defs)
    {
        var old = new List<int>();
        foreach (int worn in cashWorn)
            if (defs.TryGetValue(worn, out var wornData) && wornData.Slot != null && SameBodyArea(wornData.Slot, data.Slot))
                old.Add(worn);
        int freed = Inventory.Count(chara, "dec", id) == 1 ? 1 : 0;
        int addCells = old.Count(worn => Inventory.Count(chara, "dec", worn) == 0);
        if (Inventory.Used(chara, "dec") - freed + addCells > Inventory.Capacity) return false;
        if (!Inventory.Remove(chara, "dec", id, 1)) return false;
        foreach (int worn in old)
        {
            cashWorn.Remove(worn);
            Inventory.Add(chara, "dec", worn, 1); // the precheck above guarantees room
        }
        cashWorn.Add(id);
        return true;
    }

    // Only these BLINK and Blair Salon coupons use IDs outside the regular 5157/5158 ranges.
    public static string? CouponSlot(int id) =>
        ItemData.IsSkinItem(id) ? "skin" :
        id / 1000 == 5157 || id is 5150210 or 5150211 or 5150219 or 5150220 ? "hair" :
        id / 1000 == 5158 || id is 5152280 or 5152281 ? "face" : null;

    // Takes one fashion off, back to DEC. A hair, face or skin item comes off
    // too: the look falls back to the default one.
    public static bool TakeOffCashFashion(CharaSlot chara, int id, IReadOnlyDictionary<int, ItemData> defs)
    {
        if (chara.CashWorn == null || !chara.CashWorn.Contains(id)) return false;
        if (!defs.TryGetValue(id, out var data)) return false;
        string? coupon = CouponSlot(id);
        if (data.Slot == null && coupon == null) return false;
        if (!Inventory.CanAdd(chara, "dec", id, 1)) return false; // bag full: stay worn
        chara.CashWorn.Remove(id);
        Inventory.Add(chara, "dec", id, 1);
        if (coupon == "hair") chara.Hair = ItemData.DefaultHair;
        else if (coupon == "face") chara.Face = ItemData.DefaultFace;
        else if (coupon == "skin") chara.Skin = 0;
        return true;
    }

    // The swing actions of a basic attack by weapon group (WZ info/attack):
    // the swing is rolled from the group's pool. Groups 2 to 5 keep their old
    // single action (not checked against the WZ yet); 6 is the wand and staff
    // group: they swing O1, O2 or O3 (their shoot1 is the cast pose, the same
    // art as swingO2). Any other group swings O1.
    public static readonly Dictionary<int, string[]> SwingPools = new()
    {
        [2] = new[] { "swingT1" },
        [3] = new[] { "swingP1" },
        [4] = new[] { "stabO1" },
        [5] = new[] { "stabT1" },
        [6] = new[] { "swingO1", "swingO2", "swingO3" },
    };

    private static readonly string[] DefaultSwingPool = { "swingO1" };

    // The swing pool for the current appearance: a cash weapon wins, then the
    // worn gear weapon, then the beginner one-handed sword.
    public static string[] SwingPool(CharaSlot? chara, IReadOnlyDictionary<int, ItemData> defs)
    {
        int? weapon = null;
        if (chara?.CashWorn != null)
            foreach (int id in chara.CashWorn)
                if (defs.TryGetValue(id, out var data) && data.Slot == "Wp") { weapon = data.Attack; break; }
        if (weapon == null && chara?.Gear != null)
            foreach (var piece in chara.Gear)
                if (defs.TryGetValue(piece.ItemId, out var data) && data.Slot == "Wp") { weapon = data.Attack; break; }
        return SwingPools.GetValueOrDefault(weapon ?? 1, DefaultSwingPool);
    }

    // One mob touch that already went through DEF and the damage-taken zone (MobTouch,
    // DamageChain.TakenDamage): HP floors at 0. Returns the damage dealt (the client shows
    // it; Hp 0 means dead). A Touch-0 mob is harmless: 0 in, 0 out.
    // mpPct is Magic Guard: that share of the damage (rounded down) is paid by MP, the rest by HP.
    // When the MP runs out the unpaid part goes to HP too. 0 means no Magic Guard.
    public static long ApplyHurt(CharaSlot chara, long damage, int mpPct = 0)
    {
        if (damage <= 0) return 0;
        long fromMp = Math.Min(chara.Mp, damage * mpPct / 100);
        chara.Mp -= fromMp;
        chara.Hp = Math.Max(0, chara.Hp - (damage - fromMp));
        return damage;
    }
}

// The attacker's combat stats. Str/Dex hold the final main and sub stat of the job (a Fire/Poison Mage: INT and
// LUK; the names stay).
// WeaponAtk is the final total attack.
// SkillMasteryPct is the mastery that skills add to the weapon's own (Spell Mastery), percent points.
// IgnoreElemPct is the share of an enemy's elemental resistance our hits ignore (Elemental Decrease, Insight): it shrinks the damage cut
// of a resist or immune mob. MagicDmgPct is Element Amplification: damage % added to a magic skill hit (not a basic swing).
// DotTimePct is Burning Magic: longer DoT time; DotFinalPct is its final damage % on a hit against a mob that has a DoT.
// Passives are the numbers of the passive skills that the hit judge reads (Elemental Weakness, MP Eater, Elemental Drain, Fervent Drain, Empirical Knowledge, Ignite, Mist Eruption, Meteor Shower's passive):
// each skill gives its own in its main class (SkillDef.Passives), a number that is not there is 0 (= not learned). A new passive adds no field here.
public readonly record struct Build(
    long Str,
    long Dex,
    long WeaponAtk,
    int DmgPct,
    int CritPct,
    int BossPct = 0,
    int NormalPct = 0,
    double FinalDamagePct = 0,
    int CritDamage = 0,
    double IedPct = 0,
    int Level = 1,
    int WeaponType = 0,
    int SkillMasteryPct = 0,
    int IgnoreElemPct = 0,
    int MagicDmgPct = 0,
    int DotTimePct = 0,
    int DotFinalPct = 0,
    int Arc = 0, // the player's Arcane Power: the map's Arcane Force multiplier reads it (DamageChain.MapMultiplier)
    PassiveValues Passives = default,
    int Job = 0) // the job id (0 = none sent): a boss drops the weapons of the jobs in its room
{
    public int Passive(PassiveKey key) => Passives.Get(key);

    public Build WithPassive(PassiveKey key, int value) => this with { Passives = Passives.With(key, value) };
}
