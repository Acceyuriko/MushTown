using MushTown.Shared;

namespace MushTown.Client;

// Demo data for --shot: the dummy save (the Lv.7 character and a mage), its key bindings, its gear, and the bag the invscroll shot fills. Every shot rides on it (InitializeShotScreen poses each --screen on top).
public partial class MushTownGame
{
    // The invscroll shot: 40 filled cells make ten rows, so the small 4x8
    // window scrolls to its bottom at row 2 (the shot shows items 9..40).
    // The roster has fewer than 40 potion arts, so the cells cycle through it;
    // this demo bag only proves the grid moves, not the bag rules.
    private void FillInvScrollShot()
    {
        var chara = _save!.Slots[0]!;
        var ids = _potions.Where(id => !string.IsNullOrEmpty(_items[id].Image)).ToList();
        if (ids.Count == 0) throw new InvalidDataException("invscroll needs potion art");
        chara.Use = new Dictionary<int, int>();
        chara.UseOrder = new List<int>(new int[Inventory.Capacity]);
        for (int i = 0; i < 40; i++)
        {
            int id = ids[i % ids.Count];
            chara.UseOrder[i] = id;
            chara.Use[id] = 1;
        }
        _invScroll[1] = 2;
    }

    // The character info and the equipment window show the starter kit every
    // new character gets: the six Pensalir pieces. The extended demo gear
    // fills the other slots of the equipment window only; the stat and hud shots wear the six alone.
    // The demo bag's old shop gear goes, so the inventory page keeps the demo
    // ring. The backup coupons and cash armor prove the W5 look in the static
    // shots.
    private static void DropDemoPiece(CharaSlot chara, int itemId) =>
        Inventory.RemovePiece(chara, chara.GearBag!.First(p => p?.ItemId == itemId)!.Uid);

    private void DressDemoForShot(bool extended = false)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Gear = ItemData.StarterEquips.Select(id => chara.NewPiece(id)).ToList();
        foreach (int id in new[] { ItemData.LongSword, ItemData.LolicoArmor })
            DropDemoPiece(chara, id);
        if (extended)
        {
            chara.Gear.Add(chara.NewPiece(ItemData.IslandRing));
            DropDemoPiece(chara, ItemData.IslandRing);
            foreach (int id in ItemData.DemoSlotGear)
            {
                if (chara.Gear.Any(worn => _items[worn.ItemId].Slot == _items[id].Slot)) continue; // the starter kit already fills this slot
                chara.Gear.Add(chara.NewPiece(id));
                DropDemoPiece(chara, id);
            }
        }
        Inventory.Add(chara, "dec", ItemData.LolicoArmor, 1);
        Progression.WearCash(chara, ItemData.LolicoArmor, _items);
        Progression.WearCash(chara, ItemData.HairCouponAlt, _items);
        Progression.WearCash(chara, ItemData.FaceCouponAlt, _items);
    }

    // The --screen arc shot: the Arcane Equipment window with a symbol in every slot, so the six cards show every state: a half
    // filled exp bar (level 7), a nearly full one (level 12, one point short, so it still shows the bar), an empty one (level 3
    // and level 1), the MAX Lv plate (level 20) and a live ENHANCE button (level 19 with its exp full and enough mesos to pay).
    // The bag holds no symbol: they never go in it. --screen arcask also opens the level 19 card's question, and arcfx plays the
    // upgrade show at --flyms.
    private void PoseArcShot(string screen)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Mesos = 200_000_000;
        int[] levels = { 7, 20, 3, 19, 12, 1 };
        for (int area = 0; area < ArcaneLoadout.Slots; area++)
            ArcaneLoadout.Owned(chara).Add(new ArcaneSymbolSlot { ItemId = ArcaneSymbol.ItemIds[area], Level = levels[area] });
        ArcaneLoadout.InSlot(chara, 0)!.Exp = 30; // half of the 60 level 7 takes
        ArcaneLoadout.InSlot(chara, 3)!.Exp = ArcaneSymbol.NextLevelCost(19); // full: the card shows ENHANCE
        ArcaneLoadout.InSlot(chara, 4)!.Exp = ArcaneSymbol.NextLevelCost(12) - 1; // one point short of full, so it still shows the bar
        if (WindowFor(HotkeyAction.Arcane) is ArcWindow window)
        {
            if (screen == "arcask") window.AskForShot(3);
            if (screen == "arcfx") window.ShowFxForShot(3, _shot.Flyms / 1000f);
        }
        ShowWindow(HotkeyAction.Arcane);
    }

    // The shot dummy: Astra holds the Lv.7 character plus a mage, Blackveil is empty.
    private static SaveStore DemoStore(int skin = 0)
    {
        var store = new SaveStore();
        store.Saves[0]!.Slots[0] = DemoChara(skin);
        var mage = new CharaSlot { Name = "mage", Level = 2, Map = 20000, Hp = Progression.MaxHp(2), Mp = Progression.MaxMp(2) };
        Inventory.GiveCashDefaults(mage);
        Inventory.Ensure(mage);
        store.Saves[0]!.Slots[2] = mage;
        return store;
    }

    // The Lv.7 shot dummy: leveled stats (6 level-ups at +4/+1), half-full
    // EXP bar, full pools. Plain --skill buff shots (no screen, no account) borrow it too. The bag holds the shop gear, one
    // ring and one sample for each extended slot (paper-doll art or icon
    // only), so --wear has every demo piece available.
    private static CharaSlot DemoChara(int skin = 0)
    {
        var chara = new CharaSlot
        {
            Skin = skin,
            Name = "hero",
            Level = 7,
            Map = 10000,
            X = 100,
            Y = 200,
            Mesos = SaveStore.NewCharaMesos,
            Exp = 77,
            Hp = Progression.MaxHp(7),
            Mp = Progression.MaxMp(7),
            Str = 28,
            Dex = 10,
            Use = new Dictionary<int, int> { { ItemData.RedPotion, 20 }, { ItemData.BluePotion, 10 }, { ItemData.Nodestone, SaveStore.NewCharaNodestones } },
            KeyPresets = DemoPresets(),
        };
        chara.Gear = ItemData.StarterEquips.Select(id => chara.NewPiece(id)).ToList();
        Inventory.GiveCashDefaults(chara);
        Inventory.Ensure(chara);
        foreach (int id in new[] { ItemData.IslandRing, ItemData.LongSword, ItemData.LolicoArmor }.Concat(ItemData.DemoSlotGear)) Inventory.Add(chara, "equip", id, 1);
        return chara;
    }

    // The demo bindings: the KMS defaults, plus the two potions on the item
    // cells of the first preset (the bottom strip shows two bound cells).
    private static List<Dictionary<string, string>> DemoPresets()
    {
        var first = KeyDefaults.Table();
        first["D1"] = $"Item:{ItemData.RedPotion}";
        first["D3"] = $"Item:{ItemData.BluePotion}";
        return new List<Dictionary<string, string>> { first, KeyDefaults.Table(), KeyDefaults.Table() };
    }
}
