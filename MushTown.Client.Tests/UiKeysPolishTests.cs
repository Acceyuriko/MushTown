using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class UiKeysPolishTests
{
    private static MushTownGame CreateReadyGame(int mapId = PrincessNoData.LobbyMap)
    {
        UiWindow.List.Clear();
        var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var save = new SaveData();
        save.Slots[0] = new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage, Level = 200, Hp = 50_000, Mp = 50_000 };
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = save;
        session.Slot = 0;
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "EnterMap", mapId);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        while (preload.Active) preload.Step();
        return game;
    }

    private static bool StepInput(MushTownGame game, float dtMs, params Keys[] keys)
    {
        var frame = new FrameInput();
        var gt = new GameTime(TimeSpan.FromMilliseconds(dtMs), TimeSpan.FromMilliseconds(dtMs));
        return (bool)TestGame.Call(game, "UpdateInput", gt, new KeyboardState(keys), new MouseState(), frame)!;
    }

    [TestMethod]
    public void DeathPopup_SpaceRevives_TypingBlocksSpace_And30sAutoRevives()
    {
        using var game = CreateReadyGame();
        var combat = TestGame.Get<CombatSession>(game, "_combat");
        var chat = TestGame.Get<ChatWindow>(game, "_chatWindow");

        // Die sets 30s countdown.
        TestGame.Call(game, "Die");
        Assert.IsTrue(combat.Death.Dead);
        Assert.AreEqual(MushTownGame.DeathAutoReviveMs, TestGame.Get<float>(game, "_deathAutoReviveMs"));

        // Chat focused: Space does NOT revive.
        chat.FocusInput(new KeyboardState());
        Assert.IsTrue(chat.Focused);
        StepInput(game, 16f, Keys.Space);
        Assert.IsTrue(combat.Death.Dead, "Space while chat is focused must not revive");
        TestGame.Call(chat, "Unfocus");
        Assert.IsFalse(chat.Focused);

        // Release Space then press Space -> revives immediately and consumes the frame (returns false).
        StepInput(game, 16f);
        bool keepGoing = StepInput(game, 16f, Keys.Space);
        Assert.IsFalse(keepGoing, "Space revive must return false to stop same-frame bleed-through");
        Assert.IsFalse(combat.Death.Dead);
        Assert.AreEqual(0f, TestGame.Get<float>(game, "_deathAutoReviveMs"));

        // Die again and let 30s elapse -> auto-revives even without pressing Space.
        TestGame.Call(game, "Die");
        Assert.IsTrue(combat.Death.Dead);
        StepInput(game, 29_900f);
        Assert.IsTrue(combat.Death.Dead);
        bool autoKeep = StepInput(game, 200f);
        Assert.IsFalse(autoKeep);
        Assert.IsFalse(combat.Death.Dead);
    }

    [TestMethod]
    public void BossWindow_And_BossEnterWindow_KeyboardNavigation_AndPartyMemberGuard()
    {
        using var game = CreateReadyGame(PrincessNoData.LobbyMap);
        var bossWin = TestGame.Get<BossWindow>(game, "_bossWindow");
        var enterWin = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        var input = new InputController();

        // BossWindow: Down moves _sel from 0 to 1, Up moves back to 0.
        bossWin.Show = true;
        Assert.AreEqual(0, bossWin.SelectedIndex);
        input.Poll(new KeyboardState(Keys.Down), Point.Zero, false, false, 0);
        bossWin.UpdateKeys(input);
        Assert.AreEqual(1, bossWin.SelectedIndex);
        input.Poll(new KeyboardState(), Point.Zero, false, false, 0);
        input.Poll(new KeyboardState(Keys.Up), Point.Zero, false, false, 0);
        bossWin.UpdateKeys(input);
        Assert.AreEqual(0, bossWin.SelectedIndex);

        // BossEnterWindow: member pose blocks Space entry.
        bossWin.Show = false;
        enterWin.OpenForFamily(PrincessNoData.Family);
        enterWin.PoseMemberForShot();
        input.Poll(new KeyboardState(), Point.Zero, false, false, 0);
        input.Poll(new KeyboardState(Keys.Space), Point.Zero, false, false, 0);
        enterWin.UpdateKeys(input);
        Assert.IsTrue(enterWin.Show, "non-leader party member must not enter via Space");
    }

    [TestMethod]
    public void NpcTalk_KeyboardSelectsOptions_TurnsPages_AndRespectsCapture()
    {
        using var game = CreateReadyGame(PrincessNoData.WaitingMap);
        var hud = TestGame.Get<HudSession>(game, "_hud");

        // Open Ayame (9270325) in PNO waiting room -> has option "Enter Temple 5th Floor" (and possibly quests).
        TestGame.Call(game, "OpenTalk", PrincessNoData.WaitingNpc, true);
        int npc = TestGame.Get<int>(game, "_talkNpc");
        Assert.AreEqual(PrincessNoData.WaitingNpc, npc);
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkSel"));

        // Capture=true blocks Up/Down/Space talk navigation.
        hud.Input.Capture = true;
        var chat = TestGame.Get<ChatWindow>(game, "_chatWindow");
        chat.FocusInput(new KeyboardState());
        StepInput(game, 16f, Keys.Down);
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkSel"));
        TestGame.Call(chat, "Unfocus");

        // With _craPieceId open, NPC talk keyboard logic must yield.
        TestGame.Set(game, "_craPieceId", PrincessNoData.PieceCaptivating);
        StepInput(game, 16f, Keys.Space);
        Assert.AreEqual(PrincessNoData.WaitingNpc, TestGame.Get<int>(game, "_talkNpc"));
        TestGame.Set(game, "_craPieceId", 0);

        // Fresh Space with no chat capture executes the selected option (0).
        StepInput(game, 16f); // clear any held key edge
        StepInput(game, 16f, Keys.Space);
        Assert.AreNotEqual(PrincessNoData.WaitingMap, TestGame.Get<MapSession>(game, "_mapSession").Id,
            "Space on Ayame's waiting room option must enter Temple 5th Floor");
    }

    [TestMethod]
    public void ShopAdvanceSelection_MovesToNextOnKeep_KeepsIndexOnRemove_AndClampsAtEnd()
    {
        using var game = CreateReadyGame(PrincessNoData.LobbyMap);
        var chara = TestGame.Get<CharaSession>(game, "_session").Save!.Slots[0]!;
        Inventory.Ensure(chara);
        chara.Mesos = 100_000_000;
        var items = TestGame.Get<Dictionary<int, ItemData>>(game, "_items");
        int potionA = items.Values.First(i => i.Slot == null && i.Price > 0 && !ItemData.IsChairId(i.ItemId)).ItemId;
        var shopNpc = TestGame.Get<Dictionary<int, ShopData>>(game, "_shops").Keys.First();

        TestGame.Call(game, "OpenShop", shopNpc);
        TestGame.Call(game, "BuildShopScene");
        var left = TestGame.Get<List<(int Key, string Tab, Action Act)>>(game, "_shopLeftActions");
        Assert.IsTrue(left.Count >= 2, "expected shop with at least 2 items");

        // Buy (row remains in left list): advancing from index 0 selects index 1.
        TestGame.Call(game, "SelectShopRow", left[0].Key, false, left[0].Tab);
        TestGame.Call(game, "AdvanceShopSelection", false, 0, left[0].Key, left[0].Tab);
        Assert.AreEqual(left[1].Key, TestGame.Get<int>(game, "_shopSelId"), "after buying row 0, selection must advance to row 1");

        // At last row (row remains): stays clamped at last row.
        int last = left.Count - 1;
        TestGame.Call(game, "AdvanceShopSelection", false, last, left[last].Key, left[last].Tab);
        Assert.AreEqual(left[last].Key, TestGame.Get<int>(game, "_shopSelId"));

        // Sell simulation (removed row): selecting index 0 with a key no longer in the list keeps index 0 (the new next item).
        TestGame.Call(game, "AdvanceShopSelection", false, 0, -999999, "");
        Assert.AreEqual(left[0].Key, TestGame.Get<int>(game, "_shopSelId"));
        _ = potionA;
    }

    [TestMethod]
    public void PushAppearance_SplitsSyncCurrentAndAsyncRest_InLiveMode_AndFullSyncInShotMode()
    {
        var (liveSync, liveAsync) = MushTownGame.SplitAppearanceActions("walk1", shot: false);
        CollectionAssert.AreEquivalent(new[] { "walk1", "stand1" }, liveSync);
        Assert.IsTrue(liveAsync.Length > 0);
        CollectionAssert.AreEquivalent(Net.Actions, liveSync.Concat(liveAsync).ToArray());

        var (fallbackSync, fallbackAsync) = MushTownGame.SplitAppearanceActions("invalid_action", shot: false);
        CollectionAssert.AreEquivalent(new[] { "stand1" }, fallbackSync);
        CollectionAssert.AreEquivalent(Net.Actions, fallbackSync.Concat(fallbackAsync).ToArray());

        var (shotSync, shotAsync) = MushTownGame.SplitAppearanceActions("walk1", shot: true);
        CollectionAssert.AreEquivalent(Net.Actions, shotSync);
        Assert.AreEqual(0, shotAsync.Length);
    }
}
