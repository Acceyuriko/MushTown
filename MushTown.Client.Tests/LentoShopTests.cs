using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261207172102: Lento (3003100, the Vanishing Journey shop) sells the starter pieces at their WZ price (now all 14 of ItemData.StarterEquips) (shops/3003100.json:
// ids only, the price is the item def's). Bought through the shop's own BuyFromShop: the price comes off the purse, one new piece
// lands in the bag with the default Epic potential and the flame lines its slot takes.
// T-20261208115323 adds the five starter pieces no boss drops to the same shelf, so a destroyed one can be replaced.
// T-20261211092222 adds the three Red Beryl totems (free: the WZ price is 0), the last of the 14 starter pieces; EveryStarterEquip_IsOnTheShelf keeps the shelf and the kit together.
[TestClass]
public class LentoShopTests
{
    private const int Lento = 3003100;
    private static readonly (int Id, int Price, string Slot, int Flames, int ReqLevel)[] Starter =
    {
        (ItemData.StarterHat, 23_000, "Cp", Flame.MaxLines, 140),
        (ItemData.StarterOverall, 47_000, "MaPn", Flame.MaxLines, 140),
        (ItemData.StarterGloves, 45_000, "Gv", Flame.MaxLines, 140),
        (ItemData.StarterShoes, 36_000, "So", Flame.MaxLines, 140),
        (ItemData.StarterCape, 40_000, "Sr", Flame.MaxLines, 140),
        (ItemData.StarterWand, 64_000, "Wp", Flame.MaxLines, 140),
        (ItemData.StarterEmblem, 1, "Em", 0, 100),
        (ItemData.StarterMedal, 0, "Me", 0, 0),
        (ItemData.StarterSecondary, 38_000, "Si", 0, 130),
        (ItemData.StarterHeart, 1, "Hc", 0, 100),
        (ItemData.StarterBadge, 1, "Ba", 0, 200),
        (ItemData.StarterTotem1, 0, "To", 0, 100), // the three Red Beryl totems (T-20261211092222): the WZ price is 0, so they are free
        (ItemData.StarterTotem2, 0, "To", 0, 100),
        (ItemData.StarterTotem3, 0, "To", 0, 100),
    };

    private static MushTownGame Game(CharaSlot chara)
    {
        var game = TestGame.Loaded("lento-shop.png", chara);
        try
        {
            TestGame.Call(game, "LoadShops");
            var shops = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops");
            TestGame.Set(game, "_shopStock", shops[Lento].Stock);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static void Buy(MushTownGame game, int id) =>
        typeof(MushTownGame).GetMethod("BuyFromShop", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(game, new object[] { id, 1 });

    [TestMethod]
    public void ShopKeys_SelectScrollBuyAndSellWithSeparateEnterPresses()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 3_000_000 };
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = new SaveData();
        session.Slot = 0;
        session.Save.Slots[0] = chara;
        TestGame.Call(game, "OpenShop", Lento);
        TestGame.Set(game, "_shopInvTab", 1);
        TestGame.Call(game, "BuildShopScene");
        void Frame(params Keys[] keys)
        {
            object[] args = { new GameTime(), new KeyboardState(keys), new MouseState(), new FrameInput() };
            Assert.AreEqual(true, TestGame.Call(game, "UpdateInput", args));
            Assert.IsFalse(TestGame.Get<ChatWindow>(game, "_chatWindow").Focused);
        }
        void Press(Keys key) { Frame(key); Frame(); }
        var scroll = TestGame.Get<ShopScroll>(game, "_shopScroll");
        for (int i = 0; i < 10; i++) Press(Keys.Down);
        Assert.AreEqual(1, scroll.Left(0));
        Assert.AreEqual(1672079, TestGame.Get<int>(game, "_shopSelId"));
        for (int i = 0; i < 10; i++) Press(Keys.Up);
        Assert.AreEqual(0, scroll.Left(0));
        Frame(Keys.Enter);
        Frame(Keys.Enter);
        Assert.AreEqual(ItemData.PowerElixir, TestGame.Get<int>(game, "_shopQtyId"));
        Assert.AreEqual("999", TestGame.Get<TextField>(game, "_shopQtyField").Text);
        Frame();
        Press(Keys.Enter);
        Assert.AreEqual(999, Inventory.Count(chara, "use", ItemData.PowerElixir));
        TestGame.Call(game, "BuildShopScene");
        Press(Keys.Right);
        Assert.AreEqual(ItemData.PowerElixir, TestGame.Get<int>(game, "_shopInvSelId"));
        Press(Keys.Enter);
        Assert.AreEqual("999", TestGame.Get<TextField>(game, "_shopQtyField").Text);
        Press(Keys.D3);
        Press(Keys.Enter);
        Assert.AreEqual(996, Inventory.Count(chara, "use", ItemData.PowerElixir));
        TestGame.Call(game, "BuildShopScene");
        Press(Keys.Enter);
        Assert.AreEqual("996", TestGame.Get<TextField>(game, "_shopQtyField").Text);
        Press(Keys.Enter);
        Assert.AreEqual(0, Inventory.Count(chara, "use", ItemData.PowerElixir));
        Press(Keys.Left);
        Assert.IsFalse(TestGame.Get<bool>(game, "_shopInvFocus"));

        // Identical equipment pieces must keep their own row identity when scrolling.
        for (int i = 0; i < 11; i++) Inventory.AddPiece(chara, chara.NewPlainPiece(ItemData.StarterGloves));
        var last = Inventory.PieceAt(chara, 10)!;
        TestGame.Set(game, "_shopInvTab", 0);
        TestGame.Call(game, "BuildShopScene");
        Press(Keys.Right);
        for (int i = 0; i < 10; i++) Press(Keys.Down);
        Assert.AreEqual(1, scroll.Inv(0));
        Assert.AreEqual(last.Uid, TestGame.Get<int>(game, "_shopInvSelId"));
        Press(Keys.Enter);
        Assert.IsNull(Inventory.FindBagPiece(chara, last.Uid));
        Assert.AreEqual(10, Inventory.Count(chara, "equip", ItemData.StarterGloves));
    }

    [TestMethod]
    public void Buyback_DefaultsToAffordableCount_EnterLeavesRestOnShelf()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 5_000 };
        using var game = Game(chara);
        var buyback = (ShopBuybackList)TestGame.Call(game, "ShopBuyback")!;
        buyback.Add(ItemData.PowerElixir, 5, "use");
        TestGame.Call(game, "OpenQuantityPopup", false, ItemData.PowerElixir, "use", true, 0L);
        Assert.AreEqual("2", TestGame.Get<TextField>(game, "_shopQtyField").Text);
        TestGame.Call(game, "UpdateShopPopupKeys", new KeyboardState(Keys.Enter), 16f);
        Assert.AreEqual(0L, chara.Mesos);
        Assert.AreEqual(2, Inventory.Count(chara, "use", ItemData.PowerElixir));
        Assert.AreEqual(3, buyback.Rows.Single().count);
    }

    [TestMethod]
    public void QuantityMax_UsesFreeGearCellsAndMesos_AndKeepsFailureNotices()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 6_000 };
        using var game = Game(chara);
        void Open(int id, int expected)
        {
            TestGame.Call(game, "OpenQuantityPopup", false, id, "", false, 0L);
            Assert.AreEqual(expected.ToString(), TestGame.Get<TextField>(game, "_shopQtyField").Text);
            Assert.AreEqual(expected, TestGame.Call(game, "ShopQuantityMax"));
        }
        Open(ItemData.PowerElixir, 2);
        TestGame.Call(game, "ConfirmQuantity");
        Assert.AreEqual(1_000L, chara.Mesos);
        Open(ItemData.PowerElixir, 1);
        TestGame.Call(game, "ConfirmQuantity");
        StringAssert.StartsWith(TestGame.Get<string>(game, "_shopNotice"), "Not enough mesos.");
        for (int i = 0; i < Inventory.Capacity - 2; i++) Inventory.AddPiece(chara, chara.NewPlainPiece(ItemData.StarterHat));
        Open(ItemData.StarterTotem1, 2); // zero price, only space limits the purchase
        TestGame.Call(game, "ConfirmQuantity");
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));
        Open(ItemData.StarterTotem1, 1);
        TestGame.Call(game, "ConfirmQuantity");
        Assert.AreEqual("Your bag is full.", TestGame.Get<string>(game, "_shopNotice"));
    }

    [TestMethod]
    public void TheShopStocksTheStarterKit_AtItsWzPrice()
    {
        using var game = Game(new CharaSlot { Name = "hero", Mesos = 1 });
        var stock = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops")[Lento].Stock;
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        foreach (var (id, price, slot, _, reqLevel) in Starter)
        {
            Assert.IsTrue(stock.Contains(id), $"{id} is on the shelf");
            Assert.AreEqual(reqLevel, items[id].ReqLevel);
            Assert.AreEqual(slot, items[id].Slot, $"{id}: the exported slot");
            Assert.AreEqual(price, items[id].Price, $"{items[id].Name}: the WZ price");
        }
        CollectionAssert.AreEqual(new[] { ItemData.PowerElixir }, stock.Where(i => !Starter.Any(g => g.Id == i)).ToArray());
    }

    [TestMethod]
    public void PioAndLentoSellPowerElixirInsteadOfStarterPotions()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 5000 };
        using var game = Game(chara);
        var shops = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops");
        CollectionAssert.AreEqual(new[] { ItemData.PowerElixir, 1112200, 1112205 }, shops[10000].Stock);
        foreach (int npc in new[] { Lento, 10000 })
        {
            TestGame.Call(game, "OpenShop", npc);
            Buy(game, ItemData.PowerElixir);
        }
        Assert.AreEqual(0L, chara.Mesos);
        Assert.AreEqual(2, Inventory.Count(chara, "use", ItemData.PowerElixir));
    }

    [TestMethod]
    [DataRow(Lento, true)]
    [DataRow(11000, true)]
    [DataRow(21000, true)]
    [DataRow(10000, false)]
    public void ShopInteractionUsesTheKeeperFlag(int npc, bool direct)
    {
        foreach (bool byMouse in new[] { true, false })
        {
            using var game = Game(new CharaSlot { Name = "hero" });
            Interact(game, npc, byMouse);
            Assert.AreEqual(direct, TestGame.Get<bool>(game, "_showShop"), $"npc {npc}, byMouse {byMouse}: _showShop");
            Assert.AreEqual(direct ? 0 : npc, TestGame.Get<int>(game, "_talkNpc"), $"npc {npc}, byMouse {byMouse}: _talkNpc");
        }
    }

    [TestMethod]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void DirectKeeperShowsDialogueOnlyForReadyQuests(bool accepted, bool completed, bool dialogue)
    {
        foreach (bool byMouse in new[] { true, false })
        {
            var chara = new CharaSlot { Name = "hero", Level = 7 };
            using var game = Game(chara);
            var quests = TestGame.Get<Dictionary<int, QuestData>>(game, "_quests");
            quests.Add(1, new QuestData { QuestId = 1, Npc0 = Lento, Npc1 = Lento, Kills = { new QuestKill { Mob = 100000, Count = 1 } } });
            var log = new QuestLog(quests);
            TestGame.Set(game, "_questLog", log);
            if (accepted) Assert.IsTrue(log.Accept(chara, 1));
            if (completed) log.BumpKills(chara, 100000);
            Interact(game, Lento, byMouse);
            Assert.AreEqual(!dialogue, TestGame.Get<bool>(game, "_showShop"), $"byMouse {byMouse}, accepted {accepted}, completed {completed}: _showShop");
            Assert.AreEqual(dialogue ? Lento : 0, TestGame.Get<int>(game, "_talkNpc"), $"byMouse {byMouse}, accepted {accepted}, completed {completed}: _talkNpc");
        }
    }

    private static void Interact(MushTownGame game, int npc, bool byMouse)
    {
        var obj = new GameObject();
        obj.Add(new LifeStand { Game = game, Kind = 0, Id = npc });
        var spawn = new NpcSpawn { NpcId = npc };
        TestGame.Get<MapSession>(game, "_mapSession").NpcArts.Add(obj.Add(new NpcArt { Spawn = spawn }));
        // NPC hit testing only reads the image dimensions. Supply those without a graphics device.
        // Texture2D keeps its size in private fields; there is no graphics device, so an uninitialized object stands in and GC.SuppressFinalize turns its finalizer off.
        var type = typeof(Texture2D);
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(type);
        GC.SuppressFinalize(texture);
        type.GetField("width", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, 32);
        type.GetField("height", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, 32);
        TestGame.Get<TextureResources>(game, "_resources").Textures[$"npc/{npc}.png"] = texture;
        TestGame.Get<Dictionary<int, NpcData>>(game, "_npcs").Add(npc, new NpcData { NpcId = npc, StandDelays = { 100 }, StandOrigins = { new Origin(16, 32) } });
        if (byMouse)
        {
            TestGame.Call(game, "NpcClick", 0, -16);
            return;
        }

        var keys = new KeyboardState(Keys.Space);
        var mouse = new Point(100, 100);
        TestGame.Get<MinimapWindow>(game, "_minimap").Show = false; // this fixture has no map for the minimap to draw
        game.Input.Install(KeyDefaults.Table());
        game.Input.Poll(keys, mouse, false, false, 0);
        var frame = new FrameInput { Kb = keys, Mx = mouse.X, My = mouse.Y };
        TestGame.Call(game, "UpdateHudFrame", new GameTime(), frame);
    }

    [TestMethod]
    public void BuyingEachStarterPiece_TakesItsPrice_AndPutsOnePieceInTheBag()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1_000_000 };
        using var game = Game(chara);
        long mesos = chara.Mesos;
        var stock = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops")[Lento].Stock;
        foreach (var (id, price, _, flames, _) in Starter)
        {
            Assert.IsTrue(stock.Contains(id), $"{id} is on Lento's shelf");
            int before = Inventory.Count(chara, "equip", id);
            Buy(game, id);
            mesos -= price;
            Assert.AreEqual(mesos, chara.Mesos, $"{id}: the price is taken");
            Assert.AreEqual(before + 1, Inventory.Count(chara, "equip", id), $"{id}: one piece arrived");
            var piece = chara.GearBag!.Last(p => p?.ItemId == id)!;
            if (id == ItemData.StarterMedal || EquipSlots.IsTotem(id)) // a medal and a totem take no potential (enhance_rules.json): a plain piece
            {
                Assert.IsNull(piece.Enhance, $"{id}: no enhancement");
                continue;
            }
            Assert.AreEqual(PotentialGrade.Epic, piece.Enhance?.Grade, $"{id}: Epic potential");
            Assert.AreEqual(EquipEnhance.PotentialLines, piece.Enhance?.Potential.Count ?? 0, $"{id}: three potential lines");
            Assert.AreEqual(flames, piece.Enhance!.Flame.Count, $"{id}: flame lines");
        }
    }

    // Every piece a new character starts with can be bought here, so a destroyed one can be replaced (a new default piece must be put on the shelf).
    [TestMethod]
    public void EveryStarterEquip_IsOnTheShelf()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "shops", "3003100.json");
        var stock = System.Text.Json.JsonSerializer.Deserialize<ShopData>(File.ReadAllText(file))!.Stock;
        foreach (int id in ItemData.StarterEquips) Assert.IsTrue(stock.Contains(id), $"starter equip {id} is on Lento's shelf");
    }

    // A bought totem goes on like any other: into the first free totem box.
    [TestMethod]
    public void ABoughtTotem_Wears()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 1 };
        using var game = Game(chara);
        Buy(game, ItemData.StarterTotem1);
        var piece = chara.GearBag!.Single(p => p?.ItemId == ItemData.StarterTotem1)!;
        Assert.IsTrue(Progression.WearPiece(chara, piece.Uid, game.Items));
        Assert.AreEqual(1, chara.Gear!.Single().TotemBox);
    }

    [TestMethod]
    public void NotEnoughMesos_BuysNothing()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 63_999 };
        using var game = Game(chara);
        Buy(game, 1372207);
        Assert.AreEqual(63_999, chara.Mesos);
        Assert.AreEqual(0, Inventory.Count(chara, "equip", 1372207));
    }

    [TestMethod]
    public void ShopRows_TooltipTriggersOnlyOnLeftIconWell_NotOnTextArea()
    {
        var chara = new CharaSlot { Name = "hero", Mesos = 100_000 };
        Assert.IsTrue(Inventory.Add(chara, "use", 2000005, 3));
        using var game = Game(chara);
        var shopRow = typeof(MushTownGame).GetMethod("ShopRow", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var leftRow = (GameObject)shopRow.Invoke(game, new object?[] { new Rectangle(10, 10, 210, 45), false, 2000005, 2000005, "Power Elixir", 1, "100", "shopleft0", "use", (Action)(() => { }), null })!;
        var rightRow = (GameObject)shopRow.Invoke(game, new object?[] { new Rectangle(240, 10, 210, 45), true, 2000005, 2000005, "Power Elixir", 3, "50", "shopinv0", "use", (Action)(() => { }), null })!;
        var host = new GameObject();
        host.AddChild(leftRow);
        host.AddChild(rightRow);
        var scene = new Scene();
        scene.Add(host);
        scene.Layout();

        foreach (var row in new[] { leftRow, rightRow })
        {
            var r = row.Get<Rect>()!.Screen;
            // Hovering the left icon well shows ItemTip.
            scene.Hover(r.X + r.Height / 2, r.Y + r.Height / 2);
            Assert.IsNotNull(scene.Hovered?.Get<ItemTip>(), $"icon well must show ItemTip for {row.Get<Button>()!.LegacyId}");
            // Hovering the text/price region on the same row shows NO ItemTip, while preserving the row button hover/click target.
            scene.Hover(r.X + r.Height + 30, r.Y + r.Height / 2);
            Assert.IsNull(scene.Hovered?.Get<ItemTip>(), $"text area must not show ItemTip for {row.Get<Button>()!.LegacyId}");
            Assert.AreSame(row.Get<Button>(), scene.HoverButton, "text area must remain clickable on the row button");
        }
    }
}
