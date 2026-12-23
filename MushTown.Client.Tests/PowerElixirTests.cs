using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class PowerElixirTests
{
    private const int Elixir = ItemData.PowerElixir;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ExportedElixirFillsBothPools(bool quickSlot)
    {
        var chara = new CharaSlot { Name = "hero", Level = 7, Hp = 1, Mp = 1 };
        using var game = TestGame.Loaded("power-elixir.png", chara);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(0, new MapData()); // a drink reads the map's potion cooldown (none here)
        Assert.IsTrue(Inventory.Add(chara, "use", Elixir, 1));
        var item = game.Items[Elixir];
        Assert.AreEqual(100, item.HpR);
        Assert.AreEqual(100, item.MpR);
        Assert.AreEqual(2500L, item.Price);
        Assert.AreEqual("item/2000005.png", item.Image);
        TestGame.Call(game, "RefreshStats");
        long maxHp = (long)TestGame.Call(game, "MaxHpNow")!;
        long maxMp = (long)TestGame.Call(game, "MaxMpNow")!;
        if (quickSlot)
        {
            game.Input.Install(new() { ["D1"] = $"Item:{Elixir}" });
            game.Input.Poll(new KeyboardState(Keys.D1), Point.Zero, false, false, 0);
            TestGame.Call(game, "ItemHeld", true);
        }
        else
        {
            var hand = new CarryHand();
            Assert.AreEqual(HandAct.Moved, hand.Click(chara, "use", Elixir, game.Items, maxHp, maxMp, 0, 0));
            Assert.AreEqual(HandAct.Drank, hand.Click(chara, "use", Elixir, game.Items, maxHp, maxMp, 100, 0));
        }
        Assert.AreEqual(maxHp, chara.Hp);
        Assert.AreEqual(maxMp, chara.Mp);
        Assert.AreEqual(0, Inventory.Count(chara, "use", Elixir));
    }

    [TestMethod]
    public void RecoveryLimitAppliesToEachPool()
    {
        var chara = new CharaSlot { Hp = 200, Mp = 300 };
        var item = new ItemData { ItemId = Elixir, HpR = 100, MpR = 100 };
        Assert.IsTrue(Inventory.Add(chara, "use", Elixir, 1));
        Assert.IsTrue(Progression.UsePotion(chara, item, 2_000_000, 1_500_000));
        Assert.AreEqual(1_000_199L, chara.Hp);
        Assert.AreEqual(1_000_299L, chara.Mp);
    }
}
