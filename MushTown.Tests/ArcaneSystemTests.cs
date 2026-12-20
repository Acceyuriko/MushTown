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

    // The six areas of the repo table: the symbol, the map prefix and the 1x chance of the research.
    [TestMethod]
    public void SymbolTable_HasTheSixAreasOfTheResearch()
    {
        var data = ServerAssets.LoadJson<ArcaneSymbolDropData>(Path.Combine(Root, "drops", "symbols", "arcane.json"));
        Assert.AreEqual(6, data.Areas.Count);
        var expected = new (int Symbol, int Prefix, double Chance)[]
        {
            (1712001, 450001, 0.006828), (1712002, 450002, 0.005281), (1712003, 450003, 0.006361),
            (1712004, 450005, 0.005141), (1712005, 450006, 0.004018), (1712006, 450007, 0.001400),
        };
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i].Symbol, data.Areas[i].Symbol);
            Assert.AreEqual(expected[i].Prefix, data.Areas[i].MapPrefix);
            Assert.AreEqual(expected[i].Chance, data.Areas[i].BaseChance1x, 1e-9);
        }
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

    // The roll picks the map's area; a map outside the six areas pays nothing.
    [TestMethod]
    public void SymbolRoll_UsesTheAreaOfTheMap()
    {
        using var assets = new TempAssets();
        assets.AddSymbolDrops(OneArea(0.05));
        var symbols = new SymbolDrops(assets.Dir);
        Assert.AreEqual((1712001, 1), symbols.Roll(450001010, new FixedRandom(0.0), 1));
        Assert.AreEqual((1712001, 1), symbols.Roll(450001999, new FixedRandom(0.24), 5));
        Assert.AreEqual((0, 0), symbols.Roll(450001010, new FixedRandom(0.25), 5));
        Assert.AreEqual((0, 0), symbols.Roll(450002010, new FixedRandom(0.0), 1), "another area pays its own symbol, not this one");
        Assert.AreEqual((0, 0), symbols.Roll(100000000, new FixedRandom(0.0), 1));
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

    // One area of the drop table: Vanishing Journey's symbol on the 450001 maps, with the 1x chance given.
    private static string OneArea(double chance)
    {
        string text = chance.ToString(CultureInfo.InvariantCulture);
        return $$"""{"Areas":[{"Name":"A","Symbol":1712001,"MapPrefix":450001,"BaseChance1x":{{text}}}]}""";
    }

    private sealed class FixedRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }
}
