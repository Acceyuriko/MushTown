using System.Text.Json;
using System.Text.Json.Nodes;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class SaveTests
{
    [TestMethod]
    public void NewStore_ThreeSavesPreexist()
    {
        var store = new SaveStore();
        Assert.AreEqual(SaveStore.MaxSaves, store.Saves.Count);
        Assert.IsTrue(store.Saves.All(s => s != null && s.Slots.Count == SaveStore.MaxCharas));
    }

    [TestMethod]
    public void CreateChara_StartsWithTenBillionMesos()
    {
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);
        Assert.AreEqual(10_000_000_000L, chara.Mesos);
    }

    [TestMethod]
    public void Save_LoadsTenBillionMesos()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Mesos = 10_000_000_000L;
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(10_000_000_000L, loaded.Mesos);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_OldIntMesos_BecomesLong()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Mesos = 12345;
            store.Save(path);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"Mesos\":12345", "\"Mesos\":2147483647"));
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(2147483647L, loaded.Mesos);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void CreateChara_SixtySlots_NameUniquePerFile()
    {
        var store = new SaveStore();
        store.CreateChara(0, 0, "hero", 210);
        store.CreateChara(0, 1, "hero2", 210);
        store.CreateChara(0, 59, "hero60", 210);
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(0, 0, "other", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(0, 60, "other", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(0, -1, "neg", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(3, 0, "nosave", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(1, 0, "hero", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(1, 0, "bad name", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(1, 0, "", 210));
        Assert.ThrowsException<InvalidDataException>(() => store.CreateChara(1, 0, "toolongheroname", 210));
        var chara = store.Saves[0]!.Slots[0]!;
        Assert.AreEqual("hero", chara.Name);
        Assert.AreEqual(200, chara.Level);
        Assert.AreEqual(0, chara.Exp);
        Assert.AreEqual(Progression.FullPool, chara.Hp);
        Assert.AreEqual(Progression.FullPool, chara.Mp);
        Assert.AreEqual(20, chara.Use![ItemData.RedPotion]); // starter kit
        Assert.AreEqual(10, chara.Use[ItemData.BluePotion]);
        Assert.IsNull(chara.X);
        Assert.AreEqual(StarterSlots.Length, chara.Gear!.Count); // the Fire/Poison starter set
    }

    // The WZ slot of each starter piece and the window box it fills.
    private static readonly (int Id, string Slot, string Box)[] StarterSlots =
    {
        (1004230, "Cp", "hat"),
        (1052800, "MaPn", "top"),
        (1082609, "Gv", "gloves"),
        (1072968, "So", "shoes"),
        (1102719, "Sr", "cape"),
        (1372207, "Wp", "weapon"),
        (1190301, "Em", "emblem"),
        (1142100, "Me", "medal"),
        (1092089, "Si", "secondary"),
        (1672079, "Hc", "heart"),
        (1182306, "Ba", "badge"),
        (1202326, "To", "totem1"),
        (1202327, "To", "totem2"),
        (1202328, "To", "totem3"),
    };

    // The kit is the six Pensalir / Utgard pieces, the five no-boss-drop pieces of T-20261208115323 and the three Red Beryl totems of T-20261208121122.
    [TestMethod]
    public void CreateChara_WearsTheStarterKit()
    {
        var chara = new SaveStore().CreateChara(0, 0, "mage", 210);
        CollectionAssert.AreEqual(StarterSlots.Select(x => x.Id).ToArray(), chara.WornIds());
        Assert.IsTrue(chara.Gear!.All(p => p.Enhance == null)); // a new piece has no stars, flame or potential
        CollectionAssert.AreEqual(Enumerable.Range(1, StarterSlots.Length).ToArray(), chara.Gear!.Select(p => p.Uid).ToArray());
        Assert.AreEqual(StarterSlots.Length + 1, chara.NextUid);
        var defs = StarterSlots.ToDictionary(x => x.Id, x => new ItemData { ItemId = x.Id, Slot = x.Slot });
        foreach (var (id, _, box) in StarterSlots)
            Assert.IsTrue(EquipSlots.Accepts(box, id, defs), $"{id} fits {box}");
        Assert.AreEqual(0, chara.GearBag?.Count(p => p != null) ?? 0); // nothing extra goes in the bag
    }

    // A job with no kit throws instead of starting with nothing worn; the one playable class gets the whole kit. 110 is a
    // real job id (Hero) without a kit; a job that is not a job at all is the next test.
    [TestMethod]
    public void StarterKitOf_OtherClass_Throws()
    {
        CollectionAssert.AreEqual(ItemData.StarterEquips, ItemData.StarterEquipsOf(StatTables.FirePoisonMage));
        Assert.ThrowsException<NotSupportedException>(() => ItemData.StarterEquipsOf(110));
    }

    // A job with no table row has no stats: StatTables.Own throws, and CreateChara on the same job throws too (its kit
    // lookup comes first, so that is the guard that fires there).
    [TestMethod]
    public void JobWithoutATableRow_Throws()
    {
        var store = new SaveStore();
        Assert.ThrowsException<NotSupportedException>(() => StatTables.Own(230));
        Assert.ThrowsException<NotSupportedException>(() => store.CreateChara(0, 1, "bishop", 230));
    }

    [TestMethod]
    public void Save_Load_KeepsTheStarterKit()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-starter-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "mage", 210);
            store.Save(path);
            CollectionAssert.AreEqual(StarterSlots.Select(x => x.Id).ToArray(),
                SaveStore.Load(path).Saves[0]!.Slots[0]!.WornIds());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void CreateChara_GivesDefaultCoupons()
    {
        var store = new SaveStore();
        var chara = store.CreateChara(0, 0, "hero", 210);

        Assert.AreEqual(0, chara.Skin);
        Assert.AreEqual(ItemData.DefaultHair, chara.Hair);
        Assert.AreEqual(ItemData.DefaultFace, chara.Face);
        CollectionAssert.AreEquivalent(
            new[] { ItemData.HairCoupon, ItemData.FaceCoupon, ItemData.DefaultSkinItem }, chara.CashWorn);
        Assert.AreEqual(1, chara.DecBag![ItemData.HairCouponAlt]);
        Assert.AreEqual(1, chara.DecBag[ItemData.FaceCouponAlt]);
        CollectionAssert.AreEquivalent(
            new[] { ItemData.HairCouponAlt, ItemData.FaceCouponAlt }, chara.DecOrder!.Take(2).ToArray());
    }

    [TestMethod]
    public void Load_OldGenderField_Ignored()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-old-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", 210);
            store.Version = SaveStore.FormatVersion;
            string json = JsonSerializer.Serialize(store).Replace("\"Skin\":0,", "\"Female\":true,");
            StringAssert.Contains(json, "\"Female\":true");
            File.WriteAllText(path, json);

            var loaded = SaveStore.Load(path);
            Assert.AreEqual(0, loaded.Saves[0]!.Slots[0]!.Skin);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_Load_RoundtripsEveryEquipSlot()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-equips-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            var ids = new List<int>(ItemData.StarterEquips);
            ids.AddRange(DemoSlots.All.Select(x => x.Id).Where(id => !ItemData.StarterEquips.Contains(id)));
            ids.Add(ItemData.IslandRing);
            chara.Wear(ids.ToArray());
            store.Save(path);
            CollectionAssert.AreEqual(ids,
                SaveStore.Load(path).Saves[0]!.Slots[0]!.WornIds());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_Load_RoundtripsSkin()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-skin-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var old = store.CreateChara(0, 0, "hero", 210);
            old.CashWorn!.Remove(ItemData.DefaultSkinItem);
            old.Skin = 4;
            var bare = store.CreateChara(0, 1, "bare", 210);
            bare.CashWorn!.Remove(ItemData.DefaultSkinItem);
            store.Save(path);
            int id = ItemData.SkinItem(4);
            var defs = new Dictionary<int, ItemData> { [id] = new() { ItemId = id, Cash = true, Cosmetic = id } };
            for (int pass = 0; pass < 2; pass++)
            {
                store = SaveStore.Load(path);
                var hero = store.Saves[0]!.Slots[0]!;
                Assert.AreEqual(4, hero.Skin);
                CollectionAssert.AreEqual(new[] { id }, hero.CashWorn!.Where(ItemData.IsSkinItem).ToArray());
                Assert.AreEqual(0, Inventory.Count(hero, "dec", id));
                Assert.IsFalse(store.Saves[0]!.Slots[1]!.CashWorn!.Any(ItemData.IsSkinItem));
                store.Save(path);
            }
            var chara = store.Saves[0]!.Slots[0]!;
            Assert.IsTrue(Progression.TakeOffCashFashion(chara, id, defs));
            store.Save(path);
            chara = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(0, chara.Skin);
            Assert.IsFalse(chara.CashWorn!.Any(ItemData.IsSkinItem));
            Assert.AreEqual(1, Inventory.Count(chara, "dec", id));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void SkinTable_HasFortyThreeOfficialIds_AndLastSkinRoundtripsSave()
    {
        int[] heads = Enumerable.Range(0, CharaSlot.SkinCount).Select(CharaSlot.HeadId).ToArray();
        Assert.AreEqual(43, heads.Length);
        Assert.AreEqual(43, heads.Distinct().Count());
        CollectionAssert.AreEqual(new[] { 12000, 12001, 12002, 12003, 12011, 12012 }, heads.Take(6).ToArray());
        CollectionAssert.AreEqual(
            heads.Select(h => h - 10000).ToArray(),
            Enumerable.Range(0, CharaSlot.SkinCount).Select(CharaSlot.BodyId).ToArray());
        foreach (int excluded in new[] { 12005, 12041, 12050, 12051 })
            CollectionAssert.DoesNotContain(heads, excluded);

        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            int last = CharaSlot.SkinCount - 1;
            int lastId = ItemData.SkinItem(last);
            chara.Skin = last;
            chara.CashWorn!.RemoveAll(ItemData.IsSkinItem);
            chara.CashWorn.Add(lastId);
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(last, loaded.Skin);
            CollectionAssert.Contains(loaded.CashWorn, lastId);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_Load_RoundtripsJob()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "hero", 210);
            store.Save(path);
            Assert.AreEqual(210, SaveStore.Load(path).Saves[0]!.Slots[0]!.Job);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The dropped SP fields stay in old files: the reader ignores them and keeps the rest.
    [TestMethod]
    public void Load_SlotWithDroppedSpFields_ReadsTheRest()
    {
        var slot = JsonSerializer.Deserialize<CharaSlot>("""{"Name":"mage","Job":210,"Level":200,"Int":1018,"Sp":3,"SkillLv":{"1":2}}""")!;
        Assert.AreEqual(("mage", 210, 200, 1018L), (slot.Name, slot.Job, slot.Level, slot.Int));
    }

    [TestMethod]
    public void Load_OldSlot_MissingVitalsDefault()
    {
        var slot = System.Text.Json.JsonSerializer.Deserialize<CharaSlot>("""{"Name":"hero"}""")!;
        Assert.AreEqual(StatTables.FirePoisonMage, slot.Job); // the default job
        Assert.AreEqual(1, slot.Level);
        Assert.AreEqual(0, slot.Exp);
        Assert.AreEqual(Progression.MaxHp(1), slot.Hp);
        Assert.AreEqual(Progression.MaxMp(1), slot.Mp);
        Assert.IsNull(slot.Use); // pre-W10 saves never got the starter kit
    }

    [TestMethod]
    public void Load_OldSaveWithoutOrderLists_FailsLoud()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.Saves[0]!.Slots[0] = new CharaSlot { Name = "old" };
            store.Save(path);
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_ShortOrderLists_FailsLoud()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.Saves[0]!.Slots[0] = new CharaSlot
            {
                Name = "short",
                UseOrder = new List<int>(),
                GearBag = new List<EquipPiece?>(),
                CashOrder = new List<int>(),
                DecOrder = new List<int>(),
            };
            store.Save(path);
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void DeleteChara_ClearsSlot()
    {
        var store = new SaveStore();
        store.CreateChara(0, 0, "hero", 210);
        store.DeleteChara(0, 0);
        Assert.IsNull(store.Saves[0]!.Slots[0]);
        store.DeleteChara(0, 0); // deleting an empty slot is a no-op
        Assert.ThrowsException<InvalidDataException>(() => store.DeleteChara(0, 60));
        Assert.ThrowsException<InvalidDataException>(() => store.DeleteChara(0, -1));
        store.CreateChara(0, 0, "hero", 210); // the freed name is reusable
        Assert.AreEqual("hero", store.Saves[0]!.Slots[0]!.Name);
    }

    [TestMethod]
    public void DeleteChara_CompactsSlotsInOrder()
    {
        var store = new SaveStore();
        store.CreateChara(0, 0, "a", 210);
        store.CreateChara(0, 1, "b", 210);
        store.CreateChara(0, 2, "c", 210);
        store.DeleteChara(0, 1); // b goes: c slides left, no gap
        Assert.AreEqual("a", store.Saves[0]!.Slots[0]!.Name);
        Assert.AreEqual("c", store.Saves[0]!.Slots[1]!.Name);
        Assert.IsNull(store.Saves[0]!.Slots[2]);
        store.DeleteChara(0, 0); // a goes: c slides to the front
        Assert.AreEqual("c", store.Saves[0]!.Slots[0]!.Name);
        Assert.IsNull(store.Saves[0]!.Slots[1]);
    }

    [TestMethod]
    public void Save_Load_RoundtripsPosition()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(1, 0, "hero", 210);
            chara.Map = 20000;
            chara.X = 300;
            chara.Y = 400;
            chara.Exp = 12;
            chara.Hp = 40;
            store.Save(path);
            Assert.IsFalse(File.Exists(path + ".tmp")); // atomic write leaves no tmp behind
            var back = SaveStore.Load(path);
            var slot = back.Saves[1]!.Slots[0]!;
            Assert.AreEqual(20000, slot.Map);
            Assert.AreEqual(300, slot.X);
            Assert.AreEqual(400, slot.Y);
            Assert.AreEqual(12, slot.Exp);
            Assert.AreEqual(40, slot.Hp);
            Assert.AreEqual(20, slot.Use![ItemData.RedPotion]); // int-keyed dict roundtrips
            Assert.AreEqual(10, slot.Use[ItemData.BluePotion]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_TrimsTrailingEmptySlots()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 1, "hero", 210);
            store.Save(path);
            // slot 1 kept, slots 2-59 trimmed; load pads back to 60
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var slots = doc.RootElement.GetProperty("Saves")[0].GetProperty("Slots");
            Assert.AreEqual(2, slots.GetArrayLength()); // [null, character]: the tail is gone
            Assert.AreEqual("hero", slots[1].GetProperty("Name").GetString());
            var back = SaveStore.Load(path);
            Assert.AreEqual(SaveStore.MaxCharas, back.Saves[0]!.Slots.Count);
            Assert.AreEqual("hero", back.Saves[0]!.Slots[1]!.Name);
            Assert.IsNull(back.Saves[0]!.Slots[2]);
            Assert.IsNull(back.Saves[0]!.Slots[59]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_MissingFile_StartsEmpty()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        var store = SaveStore.Load(path);
        Assert.AreEqual(SaveStore.MaxSaves, store.Saves.Count);
        Assert.IsTrue(store.Saves.All(s => s != null && s.Slots.All(h => h == null))); // saves exist, characters don't
    }

    [TestMethod]
    public void Save_Load_RoundtripsQuests()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Quests.Add(90001);
            chara.QuestsDone.Add(90002);
            chara.QuestKills["90001:0"] = 2;
            chara.QuestHelper.Add(90001);
            store.Save(path);
            var slot = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.IsTrue(slot.Quests.Contains(90001));
            Assert.IsTrue(slot.QuestsDone.Contains(90002));
            Assert.AreEqual(2, slot.QuestKills["90001:0"]);
            Assert.IsTrue(slot.QuestHelper.Contains(90001));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_Load_RoundtripsKeyPresets()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.KeyPresets = new List<Dictionary<string, string>>
            {
                new() { ["I"] = "Inventory", ["D1"] = "Skill:2101004", ["D2"] = "Item:2000000" },
                new() { ["S"] = "Stat" },
                new(),
            };
            chara.ActivePreset = 1;
            store.Save(path);
            var slot = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            var presets = slot.KeyPresets!;
            Assert.AreEqual(1, slot.ActivePreset);
            Assert.AreEqual("Inventory", presets[0]["I"]);
            Assert.AreEqual("Skill:2101004", presets[0]["D1"]);
            Assert.AreEqual("Item:2000000", presets[0]["D2"]);
            Assert.AreEqual("Stat", presets[1]["S"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_MissingDirectory_CreatesIt()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "saves.json");
        try
        {
            var store = new SaveStore();
            store.Save(path); // first run: data/ does not exist yet
            Assert.IsNotNull(SaveStore.Load(path).Saves[0]);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [TestMethod]
    public void Load_BadJson_Throws()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{not json");
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Save_Load_RoundtripsCashFashion()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-cashfashion-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.CashWorn = new List<int> { 1701000, 1040001 };

            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;

            CollectionAssert.AreEqual(new[] { 1701000, 1040001 }, loaded.CashWorn);
            CollectionAssert.AreEqual(chara.WornIds(), loaded.WornIds());
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_ShortFile_PadsWithSaves()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            // a short outer array: Load pads saves and slots back to the caps
            var source = new SaveStore();
            var chara = source.CreateChara(0, 0, "hero", 210);
            File.WriteAllText(path, "{\"Version\":" + SaveStore.FormatVersion + ",\"Saves\":[null,{\"Slots\":[" + JsonSerializer.Serialize(chara) + "]}]}");
            var store = SaveStore.Load(path);
            Assert.AreEqual(SaveStore.MaxSaves, store.Saves.Count);
            Assert.IsNotNull(store.Saves[0]);
            Assert.IsNotNull(store.Saves[2]);
            Assert.IsTrue(store.Saves[0]!.Slots.All(h => h == null));
            Assert.AreEqual(SaveStore.MaxCharas, store.Saves[1]!.Slots.Count);
            var loaded = store.Saves[1]!.Slots[0]!;
            Assert.AreEqual("hero", loaded.Name);
            Assert.IsNotNull(loaded.CashWorn);
            Assert.IsNull(store.Saves[1]!.Slots[1]);
            Assert.AreEqual(Inventory.Capacity, loaded.UseOrder!.Count);
            Assert.AreEqual(Inventory.Capacity, loaded.GearBag!.Count);
            Assert.AreEqual(Inventory.Capacity, loaded.CashOrder!.Count);
            Assert.AreEqual(Inventory.Capacity, loaded.DecOrder!.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_CorruptShape_ThrowsInvalidData()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{"Version":2,"Saves":null}""");
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
            File.WriteAllText(path, """{"Version":2,"Saves":[null,null,null,null]}""");
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
            File.WriteAllText(path, """{"Version":2,"Saves":[{"Slots":null}]}""");
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
            // 61 slots breaks the 60 cap (4 nulls would just pad back up)
            string over = string.Join(",", Enumerable.Repeat("null", 61));
            File.WriteAllText(path, """{"Version":2,"Saves":[{"Slots":[""" + over + """]}]}""");
            Assert.ThrowsException<InvalidDataException>(() => SaveStore.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void CreateChara_Level200_AllApOnTheMainStat()
    {
        var store = new SaveStore();
        Assert.ThrowsException<NotSupportedException>(() => store.CreateChara(0, 0, "hero", 999)); // a job with no row: no default main stat
        Assert.IsNull(store.Saves[0]!.Slots[0]); // and no character is made
        Assert.AreEqual(1014, Progression.StartAp);
        var mage = store.CreateChara(0, 1, "mage", 210); // Fire/Poison: INT
        Assert.AreEqual((200, 0L), (mage.Level, mage.Exp));
        Assert.AreEqual((4L, 4L, 1018L, 4L), (mage.Str, mage.Dex, mage.Int, mage.Luk));
        Assert.AreEqual((210, 450001000), (mage.Job, mage.Map)); // Fire/Poison, born in Nameless Town
        Assert.IsNull(mage.X); // never played: the map's own spawn point
        Assert.AreEqual(Progression.FullPool, mage.Hp);
        Assert.AreEqual(Progression.FullPool, mage.Mp);
        Assert.AreEqual(SaveStore.NewCharaMesos, mage.Mesos);
    }

    [TestMethod]
    public void Save_Load_RoundtripsLevelApAndMesos()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "mage", 210);
            store.Save(path);
            var charas = SaveStore.Load(path).Saves[0]!.Slots;
            Assert.AreEqual((200, 0L, 4L, 4L, 1018L, 4L, SaveStore.NewCharaMesos),
                (charas[0]!.Level, charas[0]!.Exp, charas[0]!.Str, charas[0]!.Dex, charas[0]!.Int, charas[0]!.Luk, charas[0]!.Mesos));
            Assert.AreEqual((210, 450001000, SaveStore.NewCharaMesos), (charas[0]!.Job, charas[0]!.Map, charas[0]!.Mesos));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_OtherFormatVersion_IsVoid_NoThrow()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            store.CreateChara(0, 0, "old", 210);
            string json = JsonSerializer.Serialize(store);
            // number 0 is any file from before the version field; another number is void too
            File.WriteAllText(path, json);
            Assert.IsTrue(SaveStore.Load(path).Saves.All(s => s!.Slots.All(h => h == null)));
            Assert.AreEqual(json, File.ReadAllText(path + ".old")); // the void file is kept, not lost
            File.WriteAllText(path, json.Replace("\"Version\":0", "\"Version\":" + (SaveStore.FormatVersion + 1)));
            Assert.IsTrue(SaveStore.Load(path).Saves.All(s => s!.Slots.All(h => h == null)));
            File.WriteAllText(path, json.Replace("\"Version\":0,", "")); // no number at all
            var loaded = SaveStore.Load(path);
            Assert.AreEqual(SaveStore.MaxSaves, loaded.Saves.Count);
            Assert.IsTrue(loaded.Saves.All(s => s!.Slots.All(h => h == null)));
            loaded.CreateChara(0, 0, "old", 210); // the slot and the name are free again
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".old");
        }
    }

    [TestMethod]
    public void Save_RoundtripsTheHyperLevels()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Level = 250; // 894 points cover the 610 the two levels cost
            chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[2]] = 7, [HyperStat.Terms[13]] = 15 };
            store.Save(path);
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!;
            Assert.AreEqual(2, loaded.Hyper!.Count);
            Assert.AreEqual(7, HyperStat.LevelOf(loaded, HyperStat.Terms[2]));
            Assert.AreEqual(15, HyperStat.LevelOf(loaded, HyperStat.Terms[13]));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Load_OldSaveWithoutHyper_HasEveryTermAtZero()
    {
        string path = Path.Combine(Path.GetTempPath(), $"saves-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SaveStore();
            var chara = store.CreateChara(0, 0, "hero", 210);
            chara.Hyper = new Dictionary<int, int> { [HyperStat.Terms[0]] = 3 };
            store.Save(path);
            // a file from before the field: the property is simply not there
            var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            node["Saves"]![0]!["Slots"]![0]!.AsObject().Remove("Hyper");
            File.WriteAllText(path, node.ToJsonString());
            var loaded = SaveStore.Load(path).Saves[0]!.Slots[0]!; // FormatVersion does not change: the field is additive
            Assert.IsNull(loaded.Hyper);
            Assert.AreEqual(0, HyperStat.LevelOf(loaded, HyperStat.Terms[0]));
            Assert.AreEqual(HyperStat.Points(loaded.Level), HyperStat.Left(loaded));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
