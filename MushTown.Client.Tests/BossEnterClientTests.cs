using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261220103747: Adobis in the Zakum lobby opens the Boss Entry window (UIBossEnter), which shows only
// the implemented difficulties and enters the battle map.
[TestClass]
public sealed class BossEnterClientTests
{
    private const int Town = 10000, Lobby = 211042300, Battle = 280030000;
    private const int Adobis = 2030008;

    private static BossFamily Zakum(MushTownGame game) => game.BossParty.Family(1)!;
    private static BossDifficulty Chaos(MushTownGame game) => MushTownGame.DefaultDifficulty(Zakum(game))!;
    private static int MapId(MushTownGame game) => TestGame.Get<MapSession>(game, "_mapSession").Id;
    private static BossEnterWindow Window(MushTownGame game) => UiWindow.List.OfType<BossEnterWindow>().Single();

    private static MushTownGame GameAtTown()
    {
        var game = TestGame.Loaded("boss-enter.png", new CharaSlot { Level = 100 });
        try
        {
            TestGame.Call(game, "LoadQuestData");
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", Town);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static MushTownGame GameInLobby()
    {
        var game = GameAtTown();
        try
        {
            game.EnterBossLobby(Zakum(game));
            Assert.AreEqual(Lobby, MapId(game));
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static MushTownGame GameInBattle()
    {
        var game = GameInLobby();
        try
        {
            game.EnterBossRoom(Zakum(game), Chaos(game));
            Assert.AreEqual(Battle, MapId(game));
            return game;
        }
        catch { game.Dispose(); throw; }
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

    private static void ClickNpc(MushTownGame game, int npcId)
    {
        TestGame.Get<TextureResources>(game, "_resources").Textures[$"npc/{npcId}.png"] = FakeTexture(32, 32);
        var npc = TestGame.Get<MapSession>(game, "_mapSession").NpcArts.Single(a => a.Spawn.NpcId == npcId);
        var frame = ((Point, string))TestGame.Call(game, "NpcFrame", npc)!;
        var camera = TestGame.Get<CameraComp>(game, "_camera");
        TestGame.Call(game, "NpcClick", frame.Item1.X - camera.X + 16, frame.Item1.Y - camera.Y + 16);
    }

    private static List<Button> Buttons(MushTownGame game)
    {
        var buttons = new List<Button>();
        void Walk(GameObject o)
        {
            if (o.Get<Button>() is { } b) buttons.Add(b);
            foreach (var child in o.Children) Walk(child);
        }
        Walk(Window(game).Host);
        return buttons;
    }

    private static List<string> ButtonIds(MushTownGame game) =>
        Buttons(game).Select(b => b.LegacyId).Where(id => id.StartsWith("bossenter_", StringComparison.Ordinal)).ToList();

    private static string LastSystemLine(MushTownGame game)
    {
        var chat = TestGame.Get<ChatWindow>(game, "_chatWindow");
        var log = typeof(ChatWindow).GetField("_log", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chat)!;
        var lines = (System.Collections.IEnumerable)typeof(ChatLog)
            .GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(log)!;
        object? last = null;
        foreach (var line in lines) last = line;
        return (string)last!.GetType().GetProperty("Text")!.GetValue(last)!;
    }

    [TestMethod]
    public void PapulatusNpc_LoadsEntryPortraitAndEntersChaos()
    {
        using var game = GameAtTown();
        game.Chara!.Level = 200;
        game.EnterBossLobby(game.BossParty.Family(PapulatusData.Family)!);
        Assert.AreEqual(PapulatusData.LobbyMap, MapId(game));
        ClickNpc(game, PapulatusData.LobbyNpc);
        var window = Window(game);
        Assert.IsTrue(window.Show);
        window.Sync();
        Assert.IsTrue(File.Exists(Path.Combine(MushTownGame.AssetsDir, "ui", "bossenter_mob_22.png")));
        Assert.AreEqual(PapulatusData.ChaosDifficulty, window.Difficulties.Single().Difficulty);
        Buttons(game).Single(b => b.LegacyId == "bossenter_entry").Press();
        Assert.IsFalse(window.Show);
        Assert.AreEqual(PapulatusData.BattleMap, MapId(game));
        Assert.AreEqual(new BossRoom(22, 3, 220080300), game.BossRoom);
    }

    // Clicking Adobis in the lobby opens the Boss Entry window directly, with no dialogue.
    [TestMethod]
    public void AdobisClick_InTheLobby_OpensTheBossEntryWindow_WithoutATalk()
    {
        using var game = GameInLobby();

        ClickNpc(game, Adobis);

        Assert.IsTrue(Window(game).Show);
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"), "no dialogue opens");
        Assert.AreEqual(Lobby, MapId(game));
    }

    // Only the lobby opens the window: the town and the battle map keep the normal talk path.
    [TestMethod]
    public void Adobis_OpensTheBossEntryWindow_OnlyInTheLobby()
    {
        using var town = GameAtTown();
        TestGame.Call(town, "OpenTalk", Adobis, true);
        Assert.IsFalse(Window(town).Show, "the town does not open it");
        Assert.AreEqual(Adobis, TestGame.Get<int>(town, "_talkNpc"));

        using var lobby = GameInLobby();
        TestGame.Call(lobby, "OpenTalk", Adobis, true);
        Assert.IsTrue(Window(lobby).Show, "the lobby opens it");
        Assert.AreEqual(0, TestGame.Get<int>(lobby, "_talkNpc"));

        using var battle = GameInBattle();
        TestGame.Call(battle, "OpenTalk", Adobis, true);
        Assert.IsFalse(Window(battle).Show, "the battle map does not open it");
        Assert.AreEqual(Adobis, TestGame.Get<int>(battle, "_talkNpc"));
    }

    // The window is the 802x602 WZ frame at (282,83) and shows only the implemented difficulty: Chaos, checked,
    // at the WZ spot (609,412) 154x42. Help and PRACTICE MODE have no buttons.
    [TestMethod]
    public void BossEntry_ShowsOnlyImplementedDifficulties_AtTheWzSpots()
    {
        using var game = GameInLobby();
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();

        Assert.AreEqual(new Rectangle(0, 0, 802, 602), window.Rect());
        Assert.AreEqual(new Point(282, 83), window.LayoutPos());
        Assert.AreEqual(1, window.Difficulties.Count);
        Assert.AreEqual(3, window.Difficulties[0].Difficulty, "only Chaos is implemented");
        var art = window.DifficultyArt();
        Assert.AreEqual(1, art.Count);
        Assert.AreEqual("ui/bossenter_diff_3_c.png", art[0].Key);
        Assert.AreEqual(new Rectangle(609, 412, 154, 42), art[0].Box);
        CollectionAssert.AreEquivalent(
            new[] { "bossenter_diff_3", "bossenter_entry", "bossenter_close" },
            ButtonIds(game));
    }

    // ENTER calls EnterBossRoom: it lands in 280030000 with the room set, keeps the town return map and hides the window.
    [TestMethod]
    public void BossEntry_Enter_EntersTheBattleMap_AndHidesTheWindow()
    {
        using var game = GameInLobby();
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();

        Buttons(game).Single(b => b.LegacyId == "bossenter_entry").Press();

        Assert.IsFalse(window.Show);
        Assert.AreEqual(Battle, MapId(game));
        Assert.AreEqual(new BossRoom(1, 3, Battle), game.BossRoom);
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
    }

    // Enter gives one Eye of Fire into the ETC bag; the USE bag is untouched.
    [TestMethod]
    public void BossEntry_Enter_GivesOneEyeOfFireInEtc()
    {
        using var game = GameInLobby();
        var chara = game.Chara!;
        chara.Use = new Dictionary<int, int> { [ItemData.RedPotion] = 2 };
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();

        Buttons(game).Single(b => b.LegacyId == "bossenter_entry").Press();

        Assert.AreEqual(Battle, MapId(game));
        Assert.IsFalse(window.Show);
        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire));
        Assert.AreEqual(ItemData.EyeOfFire, chara.EtcOrder![0]);
        Assert.AreEqual(2, Inventory.Count(chara, "use", ItemData.RedPotion));
    }

    // Having one Eye of Fire already gives no second one, but Enter still enters.
    [TestMethod]
    public void BossEntry_Enter_WithEyeOfFireAlready_DoesNotGiveAnother_StillEnters()
    {
        using var game = GameInLobby();
        var chara = game.Chara!;
        Assert.IsTrue(Inventory.Add(chara, "etc", ItemData.EyeOfFire, 1));
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();

        Buttons(game).Single(b => b.LegacyId == "bossenter_entry").Press();

        Assert.AreEqual(Battle, MapId(game));
        Assert.IsFalse(window.Show);
        Assert.AreEqual(1, Inventory.Count(chara, "etc", ItemData.EyeOfFire));
    }

    // A full ETC bag with no Eye of Fire refuses the entry: stays in the lobby,
    // keeps the window and says the existing bag-full line.
    [TestMethod]
    public void BossEntry_Enter_WithFullEtcAndNoEyeOfFire_StaysAndShowsBagFull()
    {
        using var game = GameInLobby();
        var chara = game.Chara!;
        for (int id = 1; id <= Inventory.Capacity; id++) Assert.IsTrue(Inventory.Add(chara, "etc", 3000000 + id, 1));
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();

        Buttons(game).Single(b => b.LegacyId == "bossenter_entry").Press();

        Assert.AreEqual(Lobby, MapId(game));
        Assert.IsTrue(window.Show, "the window stays open");
        Assert.IsNull(game.BossRoom);
        Assert.AreEqual(0, Inventory.Count(chara, "etc", ItemData.EyeOfFire));
        Assert.AreEqual(MushTownGame.BagFullText, LastSystemLine(game));
    }

    // Close hides the window; the map and the saved return map stay as they were.
    [TestMethod]
    public void BossEntry_Close_HidesTheWindow_AndStaysInTheLobby()
    {
        using var game = GameInLobby();
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();

        Buttons(game).Single(b => b.LegacyId == "bossenter_close").Press();

        Assert.IsFalse(window.Show);
        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
    }

    // Walking out through west00 with the window open hides it as the lobby is left.
    [TestMethod]
    public void BossEntry_West00OutOfTheLobby_HidesTheWindow()
    {
        using var game = GameInLobby();
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();
        Assert.IsTrue(window.Show);

        TestGame.Get<PlayerMover>(game, "_mover").Travel = TestGame.Get<MapSession>(game, "_mapSession").Map.Portals.Single(p => p.Pn == "west00");
        TestGame.Call(game, "SweepAndLand");

        Assert.AreEqual(Town, MapId(game));
        Assert.IsFalse(window.Show);
    }

    // The trip keeps the town through Enter, Amon's Leave to the lobby, and only west00 returns and clears it.
    [TestMethod]
    public void BossEntry_EnterThenAmonLeaveAndWest00_KeepsThenClearsTheReturnMap()
    {
        using var game = GameInLobby();
        TestGame.Call(game, "OpenTalk", Adobis, true);
        var window = Window(game);
        window.Sync();
        Buttons(game).Single(b => b.LegacyId == "bossenter_entry").Press();
        Assert.AreEqual(Battle, MapId(game));
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);

        game.LeaveBossRoom();
        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(Town, game.Chara.BossReturnMap);

        TestGame.Get<PlayerMover>(game, "_mover").Travel = TestGame.Get<MapSession>(game, "_mapSession").Map.Portals.Single(p => p.Pn == "west00");
        TestGame.Call(game, "SweepAndLand");

        Assert.AreEqual(Town, MapId(game));
        Assert.AreEqual(0, game.Chara.BossReturnMap);
        Assert.IsNull(game.BossRoom);
    }
}
