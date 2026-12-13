using System.Text.Json.Nodes;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class PetPotionTests
{
    private static ItemData Def(int id, long hp = 0, long mp = 0, int hpR = 0, int mpR = 0) =>
        new() { ItemId = id, Hp = hp, Mp = mp, HpR = hpR, MpR = mpR };

    private static readonly ItemData Red = Def(ItemData.RedPotion, hp: 50);
    private static readonly ItemData Blue = Def(ItemData.BluePotion, mp: 100);
    private static readonly ItemData Elixir = Def(ItemData.PowerElixir, hpR: 100, mpR: 100);

    private static CharaSlot Summoned()
    {
        var chara = new CharaSlot { Name = "hero", Hp = 500, Mp = 500 };
        chara.PetSlots = [new CashPiece { ItemId = 5002197, Uid = 1, Cell = -1 }, null, null];
        return chara;
    }

    [TestMethod]
    public void RegisterFillsOneBoxWithAPotionOfThatPoolAndCostsNoBottle()
    {
        var chara = Summoned();
        Assert.IsTrue(Inventory.Add(chara, "use", ItemData.RedPotion, 5));
        Assert.IsTrue(PetPotion.Register(chara, true, Red));
        Assert.AreEqual(ItemData.RedPotion, chara.PetHpPotion);
        Assert.AreEqual(0, chara.PetMpPotion, "the MP box stays empty");
        Assert.AreEqual(5, Inventory.Count(chara, "use", ItemData.RedPotion), "registering costs no bottle");
        Assert.IsFalse(PetPotion.Register(chara, false, Red), "a red potion restores no MP");
        Assert.AreEqual(0, chara.PetMpPotion);
        Assert.IsFalse(PetPotion.Register(chara, true, Blue), "a blue potion restores no HP");
        Assert.AreEqual(ItemData.RedPotion, chara.PetHpPotion, "a refused potion replaces nothing");
    }

    [TestMethod]
    public void ReplaceAndClearChangeOneBoxOnly()
    {
        var chara = Summoned();
        Assert.IsTrue(PetPotion.Register(chara, true, Red));
        Assert.IsTrue(PetPotion.Register(chara, false, Blue));
        Assert.IsTrue(PetPotion.Register(chara, true, Elixir)); // a potion that restores both replaces the HP one
        Assert.AreEqual(ItemData.PowerElixir, chara.PetHpPotion);
        Assert.AreEqual(ItemData.BluePotion, chara.PetMpPotion);
        PetPotion.Clear(chara, true);
        Assert.AreEqual(0, chara.PetHpPotion);
        Assert.AreEqual(ItemData.BluePotion, chara.PetMpPotion, "clearing HP leaves MP registered");
        PetPotion.Clear(chara, false);
        Assert.AreEqual(0, chara.PetMpPotion);
    }

    [TestMethod]
    public void ADoublePotionGoesInBothBoxes()
    {
        var chara = Summoned();
        Assert.IsTrue(PetPotion.Register(chara, true, Elixir));
        Assert.IsTrue(PetPotion.Register(chara, false, Elixir));
        Assert.AreEqual(ItemData.PowerElixir, chara.PetHpPotion);
        Assert.AreEqual(ItemData.PowerElixir, chara.PetMpPotion);
    }

    [TestMethod]
    public void UnderIsStrictlyBelowTheThreshold()
    {
        var chara = Summoned();
        chara.PetHpThreshold = 50;
        chara.PetMpThreshold = 50;
        chara.Hp = 500;
        chara.Mp = 500;
        Assert.IsFalse(PetPotion.Under(chara, true, 1000, 1000), "at the threshold the pet drinks nothing");
        Assert.IsFalse(PetPotion.Under(chara, false, 1000, 1000));
        chara.Hp = 499;
        chara.Mp = 501;
        Assert.IsTrue(PetPotion.Under(chara, true, 1000, 1000));
        Assert.IsFalse(PetPotion.Under(chara, false, 1000, 1000), "the two pools are read apart");
        chara.PetHpThreshold = 0; // threshold 0 never drinks (an old save)
        chara.Hp = 1;
        Assert.IsFalse(PetPotion.Under(chara, true, 1000, 1000));
        chara.PetHpThreshold = 100;
        chara.Hp = 999;
        Assert.IsTrue(PetPotion.Under(chara, true, 1000, 1000));
        chara.Hp = 1000; // a full pool never drinks
        Assert.IsFalse(PetPotion.Under(chara, true, 1000, 1000));
    }

    [TestMethod]
    public void SummonedNeedsAPetInASlot()
    {
        Assert.IsFalse(PetPotion.Summoned(new CharaSlot()), "an old save has no pet slots");
        Assert.IsFalse(PetPotion.Summoned(new CharaSlot { PetSlots = [null, null, null] }));
        Assert.IsTrue(PetPotion.Summoned(Summoned()));
    }

    [TestMethod]
    public void OldSaveHasNoRegistrationAndNewOnesSurviveReload()
    {
        string path = Path.Combine(Path.GetTempPath(), $"pet-potion-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", 210);
            store.Save(path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            var slot = json["Saves"]![0]!["Slots"]![0]!.AsObject();
            slot.Remove("PetHpPotion");
            slot.Remove("PetMpPotion");
            File.WriteAllText(path, json.ToJsonString());
            store = SaveStore.Load(path);
            var chara = store.Saves[0]!.Slots[0]!;
            Assert.AreEqual(0, chara.PetHpPotion);
            Assert.AreEqual(0, chara.PetMpPotion);
            chara.PetHpPotion = ItemData.RedPotion;
            chara.PetMpPotion = ItemData.PowerElixir;
            store.Save(path);
            chara = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(ItemData.RedPotion, chara.PetHpPotion);
            Assert.AreEqual(ItemData.PowerElixir, chara.PetMpPotion);
        }
        finally { File.Delete(path); }
    }
}
