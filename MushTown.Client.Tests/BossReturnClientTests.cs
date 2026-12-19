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

    // Inside a boss field the detail builds only the difficulty rows: no extra Leave row.
    [TestMethod]
    public void BossWindow_InsideAField_HasOnlyTheDifficultyRows()
    {
        using var game = TestGame.Loaded("boss-no-leave.png", new CharaSlot { Level = 100 });
        var party = Party();
        TestGame.Set(game, "_bossParty", party);
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(ZakumEntry);
        game.Chara!.BossReturnMap = ReturnMap;
        var window = TestGame.Get<BossWindow>(game, "_bossWindow");
        window.PoseForShot(1, 0);

        var root = new GameObject();
        TestGame.Call(window, "AddDetail", root);

        Assert.AreEqual(party.Families[0].Difficulties.Count, root.Children.Count);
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
