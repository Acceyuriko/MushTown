using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261220103746: Chaos Zakum's battle map 280030000, Amon's official talk and Leave row, and the trip's
// return map from the lobby to the battle map and back.
[TestClass]
public sealed class BossRoomClientTests
{
    private const int Town = 10000, Lobby = 211042300, Battle = 280030000;
    private const int Amon = 2030010, Adobis = 2030008;

    private static BossFamily Zakum(MushTownGame game) => game.BossParty.Family(1)!;
    private static BossDifficulty Chaos(MushTownGame game) => MushTownGame.DefaultDifficulty(Zakum(game))!;
    private static int MapId(MushTownGame game) => TestGame.Get<MapSession>(game, "_mapSession").Id;

    private static Button? TalkButton(MushTownGame game, string id)
    {
        Button? found = null;
        void Walk(GameObject o)
        {
            if (o.Get<Button>() is { } button && button.LegacyId == id) found = button;
            foreach (var child in o.Children) Walk(child);
        }
        Walk(TestGame.Get<GameObject>(game, "_talkHost"));
        return found;
    }

    // There is no graphics device in a test: an uninitialized Texture2D stands in, its size written by hand (as LentoShopTests does).
    private static Texture2D FakeTexture(int width, int height)
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        GC.SuppressFinalize(texture);
        typeof(Texture2D).GetField("width", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, width);
        typeof(Texture2D).GetField("height", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, height);
        return texture;
    }

    // The talk scene needs the UI text measure and the two textures it sizes itself from.
    private static UiText TalkSceneSetup(MushTownGame game, int npc)
    {
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        textures["ui/talk_dlg_nameplate.png"] = FakeTexture(100, 20);
        textures[$"npc/{npc}.png"] = FakeTexture(80, 120);
        var ui = new UiText(null!, "no-fonts");
        TestGame.Set(game, "_ui", ui);
        return ui;
    }

    private static MushTownGame GameAtTown()
    {
        var game = TestGame.Loaded("boss-room.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", Town);
        return game;
    }

    private static MushTownGame GameInBattleMap()
    {
        var game = GameAtTown();
        game.EnterBossLobby(Zakum(game));
        game.EnterBossRoom(Zakum(game), Chaos(game));
        Assert.AreEqual(Battle, MapId(game));
        return game;
    }

    // The timer and death boxes (T-20261221183116) draw _bossRoomNumbers: the world's numbers on the battle map, none elsewhere.
    [TestMethod]
    public void BossRoomBoxes_ShowTheWorldsNumbersOnTheBattleMapOnly()
    {
        using var game = GameInBattleMap();
        (int LeftMs, int Deaths)? Numbers() => TestGame.Get<(int, int)?>(game, "_bossRoomNumbers");
        if (TestGame.Get<MapSession>(game, "_mapSession").Local == null) TestGame.Call(game, "StartLocalWorld");
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;

        TestGame.Call(game, "TickLocalWorld", 1000, true);
        Assert.AreEqual((1_199_000, 5), Numbers());
        world.JoinRoom(Battle, 0)!.Deaths[0] = 3;
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        Assert.AreEqual((1_198_000, 3), Numbers());

        game.LeaveBossRoom();
        Assert.IsNull(Numbers(), "the lobby has no boxes");
        TestGame.Call(game, "TickLocalWorld", 1000, true);
        Assert.IsNull(Numbers());
    }

    // The cash shop takes the player off the map, which would close the room: it does not open on the battle map, by key or by menu (user 2026-12-23).
    [TestMethod]
    public void CashShop_DoesNotOpenOnTheBattleMap_ButOpensInTheLobby()
    {
        using var game = GameInBattleMap();
        bool InShop() => TestGame.Get<bool>(game, "_cashShopScene");

        TestGame.Call(game, "ToggleWindow", HotkeyAction.CashShop); // the key
        Assert.IsFalse(InShop());
        TestGame.Call(game, "ShowWindow", HotkeyAction.CashShop); // the menu
        Assert.IsFalse(InShop());

        game.LeaveBossRoom();
        TestGame.Call(game, "ShowWindow", HotkeyAction.CashShop);
        Assert.IsTrue(InShop(), "the lobby still has the shop");
    }

    // A 60 Hz frame is not a whole number of milliseconds: the single player world adds the parts up, so the room's time is not slow.
    [TestMethod]
    public void LocalWorld_KeepsTheFractionsOfAFrame()
    {
        using var game = GameInBattleMap();
        if (TestGame.Get<MapSession>(game, "_mapSession").Local == null) TestGame.Call(game, "StartLocalWorld");
        var world = TestGame.Get<MapSession>(game, "_mapSession").Local!;

        for (int i = 0; i < 4; i++) TestGame.Call(game, "TickLocalWorld", 16.75f, true);
        Assert.AreEqual(20 * 60 * 1000 - 67, world.JoinRoom(Battle, 0)!.LeftMs, "4 x 16.75 ms; whole frames only would give 64");
    }

    // The lobby and the battle map are boss areas; the town is not. EnterBossRoom sets the room, the lobby does not.
    [TestMethod]
    public void BossField_IsTheLobbyAndTheBattleMap_NotTheTown()
    {
        using var game = GameAtTown();
        Assert.IsFalse(game.InBossField, "the town is not a boss area");
        Assert.IsNull(game.BossRoom);

        game.EnterBossLobby(Zakum(game));
        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsTrue(game.InBossField, "the lobby is a boss area");
        Assert.IsNull(game.BossRoom, "the lobby sets no room");
        Assert.AreEqual(Town, game.Chara!.BossReturnMap, "the lobby keeps the town the trip started from");

        game.EnterBossRoom(Zakum(game), Chaos(game));
        Assert.AreEqual(Battle, MapId(game));
        Assert.IsTrue(game.InBossField, "the battle map is a boss area");
        Assert.AreEqual(new BossRoom(1, 3, Battle, 0), game.BossRoom);
        Assert.AreEqual(Town, game.Chara.BossReturnMap, "the battle map keeps the town the trip started from");
    }

    // The one implemented boss table names the battle map; BossParty keeps its own entry map.
    [TestMethod]
    public void ImplementedBoss_ZakumChaos_HasTheBattleMap_AndBossPartyIsUnchanged()
    {
        using var game = GameAtTown();
        var chaos = Chaos(game);

        Assert.AreEqual(3, chaos.Difficulty);
        Assert.AreEqual(Lobby, chaos.EnterFieldId, "BossParty still names the lobby as the entry map");
        Assert.AreEqual(Battle, MushTownGame.BattleMap(Zakum(game), chaos));
    }

    // The battle map carries Amon where the WZ puts him: x=569, cy=86, facing left.
    [TestMethod]
    public void BattleMap_HasAmonAtTheWzSpot()
    {
        using var game = GameInBattleMap();
        var amon = TestGame.Get<MapSession>(game, "_mapSession").Map.Npcs.Single(n => n.NpcId == Amon);

        Assert.AreEqual(569, amon.X);
        Assert.AreEqual(86, amon.Cy);
        Assert.IsFalse(amon.FacingRight);
    }

    // The return map survives entering the lobby, entering the battle map and Amon's Leave back to the lobby;
    // the lobby's west00 clears it and returns to town.
    [TestMethod]
    public void BossTrip_KeepsTheTown_UntilWest00LeavesTheLobby()
    {
        using var game = GameInBattleMap();
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);

        game.LeaveBossRoom();
        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsNull(game.BossRoom, "the lobby sets no room");
        Assert.AreEqual(Town, game.Chara.BossReturnMap, "Amon's Leave keeps the trip's town");
        Assert.IsTrue(game.InBossField, "the lobby is a boss area");

        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Travel = TestGame.Get<MapSession>(game, "_mapSession").Map.Portals.Single(p => p.Pn == "west00");
        TestGame.Call(game, "SweepAndLand");

        Assert.AreEqual(Town, MapId(game));
        Assert.AreEqual(0, game.Chara.BossReturnMap);
        Assert.IsFalse(game.InBossField);
    }

    // Direct --map 280030000 has no town in the trip: Amon's Leave goes to the lobby and leaves no fake
    // return map pointing back at the battle map.
    [TestMethod]
    public void BossTrip_DirectBattleMap_LeavesNoReturnMap()
    {
        using var game = GameAtTown();
        TestGame.Call(game, "LoadMapData", Battle);
        Assert.AreEqual(Battle, MapId(game));
        Assert.IsTrue(game.InBossField);

        game.LeaveBossRoom();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(0, game.Chara!.BossReturnMap);
        Assert.IsTrue(game.InBossField);
    }

    // Death in the battle map revives in the lobby (the battle map's ReturnMap): the room goes away, the town stays for west00.
    [TestMethod]
    public void BattleMap_ReviveInTheLobby_DropsTheRoom_AndKeepsTheTown()
    {
        using var game = GameInBattleMap();
        Assert.IsNotNull(game.BossRoom);

        TestGame.Call(game, "Revive");

        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsNull(game.BossRoom, "the lobby sets no room");
        Assert.AreEqual(Town, game.Chara!.BossReturnMap, "the trip's town stays for west00");
    }

    // Opening Amon's talk shows his two official lines together and does not change the map.
    [TestMethod]
    public void AmonTalk_ShowsBothOfficialLines_AndDoesNotTravel()
    {
        using var game = GameInBattleMap();
        CollectionAssert.AreEqual(
            new[]
            {
                "Talk to me anytime if you want to drop out.",
                "It won't get any easier up ahead..."
            },
            game.NpcLines(Amon), "the exported info/speak lines");

        TestGame.Call(game, "OpenTalk", Amon, true);

        Assert.AreEqual(Amon, TestGame.Get<int>(game, "_talkNpc"));
        Assert.AreEqual(Battle, MapId(game), "opening the talk never leaves the battle map");
        var pages = (List<string>)TestGame.Call(game, "TalkPages")!;
        Assert.AreEqual(1, pages.Count);
        StringAssert.Contains(pages[0], "Talk to me anytime if you want to drop out.");
        StringAssert.Contains(pages[0], "It won't get any easier up ahead...");
    }

    // Clicking Amon in the battle map goes through the real click entry: the talk opens and the map does not change.
    [TestMethod]
    public void NpcClick_Amon_OpensTheTalk_AndStaysInTheBattleMap()
    {
        using var game = GameInBattleMap();
        TestGame.Get<TextureResources>(game, "_resources").Textures[$"npc/{Amon}.png"] = FakeTexture(32, 32);
        var amon = TestGame.Get<MapSession>(game, "_mapSession").NpcArts.Single(a => a.Spawn.NpcId == Amon);
        var frame = ((Point, string))TestGame.Call(game, "NpcFrame", amon)!;
        var camera = TestGame.Get<CameraComp>(game, "_camera");

        TestGame.Call(game, "NpcClick", frame.Item1.X - camera.X + 16, frame.Item1.Y - camera.Y + 16);

        Assert.AreEqual(Amon, TestGame.Get<int>(game, "_talkNpc"));
        Assert.AreEqual(Battle, MapId(game));
    }

    // Amon's Leave row is there for him only, and only its action goes back to the lobby.
    [TestMethod]
    public void AmonTalk_HasTheLeaveRow_OtherNpcsDoNot()
    {
        using var game = GameInBattleMap();
        Assert.IsTrue(game.NpcHasLeave(Amon));
        Assert.IsFalse(game.NpcHasLeave(Adobis));
    }

    // The Amon dialogue scene carries the talkleave button, and pressing it goes to the lobby.
    [TestMethod]
    public void AmonTalk_Scene_LeaveButton_GoesToTheLobby()
    {
        using var game = GameInBattleMap();
        using var ui = TalkSceneSetup(game, Amon);
        TestGame.Call(game, "OpenTalk", Amon, true);
        TestGame.Call(game, "BuildTalkScene");
        var leave = TalkButton(game, "talkleave");
        Assert.IsNotNull(leave, "Amon's dialogue has the Leave row");

        leave!.Press();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsNull(game.BossRoom);
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
    }

    // The Adobis dialogue scene has no talkleave button.
    [TestMethod]
    public void OtherNpcTalk_Scene_HasNoLeaveButton()
    {
        using var game = GameInBattleMap();
        using var ui = TalkSceneSetup(game, Adobis);
        TestGame.Call(game, "OpenTalk", Adobis, true);
        TestGame.Call(game, "BuildTalkScene");
        Assert.IsTrue(TestGame.Get<GameObject>(game, "_talkHost").Children.Count > 0, "the dialogue scene is built");
        Assert.IsNull(TalkButton(game, "talkleave"), "Adobis's dialogue has no Leave row");
    }

    [TestMethod]
    public void AmonLeave_ReturnsToTheLobby_NotTheTown()
    {
        using var game = GameInBattleMap();
        TestGame.Call(game, "OpenTalk", Amon, true);

        game.LeaveBossRoom();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"), "the talk closes with the map change");
        Assert.IsNull(game.BossRoom);
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
    }

    // Closing Amon's talk keeps the battle map and the trip's town.
    [TestMethod]
    public void AmonTalk_EndChat_DoesNotChangeTheMap()
    {
        using var game = GameInBattleMap();
        TestGame.Call(game, "OpenTalk", Amon, true);

        TestGame.Call(game, "TalkAction", "End Chat");

        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"));
        Assert.AreEqual(Battle, MapId(game));
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
        Assert.IsTrue(game.InBossField);
    }

    // The exporter's map list keeps the battle map.
    [TestMethod]
    public void BattleMap_IsInTheExportedMapList()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string path = Path.Combine(root, "MushTown.Exporter", "Export", "lists", "maps.json");
        Assert.IsTrue(File.Exists(path), $"missing {path}");
        var ids = JsonSerializer.Deserialize<int[]>(File.ReadAllText(path))!;
        CollectionAssert.Contains(ids, Battle);
    }
}
