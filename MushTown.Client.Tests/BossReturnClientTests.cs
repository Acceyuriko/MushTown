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
                new BossDifficulty { Difficulty = 3, LevelMin = 90, EnterFieldId = ZakumEntry } // the implemented one (Chaos)
            }
        });
        return party;
    }

    private static MushTownGame GameInZakum()
    {
        var game = TestGame.Loaded("zakum-return.png", new CharaSlot { Level = 100 });
        try
        {
            TestGame.Call(game, "LoadQuestData");
            TestGame.Set(game, "_bossParty", Party());
            TestGame.Call(game, "LoadMapData", Town);
            var family = game.BossParty.Families[0];
            game.EnterBossLobby(family); // the Boss UI's entry path: the lobby of the implemented difficulty
            TestGame.Set(game, "_bossRoom", null); // a relog keeps BossReturnMap but loses the room
            Assert.AreEqual(ZakumEntry, TestGame.Get<MapSession>(game, "_mapSession").Id);
            Assert.AreEqual(ReturnMap, game.Chara!.BossReturnMap);
            var reloaded = JsonSerializer.Deserialize<CharaSlot>(JsonSerializer.Serialize(game.Chara))!;
            Assert.AreEqual(ReturnMap, reloaded.BossReturnMap, "the saved trip survives a reload");
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static PortalItem West00(MushTownGame game) =>
        TestGame.Get<MapSession>(game, "_mapSession").Map.Portals.Single(p => p.Pn == "west00");

    // T-20261220005101: Move to Boss enters the family's lobby (the implemented difficulty's entry field) and sets no room:
    // only entering a battle map sets the room (T-20261220103746).
    [TestMethod]
    public void BossWindow_MoveToBoss_EntersTheLobbyWithoutARoom()
    {
        using var game = TestGame.Loaded("boss-lobby.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Set(game, "_bossParty", Party());
        TestGame.Call(game, "LoadMapData", Town);
        var family = game.BossParty.Families[0];

        game.EnterBossLobby(family);

        Assert.AreEqual(ZakumEntry, TestGame.Get<MapSession>(game, "_mapSession").Id);
        Assert.IsNull(game.BossRoom, "the Move page sets no room; only a battle map does");
    }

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
        CollectionAssert.AreEqual(new[] { 1 }, window.Rows.Select(f => f.Id).ToArray(), "only the family with an implemented difficulty is listed");
    }

    // T-20261220005101 / T-20261223102905 / CYG-1: the Move page lists only the boss families with an implemented difficulty
    // (Zakum Chaos, CRA four bosses, Cygnus Normal, and Gollux Hard) and only those difficulties; the level line lists only them.
    [TestMethod]
    public void BossWindow_ShowsOnlyImplementedFamiliesAndDifficulties()
    {
        using var game = TestGame.Loaded("boss-implemented.png", new CharaSlot { Level = 100 });
        TestGame.Call(game, "LoadBossParty");
        var party = game.BossParty;
        Assert.AreEqual(39, party.Families.Count, "the examined WZ table still has all 39 families");
        var rows = MushTownGame.ImplementedFamilies(party);
        CollectionAssert.AreEquivalent(new[] { 1, 4, 5, 6, 7, 11, 12, 16, 18, 22 }, rows.Select(f => f.Id).ToArray(), "Zakum, CRA four bosses, Chaos Pink Bean, Cygnus Normal, Gollux, Princess No, and Chaos Papulatus have an implemented difficulty; the rest stay hidden");

        var zakum = party.Family(1)!;
        CollectionAssert.AreEqual(new[] { 3 }, MushTownGame.ImplementedDifficulties(zakum).Select(d => d.Difficulty).ToArray());
        Assert.AreEqual(3, MushTownGame.DefaultDifficulty(zakum)!.Difficulty, "the default is Chaos, not Easy");
        Assert.AreEqual("Chaos 90", BossWindow.LevelLine(zakum), "the Level Requirement lists the implemented difficulties only");

        var gollux = party.Family(16)!;
        CollectionAssert.AreEqual(new[] { 2 }, MushTownGame.ImplementedDifficulties(gollux).Select(d => d.Difficulty).ToArray());
        Assert.AreEqual(2, MushTownGame.DefaultDifficulty(gollux)!.Difficulty, "Gollux is Hard-only");
        Assert.AreEqual("Hard 180", BossWindow.LevelLine(gollux));

        var window = TestGame.Get<BossWindow>(game, "_bossWindow");
        CollectionAssert.AreEquivalent(new[] { 1, 4, 5, 6, 7, 11, 12, 16, 18, 22 }, window.Rows.Select(f => f.Id).ToArray());
        Assert.AreEqual(3, window.SelectedDifficulty!.Difficulty, "a fresh window opens on Zakum Chaos");
        window.PoseForShot(1);
        Assert.AreEqual(3, window.SelectedDifficulty!.Difficulty, "the boss shot poses on Chaos");
        window.PoseForShot(16);
        Assert.AreEqual(2, window.SelectedDifficulty!.Difficulty, "Gollux poses on Hard");
    }

    // T-20261220005101: the Move page's entry box has no clickable difficulty row, no pick frame and no date headings: the
    // difficulty plate is the only row art, the count is the font's infinity in the WZ count spot, and no Unlimited or
    // DAILY/WEEKLY/MONTHLY label appears.
    [TestMethod]
    public void BossWindow_MovePage_NoDifficultyClick_InfinityInTheCountSpot_NoDateTitles()
    {
        using var game = TestGame.Loaded("boss-move-page.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadBossParty");
        var window = TestGame.Get<BossWindow>(game, "_bossWindow");
        var root = new GameObject();
        root.Add(new Rect(window.Rect()));
        var family = game.BossParty.Family(1)!;
        TestGame.Call(window, "AddCountBox", root, family);

        var labels = new List<Label>();
        var buttons = new List<GameObject>();
        void Walk(GameObject o)
        {
            if (o.Get<Label>() is { } label) labels.Add(label);
            if (o.Get<Button>() != null) buttons.Add(o);
            foreach (var child in o.Children) Walk(child);
        }
        Walk(root);

        string Text(Label label) => (string)typeof(Label).GetField("_text", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(label)!;
        var texts = labels.Select(Text).ToList();
        Assert.IsFalse(texts.Any(t => t.Contains("Daily", StringComparison.OrdinalIgnoreCase) || t.Contains("Weekly", StringComparison.OrdinalIgnoreCase) || t.Contains("Monthly", StringComparison.OrdinalIgnoreCase)));
        Assert.IsFalse(texts.Any(t => t.Contains("Unlimited", StringComparison.OrdinalIgnoreCase)));

        var counts = labels.Where(l => Text(l) == "∞").ToList();
        Assert.AreEqual(1, counts.Count, "one implemented difficulty, one infinity");
        var count = counts[0];
        int Dx(string name) => (int)typeof(Label).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(count)!;
        Assert.AreEqual(540, Dx("_dx"), "∞ x = countX + countNumDx = 435 + 105");
        Assert.AreEqual(134, Dx("_dy"), "∞ y = countY + countNumDy = 132 + 2");
        Assert.AreEqual(9, Dx("_px"));

        var art = window.CountBoxArt(family, open: true);
        CollectionAssert.AreEqual(
            new[] { "ui/boss_enter_diff_3.png" },
            art.Select(a => a.Key).ToArray(),
            "one difficulty row is the whole box; no bottom plate, top/day, top/week, top/month or routine/week art");
        CollectionAssert.AreEqual(
            new[] { "ui/boss_enter_diff_off_3.png" },
            window.CountBoxArt(family, open: false).Select(a => a.Key).ToArray(),
            "a family without the official exit uses the off plate");
        Assert.AreEqual(435, art[0].X);
        Assert.AreEqual(132, art[0].Y);
        Assert.AreEqual(1, art.Count, "no half box below the one row");

        Assert.AreEqual(0, buttons.Count, "no button sits on the entry box's difficulty rows");
    }

    // T-20261221002830: more than one difficulty keeps the bottom plate that closes the box; only the one-row box drops it.
    [TestMethod]
    public void BossWindow_TwoDifficulties_KeepTheBottomPlate()
    {
        using var game = TestGame.Loaded("boss-move-two.png", new CharaSlot { Level = 200 });
        var window = TestGame.Get<BossWindow>(game, "_bossWindow");
        var art = window.CountBoxArt(new List<BossDifficulty> { new() { Difficulty = 2 }, new() { Difficulty = 3 } }, open: true);
        CollectionAssert.AreEqual(
            new[] { "ui/boss_enter_diff_2.png", "ui/boss_enter_diff_3.png", "ui/boss_enter_bottom.png" },
            art.Select(a => a.Key).ToArray());
        Assert.AreEqual(132, art[0].Y);
        Assert.AreEqual(158, art[1].Y);
        Assert.AreEqual(184, art[2].Y);
        Assert.AreEqual(435, art[2].X);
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

    // T-20261220005101: a family with no implemented difficulty (Balrog) has no entry box at all.
    [TestMethod]
    public void BossWindow_NoImplementedDifficulty_DrawsNoEntryBox()
    {
        using var game = TestGame.Loaded("boss-none.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadBossParty");
        var window = TestGame.Get<BossWindow>(game, "_bossWindow");
        var family = game.BossParty.Family(2)!;
        Assert.AreEqual(0, MushTownGame.ImplementedDifficulties(family).Count);

        Assert.AreEqual(0, window.CountBoxArt(family, open: true).Count);
        var root = new GameObject();
        TestGame.Call(window, "AddCountBox", root, family);
        Assert.AreEqual(0, root.Children.Count, "no entry box art or labels for a family with no implemented difficulty");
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
