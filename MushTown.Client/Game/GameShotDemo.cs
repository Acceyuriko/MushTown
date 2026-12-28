using Microsoft.Xna.Framework;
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
    // new character gets: the eleven pieces (the Pensalir set and the five
    // gifts). The extended demo gear fills the other slots of the equipment
    // window only; the stat and hud shots wear the kit alone.
    // The demo bag's old shop gear goes, so the inventory page keeps the demo
    // ring. The backup coupons and cash armor prove the W5 look in the static
    // shots.
    private static void DropDemoPiece(CharaSlot chara, int itemId) =>
        Inventory.RemovePiece(chara, chara.GearBag!.First(p => p?.ItemId == itemId)!.Uid);

    private void DressDemoForShot(bool extended = false)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Gear = ItemData.StarterEquips.Select(id => chara.NewPlainPiece(id)).ToList();
        EquipSlots.SeatTotems(chara.Gear);
        foreach (int id in new[] { ItemData.LongSword, ItemData.LolicoArmor })
            DropDemoPiece(chara, id);
        if (extended)
        {
            chara.Gear.Add(chara.NewPlainPiece(ItemData.IslandRing));
            DropDemoPiece(chara, ItemData.IslandRing);
            foreach (int id in ItemData.DemoSlotGear)
            {
                if (chara.Gear.Any(worn => _items[worn.ItemId].Slot == _items[id].Slot)) continue; // the starter kit already fills this slot
                chara.Gear.Add(chara.NewPlainPiece(id));
                DropDemoPiece(chara, id);
            }
        }
        Inventory.Add(chara, "dec", ItemData.LolicoArmor, 1);
        Progression.WearCash(chara, ItemData.LolicoArmor, _items);
        Progression.WearCash(chara, ItemData.HairCouponAlt, _items);
        Progression.WearCash(chara, ItemData.FaceCouponAlt, _items);
    }

    // The --screen arc shot: the Arcane Equipment window as a new character sees it, one level 1 Vanishing Journey symbol in the
    // first slot (30 ARC, +300 main stat; T-20261114000926), how it hangs on the ARC 30 barrier of the first mob map.
    // --screen arcask also opens a card's question and arcfx plays the upgrade show at --flyms: those two pose a symbol in all
    // six slots instead, so every card state can be photographed (a half filled exp bar at level 7, the MAX Lv plate at level
    // 20, a live ENHANCE button at level 19, a nearly full bar at level 12, an empty one at level 3 and level 1).
    private void PoseArcShot(string screen)
    {
        var chara = _save!.Slots[_slot]!;
        if (screen == "arc")
        {
            ArcaneLoadout.Gain(chara, ArcaneSymbol.ItemIds[0]);
            ShowWindow(HotkeyAction.Arcane);
            return;
        }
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

    // The --screen hyper shots (T-20261209142849 / T-20261209231854): the demo character levelled to 200 (339 hyper points) with a
    // purse that covers a reset, and the Hyper Stats window open. hyperlv also stages two terms (one at the 15 level cap, so its
    // plus is grey, and one at 12 levels); hyperpop opens the Ignore Defense row's level up popup with a target two levels up,
    // hyperpopdrag the same popup dragged up and right of the window, hyperup the same two levels applied by Level Up, hyperreset the
    // reset question. hyperhover parks the mouse on the Ignore Defense row of the window with every term at 0 (the row tip: name, max
    // level, description, next level 1); hyperhovermax stages the hyperlv terms and parks it on the INT row at the 15 level cap (the tip
    // ends with "Max Level reached."). An explicit --hover wins over both.
    private void PoseHyperShot(string screen)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Level = Progression.StartLevel;
        chara.Mesos = 20_000_000;
        if (screen is "hyperlv" or "hyperhovermax") // a level 250 character has the 894 points a full term (550) and a level 12 one (265) need
        {
            chara.Level = 250;
            chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = HyperStat.MaxLevel, [HyperStat.Terms[7]] = 12 };
        }
        if (screen is "hyperpop" or "hyperpopdrag" or "hyperup")
            chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[9]] = 3 }; // 3 levels spent (7 points): 332 in hand
        ShowWindow(HotkeyAction.HyperStat);
        if (WindowFor(HotkeyAction.HyperStat) is not HyperStatWindow window) return;
        switch (screen)
        {
            case "hyperpop": window.OpenRowForShot(9, 5); break; // two plus clicks: the target is 5 and costs 18 (25 - 7)
            case "hyperpopdrag": // picked up by the green bar and put down right of the window
                window.OpenRowForShot(9, 5);
                window.DragPopupForShot(new Point(260, -210));
                break;
            case "hyperup": window.ApplyForShot(9, 5); break; // Level Up applied: the row reads 5 and the points 314
            case "hyperreset": window.AskResetForShot(); break;
            case "hyperhover": _shot.Hover ??= window.RowSpotForShot(9); break;
            case "hyperhovermax": _shot.Hover ??= window.RowSpotForShot(2); break;
        }
    }

    // The --screen inner / innerlegendary shots: the Inner Ability page on a level 200 character. inner shows what a new character has
    // (Epic total, All Stats +15 / +5 / +5, 1,000,000 Honor EXP); innerlegendary stages a Legendary total with a Unique and an Epic
    // line below it and a used-up Honor EXP, so the title bar and the line bars show the other grade colors and the % words show.
    private void PoseInnerShot(string screen)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Level = Progression.StartLevel;
        InnerAbility.EnsureDefaults(chara); // the demo slot is hand-made and has no Inner Ability: only these shots give it the defaults a new character gets, so every other shot stays as it was
        if (screen == "innerlegendary")
        {
            chara.AbilityGrade = PotentialGrade.Legendary;
            chara.AbilityLines = new List<AbilityLine>
            {
                new() { Kind = AbilityKind.Boss, Value = 18, Grade = PotentialGrade.Legendary },
                new() { Kind = AbilityKind.CritRate, Value = 17, Grade = PotentialGrade.Unique },
                new() { Kind = AbilityKind.Matt, Value = 9, Grade = PotentialGrade.Epic },
            };
            chara.Honor = 987_654;
        }
        ShowWindow(HotkeyAction.Ability);
    }

    // The --screen innerreset / innerresetlock / innerresetpoor shots: the reroll window. innerreset is the new character's Epic total;
    // the other two stage the Legendary total of innerlegendary. lock locks its Legendary Boss line; poor leaves 5,000 Honor EXP (the cost is 8,000).
    private void PoseInnerResetShot(string screen)
    {
        var chara = _save!.Slots[_slot]!;
        chara.Level = Progression.StartLevel;
        InnerAbility.EnsureDefaults(chara);
        if (screen != "innerreset")
        {
            chara.AbilityGrade = PotentialGrade.Legendary;
            chara.AbilityLines = new List<AbilityLine>
            {
                new() { Kind = AbilityKind.Boss, Value = 18, Grade = PotentialGrade.Legendary },
                new() { Kind = AbilityKind.CritRate, Value = 17, Grade = PotentialGrade.Unique },
                new() { Kind = AbilityKind.Matt, Value = 9, Grade = PotentialGrade.Epic },
            };
            chara.Honor = screen == "innerresetpoor" ? 5_000 : 987_654;
        }
        ShowWindow(HotkeyAction.AbilityReset);
        if (screen == "innerresetlock" && WindowFor(HotkeyAction.AbilityReset) is AbilityResetWindow window) window.LockForShot(0);
    }

    // The --screen innerwords shot: the page and the reroll window together on a Unique total with a dual stat, Normal Monster Damage and
    // Abnormal Status Damage (the longest name), so the words of the added pool and the grade bars of Unique show.
    private void PoseInnerWordsShot()
    {
        var chara = _save!.Slots[_slot]!;
        chara.Level = Progression.StartLevel;
        InnerAbility.EnsureDefaults(chara);
        chara.AbilityGrade = PotentialGrade.Unique;
        chara.AbilityLines = new List<AbilityLine>
        {
            new() { Kind = AbilityKind.LukDex, Value = 29, Grade = PotentialGrade.Unique },
            new() { Kind = AbilityKind.NormalDamage, Value = 5, Grade = PotentialGrade.Epic },
            new() { Kind = AbilityKind.StatusDamage, Value = 3, Grade = PotentialGrade.Rare },
        };
        ShowWindow(HotkeyAction.Ability);
        ShowWindow(HotkeyAction.AbilityReset);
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
        chara.Gear = ItemData.StarterEquips.Select(id => chara.NewPlainPiece(id)).ToList();
        EquipSlots.SeatTotems(chara.Gear);
        Inventory.GiveCashDefaults(chara);
        Inventory.Ensure(chara);
        foreach (int id in new[] { ItemData.IslandRing, ItemData.LongSword, ItemData.LolicoArmor }.Concat(ItemData.DemoSlotGear)) Inventory.AddPiece(chara, chara.NewPlainPiece(id));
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
