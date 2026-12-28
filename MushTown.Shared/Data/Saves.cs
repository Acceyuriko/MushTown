using System.Text.Json;

namespace MushTown.Shared;

// Local saves: one file per PC (data/saves.json). No accounts, no passwords:
// your saves stay on your PC and travel with you to any host you join.
// One save holds one playthrough's characters. The two consts below are the only
// caps, so raising them later needs no format change (short files grow with
// fresh saves). Every slot always holds a save: the constructor fills all
// three and Load heals nulls from old files, so readers use ! on Saves[i].
public sealed class SaveStore
{
    public const int MaxSaves = 3;
    public const int QuickKeyPresets = 3; // key presets of a character
    public const int QuickKeyCount = 32; // keys of the bottom strip in one preset (two rows of 16)
    public const int MaxCharas = 60; // 12 per page x 5 pages, like the official select
    public const long NewCharaMesos = 10_000_000_000L; // new character starting mesos
    public const int NewCharaNodestones = 1000; // new character starting Nodestones (1000 V points to spend)
    public static readonly int[] NewCharaGemstones = { 2436037, 2439279, 2435770, 2830630 }; // one of each gemstone a character may have from the start (Amazing, Experience, Skill, Ultimate); Mirror World and Mitra's come from Bosses (none yet)
    public const int StartMap = 450001000; // Nameless Town: where a new character (and the host with no save) starts

    // The save format number. Files written before it existed have none (0), so they never match.
    // Raise it whenever an old file must stop loading (the 200-level start did: all old characters are void; so did the equipment pieces, 2).
    public const int FormatVersion = 2;

    // Default 0 is on purpose: a file without this field reads as 0, so it never matches FormatVersion and is void.
    public int Version { get; set; }
    public List<SaveData?> Saves { get; set; } = new();

    public SaveStore()
    {
        for (int i = 0; i < MaxSaves; i++) Saves.Add(new SaveData());
    }

    private static void Pad<T>(List<T?> list, int n) where T : class
    {
        while (list.Count < n) list.Add(null);
    }

    // Missing file means first run: start empty. A file of another format version is void: it is
    // not read and nothing is shown, but it is not lost either: it is renamed to <path>.old (an older .old is replaced) and one line goes to log. Bad JSON fails loud.
    // keyNameOk tells whether a strip key name is a real key (the keys live in the client, not here).
    public static SaveStore Load(string path, Func<string, bool>? keyNameOk = null, Action<string>? log = null)
    {
        if (!File.Exists(path)) return new SaveStore();
        SaveStore store;
        try
        {
            store = JsonSerializer.Deserialize<SaveStore>(File.ReadAllText(path))
                ?? throw new InvalidDataException($"corrupt save file: {path}");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"corrupt save file: {path}", ex);
        }
        if (store.Version != FormatVersion)
        {
            File.Move(path, path + ".old", true);
            log?.Invoke($"save file {path} is of format {store.Version}, this build reads {FormatVersion}: kept as {path}.old, starting empty");
            return new SaveStore();
        }
        if (store.Saves == null || store.Saves.Count > MaxSaves)
            throw new InvalidDataException($"corrupt save file: {path}");
        Pad(store.Saves, MaxSaves);
        for (int i = 0; i < store.Saves.Count; i++)
        {
            if (store.Saves[i] == null) { store.Saves[i] = new SaveData(); continue; } // old files: nulls heal
            var save = store.Saves[i]!;
            if (save.Slots == null || save.Slots.Count > MaxCharas)
                throw new InvalidDataException($"corrupt save file: {path}");
            Pad(save.Slots, MaxCharas);
            // Old saves have no full order lists: the current build does not migrate them.
            // Full lists also mark a save written after the cash tabs landed.
            foreach (var chara in save.Slots)
            {
                if (chara == null) continue;
                if (chara.UseOrder == null || chara.GearBag == null || chara.CashOrder == null || chara.DecOrder == null ||
                    chara.UseOrder.Count != Inventory.Capacity || chara.GearBag.Count != Inventory.Capacity ||
                    chara.CashOrder.Count != Inventory.Capacity || chara.DecOrder.Count != Inventory.Capacity)
                    throw new InvalidDataException($"save file {path} is from an older version; delete it to start fresh");
                if (chara.EtcOrder != null && chara.EtcOrder.Count != Inventory.Capacity)
                    throw new InvalidDataException($"corrupt save file: {path}");
                if (chara.SetupOrder != null && chara.SetupOrder.Count != Inventory.Capacity)
                    throw new InvalidDataException($"corrupt save file: {path}");
                if (chara.QuickKeys != null) CheckQuickKeys(path, chara, keyNameOk);
                InnerAbility.EnsureDefaults(chara); // an old save has no Inner Ability: the defaults go in (T-20261210094712)
                Inventory.Ensure(chara); // saves from before the ETC bag have no ETC fields yet
                // Before skin items, a non-default skin existed only on the character.
                // A bare default appearance may be intentional after removing or selling the item.
                if (chara.Skin is > 0 and < CharaSlot.SkinCount && chara.CashWorn?.Any(ItemData.IsSkinItem) != true
                    && !chara.DecBag!.Keys.Any(ItemData.IsSkinItem))
                    (chara.CashWorn ??= new List<int>()).Add(ItemData.SkinItem(chara.Skin));
            }
        }
        return store;
    }

    private static void CheckQuickKeys(string path, CharaSlot chara, Func<string, bool>? keyNameOk)
    {
        if (chara.QuickKeys!.Count != QuickKeyPresets || chara.QuickKeys.Any(keys => keys == null || keys.Count != QuickKeyCount))
            throw new InvalidDataException($"save file {path}: QuickKeys of {chara.Name} must be {QuickKeyPresets} lists of {QuickKeyCount} key names");
        foreach (var name in chara.QuickKeys.SelectMany(keys => keys))
            if (name == null || (keyNameOk != null && !keyNameOk(name)))
                throw new InvalidDataException($"save file {path}: QuickKeys of {chara.Name} has a bad key name \"{name}\"");
    }

    // Atomic write: a crash leaves the old file or the new one, never half.
    // Trailing empty slots trim off (60-wide files stay small); Load pads back.
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var slim = new SaveStore
        {
            Version = FormatVersion,
            Saves = Saves.Select(s => s == null ? null : new SaveData { Slots = Trimmed(s.Slots) }).ToList(),
        };
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(slim));
        File.Move(tmp, path, true);
    }

    private static List<CharaSlot?> Trimmed(List<CharaSlot?> slots)
    {
        var kept = slots.ToList();
        while (kept.Count > 0 && kept[^1] == null) kept.RemoveAt(kept.Count - 1);
        return kept;
    }

    // items = the exported item defs: every starter piece gets the default enhancement every source gives it (an Epic
    // potential and four random flame lines, EquipDefaults; T-20261114000515). Without them (tests, a bare store) the pieces
    // start plain. The character also starts with one level 1 Vanishing Journey symbol in its slot (T-20261114000926).
    public CharaSlot CreateChara(int save, int slot, string name, int job, IReadOnlyDictionary<int, ItemData>? items = null, Random? rng = null)
    {
        CheckId(name, "character name");
        if ((uint)save >= MaxSaves)
            throw new InvalidDataException($"bad save slot {save}");
        if ((uint)slot >= MaxCharas)
            throw new InvalidDataException($"bad slot {slot}");
        foreach (var s in Saves)
        {
            foreach (var h in s!.Slots)
                if (h?.Name == name)
                    throw new InvalidDataException($"character name {name} is taken");
        }
        var charas = Saves[save]!.Slots;
        if (charas[slot] != null)
            throw new InvalidDataException($"slot {slot} is taken");
        var chara = new CharaSlot
        {
            Name = name,
            Job = job,
            Level = Progression.StartLevel,
            Map = StartMap,
            Hp = Progression.FullPool,
            Mp = Progression.FullPool,
            Mesos = NewCharaMesos,
            // Starter kit: the only potion source until W13 drops (no shop until W18).
            Use = new Dictionary<int, int> { { ItemData.RedPotion, 20 }, { ItemData.BluePotion, 10 }, { ItemData.Nodestone, NewCharaNodestones } },
        };
        // Without the defs (tests, a bare store) there is nothing to roll, so a Random on its own does nothing; with the defs but
        // no Random, a fresh one rolls the default enhancement.
        Random? random = items != null ? rng ?? new Random() : null;
        chara.Gear = ItemData.StarterEquipsOf(job)
            .Select(id => items != null ? chara.NewPiece(id, items, random!) : chara.NewPlainPiece(id))
            .ToList();
        EquipSlots.SeatTotems(chara.Gear);
        // The starter Arcane Symbol: a level 1 Vanishing Journey, straight in its area's slot (30 ARC, +300 main stat), so the
        // first mob map's ARC 30 barrier already lets the damage through.
        ArcaneLoadout.Gain(chara, ArcaneSymbol.ItemIds[0]);
        foreach (int gem in NewCharaGemstones) chara.Use[gem] = 1;
        Progression.GiveStartAp(chara, StatTables.Own(job).Main);
        Inventory.GiveCashDefaults(chara);
        Inventory.Ensure(chara);
        InnerAbility.EnsureDefaults(chara);
        charas[slot] = chara;
        return chara;
    }

    public void DeleteChara(int save, int slot)
    {
        if ((uint)save >= MaxSaves || (uint)slot >= MaxCharas)
            throw new InvalidDataException($"bad slot {save}:{slot}");
        Saves[save]!.Slots[slot] = null; // an empty save here is a programmer bug (menus always pass a live save)
        CompactCharas(save); // the rest slide left: characters always pack from slot 0, in order
    }

    // Stable pack: filled slots move to the front, order kept.
    private void CompactCharas(int save)
    {
        var charas = Saves[save]!.Slots;
        int next = 0;
        for (int i = 0; i < charas.Count; i++)
            if (charas[i] != null) charas[next++] = charas[i];
        for (int i = next; i < charas.Count; i++) charas[i] = null;
    }

    // One charset for character names: the client reuses this while typing
    // so the two can never drift apart.
    public static bool IsIdChar(char c) =>
        c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' or '-';

    private static void CheckId(string id, string what)
    {
        if (id.Length is < 1 or > 12 || !id.All(IsIdChar))
            throw new InvalidDataException($"bad {what} {id} (1-12 letters, digits, _ or -)");
    }
}

// One save: one playthrough's characters (null = empty character slot).
public sealed class SaveData
{
    public List<CharaSlot?> Slots { get; set; } = new();

    // New saves start fully padded: shot poses index Slots directly.
    // (Load replaces this list with the file content, then pads again.)
    public SaveData()
    {
        while (Slots.Count < SaveStore.MaxCharas) Slots.Add(null);
    }
}

// One character. X/Y null means never played: spawn at the map portal.
// Gear null means nothing worn; GearBag null means an empty equip bag (128 cells, one EquipPiece or null each).
// Use/Etc null means an empty bag. The *Order lists hold cell positions;
// null/0 means empty and CreateChara creates them through Inventory.Ensure.
// CashWorn/DecBag hold the free default coupons and are set on creation.
public sealed class CharaSlot
{
    public string Name { get; set; } = "";
    public int Job { get; set; } = StatTables.FirePoisonMage; // picked class id (210 = Fire/Poison Mage: the only line the game plays)
    public int Level { get; set; } = 1;
    public long Exp { get; set; }
    public int Map { get; set; } = 10000;
    public int? X { get; set; }
    public int? Y { get; set; }
    public int BossReturnMap { get; set; } // the map the character entered the boss field from (0 = not in one): the official exit goes back there, also after a relog
    public long Mesos { get; set; }
    public long Hp { get; set; } = Progression.MaxHp(1);
    public long Mp { get; set; } = Progression.MaxMp(1);
    public int PetHpThreshold { get; set; } // 0..100 percent; old saves default to 0
    public int PetMpThreshold { get; set; }
    public int PetHpPotion { get; set; } // the USE item the pets drink for HP below the threshold (0 = none); old saves default to 0
    public int PetMpPotion { get; set; }
    public long Str { get; set; } = 4;
    public long Dex { get; set; } = 4;
    public long Int { get; set; } = 4;
    public long Luk { get; set; } = 4;
    public Dictionary<int, int>? Use { get; set; } // itemId -> count (USE tab)
    public Dictionary<int, int>? CashBag { get; set; } // itemId -> count (CASH tab, non-decorative)
    public Dictionary<int, int>? DecBag { get; set; } // itemId -> count (DEC tab: bought decorations, including coupons not worn)
    public Dictionary<int, int>? EtcBag { get; set; } // itemId -> count (ETC tab)
    public Dictionary<int, int>? SetupBag { get; set; } // itemId -> count (Set-up tab, e.g. chairs; null on old saves)
    public List<int>? UseOrder { get; set; } // one item id per cell, 0 = empty
    public List<int>? CashOrder { get; set; }
    public List<CashPiece>? CashPieces { get; set; } // individual pets and pet equipment; Cell indexes CashOrder
    public List<CashPiece?>? PetSlots { get; set; } // three equipped pets; null for older saves
    public int NextCashUid { get; set; } = 1;
    public List<int>? DecOrder { get; set; }
    public List<int>? EtcOrder { get; set; }
    public List<int>? SetupOrder { get; set; } // Set-up tab cell order, 0 = empty (null on old saves)
    public List<PricedStack>? PricedStacks { get; set; } // ETC cells of items with their own sell price; Cell indexes EtcOrder (null = none, and on older saves)
    public const int SkinCount = 43;
    // The official WZ2_skin head ids; every skin shares one body outline,
    // so only the skin's images differ. Indices 0..5 keep the original order.
    // 2005, 2041, 2050 and 2051 are excluded because ghoststand/1 lacks the 3 frames.
    private static readonly int[] SkinHeadIds =
    {
        12000, 12001, 12002, 12003, 12011, 12012,
        12004, 12009, 12010, 12013, 12015, 12016, 12018, 12019,
        12020, 12021, 12022, 12023, 12024, 12025, 12026, 12027,
        12028, 12029, 12030, 12032, 12033, 12034, 12035, 12036,
        12037, 12038, 12039, 12040, 12042, 12043, 12044, 12045,
        12046, 12047, 12048, 12049, 12052,
    };
    public static int HeadId(int skin) => SkinHeadIds[skin];
    public static int BodyId(int skin) => SkinHeadIds[skin] - 10000;
    public int Skin { get; set; } // 0..42 (old saves have no field: 0)
    public int Hair { get; set; } // current hair cosmetic id; CreateChara sets the default
    public int Face { get; set; } // current face cosmetic id; CreateChara sets the default
    public int DamageSkin { get; set; } // current damage skin id; 0 = the basic skin
    public List<int>? DamageSkins { get; set; } // saved damage skin ids (null = empty)
    public List<int>? CollectedMedals { get; set; } // obtained/equipped medal item ids in collection order (null = empty, old saves compatible)
    public List<int>? CashWorn { get; set; } // worn decorative cash item ids (Fashion, current hair/face/skin items)
    public List<Dictionary<string, string>>? KeyPresets { get; set; } // three key -> target maps (null = defaults)
    public bool KeyDefaultsFilled { get; set; } // set once the default bindings this table lacked are filled in (KeyBindings.Ensure); old saves have false
    public List<List<string>>? QuickKeys { get; set; } // three lists of the 32 strip key names, row by row, one per preset (null = defaults)
    public int ActivePreset { get; set; } // which of the three is live (0..2)
    public List<ArcaneSymbolSlot>? Arcane { get; set; } // the Arcane Symbols and their exp (null = none); a pickup puts one in its area's slot (T-20261208224304)
    public List<EquipPiece>? Gear { get; set; } // the worn equipment pieces (null = nothing worn)
    public List<EquipPiece?>? GearBag { get; set; } // the EQUIP tab: one cell each (128), null = empty; each copy is its own piece
    public int NextUid { get; set; } = 1; // the Uid of the next piece made (NewPiece); only ever grows, so a Uid is never used twice
    public List<List<int>>? Macros { get; set; } // five macros of three skill ids each (0 = empty slot; null = the old save: all empty)
    public List<int> Quests { get; set; } = new(); // accepted quest ids
    public List<int> QuestsDone { get; set; } = new(); // turned-in quest ids
    public List<int> QuestHelper { get; set; } = new(); // quests shown in the quest helper
    public Dictionary<string, int> QuestKills { get; set; } = new(); // "qid:index" -> capped kill count
    public int VPoints { get; set; } // V points in hand (the ones put into nodes are not counted: VMatrixData.Total)
    public HashSet<int> OpenedNodes { get; set; } = new(); // the GemOnly V Matrix nodes the character has unlocked with a gem (VNode.GemOnly); every other node is open from the start
    public Dictionary<int, int> NodeLevels { get; set; } = new(); // V Matrix node id -> level; a node that is not here is at its free level (VMatrixData.FreeLevel)
    public Dictionary<int, int>? Hyper { get; set; } // Hyper Stat: WZ term id (HyperStat.Terms) -> level; null = an old save = every term at 0 (T-20261209142849)
    public List<AbilityLine>? AbilityLines { get; set; } // Inner Ability: the three lines; null = an old save, filled with the defaults on load (InnerAbility.EnsureDefaults, T-20261210094712)
    public PotentialGrade? AbilityGrade { get; set; } // Inner Ability: the total grade (line 1 has the same); null = an old save
    public long? Honor { get; set; } // Honor EXP in hand (the reroll's price); null = an old save

    // Default new-equipment entry: always applies EquipDefaults (Epic 3-line potential + 4 flames independently).
    // Throws loudly when item definitions or rng are missing so silent plain pieces cannot slip through.
    public EquipPiece NewPiece(int itemId, IReadOnlyDictionary<int, ItemData> items, Random rng)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(rng);
        if (!items.TryGetValue(itemId, out var def))
            throw new InvalidDataException($"missing item def {itemId} for NewPiece");
        var piece = new EquipPiece { Uid = NextUid++, ItemId = itemId };
        EquipDefaults.Apply(piece, def, rng);
        return piece;
    }

    // Explicit plain-piece entry: only for TakeIn wire copies, DummyWeaponId, MedalCollection.TryReissue, tests, and --shot staging.
    public EquipPiece NewPlainPiece(int itemId) => new() { Uid = NextUid++, ItemId = itemId };

    // The item ids of the worn pieces: what the avatar, the name plate, the sets, the stats and the balloon read (they never need the enhancement).
    public List<int> WornIds() => Gear?.Select(p => p.ItemId).ToList() ?? new List<int>();

    // The piece with this Uid, worn or in the bag; null when this character has none.
    public EquipPiece? FindPiece(int uid) =>
        Gear?.FirstOrDefault(p => p.Uid == uid) ?? GearBag?.FirstOrDefault(p => p?.Uid == uid);

    // The piece is destroyed by a Star Force attempt: it leaves the worn list, or the bag when it is not worn, and a trace of it takes its place in the
    // equip bag (the enhancement ticket keeps the recovery for T-20261207163806). The trace keeps the piece's ItemId and a copy of its Enhance (the stars
    // it broke at, its flame and potential); a bag cell is free because the window forbids an attempt that can break a piece while the bag is full, and a
    // bagged piece frees its own cell as it goes. False when this character has none.
    public bool DestroyPiece(int uid)
    {
        if (FindPiece(uid) is not { } piece) return false;
        var trace = new EquipPiece { Uid = NextUid++, ItemId = piece.ItemId, TraceOf = piece.ItemId, Enhance = piece.Enhance?.Clone() };
        if (trace.Enhance is { Grade: PotentialGrade.None }) trace.Enhance.Potential.Clear(); // an unidentified potential (no grade) is not kept
        bool removed = Gear?.RemoveAll(p => p.Uid == uid) > 0 || Inventory.RemovePiece(this, uid);
        if (!removed) return false;
        Inventory.AddPiece(this, trace);
        return true;
    }
}
