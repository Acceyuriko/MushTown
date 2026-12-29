namespace MushTown.Tests;

using System.Globalization;
using MushTown.Server;
using MushTown.Shared;

// T-20261114000523: the ARC numbers, the Arcane Force map multiplier and the Arcane Symbol drop
// (research/character-stats.md 3.13 and 9, research/drop-tables.md 2.4 and 2.5).
[TestClass]
public class ArcaneSystemTests
{
    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    [TestMethod]
    public void Arc_LevelTable_FitsTheResearch()
    {
        Assert.AreEqual(30, ArcaneSymbol.Arc(1));
        Assert.AreEqual(120, ArcaneSymbol.Arc(10));
        Assert.AreEqual(220, ArcaneSymbol.Arc(20));
        Assert.AreEqual(300, ArcaneSymbol.MainStat(1));
        Assert.AreEqual(1200, ArcaneSymbol.MainStat(10));
        Assert.AreEqual(2200, ArcaneSymbol.MainStat(20));
    }

    // The upgrade cost is level x level + 11, and 1 to 20 costs 2,679 symbols.
    [TestMethod]
    public void NextLevelCost_IsLevelSquaredPlusEleven_OneToTwentyTotals2679()
    {
        Assert.AreEqual(12, ArcaneSymbol.NextLevelCost(1));
        Assert.AreEqual(372, ArcaneSymbol.NextLevelCost(19));
        int total = 0;
        for (int level = 1; level < 20; level++)
            total += ArcaneSymbol.NextLevelCost(level);
        Assert.AreEqual(2679, total);
    }

    // Six symbols at level 1 give ARC 180 and main stat 1800.
    [TestMethod]
    public void EquippedSymbols_AddUp()
    {
        var equipped = ArcaneSymbol.ItemIds.Select(id => new ArcaneSymbolSlot { ItemId = id, Level = 1 }).ToList();
        Assert.AreEqual(180, ArcaneSymbol.TotalArc(equipped));
        Assert.AreEqual(1800, ArcaneSymbol.TotalMainStat(equipped));
    }

    // The equipped symbols as stat modifiers: the ARC as a flat value, the main stat as a final fixed value that a percent
    // does not touch (SymbolStats, shaped like WornGear.Modifiers).
    [TestMethod]
    public void SymbolStats_GiveTheArc_AndAFinalMainStat()
    {
        var job = StatTables.Job(StatTables.FirePoisonMage);
        var one = new List<ArcaneSymbolSlot> { new() { ItemId = 1712001, Level = 1 } };
        var stats = StatAggregator.Aggregate(SymbolStats.Modifiers(one, job));
        Assert.AreEqual(30, stats.IntValue(StatKey.ARCANE_POWER));
        Assert.AreEqual(300, stats.IntValue(job.Main));

        var percent = SymbolStats.Modifiers(one, job).Append(new StatModifier(job.Main, StatValueType.PERCENT, 50, StatSource.Base));
        Assert.AreEqual(300, StatAggregator.Aggregate(percent).IntValue(job.Main)); // 50% of 0 base: the 300 stays
    }

    // The table of research/character-stats.md 3.13: the share of the barrier decides the multiplier. Every edge of the nine
    // bands, with a barrier of 100 so the ARC is the percent met.
    [DataTestMethod]
    [DataRow(0, 0.1)]
    [DataRow(9, 0.1)]
    [DataRow(10, 0.3)]
    [DataRow(29, 0.3)]
    [DataRow(30, 0.6)]
    [DataRow(49, 0.6)]
    [DataRow(50, 0.7)]
    [DataRow(69, 0.7)]
    [DataRow(70, 0.8)]
    [DataRow(99, 0.8)]
    [DataRow(100, 1.0)]
    [DataRow(109, 1.0)]
    [DataRow(110, 1.1)]
    [DataRow(129, 1.1)]
    [DataRow(130, 1.3)]
    [DataRow(149, 1.3)]
    [DataRow(150, 1.5)]
    [DataRow(400, 1.5)]
    public void MapMultiplier_TableOf313(int percentMet, double expected) =>
        Assert.AreEqual(expected, DamageChain.MapMultiplier(100, percentMet), 1e-9); // barrierArc 100: ARC = percent

    [TestMethod]
    public void MapMultiplier_RoundsTheShareDown_AndNoBarrierMeansNoForce()
    {
        Assert.AreEqual(0.6, DamageChain.MapMultiplier(30, 14), 1e-9);  // 46.66% -> 46
        Assert.AreEqual(0.7, DamageChain.MapMultiplier(30, 15), 1e-9);  // exactly 50%
        Assert.AreEqual(1.0, DamageChain.MapMultiplier(0, 0), 1e-9);    // a map with no barrierArc: no modifier
        Assert.AreEqual(1.0, DamageChain.MapMultiplier(0, 500), 1e-9);
    }

    // The multiplier is a step of the one chain: the same hit on a barrier 30 map with ARC 15 (50%) is 70% of the hit on a
    // map without a barrier.
    [TestMethod]
    public void Calculate_AppliesTheMapMultiplier()
    {
        var build = new Build(1000, 0, 200, 0, 0, Level: 200);
        long plain = DamageChain.Calculate(build, 0.5, 0.9, 0.1, 200).TotalDamage;
        long weak = DamageChain.Calculate(build, 0.5, 0.9, 0.1, 200, barrierArc: 30, playerArc: 15).TotalDamage;
        Assert.AreEqual(plain * 0.7, weak, 1.0);
    }

    // Through the server pipeline: the same attack on a map whose barrier is 30 lands weaker when the Build carries ARC 15.
    [TestMethod]
    public void Resolve_ScalesTheDamageByTheMapBarrier()
    {
        var build = new Build(1000, 0, 200, 0, 0, Level: 200);
        long Hit(int barrier, int arc)
        {
            var mob = new Mob { Uid = 2, Map = 7, Level = 200, Def = 0.1, Hp = 1_000_000_000_000, MaxHp = 1_000_000_000_000 };
            var pipeline = new HitPipeline(_ => throw new InvalidOperationException("no file"), new List<Mob> { mob }, (_, _, _, _) => { }, _ => { },
                _ => barrier);
            var attack = new HitPipeline.Attack { Build = build with { Arc = arc }, Rng = new Random(8), Skill = 1000, Pct = 100, Segments = 1 };
            return pipeline.Resolve(new[] { mob }, attack)[0].Damage;
        }
        long plain = Hit(0, 0);
        Assert.AreEqual(plain, Hit(30, 30)); // 100% of the barrier: no change
        Assert.AreEqual(plain * 0.7, Hit(30, 15), 1.0); // 50%: -30%
        Assert.AreEqual(plain * 1.5, Hit(30, 60), 1.0); // 200%: +50%
    }

    // The Build carries the ARC over the wire (the server reads it for the map multiplier).
    [TestMethod]
    public void Build_CarriesTheArc()
    {
        var build = new Build(1000, 100, 200, 0, 0, Level: 200, Arc: 180);
        var frame = Net.Encode(Net.Build, w => Net.WriteBuild(w, build));
        var payload = new NetReader().Feed(frame, frame.Length).Single();
        Assert.AreEqual(build, Net.ReadBuild(new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1))));
    }

    // The twelve areas of the repo table (T-20261229213208): the six main areas with their symbols and 1x chances, the
    // three branch areas reusing a main symbol at the main chance, and the last three islands with symbol 0 (no island
    // symbol). Maps are the actual ids of plans/arcane-river-maps.csv (the nodestone_target rows), never a prefix.
    [TestMethod]
    public void SymbolTable_HasTheTwelveAreasOfTheRiver()
    {
        var data = ServerAssets.LoadJson<ArcaneSymbolDropData>(Path.Combine(Root, "drops", "symbols", "arcane.json"));
        Assert.AreEqual(12, data.Areas.Count);
        var expected = new (int Symbol, double Chance, int Maps)[]
        {
            (1712001, 0.006828, 25), (1712002, 0.005281, 20), (1712003, 0.006361, 18),
            (1712004, 0.005141, 26), (1712005, 0.004018, 17), (1712006, 0.001400, 15),
            (1712001, 0.006828, 21), (1712002, 0.005281, 21), (1712006, 0.001400, 21),
            (0, 0, 18), (0, 0, 19), (0, 0, 19),
        };
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i].Symbol, data.Areas[i].Symbol, $"area {i}");
            Assert.AreEqual(expected[i].Chance, data.Areas[i].BaseChance1x, 1e-9, $"area {i}");
            Assert.AreEqual(expected[i].Maps, data.Areas[i].Maps.Count, $"area {i}");
        }
        var all = data.Areas.SelectMany(a => a.Maps).ToList();
        Assert.AreEqual(240, all.Count);
        Assert.AreEqual(240, all.Distinct().Count(), "no map belongs to two areas");
        CollectionAssert.Contains(all, 450001010);
        CollectionAssert.Contains(all, 450014020); // Reverse City, the first branch area
        CollectionAssert.Contains(all, 450012020); // Limina, a no-symbol island
    }

    // An old-shape table (a symbol area with no Maps list) fails at load, named, instead of loading silently
    // and dropping no symbol on any map. An empty Areas list (the test fixture's shape) stays legal.
    [TestMethod]
    public void SymbolTable_OldShapeAreaWithNoMaps_ThrowsAtLoad()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops("""{"Areas":[{"Name":"Old Shape","Symbol":1712001,"BaseChance1x":0.05}]}""");
        var ex = Assert.ThrowsException<InvalidDataException>(() => new SymbolDrops(assets.Dir));
        Assert.IsTrue(ex.Message.Contains("Old Shape"), ex.Message);
    }

    // T-20261221002830: the symbol follows the same rule as every item. The 1x table chance is multiplied by the drop factor, a
    // whole 100% is a sure drop, the remainder rolls once, and a chance above 100% pays more than one.
    [TestMethod]
    public void SymbolRoll_UsesTheDropMultiplier_AndPaysEveryWholeHundred()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops(OneArea(0.5));
        var symbols = new SymbolDrops(assets.Dir);
        Assert.AreEqual((1712001, 1), symbols.Roll(450001010, new FixedRandom(0.49), 1), "50%: the remainder rolls");
        Assert.AreEqual((0, 0), symbols.Roll(450001010, new FixedRandom(0.5), 1), "50%: exactly at the chance misses");
        Assert.AreEqual((1712001, 2), symbols.Roll(450001010, new FixedRandom(0.99), 4), "200%: two sure drops");
        Assert.AreEqual((1712001, 2), symbols.Roll(450001010, new FixedRandom(0.5), 5), "250%: two sure, the 50% remainder misses");
        Assert.AreEqual((1712001, 3), symbols.Roll(450001010, new FixedRandom(0.49), 5), "250%: two sure, the 50% remainder pays");
    }

    // The roll picks the area by the actual map id listed in the table; a map that is not listed pays nothing,
    // whatever its id prefix, at any drop factor.
    [TestMethod]
    public void SymbolRoll_UsesTheAreaOfTheMap()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops(OneArea(0.05));
        var symbols = new SymbolDrops(assets.Dir);
        Assert.AreEqual((1712001, 1), symbols.Roll(450001010, new FixedRandom(0.0), 1));
        Assert.AreEqual((0, 0), symbols.Roll(450001999, new FixedRandom(0.0), 10000), "an unlisted map pays nothing, not its old prefix");
        Assert.AreEqual((0, 0), symbols.Roll(450001010, new FixedRandom(0.25), 5));
        Assert.AreEqual((0, 0), symbols.Roll(450002010, new FixedRandom(0.0), 1), "another area pays its own symbol, not this one");
        Assert.AreEqual((0, 0), symbols.Roll(100000000, new FixedRandom(0.0), 1));
        Assert.AreEqual((0, 0), symbols.Roll(180000108, new FixedRandom(0.0), 10000), "an off-river map pays nothing at any factor");
    }

    // Every area of the real table, end to end: one kill on the area's first listed map pays that area's symbol in
    // DropKill; the last three islands pay none of the six island symbols. At factor 1000 (world DropRate 100 x
    // +90000 Drop%) every main chance is a sure drop and the 0.99 roll misses the remainder and the stone curve.
    [TestMethod]
    public void TwelveAreas_EachKillDropsItsSymbol_AndTheLastThreeIslandsDropNone()
    {
        var data = ServerAssets.LoadJson<ArcaneSymbolDropData>(Path.Combine(Root, "drops", "symbols", "arcane.json"));
        Assert.AreEqual(12, data.Areas.Count);
        using var assets = new TempAssets();
        assets.AddSymbolDrops(File.ReadAllText(Path.Combine(Root, "drops", "symbols", "arcane.json")));
        foreach (int symbol in new[] { ItemData.Nodestone, 1712001, 1712002, 1712003, 1712004, 1712005, 1712006 })
            assets.AddItem(symbol); // the drop layout reads the icon width
        assets.AddMob(100000, 1, 0, 0, speed: 1, level: 200);
        assets.AddDrops(100000, "[]", 0, 0); // an empty table: only the symbol judgement can pay an island symbol
        foreach (var area in data.Areas)
            assets.AddMap(area.Maps[0], """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        var world = new MobWorld(assets.Dir, new WorldRates(5, 10, 100));
        var build = Progression.Beginner.WithPassive(RewardStats.DropPct, 90000);
        foreach (var area in data.Areas)
        {
            int map = area.Maps[0];
            world.EnterMap(map);
            var hit = world.Strike(map, -50, 100, true, new FixedRandom(0.99), build).Single();
            Assert.AreEqual(0L, hit.HpLeft, $"{area.Name} map {map}");
            var drops = world.DropsOn(map);
            if (area.Symbol == 0)
                Assert.IsFalse(drops.Any(d => d.Id is >= 1712001 and <= 1712006), $"{area.Name} map {map} drops no island symbol");
            else
                Assert.IsTrue(drops.Any(d => d.Id == area.Symbol), $"{area.Name} map {map} drops {area.Symbol}");
        }
    }

    // The whole path on a branch map: Reverse City pays Vanishing Journey's symbol, judged by the actual map in DropKill.
    [TestMethod]
    public void Kill_OnABranchMap_DropsTheMainAreasSymbol()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops(File.ReadAllText(Path.Combine(Root, "drops", "symbols", "arcane.json")));
        assets.AddSettings("""{"Bgm":10,"Sfx":12,"ExpRate":100,"DropRate":10}""");
        assets.AddStrikeSkill(1000);
        assets.AddItem(1712001); // the drop layout reads the icon width
        assets.AddMap(450014020, """[{"MobId":100000,"X":100,"Cy":100}]""", """[{"X1":-1000,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1, 0, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(450014020);
        world.Rates = new WorldRates(10, 10, 100);
        var build = new Build(1000, 0, 200, 0, 0, Level: 200).WithPassive(RewardStats.DropPct, 2500);
        var hits = world.SkillStrike(450014020, 0, 100, true, new FixedRandom(0.4), build, 1000, 100);
        Assert.AreEqual(0, hits.Single().HpLeft);
        Assert.AreEqual(1, world.DropsOn(450014020).Count(d => d.Kind == DropKind.Item && d.Id == 1712001),
            "100x Drop, +25% Drop at 0.6828% = 85.35%; the 0.4 roll pays one Reverse City symbol (1712001)");
    }

    // The whole path: a kill rolls the symbol with the same drop multiplier as every item (T-20261221002830: not the EXP rate, the
    // character's Drop% included) and can drop more than one symbol. The server judges the roll; the client only receives the drops.
    [TestMethod]
    public void Kill_OnAnAreaMap_DropsItsSymbol()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops(OneArea(0.05));
        assets.AddSettings("""{"Bgm":10,"Sfx":12,"ExpRate":100,"DropRate":10}""");
        assets.AddStrikeSkill(1000);
        assets.AddItem(1712001); // the drop layout reads the icon width
        assets.AddMap(450001010, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100000,"X":500,"Cy":100}]""", """[{"X1":-1000,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1, 0, 0, speed: 1, level: 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(450001010);
        var build = new Build(1000, 0, 200, 0, 0, Level: 200);
        var hits = world.SkillStrike(450001010, 0, 100, true, new FixedRandom(0.6), build, 1000, 100);
        Assert.AreEqual(1, hits.Count);
        Assert.AreEqual(0, hits[0].HpLeft);
        Assert.IsFalse(world.DropsOn(450001010).Any(d => d.Id == 1712001), "10x Drop at 5% = 50%; 0.6 misses, and 100x EXP is not used");
        world.Rates = new WorldRates(10, 1, 100);
        var boosted = build.WithPassive(RewardStats.DropPct, 2500);
        hits = world.SkillStrike(450001010, 400, 100, true, new FixedRandom(0.4), boosted, 1000, 100);
        Assert.AreEqual(0, hits.Single().HpLeft);
        Assert.AreEqual(6, world.DropsOn(450001010).Count(d => d.Kind == DropKind.Item && d.Id == 1712001),
            "100x Drop, +25% Drop at 5% = 625%: six sure symbols, the 25% remainder misses; one kill can pay more than one");
    }

    // The exported def of a symbol: the level 1 numbers of the formula, no slot (a pickup goes by AreaOf into the matching ARC
    // slot).
    [TestMethod]
    public void SymbolDef_HasTheNumbersOfTheFormula_AndNoSlot()
    {
        string file = Path.Combine(Root, "assets", "item", "1712001.json");
        if (!File.Exists(file))
        {
            Assert.Inconclusive("needs exported assets (run: dotnet run --project MushTown.Exporter -- symbols)");
            return;
        }
        var def = ServerAssets.LoadJson<ItemData>(file);
        Assert.IsNull(def.Slot);
        Assert.AreEqual(ArcaneSymbol.Arc(1), def.Arc);
        Assert.AreEqual(0, ArcaneSymbol.AreaOf(def.ItemId));
    }

    // One area of the drop table: Vanishing Journey's symbol on the 450001010 map, with the 1x chance given.
    private static string OneArea(double chance)
    {
        string text = chance.ToString(CultureInfo.InvariantCulture);
        return $$"""{"Areas":[{"Name":"A","Symbol":1712001,"BaseChance1x":{{text}},"Maps":[450001010]}]}""";
    }

    private sealed class FixedRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }
}
