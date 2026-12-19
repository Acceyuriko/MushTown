using System.Text.Json;
using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class BossPartyTests
{
    // Two families: the low one (id 1) with Easy 50 and Normal 90, the high one (id 2) with Easy 65.
    private static BossPartyData Table() => new()
    {
        Families =
        {
            new BossFamily
            {
                Id = 1,
                Name = "Low",
                Difficulties =
                {
                    new BossDifficulty { Difficulty = 0, LevelMin = 50, EnterFieldId = 100 },
                    new BossDifficulty { Difficulty = 1, LevelMin = 90, EnterFieldId = 100 },
                },
            },
            new BossFamily
            {
                Id = 2,
                Name = "High",
                Difficulties = { new BossDifficulty { Difficulty = 0, LevelMin = 65, EnterFieldId = 200 } },
            },
        },
    };

    [TestMethod]
    public void Lowest_IsTheLowestEntryLevel()
    {
        var low = Table().Lowest();
        Assert.AreEqual(1, low!.Value.Family.Id);
        Assert.AreEqual(0, low.Value.Difficulty.Difficulty);
    }

    [TestMethod]
    public void Lowest_TiesGoToTheLowerFamilyThenTheLowerDifficulty()
    {
        var data = new BossPartyData
        {
            Families =
            {
                new BossFamily { Id = 7, Difficulties = { new BossDifficulty { Difficulty = 0, LevelMin = 50 }, new BossDifficulty { Difficulty = 2, LevelMin = 50 } } },
                new BossFamily { Id = 3, Difficulties = { new BossDifficulty { Difficulty = 1, LevelMin = 50 } } },
            },
        };
        var low = data.Lowest();
        Assert.AreEqual(3, low!.Value.Family.Id); // the lower family key wins over the lower difficulty number
        Assert.AreEqual(1, low.Value.Difficulty.Difficulty);
    }

    [TestMethod]
    public void Lowest_EmptyTableHasNone()
    {
        Assert.IsNull(new BossPartyData().Lowest());
    }

    [TestMethod]
    public void State_TheOpenBossNeedsTheLevel()
    {
        var data = Table();
        var family = data.Family(1)!;
        var easy = family.Difficulties[0];
        Assert.AreEqual(BossEntryState.Level, data.State(family, easy, 49));
        Assert.AreEqual(BossEntryState.Open, data.State(family, easy, 50));
        Assert.AreEqual(BossEntryState.Open, data.State(family, easy, 300));
    }

    [TestMethod]
    public void State_LockedStaysLockedWhateverTheLevel()
    {
        var data = Table();
        Assert.AreEqual(BossEntryState.Locked, data.State(data.Family(2)!, data.Family(2)!.Difficulties[0], 300));
        Assert.AreEqual(BossEntryState.Locked, data.State(data.Family(1)!, data.Family(1)!.Difficulties[1], 300)); // the second difficulty of the open family is not open
    }

    [TestMethod]
    public void First_IsTheLowestDifficultyOfTheFamily()
    {
        Assert.AreEqual(50, Table().Family(1)!.First().LevelMin);
        Assert.AreEqual(65, Table().Family(2)!.First().LevelMin);
    }

    [TestMethod]
    public void Family_FindsByWzKey()
    {
        var data = Table();
        Assert.AreEqual("High", data.Family(2)!.Name);
        Assert.IsNull(data.Family(9));
    }

    [TestMethod]
    public void InField_ListsEveryEntryOfTheMap()
    {
        var data = Table();
        var inFirst = data.InField(100).ToList();
        Assert.AreEqual(2, inFirst.Count); // both difficulties of family 1 enter there
        Assert.AreEqual(1, inFirst[0].Family.Id);
        Assert.AreEqual(1, inFirst[1].Difficulty.Difficulty);
        Assert.AreEqual(1, data.InField(200).Count());
        Assert.AreEqual(0, data.InField(999).Count());
    }

    // The exporter's maps.json check covers every difficulty's entry map, not only the lowest one.
    [TestMethod]
    public void MissingEntryMaps_CoversEveryDifficulty()
    {
        var data = Table();
        Assert.AreEqual(0, Export.MissingEntryMaps(data, new[] { 100, 200 }).Count);
        CollectionAssert.AreEqual(new[] { 200 }, Export.MissingEntryMaps(data, new[] { 100 }));
        CollectionAssert.AreEqual(new[] { 100, 200 }, Export.MissingEntryMaps(data, Array.Empty<int>()));
    }

    // The Move page's fields survive the json the exporter writes and the client reads; a missing WZ value stays null.
    [TestMethod]
    public void Json_RoundTripsTheMovePageFields()
    {
        var data = new BossPartyData
        {
            Order = { 2, 1 },
            Families =
            {
                new BossFamily
                {
                    Id = 2,
                    Name = "Balrog",
                    QuestInfo = "Prerequisite Quest: -",
                    Difficulties =
                    {
                        new BossDifficulty
                        {
                            Difficulty = 0,
                            LevelMin = 65,
                            EnterFieldId = 105100100,
                            ReqItem = new BossReqItem { ItemId = 4001796, Name = "Eye of Fire Chunk" },
                            DateType = 1,
                            MaxCnt = 3,
                        },
                        new BossDifficulty { Difficulty = 1, LevelMin = 90 }, // like Balrog: recordInfo is empty
                        new BossDifficulty { Difficulty = 2, LevelMin = 100, DateType = 0, MaxCnt = 1 }, // daily
                    },
                },
            },
        };
        var back = JsonSerializer.Deserialize<BossPartyData>(JsonSerializer.Serialize(data))!;
        CollectionAssert.AreEqual(new[] { 2, 1 }, back.Order);
        Assert.AreEqual("Prerequisite Quest: -", back.Family(2)!.QuestInfo);
        var easy = back.Family(2)!.Difficulties[0];
        Assert.AreEqual(4001796, easy.ReqItem!.ItemId);
        Assert.AreEqual("Eye of Fire Chunk", easy.ReqItem.Name);
        Assert.AreEqual(1, easy.DateType);
        Assert.AreEqual(3, easy.MaxCnt);
        var normal = back.Family(2)!.Difficulties[1];
        Assert.IsNull(normal.ReqItem);
        Assert.IsNull(normal.DateType, "no WZ value stays null, not 0");
        Assert.IsNull(normal.MaxCnt, "no WZ value stays null, not 0");
        var daily = back.Family(2)!.Difficulties[2];
        Assert.AreEqual(0, daily.DateType, "daily (0) stays 0, not null");
        Assert.AreEqual(1, daily.MaxCnt);
    }
}
