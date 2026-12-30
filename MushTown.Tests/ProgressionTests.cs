using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class ProgressionTests
{
    [TestMethod]
    public void ExpNext_LinearCurve()
    {
        Assert.AreEqual(35, Progression.ExpNext(1));
        Assert.AreEqual(115, Progression.ExpNext(5));
        Assert.AreEqual(215, Progression.ExpNext(10));
    }

    [TestMethod]
    public void Vitals_GrowPerLevel()
    {
        // The Fire/Poison Mage (the default job): 50 + 16 x (level - 1) + 300 HP, 5 + 22 x (level - 1) + 700 MP.
        Assert.AreEqual(350, Progression.MaxHp(1));
        Assert.AreEqual(366, Progression.MaxHp(2));
        Assert.AreEqual(494, Progression.MaxHp(10));
        Assert.AreEqual(705, Progression.MaxMp(1));
        Assert.AreEqual(727, Progression.MaxMp(2));
        // A job with no row of its own gets the JobProfile defaults: 50 + 28 x (level - 1) + 700 HP, 5 + 12 x (level - 1) + 300 MP.
        Assert.AreEqual(750, Progression.MaxHp(1, 999));
        Assert.AreEqual(1002, Progression.MaxHp(10, 999));
        Assert.AreEqual(305, Progression.MaxMp(1, 999));
        Assert.AreEqual(317, Progression.MaxMp(2, 999));
    }

    // The design values of research/hp-mp.md section 7.3 at level 200.
    [TestMethod]
    public void Vitals_At200_UnknownJobAndFirePoisonMage()
    {
        Assert.AreEqual(6322, Progression.MaxHp(200, 999)); // a job with no row
        Assert.AreEqual(2693, Progression.MaxMp(200, 999));
        Assert.AreEqual(3534, Progression.MaxHp(200, StatTables.FirePoisonMage));
        Assert.AreEqual(5083, Progression.MaxMp(200, StatTables.FirePoisonMage));
    }

    // Base + the max-level job skills + Heroic (the default passives that touch HP/MP are Heroic only here:
    // no equipment, no Link, no Union, no trait). WZ skill values; the base is a design value.
    [TestMethod]
    public void MaxHpMp_At200_WithJobSkillsAndHeroic()
    {
        var heroic = DefaultPassives.All.Where(m => m.Label.StartsWith("Heroic") && m.Key is StatKey.MAX_HP or StatKey.MAX_MP);
        var mage = StatAggregator.Aggregate(StatTables.Vitals(StatTables.FirePoisonMage, 200).Concat(WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 200, 0)).Concat(heroic));
        Assert.AreEqual(3_734, mage.IntValue(StatKey.MAX_HP)); // 3534 + 200
        Assert.AreEqual(35_019, mage.IntValue(StatKey.MAX_MP)); // floor((5083 + 120 x 200 + 100) x 1.20)
    }

    // Everything the game adds without equipment at level 200: Vitals + every default passive
    // (Heroic, the Links, the Union, the traits). Hyper Stats are 0 and left out.
    [TestMethod]
    public void MaxHpMp_At200_WithDefaultPassives()
    {
        var mage = StatAggregator.Aggregate(StatTables.Vitals(StatTables.FirePoisonMage, 200).Concat(WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 200, 0)).Concat(DefaultPassives.All));
        Assert.AreEqual(20_611, mage.IntValue(StatKey.MAX_HP)); // floor((3534 + 12200) x 1.31)
        Assert.AreEqual(50_674, mage.IntValue(StatKey.MAX_MP)); // floor((5083 + 24000 + 9600) x 1.31)
    }

    // The 500,000 cap stays on the new records.
    [TestMethod]
    public void MaxHpMp_StayCapped()
    {
        var huge = StatAggregator.Aggregate(StatTables.Vitals(StatTables.FirePoisonMage, 5_000).Concat(WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 5_000, 0)));
        Assert.AreEqual(500_000, huge.IntValue(StatKey.MAX_MP));
    }

    // The hover lists the skill group of max MP: the per-level points and the percent, named by their source group.
    [TestMethod]
    public void MaxMp_SourcesShowTheSkillPointsAndPercent()
    {
        var mage = StatAggregator.Aggregate(StatTables.Vitals(StatTables.FirePoisonMage, 200).Concat(WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 200, 0)));
        var lines = StatDisplay.Sources(mage, 1); // row 1 is MP
        Assert.IsTrue(lines.Any(l => l.Label == "Skill" && !l.Bucket && l.Value == 24_000));
        Assert.IsTrue(lines.Any(l => l.Label == "Skill" && l.Bucket && l.Value == 20));
    }

    // The Fire/Poison Mage has no HP skill of his own: the HP hover lists the default passives, the flat points and the percent apart.
    [TestMethod]
    public void MaxHp_FirePoisonMage_SourcesShowTheFlatAndPercentSkillRecords()
    {
        var mage = StatAggregator.Aggregate(StatTables.Vitals(StatTables.FirePoisonMage, 200).Concat(WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 200, 0)).Concat(DefaultPassives.All));
        var lines = StatDisplay.Sources(mage, 0); // row 0 is HP
        Assert.IsTrue(lines.Any(l => l.Label == "Skill" && !l.Bucket && l.Value == 3_950)); // Heroic 200 + Monster Park Potion 2000 + Pirate Blessing 1750
        Assert.IsTrue(lines.Any(l => l.Label == "Skill" && l.Bucket && l.Value == 25)); // Iron Will 20 + Focus Spirit 5
    }

    // A worn equip with incMHP / incMMP adds flat max HP/MP, and the hover lists it under the Equipment group.
    [TestMethod]
    public void WornEquip_AddsFlatMaxHpMp_AndShowsAsEquipmentSource()
    {
        var gear = new Dictionary<int, ItemData> { [1] = new ItemData { ItemId = 1, Slot = "Ri", MaxHp = 70, MaxMp = 55 } };
        var worn = ItemData.EquipBonus(new List<int> { 1 }, gear);
        var baseMods = StatTables.Vitals(StatTables.FirePoisonMage, 200).Concat(WzSkillStats.Modifiers(WzSkillTests.FirePoisonPassives(), 200, 0)).ToList();
        var bare = StatAggregator.Aggregate(baseMods);
        var mods = baseMods.Concat(new[]
        {
            new StatModifier(StatKey.MAX_HP, StatValueType.FLAT, worn.hp, StatSource.Equipment),
            new StatModifier(StatKey.MAX_MP, StatValueType.FLAT, worn.mp, StatSource.Equipment),
        });
        var dressed = StatAggregator.Aggregate(mods);
        Assert.AreEqual(bare.IntValue(StatKey.MAX_HP) + 70, dressed.IntValue(StatKey.MAX_HP));
        Assert.IsTrue(dressed.IntValue(StatKey.MAX_MP) >= bare.IntValue(StatKey.MAX_MP) + 55); // the MP Boost percent multiplies it too
        Assert.IsTrue(StatDisplay.Sources(dressed, 0).Any(l => l.Label == "Equipment" && !l.Bucket && l.Value == 70));
        Assert.IsTrue(StatDisplay.Sources(dressed, 1).Any(l => l.Label == "Equipment" && !l.Bucket && l.Value == 55));
    }

    [TestMethod]
    public void Vitals_AboveInt_StayLong()
    {
        var chara = new CharaSlot
        {
            Name = "hero",
            Level = 500_000_000,
            Hp = 1_000_000_000L,
            Mp = 1_000_000_000L,
            Use = new Dictionary<int, int> { [ItemData.RedPotion] = 1 },
        };
        Assert.IsTrue(Progression.MaxHp(chara.Level) > int.MaxValue);
        Assert.IsTrue(Progression.MaxMp(chara.Level) > int.MaxValue);
        Assert.IsTrue(Progression.UsePotion(chara, ItemData.RedPotion, 2_000_000_000L, 2_000_000_000L,
            Progression.MaxHp(chara.Level), Progression.MaxMp(chara.Level)));
        Assert.IsTrue(chara.Hp > int.MaxValue);
        Assert.IsTrue(chara.Mp > int.MaxValue);
    }

    [TestMethod]
    public void PanelRange_BeginnerIs2to7()
    {
        var s = StatAggregator.Aggregate(new[]
        {
            new StatModifier(StatKey.STR, StatValueType.FLAT, 4, StatSource.Skill),
            new StatModifier(StatKey.DEX, StatValueType.FLAT, 4, StatSource.Skill),
            new StatModifier(StatKey.ATT, StatValueType.FLAT, Progression.WeaponAtk, StatSource.Skill),
        });
        var job = new JobProfile(StatKey.STR, StatKey.DEX, WeaponType.Default);
        Assert.AreEqual((2L, 7L), DamageChain.PanelRange(s, job));
    }

    [TestMethod]
    public void ApplyExp_LevelsUpWithAutoStats()
    {
        var chara = new CharaSlot { Name = "hero" }; // Job 210: Fire/Poison, main stat INT
        Assert.AreEqual(0, Progression.ApplyExp(chara, 34, Progression.MaxHp(1), Progression.MaxMp(1)));
        Assert.AreEqual(1, chara.Level);
        Assert.AreEqual(34, chara.Exp);
        Assert.AreEqual(1, Progression.ApplyExp(chara, 1, Progression.MaxHp(2), Progression.MaxMp(2))); // 35 = ExpNext(1)
        Assert.AreEqual(2, chara.Level);
        Assert.AreEqual(0, chara.Exp);
        Assert.AreEqual((4L, 4L, 9L, 4L), (chara.Str, chara.Dex, chara.Int, chara.Luk)); // +5 INT, nothing else
        Assert.AreEqual(Progression.MaxHp(2), chara.Hp); // refilled
        Assert.AreEqual(Progression.MaxMp(2), chara.Mp);
    }

    // The auto AP goes to the main stat of the job, looked up in the job table; a job with no row throws (no default stat).
    [TestMethod]
    public void ApplyExp_JobWithoutARow_Throws()
    {
        var chara = new CharaSlot { Name = "hero", Job = 999 };
        Assert.ThrowsException<NotSupportedException>(() => Progression.ApplyExp(chara, 35, 100, 100));
        Assert.AreEqual(0, Progression.ApplyExp(new CharaSlot { Name = "hero", Job = 999 }, 34, 100, 100)); // no level-up, no lookup
    }

    // A job without a row throws at the first level-up, before the level, the AP or the pools change (the EXP award itself is already added).
    [TestMethod]
    public void ApplyExp_JobWithoutARow_LeavesTheCharacterAsItWas()
    {
        var chara = new CharaSlot { Name = "hero", Job = 999, Level = 5, Exp = 10 };
        Assert.ThrowsException<NotSupportedException>(() => Progression.ApplyExp(chara, 1_000, 100, 100));
        Assert.AreEqual((5, 1_010L, 4L, 4L, 4L, 4L), (chara.Level, chara.Exp, chara.Str, chara.Dex, chara.Int, chara.Luk)); // 10 + 1000 EXP, nothing else changed
    }

    // The start AP and the level-up AP are put on a stat by the same function: a new Fire/Poison character and a character that levels up both gain on INT.
    [TestMethod]
    public void StartAp_AndLevelAp_SameStat()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        Assert.AreEqual((4L, 4L, 4L + Progression.StartAp, 4L), (chara.Str, chara.Dex, chara.Int, chara.Luk));
        Progression.ApplyExp(chara, Progression.ExpNext(chara.Level), 100, 100);
        Assert.AreEqual((4L, 4L, 4L + Progression.StartAp + Progression.ApPerLevel, 4L), (chara.Str, chara.Dex, chara.Int, chara.Luk));
    }

    // The official table (MapleStory Wiki Experience/Leveling Tables, oldid=547329, "EXP to Next Level"; .dsh/research/drop-tables.md 2.1 has 200..240).
    [TestMethod]
    public void ExpNext_OfficialTable_200To299()
    {
        Assert.AreEqual(2_207_026_470L, Progression.ExpNext(200));
        Assert.AreEqual(2_471_869_646L, Progression.ExpNext(201));
        Assert.AreEqual(7_344_309_856L, Progression.ExpNext(210));
        Assert.AreEqual(22_662_686_461L, Progression.ExpNext(220));
        Assert.AreEqual(56_071_749_123L, Progression.ExpNext(230));
        Assert.AreEqual(102_283_220_442L, Progression.ExpNext(240));
        Assert.AreEqual(105_351_717_055L, Progression.ExpNext(241));
        Assert.AreEqual(186_579_825_808L, Progression.ExpNext(250));
        Assert.AreEqual(5_412_465_491_853L, Progression.ExpNext(270));
        Assert.AreEqual(1_737_759_854_037_637L, Progression.ExpNext(299));
        for (int level = 201; level < Progression.MaxLevel; level++)
            Assert.IsTrue(Progression.ExpNext(level) > Progression.ExpNext(level - 1), $"level {level}");
        // The interval totals of the research page: the table has no typo.
        long Sum(int from, int to) => Enumerable.Range(from, to - from).Sum(l => Progression.ExpNext(l));
        Assert.AreEqual(38_730_522_783L, Sum(200, 210));
        Assert.AreEqual(125_808_438_490L, Sum(210, 220));
        Assert.AreEqual(130_327_195_096L, Sum(220, 225));
        Assert.AreEqual(204_998_840_774L, Sum(225, 230));
        Assert.AreEqual(297_692_531_192L, Sum(230, 235));
        Assert.AreEqual(402_066_679_822L, Sum(235, 240));
        Assert.AreEqual(934_222_328_907_651L, Sum(240, 290)); // checked by hand against the rows of the wiki page
        Assert.AreEqual(935_421_953_115_808L, Sum(200, 290));
    }

    // Outside the table: below 200 the old linear curve stays; at the top level (300) the bar never fills.
    [TestMethod]
    public void ExpNext_OutsideTheTable()
    {
        Assert.AreEqual(3_995L, Progression.ExpNext(199));
        Assert.AreEqual(300, Progression.MaxLevel);
        Assert.AreEqual(long.MaxValue, Progression.ExpNext(300));
    }

    // 299 to 300: the EXP left over is dropped; at 300 no EXP is taken, so Exp is always 0.
    [TestMethod]
    public void ApplyExp_299To300_ThenNoMoreLevels()
    {
        var chara = new CharaSlot { Name = "hero", Level = 299 };
        Assert.AreEqual(1, Progression.ApplyExp(chara, 2 * Progression.ExpNext(299), 100, 100)); // twice the need: the other half is dropped
        Assert.AreEqual((300, 0L), (chara.Level, chara.Exp));
        Assert.AreEqual(0, Progression.ApplyExp(chara, 1_000_000_000_000_000_000L, 100, 100));
        Assert.AreEqual((300, 0L), (chara.Level, chara.Exp));
        Assert.AreEqual(long.MaxValue, Progression.ExpNext(300));
    }

    // The bar width stays in long math: the biggest EXP need is level 299's 1.7e15, and 1366 x 1.7e15 fits in a long. Level 300 has Exp 0.
    [TestMethod]
    public void BarWidth_ExpOfLevel299And300()
    {
        Assert.AreEqual(682, SceneMath.BarWidth(1366, Progression.ExpNext(299) / 2, Progression.ExpNext(299)));
        Assert.AreEqual(1365, SceneMath.BarWidth(1366, Progression.ExpNext(299) - 1, Progression.ExpNext(299)));
        Assert.AreEqual(0, SceneMath.BarWidth(1366, 0, long.MaxValue));
    }

    [TestMethod]
    public void ApplyExp_At200_UsesTheOfficialTable()
    {
        var chara = new CharaSlot { Name = "hero", Level = Progression.StartLevel };
        Assert.AreEqual(0, Progression.ApplyExp(chara, 1_103_513_235, Progression.MaxHp(201), Progression.MaxMp(201))); // half of 2,207,026,470
        Assert.AreEqual((200, 1_103_513_235L), (chara.Level, chara.Exp));
        Assert.AreEqual(1, Progression.ApplyExp(chara, 1_103_513_235, Progression.MaxHp(201), Progression.MaxMp(201)));
        Assert.AreEqual((201, 0L), (chara.Level, chara.Exp));
        var fresh = new CharaSlot { Name = "hero", Level = Progression.StartLevel };
        Assert.AreEqual(1, Progression.ApplyExp(fresh, 2_207_026_470, Progression.MaxHp(201), Progression.MaxMp(201)));
        Assert.AreEqual((201, 0L), (fresh.Level, fresh.Exp));
    }

    [TestMethod]
    public void ClampPools_NewCharaStartsFull_OldPoolsKeepTheirValue()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", 210);
        Progression.ClampPools(chara, 29_358, 9_546); // the first frame in the game
        Assert.AreEqual((29_358L, 9_546L), (chara.Hp, chara.Mp));
        var old = new CharaSlot { Name = "old", Hp = 1_000, Mp = 200 };
        Progression.ClampPools(old, 29_358, 9_546); // a loaded character is never healed
        Assert.AreEqual((1_000L, 200L), (old.Hp, old.Mp));
        Progression.ClampPools(old, 500, 100); // a smaller max pulls the pools down
        Assert.AreEqual((500L, 100L), (old.Hp, old.Mp));
    }

    [TestMethod]
    public void ApplyExp_BigAward_LevelsTwice()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.AreEqual(2, Progression.ApplyExp(chara, 100, Progression.MaxHp(3), Progression.MaxMp(3))); // 35 + 55 = 90, 10 left
        Assert.AreEqual(3, chara.Level);
        Assert.AreEqual(10, chara.Exp);
        Assert.AreEqual((4L, 4L, 14L, 4L), (chara.Str, chara.Dex, chara.Int, chara.Luk));
    }

    [TestMethod]
    public void UsePotion_DrinksAndHeals()
    {
        var chara = new CharaSlot { Name = "hero", Hp = 10 };
        chara.Use = new Dictionary<int, int> { { ItemData.RedPotion, 2 } };
        Assert.IsTrue(Progression.UsePotion(chara, ItemData.RedPotion, 50, 0,
            50, 5));
        Assert.AreEqual(50, chara.Hp); // clamped to the max the caller gives
        Assert.AreEqual(1, chara.Use[ItemData.RedPotion]);
        Assert.IsFalse(Progression.UsePotion(chara, ItemData.RedPotion, 50, 0,
            50, 5)); // full pool: nothing happens
        Assert.AreEqual(1, chara.Use[ItemData.RedPotion]);
    }

    [TestMethod]
    public void UsePotion_EmptyOrMissing_ReturnsFalse()
    {
        var chara = new CharaSlot { Name = "hero", Hp = 10 }; // Use null (pre-W10 save)
        Assert.IsFalse(Progression.UsePotion(chara, ItemData.RedPotion, 50, 0,
            50, 5));
        chara.Use = new Dictionary<int, int> { { ItemData.RedPotion, 1 } };
        Assert.IsFalse(Progression.UsePotion(chara, ItemData.BluePotion, 0, 100,
            50, 5)); // not in the bag
        Assert.IsTrue(Progression.UsePotion(chara, ItemData.RedPotion, 50, 0,
            50, 5));
        Assert.IsFalse(chara.Use.ContainsKey(ItemData.RedPotion)); // the last bottle leaves no zero behind
    }

    [TestMethod]
    public void UsePotion_Blue_HealsMp()
    {
        var chara = new CharaSlot { Name = "hero", Mp = 1 };
        chara.Use = new Dictionary<int, int> { { ItemData.BluePotion, 1 } };
        Assert.IsTrue(Progression.UsePotion(chara, ItemData.BluePotion, 0, 100,
            50, 5));
        Assert.AreEqual(5, chara.Mp); // clamped to the max the caller gives
    }

    // Level-up refills and potions both use the max supplied by the caller.
    [TestMethod]
    public void ApplyExp_RefillsToGivenMax()
    {
        var chara = new CharaSlot { Name = "hero" };
        Assert.AreEqual(1, Progression.ApplyExp(chara, 35, 160, 90_000)); // a mage's max MP is far over the base formula
        Assert.AreEqual(160, chara.Hp);
        Assert.AreEqual(90_000, chara.Mp); // the MP refill is the caller's max too
    }

    [TestMethod]
    public void UsePotion_HealsToGivenMax()
    {
        var chara = new CharaSlot { Name = "hero", Hp = 10 };
        chara.Use = new Dictionary<int, int> { { ItemData.RedPotion, 1 } };
        Assert.IsTrue(Progression.UsePotion(chara, ItemData.RedPotion, 50, 0, 60, 5));
        Assert.AreEqual(60, chara.Hp);
    }

    private static Dictionary<int, ItemData> EquipDefs() => new()
    {
        [ItemData.Mop] = new ItemData { ItemId = ItemData.Mop, Slot = "Wp", Atk = 47 },
        [1442000] = new ItemData { ItemId = 1442000, Slot = "Wp", Atk = 32 },
        [ItemData.BambooRing] = new ItemData { ItemId = ItemData.BambooRing, Slot = "Ri", NameTag = 58 },
        [ItemData.InkRing] = new ItemData { ItemId = ItemData.InkRing, Slot = "Ri", NameTag = 59 },
    };

    // Wearing swaps the same-slot piece out; wearing the worn id again is a
    // no-op (out and back in); empty bags do nothing.
    [TestMethod]
    public void WearPiece_SwapsSameSlot()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(1442000).Bag(ItemData.Mop);
        Assert.IsTrue(chara.WearId(ItemData.Mop, EquipDefs()));
        CollectionAssert.AreEqual(new[] { ItemData.Mop }, chara.WornIds());
        Assert.AreEqual(1, chara.BagCount(1442000)); // the axe swapped out
        Assert.AreEqual(0, chara.BagCount(ItemData.Mop));

        chara.Bag(ItemData.Mop);
        Assert.IsTrue(chara.WearId(ItemData.Mop, EquipDefs()));
        CollectionAssert.AreEqual(new[] { ItemData.Mop }, chara.WornIds());
        Assert.AreEqual(1, chara.BagCount(ItemData.Mop)); // out and back in

        Assert.IsTrue(Inventory.RemovePiece(chara, chara.GearBag!.First(p => p?.ItemId == 1442000)!.Uid));
        Assert.IsFalse(chara.WearId(1442000, EquipDefs())); // not in the bag
    }

    // Every demo slot uses the same generic one-piece rule as weapons.
    [TestMethod]
    public void WearPiece_EveryDemoSlotSwapsSameSlot()
    {
        foreach (var (id, slot, _) in DemoSlots.All)
        {
            if (EquipSlots.IsMultiSlot(slot)) continue; // multi-slot equips fill empty boxes first (tested in MultiSlotEquipTests)
            int oldId = id + 1_000_000;
            var defs = new Dictionary<int, ItemData>
            {
                [id] = new() { ItemId = id, Slot = slot },
                [oldId] = new() { ItemId = oldId, Slot = slot },
            };
            var chara = new CharaSlot { Name = "hero" }.Wear(oldId).Bag(id);

            Assert.IsTrue(chara.WearId(id, defs), $"wear {id} ({slot})");
            CollectionAssert.AreEqual(new[] { id }, chara.WornIds(), $"{slot} should replace {oldId}");
            Assert.AreEqual(1, chara.BagCount(oldId), $"{slot} old item should return to the bag");
            Assert.AreEqual(0, chara.BagCount(id), $"{slot} new item should leave the bag");
        }
    }

    // Four ring fingers coexist: wearing a second distinct ring fills ring2
    // instead of swapping the first out, and both coexist with the weapon.
    [TestMethod]
    public void WearPiece_RingsSwapOneFinger()
    {
        var chara = new CharaSlot { Name = "hero" }.Bag(ItemData.Mop, ItemData.BambooRing, ItemData.InkRing);
        Assert.IsTrue(chara.WearId(ItemData.Mop, EquipDefs()));
        Assert.IsTrue(chara.WearId(ItemData.BambooRing, EquipDefs()));
        Assert.AreEqual(2, chara.Gear!.Count);
        Assert.IsTrue(chara.WearId(ItemData.InkRing, EquipDefs()));
        Assert.AreEqual(3, chara.Gear.Count);
        CollectionAssert.Contains(chara.WornIds(), ItemData.Mop);
        CollectionAssert.Contains(chara.WornIds(), ItemData.BambooRing);
        CollectionAssert.Contains(chara.WornIds(), ItemData.InkRing);
        Assert.AreEqual(0, chara.BagCount(ItemData.BambooRing)); // stays worn in ring1
    }

    // A top, pants and overall share the body area: an overall takes both
    // boxes and sends the top and pants back to the bag.
    [TestMethod]
    public void WearPiece_OverallTakesTopAndPants()
    {
        var defs = new Dictionary<int, ItemData>
        {
            [1] = new() { ItemId = 1, Slot = "Ma" },
            [2] = new() { ItemId = 2, Slot = "Pn" },
            [3] = new() { ItemId = 3, Slot = "MaPn" },
        };
        var chara = new CharaSlot { Name = "hero" }.Wear(1, 2).Bag(3);

        Assert.IsTrue(chara.WearId(3, defs));
        CollectionAssert.AreEqual(new[] { 3 }, chara.WornIds());
        Assert.AreEqual(1, chara.BagCount(1));
        Assert.AreEqual(1, chara.BagCount(2));
    }

    // A full bag must not eat the second old piece when an overall takes
    // both a top and pants.
    [TestMethod]
    public void WearPiece_OverallFullBagKeepsOldPieces()
    {
        var defs = new Dictionary<int, ItemData>
        {
            [1] = new() { ItemId = 1, Slot = "Ma" },
            [2] = new() { ItemId = 2, Slot = "Pn" },
            [3] = new() { ItemId = 3, Slot = "MaPn" },
        };
        var chara = new CharaSlot { Name = "hero" }.Wear(1, 2);
        Inventory.Ensure(chara);
        for (int i = 0; i < Inventory.Capacity - 1; i++)
            Assert.IsTrue(TestGear.AddPlain(chara, 1000 + i, 1));
        Assert.IsTrue(TestGear.AddPlain(chara, 3, 1));

        Assert.IsFalse(chara.WearId(3, defs));
        CollectionAssert.AreEqual(new[] { 1, 2 }, chara.WornIds());
        Assert.AreEqual(1, Inventory.Count(chara, "equip", 3));
    }

    // Wearing a top or pants under an overall swaps the overall back out.
    [TestMethod]
    public void WearPiece_TopAndPantsSwapOutOverall()
    {
        var defs = new Dictionary<int, ItemData>
        {
            [1] = new() { ItemId = 1, Slot = "Ma" },
            [2] = new() { ItemId = 2, Slot = "Pn" },
            [3] = new() { ItemId = 3, Slot = "MaPn" },
        };
        var chara = new CharaSlot { Name = "hero" }.Wear(3).Bag(1, 2);

        Assert.IsTrue(chara.WearId(1, defs));
        CollectionAssert.AreEqual(new[] { 1 }, chara.WornIds());
        Assert.AreEqual(1, chara.BagCount(3));
        Assert.IsTrue(chara.WearId(2, defs));
        CollectionAssert.AreEqual(new[] { 1, 2 }, chara.WornIds());
        Assert.AreEqual(1, chara.BagCount(3));
    }

    // Takeoff returns every demo piece to the bag; unworn slots do nothing.
    [TestMethod]
    public void TakeOffPiece_EveryDemoSlotReturnsToBag()
    {
        foreach (var (id, slot, _) in DemoSlots.All)
        {
            var chara = new CharaSlot { Name = "hero" }.Wear(id);

            Assert.IsTrue(chara.TakeOffId(id), $"take off {id} ({slot})");
            Assert.AreEqual(0, chara.Gear!.Count, $"{slot} should be empty");
            Assert.AreEqual(1, chara.BagCount(id), $"{slot} should return to the bag");
        }
    }

    [TestMethod]
    public void TakeOffPiece_ReturnsToBag()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(ItemData.Mop);
        Assert.IsFalse(chara.TakeOffId(1442000)); // not worn
        Assert.IsTrue(chara.TakeOffId(ItemData.Mop));
        Assert.AreEqual(0, chara.Gear!.Count);
        Assert.AreEqual(1, chara.BagCount(ItemData.Mop));
        Assert.IsFalse(chara.TakeOffId(ItemData.Mop)); // already off
        Assert.IsFalse(new CharaSlot { Name = "nobody" }.WearId(ItemData.Mop, EquipDefs())); // no bag
    }

    [TestMethod]
    public void TakeOffPiece_FullBag_StaysWorn()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(ItemData.Mop).Bag(Enumerable.Range(0, Inventory.Capacity).Select(n => 1300000 + n).ToArray());

        Assert.IsFalse(chara.TakeOffId(ItemData.Mop));
        Assert.AreEqual(1, chara.Gear!.Count);
        Assert.AreEqual(0, chara.BagCount(ItemData.Mop));
    }

    // T-20261213205906: a worn piece lands in the EQUIP cell asked for, and leaves the doll only when it landed.
    [TestMethod]
    public void TakeOffPieceTo_ChosenCell_Succeeds()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(ItemData.Mop);
        int uid = chara.Gear!.Single().Uid;

        Assert.IsTrue(Progression.TakeOffPieceTo(chara, uid, 17));
        Assert.AreEqual(0, chara.Gear!.Count);
        Assert.AreEqual(uid, Inventory.PieceAt(chara, 17)!.Uid);
        Assert.AreEqual(1, Inventory.Used(chara, "equip"));
    }

    [TestMethod]
    public void TakeOffPieceTo_TakenCellOrBadCell_StaysWorn()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(ItemData.Mop).Bag(1300000);
        int uid = chara.Gear!.Single().Uid;
        int taken = Enumerable.Range(0, Inventory.Capacity).First(i => Inventory.PieceAt(chara, i) != null);

        Assert.IsFalse(Progression.TakeOffPieceTo(chara, uid, taken));
        Assert.IsFalse(Progression.TakeOffPieceTo(chara, uid, -1));
        Assert.IsFalse(Progression.TakeOffPieceTo(chara, uid, Inventory.Capacity));
        Assert.AreEqual(1, chara.Gear!.Count);
        Assert.AreEqual(1300000, Inventory.PieceAt(chara, taken)!.ItemId);
        Assert.AreEqual(1, Inventory.Used(chara, "equip"));
    }

    [TestMethod]
    public void TakeOffPieceTo_FullBag_StaysWorn()
    {
        var chara = new CharaSlot { Name = "hero" }.Wear(ItemData.Mop).Bag(Enumerable.Range(0, Inventory.Capacity).Select(n => 1300000 + n).ToArray());
        int uid = chara.Gear!.Single().Uid;

        for (int cell = 0; cell < Inventory.Capacity; cell++) Assert.IsFalse(Progression.TakeOffPieceTo(chara, uid, cell));
        Assert.AreEqual(1, chara.Gear!.Count);
        Assert.AreEqual(Inventory.Capacity, Inventory.Used(chara, "equip"));
    }
}
