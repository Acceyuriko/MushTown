using System.Text.Json;
using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class SpawnSpreadTests
{
    private const int Reach = 10_000, Mob = 100000;

    private static List<FootholdItem> Floor(int left, int right, int y) => new()
    {
        new FootholdItem { X1 = left, Y1 = y, X2 = right, Y2 = y }
    };

    private static List<LifeItem> Spread(List<FootholdItem> footholds, int x, int y, HashSet<(int X, int Y)>? used = null)
    {
        var points = Export.SpreadLife(footholds, Mob, x, y, Reach, used ?? new HashSet<(int X, int Y)>());
        Assert.IsNotNull(points);
        return points!;
    }

    // A flat platform takes 3 points 100 px apart, left to right.
    [TestMethod]
    public void Spread_OnAFlatFloor_ThreePoints100PxApart()
    {
        var points = Spread(Floor(-400, 400, 100), 0, 100);

        CollectionAssert.AreEqual(new[] { -100, 0, 100 }, points.Select(p => p.X).ToList());
        Assert.IsTrue(points.All(p => p.MobId == Mob && p.Cy == 100));
    }

    // Near an edge the whole group moves inside: the gap stays 100.
    [TestMethod]
    [DataRow(390, 200)]
    [DataRow(-390, -400)]
    public void Spread_NearAnEdge_MovesTheWholeGroupInside(int x, int leftmost)
    {
        var points = Spread(Floor(-400, 400, 100), x, 100);

        CollectionAssert.AreEqual(new[] { leftmost, leftmost + 100, leftmost + 200 }, points.Select(p => p.X).ToList());
        Assert.IsTrue(points.All(p => p.Cy == 100));
    }

    // The current narrow platform: 168 px between the ends, so the gap shrinks to 84.
    [TestMethod]
    public void Spread_NarrowPlatform_ShortensTheGap()
    {
        var points = Spread(Floor(-399, -231, -25), -318, -25);

        CollectionAssert.AreEqual(new[] { -399, -315, -231 }, points.Select(p => p.X).ToList());
    }

    // Three distinct X need right-left at least 2. Below that the spawn keeps
    // its original point alone and the map logs it (never silently dropped).
    [TestMethod]
    public void Spread_TooNarrow_KeepsOriginAsOnePoint()
    {
        var points = Spread(Floor(0, 1, 100), 0, 100);

        CollectionAssert.AreEqual(new[] { 0 }, points.Select(p => p.X).ToList());
        Assert.AreEqual(100, points[0].Cy);
        Assert.AreEqual(Mob, points[0].MobId);
    }

    // The smallest platform that fits: right-left = 2, one pixel between the points.
    [TestMethod]
    public void Spread_TwoPxPlatform_StillFitsThreePoints()
    {
        var points = Spread(Floor(0, 2, 100), 1, 100);

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, points.Select(p => p.X).ToList());
    }

    // On a slope each point gets the Y of its own X, not the original Y.
    [TestMethod]
    public void Spread_OnASlope_RecomputesEachY()
    {
        var slope = new List<FootholdItem> { new() { X1 = 0, Y1 = 100, X2 = 1000, Y2 = 200 } };
        var points = Spread(slope, 500, 150);

        CollectionAssert.AreEqual(new[] { 400, 500, 600 }, points.Select(p => p.X).ToList());
        CollectionAssert.AreEqual(new[] { 140, 150, 160 }, points.Select(p => p.Cy).ToList());
    }

    // The WZ can write an original life point one pixel off the slope. The group's
    // point at the same X is still recomputed from the ground.
    [TestMethod]
    public void Spread_OriginalOnePxOff_SnapsItToTheGround()
    {
        var slope = new List<FootholdItem> { new() { X1 = 0, Y1 = 100, X2 = 1000, Y2 = 200 } };
        var points = Spread(slope, 500, 149);

        CollectionAssert.AreEqual(new[] { 400, 500, 600 }, points.Select(p => p.X).ToList());
        CollectionAssert.AreEqual(new[] { 140, 150, 160 }, points.Select(p => p.Cy).ToList());
    }

    // This is a flat-floor case: a wall on the platform blocks the right-hand group, so the search takes a group left of it.
    [TestMethod]
    public void Spread_DoesNotCrossAWall()
    {
        var footholds = Floor(-400, 400, 100);
        footholds.Add(new FootholdItem { X1 = 50, Y1 = 40, X2 = 50, Y2 = 100 });

        var points = Spread(footholds, 0, 100);

        CollectionAssert.AreEqual(new[] { -151, -51, 49 }, points.Select(p => p.X).ToList());
        Assert.IsTrue(points.All(p => p.Cy == 100 && p.X < 50));
    }

    // A group already used elsewhere on the map is skipped for the next free group.
    [TestMethod]
    public void Spread_AvoidsUsedCoordinates()
    {
        var used = new HashSet<(int X, int Y)> { (-100, 100) };
        var points = Spread(Floor(-400, 400, 100), 0, 100, used);

        CollectionAssert.AreEqual(new[] { -99, 1, 101 }, points.Select(p => p.X).ToList());
        Assert.IsTrue(points.All(p => !used.Contains((p.X, p.Cy))));
    }

    // A point off any platform keeps its original coordinates alone.
    [TestMethod]
    public void Spread_OffThePlatform_KeepsOriginAsOnePoint()
    {
        var points = Spread(Floor(0, 100, 100), 500, 100);

        Assert.AreEqual(1, points.Count);
        Assert.AreEqual(500, points[0].X);
        Assert.AreEqual(100, points[0].Cy);
        Assert.AreEqual(Mob, points[0].MobId);
    }

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static MapData LoadMap(int id)
    {
        string path = Path.Combine(Root, "assets", "maps", $"{id}.json");
        Assert.IsTrue(File.Exists(path), $"needs exported assets (run: dotnet run --project MushTown.Exporter -- export): {path}");
        return JsonSerializer.Deserialize<MapData>(File.ReadAllText(path))!;
    }

    // The open maps (lists/maps.json) carry the Wheel's always-on spawn spread:
    // every normal WZ life is 3 points, all on the ground, no two Life points
    // share a spot. The unopened Arcane raw exports hold the kept-single-point
    // exceptions and are not checked here.
    [TestMethod]
    public void ExportedMaps_HaveThreeTimesTheLife_AllOnTheGround()
    {
        var expected = new Dictionary<int, int>
        {
            [20000] = 24,
            [40000] = 24,
            [50000] = 51,
            [1010000] = 45,
            [1010100] = 45,
            [1010200] = 48,
            [1010300] = 45,
            [1010400] = 39,
            [211041700] = 108,
            [450001010] = 66,
            [450001011] = 87, // 14 Happy + 15 Raging WZ lives x 3 (T-20261229204608)
            [450001012] = 78, // 26 Raging WZ lives x 3
            [450001013] = 87, // 15 Raging + 14 Sad WZ lives x 3 (T-20261229214935)
            [450001014] = 78, // 26 Sad
            [450001015] = 87, // 14 Sad + 15 Joyful
            [450001016] = 78, // 26 Joyful
            [450001110] = 87, // 29 Stone
            [450001111] = 87, // 15 Stone + 14 Blazing
            [450001112] = 84, // 28 Blazing
            [450001113] = 87, // 15 Blazing + 14 Soulful
            [450001114] = 78, // 26 Soulful
            [450001210] = 45, // 15 Tranquil WZ lives x 3 (T-20261230002427)
            [450001211] = 45,
            [450001212] = 45,
            [450001213] = 45,
            [450001214] = 45,
            [450001215] = 45,
            [450001216] = 45,
            [450001217] = 45,
            [450001218] = 45,
            [450001230] = 105, // 35 Arma's Follower WZ lives x 3 (T-20261230002428)
            [450001260] = 111, // 37 Joyful WZ lives x 3 (T-20261229222629)
            [450001261] = 87, // 29 Soulful WZ lives x 3
            [450001262] = 108, // 36 Arma's Follower WZ lives x 3 (T-20261230002428)
            [450002001] = 102, // 34 Pinedeer WZ lives x 3 (T-20261230002432)
            [450002002] = 96, // 32 Bighorn Pinedeer WZ lives x 3
            [450002003] = 102, // 34 Ewenana WZ lives x 3
            [450002004] = 96, // 16 Ewenana + 16 Ramanana WZ lives x 3 (T-20261230002433)
            [450002005] = 93, // 31 Ramanana WZ lives x 3
            [450002006] = 84, // 28 Unripe Wolfruit WZ lives x 3
            [450002007] = 87, // 29 Ripe Wolfruit WZ lives x 3
            [450002008] = 75, // 25 Flyon WZ lives x 3
            [450002009] = 90, // 30 Angry Flyon WZ lives x 3
            [450002010] = 84, // 14 Angry Flyon + 14 Ripe Wolfruit WZ lives x 3
            [450002011] = 93, // 31 Green Catfish WZ lives x 3
            [450002012] = 84, // 28 Blue Catfish WZ lives x 3
            [450002013] = 87, // 29 Rhyturtle WZ lives x 3
            [450002014] = 84, // 14 Rhyturtle + 14 Boss Rhyturtle WZ lives x 3
            [450002015] = 84, // 28 Boss Rhyturtle WZ lives x 3
            [450002016] = 87, // 29 Crilia WZ lives x 3
            [450002017] = 84, // 19 Crilia + 9 Patriarch Crilia WZ lives x 3
            [450002018] = 90, // 30 Birdshark WZ lives x 3
            [450002019] = 28, // 28 Patriarch Crilia single-point exception (2 px platform)
            [450002020] = 90, // 30 Patriarch Birdshark WZ lives x 3
            [450003200] = 90, // 30 Paper Bag Alley Citizen WZ lives x 3 (T-20261230002437)
            [450003210] = 90, // 16 Paper Bag + 14 Wood Board Alley Citizen WZ lives x 3
            [450003220] = 90, // 30 Wood Board Alley Citizen WZ lives x 3
            [450003300] = 81, // 27 Gallina WZ lives x 3
            [450003310] = 84, // 28 Gallus WZ lives x 3
            [450003320] = 117, // 20 Gallina + 19 Gallus WZ lives x 3
            [450003340] = 120, // 40 Angry Victory Plate WZ lives x 3
            [450003350] = 120, // 40 Crooked Victory Plate WZ lives x 3
            [450003400] = 93, // 31 Angry Masquerade Citizen WZ lives x 3 (T-20261230002438)
            [450003410] = 81, // 27 Insane Masquerade Citizen WZ lives x 3
            [450003420] = 75, // 12 Angry + 13 Insane Masquerade Citizen WZ lives x 3
            [450003440] = 87, // 29 Weakened Dreamkeeper WZ lives x 3
            [450003450] = 93, // 31 Red Dancing Shoes WZ lives x 3
            [450003500] = 118, // 39 Dreamkeeper WZ lives x 3 + 1 kept single-point exception
            [450003510] = 120, // 40 Dreamkeeper WZ lives x 3
            [450003520] = 120, // 40 Blue-eyed Gargoyle WZ lives x 3
            [450003530] = 120, // 40 Red-eyed Gargoyle WZ lives x 3
            [450003540] = 120, // 20 Blue-eyed + 20 Red-eyed Gargoyle WZ lives x 3
            [450014020] = 78, // 26 Erda Rat WZ lives x 3 (T-20261230002429)
            [450014030] = 78, // 13 Erda Rat + 13 Monto WZ lives x 3
            [450014040] = 78, // 26 Monto WZ lives x 3
            [450014060] = 78, // 26 Erda Rat WZ lives x 3
            [450014070] = 81, // 14 Erda Rat + 13 Monto WZ lives x 3
            [450014080] = 78, // 26 Monto WZ lives x 3
            [450014100] = 81, // 27 Seeker T-Drone A WZ lives x 3
            [450014110] = 84, // 14 Seeker T-Drone A + 14 B WZ lives x 3
            [450014120] = 81, // 27 Seeker T-Drone B WZ lives x 3
            [450014140] = 78, // 26 Combat T-Drone A WZ lives x 3 (T-20261230002430)
            [450014150] = 78, // 16 Combat T-Drone A + 10 B WZ lives x 3
            [450014160] = 81, // 27 Combat T-Drone B WZ lives x 3
            [450014170] = 81, // 27 Combat T-Drone A WZ lives x 3
            [450014180] = 78, // 13 Combat T-Drone A + 13 B WZ lives x 3
            [450014190] = 81, // 27 Combat T-Drone B WZ lives x 3
            [450014210] = 105, // 35 Exterminator T-Drone A WZ lives x 3 (T-20261230002431)
            [450014220] = 102, // 17 Exterminator T-Drone A + 17 B WZ lives x 3
            [450014230] = 105, // 35 Exterminator T-Drone B WZ lives x 3
            [450014300] = 84, // 15 Strong Seeker A + 13 B WZ lives x 3
            [450014310] = 84, // 15 Strong Combat A + 13 B WZ lives x 3
            [450014320] = 105, // 17 Strong Exterminator A + 18 B WZ lives x 3
            [450015030] = 81, // 27 Monkeyrog WZ lives x 3 (T-20261230002434)
            [450015040] = 81, // 14 Monkeyrog + 13 Bunshroom WZ lives x 3
            [450015050] = 81, // 27 Bunshroom WZ lives x 3
            [450015070] = 81, // 27 Monkeyrog WZ lives x 3
            [450015080] = 81, // 11 Monkeyrog + 16 Bunshroom WZ lives x 3
            [450015090] = 81, // 27 Bunshroom WZ lives x 3
            [450015110] = 81, // 27 Lytone WZ lives x 3
            [450015120] = 81, // 13 Lytone + 14 Stonepy WZ lives x 3
            [450015130] = 81, // 27 Stonepy WZ lives x 3
            [450015150] = 81, // 27 Lytone WZ lives x 3 (T-20261230002435)
            [450015160] = 81, // 15 Lytone + 12 Stonepy WZ lives x 3
            [450015170] = 81, // 27 Stonepy WZ lives x 3
            [450015200] = 81, // 27 Kumpider WZ lives x 3
            [450015210] = 81, // 15 Kumpider + 12 Squirrelnon WZ lives x 3
            [450015220] = 81, // 27 Squirrelnon WZ lives x 3
            [450015240] = 81, // 27 Kumpider WZ lives x 3 (T-20261230002436)
            [450015250] = 81, // 12 Kumpider + 15 Squirrelnon WZ lives x 3
            [450015260] = 81, // 27 Squirrelnon WZ lives x 3
            [450015280] = 81, // 13 Potent Monkeyrog + 14 Potent Bunshroom WZ lives x 3
            [450015290] = 81, // 14 Potent Lytone + 13 Potent Stonepy WZ lives x 3
            [450015300] = 81 // 12 Potent Kumpider + 15 Potent Squirrelnon WZ lives x 3
        };
        // Only the open maps (lists/maps.json): the Arcane River raw exports
        // (T-20261229222811) sit in the same folder unopened and are checked by
        // ArcaneRiverExportTests instead.
        var openMaps = JsonSerializer.Deserialize<int[]>(File.ReadAllText(
            Path.Combine(Root, "MushTown.Exporter", "Export", "lists", "maps.json")))!;
        int total = 0, mapsWithLife = 0;
        foreach (int mapId in openMaps)
        {
            string file = Path.Combine(Root, "assets", "maps", $"{mapId}.json");
            var map = LoadMap(mapId);
            Assert.AreEqual(expected.GetValueOrDefault(mapId), map.Life.Count, $"map {mapId} life");
            Assert.IsFalse(File.ReadAllText(file).Contains("InstantRespawn"), $"map {mapId} still has InstantRespawn");
            if (map.Life.Count == 0) continue;
            mapsWithLife++;
            total += map.Life.Count;
            Assert.IsFalse(map.Life.GroupBy(l => (l.X, l.Cy)).Any(g => g.Count() > 1), $"map {mapId} has two Life points at one spot");
            foreach (var life in map.Life)
            {
                // 450002019 keeps raw WZ (x, cy); 5 slope points sit ±1 px off their foothold line.
                // 450003500 keeps raw WZ (270,-852) on a 2 px slope [269,270], 1 px above foothold y=-851.
                bool rawSlope = mapId == 450002019 || (mapId == 450003500 && life.X == 270 && life.Cy == -852);
                var ground = SceneMath.GroundBelow(map.Footholds, life.X, rawSlope ? life.Cy - 1 : life.Cy);
                Assert.IsNotNull(ground, $"map {mapId}: life at ({life.X},{life.Cy}) has no ground");
                int fy = SceneMath.FootholdY(ground, life.X);
                if (rawSlope)
                    Assert.IsTrue(Math.Abs(life.Cy - fy) <= 1, $"map {mapId}: life at ({life.X},{life.Cy}) off ground y={fy}");
                else
                    Assert.AreEqual(life.Cy, fy, $"map {mapId}: life at ({life.X},{life.Cy}) is not on its ground");
            }
        }
        Assert.AreEqual(114, mapsWithLife);
        Assert.AreEqual(9248, total); // 3073 WZ lives x 3 + 28 single-point on 450002019 + 1 single-point on 450003500 (Mushmom removed)
    }

    // The real narrow platforms use 84, 83 and 16 px. The gap is still the
    // platform's half-width; no minimum gap is enforced.
    [TestMethod]
    public void ExportedMaps_NarrowPlatforms_Use84_83_16()
    {
        AssertLifeXs(1010000, 100001, -25, new[] { -399, -315, -231 });
        AssertLifeXs(211041700, 5130108, -282, new[] { -758, -675, -592 });
        AssertLifeXs(211041700, 5130108, 181, new[] { -323, -307, -291 });
    }

    private static void AssertLifeXs(int mapId, int mobId, int cy, int[] expected)
    {
        var xs = LoadMap(mapId).Life
            .Where(l => l.MobId == mobId && l.Cy == cy)
            .Select(l => l.X)
            .OrderBy(x => x)
            .ToList();
        CollectionAssert.AreEqual(expected, xs);
    }

    // A Boss life stays one point; a normal life on the same floor becomes three.
    [TestMethod]
    public void BossLife_StaysOne_NormalLifeBecomesThree()
    {
        if (!Directory.Exists(ExporterPaths.DataDir)) { Assert.Inconclusive("needs the WZ data"); return; }
        var root = WzRoot.LoadBase(ExporterPaths.DataDir, packs: true);
        var floor = Floor(-400, 400, 100);
        var used = new HashSet<(int X, int Y)>();

        var boss = Export.LifePoints(root, floor, 8800000, 0, 100, Reach, used);
        Assert.IsNotNull(boss);
        Assert.AreEqual(1, boss!.Count);
        Assert.AreEqual(0, boss[0].X);
        Assert.AreEqual(100, boss[0].Cy);

        var normal = Export.LifePoints(root, floor, 100000, 0, 100, Reach, used);
        Assert.IsNotNull(normal);
        CollectionAssert.AreEqual(new[] { -100, 0, 100 }, normal!.Select(p => p.X).ToList());

        used.Add((0, 100));
        Assert.IsNull(Export.LifePoints(root, floor, 8800000, 0, 100, Reach, used));
    }

    // Mushmom is gone: no art, no drop table, and map 2000000 is now empty.
    [TestMethod]
    public void MushmomIsGone()
    {
        Assert.IsFalse(File.Exists(Path.Combine(Root, "drops", "6130101.json")));
        Assert.IsFalse(File.Exists(Path.Combine(Root, "assets", "mob", "6130101.json")));
        Assert.IsFalse(Directory.Exists(Path.Combine(Root, "assets", "mob", "6130101")));
        Assert.AreEqual(0, LoadMap(2000000).Life.Count);
    }
}
