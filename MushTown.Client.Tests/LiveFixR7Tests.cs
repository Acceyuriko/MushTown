using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// Regression tests for live-fix r7 (2026-12-29):
// 1. Boss UI Space/Enter does not bleed through to TalkNearest().
// 2. NPC dialogue option red arrow sits strictly inside the x=155 white box (right of the x=148 divider).
// 3. Chat window defaults to minimised (folded) on fresh launch.
// 4. Overhead single-slot debuffs rotate every 1000ms.
[TestClass]
public sealed class LiveFixR7Tests
{
    private static bool FieldBool(object o, string name) =>
        (bool)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    [TestMethod]
    public void LiveTint_OptionArrow_StaysInsideWhiteBoxRightOfDivider()
    {
        var (arrowX, textX) = LiveTint.OptionDrawXs(rectX: 155, dx: 0, arrowW: 6, hasArrow: true);
        Assert.IsTrue(arrowX >= 151, $"arrow left edge ({arrowX}) must stay strictly right of x=148 divider");
        Assert.AreEqual(155, arrowX);
        Assert.AreEqual(164, textX);

        var (noArrowX, plainTextX) = LiveTint.OptionDrawXs(rectX: 155, dx: 0, arrowW: 0, hasArrow: false);
        Assert.AreEqual(155, noArrowX);
        Assert.AreEqual(155, plainTextX);
    }

    [TestInitialize]
    public void ResetWindows() => UiWindow.List.Clear();

    [TestCleanup]
    public void ClearWindows() => UiWindow.List.Clear();

    [TestMethod]
    public void ChatWindow_DefaultsMinimised()
    {
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        var chat = (ChatWindow)TestGame.Call(game, "WindowFor", HotkeyAction.Chat)!;
        Assert.IsTrue(FieldBool(chat, "_minimised"), "fresh chat window must start folded");
    }

    [TestMethod]
    public void OverheadDebuffs_RotateEvery1000ms()
    {
        var none = MushTownGame.CollectHeadDebuffs(false, false, false, false, false);
        Assert.IsNull(MushTownGame.PickHeadDebuff(none, 0));

        var one = MushTownGame.CollectHeadDebuffs(true, false, false, false, false);
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(one, 0));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(one, 1500));

        var two = MushTownGame.CollectHeadDebuffs(true, false, false, true, false);
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(two, 0));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(two, 999));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Seal, MushTownGame.PickHeadDebuff(two, 1000));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(two, 2000));

        var four = MushTownGame.CollectHeadDebuffs(true, true, true, false, true);
        Assert.AreEqual(4, four.Count);
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(four, 0));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Reverse, MushTownGame.PickHeadDebuff(four, 1000));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Poison, MushTownGame.PickHeadDebuff(four, 2000));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Zombify, MushTownGame.PickHeadDebuff(four, 3000));
        Assert.AreEqual(MushTownGame.HeadDebuffKind.Stun, MushTownGame.PickHeadDebuff(four, 4000));
    }

    [TestMethod]
    public void BossEnterWindow_Space_DoesNotBleedThroughToTalkNearest()
    {
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var save = new SaveData();
        save.Slots[0] = new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage, Level = 200, Hp = 50_000, Mp = 50_000 };
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = save;
        session.Slot = 0;
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "EnterMap", PinkBeanData.LobbyMap);

        var enterWin = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        enterWin.OpenForFamily(PinkBeanData.Family);
        Assert.IsTrue(enterWin.Show, "OpenForFamily must open BossEnterWindow");

        // Empty / navigation keys while BossEnterWindow is open must return true so mouse/hover/drag/network keep running.
        var idleFrame = new FrameInput();
        var gt = new GameTime(TimeSpan.FromMilliseconds(16.6), TimeSpan.FromMilliseconds(16.6));
        Assert.IsTrue((bool)TestGame.Call(game, "UpdateInput", gt, new KeyboardState(), new MouseState(), idleFrame)!,
            "idle frame with BossEnterWindow open must continue processing mouse/HUD/world updates");
        Assert.IsTrue((bool)TestGame.Call(game, "UpdateInput", gt, new KeyboardState(Keys.Down), new MouseState(), new FrameInput())!,
            "navigation key with BossEnterWindow open must continue processing mouse/HUD/world updates");

        // Press Space while BossEnterWindow is open; UpdateInput must return false without opening TalkNpc.
        var confirmFrame = new FrameInput();
        bool cont = (bool)TestGame.Call(game, "UpdateInput", gt, new KeyboardState(Keys.Space), new MouseState(), confirmFrame)!;
        Assert.IsFalse(cont, "BossEnterWindow confirm key must stop same-frame input propagation");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_talkNpc"), "Space must not bleed through to TalkNearest");
    }

    [TestMethod]
    public void ReviveGaugeEdgeY_AlignsInsideDarkBlueTrough()
    {
        int edgeY = MushTownGame.ReviveGaugeEdgeY(fillY: 115, fillH: 12, edgeOy: 16);
        Assert.AreEqual(111, edgeY);
        Assert.IsTrue(edgeY >= 111 && edgeY + 20 <= 133, $"edge [y={edgeY}..{edgeY + 20}] must stay inside [111, 133] trough");
    }
}
