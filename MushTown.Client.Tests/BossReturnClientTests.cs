using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261219201048: Zakum's west00 goes back to BossReturnMap; without it Up does nothing.
// The Boss UI no longer draws its self-made Leave row inside a boss field.
[TestClass]
public sealed class BossReturnClientTests
{
    private const int Town = 10000, ZakumEntry = 211042300, ReturnMap = 10000;

    private static BossPartyData Party()
    {
        var party = new BossPartyData();
        party.Families.Add(new BossFamily
        {
            Id = 1,
            Name = "Zakum",
            Difficulties =
            {
                new BossDifficulty { Difficulty = 0, LevelMin = 50, EnterFieldId = ZakumEntry }
            }
        });
        return party;
    }

    private static MushTownGame GameInZakum()
    {
        var game = TestGame.Loaded("zakum-return.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Set(game, "_bossParty", Party());
        TestGame.Call(game, "LoadMapData", Town);
        var family = game.BossParty.Families[0];
        game.EnterBoss(family, family.Difficulties[0]); // the Boss UI's entry path
        TestGame.Set(game, "_bossRoom", null); // a relog keeps BossReturnMap but loses the room
        Assert.AreEqual(ZakumEntry, TestGame.Get<MapSession>(game, "_mapSession").Id);
        Assert.AreEqual(ReturnMap, game.Chara!.BossReturnMap);
        var reloaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(game.Chara))!;
        Assert.AreEqual(ReturnMap, reloaded.BossReturnMap, "the saved trip survives a reload");
        return game;
    }

    private static PortalItem West00(MushTownGame game) =>
        TestGame.Get<MapSession>(game, "_mapSession").Map.Portals.Single(p => p.Pn == "west00");

    // Through the Boss UI, into Zakum, after a relog: west00 returns to the map entered from and clears the trip.
    [TestMethod]
    public void ReturnDoor_TakesTheSavedTripBack_AndClearsIt()
    {
        using var game = GameInZakum();
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Travel = West00(game);
        TestGame.Call(game, "SweepAndLand");

        Assert.AreEqual(ReturnMap, TestGame.Get<MapSession>(game, "_mapSession").Id);
        Assert.AreEqual(0, game.Chara!.BossReturnMap);
        Assert.IsNull(mover.Travel);
    }

    // Direct --map 211042300 has no return map: Up on west00 is a no-op, not a bad map switch or a repeated trigger.
    [TestMethod]
    public void ReturnDoor_WithoutASavedTrip_IsANoOp()
    {
        using var game = TestGame.Loaded("zakum-no-return.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadMapData", ZakumEntry);
        game.Chara!.BossReturnMap = 0;
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Travel = West00(game);
        TestGame.Call(game, "SweepAndLand");
        TestGame.Call(game, "SweepAndLand");

        Assert.AreEqual(ZakumEntry, TestGame.Get<MapSession>(game, "_mapSession").Id);
        Assert.AreEqual(0, game.Chara.BossReturnMap);
        Assert.IsNull(mover.Travel);
    }

    // The entry is open by the official exit only: Zakum has the return door, Balrog does not yet.
    // The character level does not matter.
    [TestMethod]
    public void BossWindow_EntryFollowsOfficialExit_NotLevel()
    {
        using var game = TestGame.Loaded("boss-open.png", new CharaSlot { Level = 1 });
        var party = Party();
        var zakum = party.Family(1)!;
        zakum.QuestInfo = "Prerequisite Quest: [Zakum]";
        zakum.Difficulties[0].ReqItem = new BossReqItem { ItemId = 4001006, Name = "Fire Eye" };
        zakum.Difficulties[0].DateType = 1;
        zakum.Difficulties[0].MaxCnt = 9;
        party.Families.Add(new BossFamily
        {
            Id = 2,
            Name = "Balrog",
            Difficulties =
            {
                new BossDifficulty { Difficulty = 0, LevelMin = 65, EnterFieldId = 105100100 }
            }
        });
        TestGame.Set(game, "_bossParty", party);
        var window = TestGame.Get<BossWindow>(game, "_bossWindow");

        Assert.IsTrue(window.CanEnter(party.Family(1)!), "Zakum has the return door; its quest, item, date and count do not matter");
        Assert.IsFalse(window.CanEnter(party.Family(2)!), "Balrog has no official exit yet");
    }

    // The entry box groups every difficulty once by DateType, daily first; two monthly difficulties
    // share one group. The row carries its index in the family's difficulty list.
    [TestMethod]
    public void BossWindow_CountGroups_EveryDifficultyOnce_DailyFirst()
    {
        var family = new BossFamily
        {
            Difficulties =
            {
                new BossDifficulty { Difficulty = 4, DateType = 2 },
                new BossDifficulty { Difficulty = 0, DateType = 0 },
                new BossDifficulty { Difficulty = 2, DateType = 2 },
                new BossDifficulty { Difficulty = 1, DateType = 1 },
                new BossDifficulty { Difficulty = 3, DateType = 0 },
            },
        };
        var groups = BossWindow.CountGroups(family);

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, groups.Select(g => g.Date).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 3 }, groups[0].Rows.Select(r => r.Difficulty.Difficulty).ToArray());
        CollectionAssert.AreEqual(new[] { 1 }, groups[1].Rows.Select(r => r.Difficulty.Difficulty).ToArray());
        CollectionAssert.AreEqual(new[] { 4, 2 }, groups[2].Rows.Select(r => r.Difficulty.Difficulty).ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(0, family.Difficulties.Count).ToArray(),
            groups.SelectMany(g => g.Rows).Select(r => r.Index).OrderBy(i => i).ToArray());
    }

    // Inside a boss field the entry button is off (the official exit goes back out).
    [TestMethod]
    public void BossWindow_InsideAField_CannotEnter()
    {
        using var game = TestGame.Loaded("boss-in.png", new CharaSlot { Level = 100 });
        var party = Party();
        TestGame.Set(game, "_bossParty", party);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(ZakumEntry);
        game.Chara!.BossReturnMap = ReturnMap;
        var window = TestGame.Get<BossWindow>(game, "_bossWindow");

        Assert.IsFalse(window.CanEnter(party.Family(1)!));
    }

    // The self-made Leave row's layout keys are gone too.
    [TestMethod]
    public void BossLayout_HasNoLeaveRows()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string path = Path.Combine(root, "layouts", "panel-boss.json");
        Assert.IsTrue(File.Exists(path), $"missing {path}");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Assert.IsFalse(doc.RootElement.EnumerateObject().Any(p => p.Name.StartsWith("leave", StringComparison.OrdinalIgnoreCase)));
    }
}
