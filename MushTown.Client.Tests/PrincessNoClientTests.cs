using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PrincessNoClientTests
{
    [TestMethod]
    public void BossMaps_NoChair_NpcRows_AndBossEnterWindow()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var party = game.BossParty;
        var family = party.Family(PrincessNoData.Family)!;
        Assert.AreEqual("Princess No", family.Name);
        Assert.AreEqual(PrincessNoData.LobbyMap, MushTownGame.DefaultDifficulty(family)!.EnterFieldId);

        // Plaza -> opens BossEnterWindow for family 18.
        TestGame.Call(game, "EnterMap", PrincessNoData.LobbyMap);
        Assert.IsTrue(game.InBossField);
        TestGame.Call(game, "OpenTalk", PrincessNoData.LobbyNpc, true);
        var enterWnd = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        Assert.AreEqual(1, enterWnd.Difficulties.Count);
        Assert.AreEqual(PrincessNoData.NormalDifficulty, enterWnd.Difficulties[0].Difficulty);

        // Waiting room: NoChair blocks sitting, Ayame 9270325 exposes Enter + Leave, IsBossReadyMap is false.
        TestGame.Call(game, "EnterMap", PrincessNoData.WaitingMap);
        Assert.IsTrue(game.InBossField);
        Assert.IsTrue(game.GameMap.Info.NoChair);
        Assert.IsFalse(game.CanSitNow());
        Assert.IsTrue(game.NpcHasEnterPno(PrincessNoData.WaitingNpc));
        Assert.IsTrue(game.NpcHasLeave(PrincessNoData.WaitingNpc));
        Assert.IsFalse((bool)typeof(MushTownGame).GetMethod("IsBossReadyMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, new object[] { PrincessNoData.WaitingMap })!);

        // 5th floor: NoChair blocks sitting, HideMinimap=true, Door 9401486 exposes Leave, IsBossReadyMap is true.
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);
        Assert.IsTrue(game.InBossField);
        Assert.IsTrue(game.GameMap.Info.NoChair);
        Assert.IsTrue(game.GameMap.Info.HideMinimap);
        Assert.IsFalse(game.CanSitNow());
        Assert.IsTrue(game.NpcHasLeave(PrincessNoData.GateNpc));
        Assert.IsTrue((bool)typeof(MushTownGame).GetMethod("IsBossReadyMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, new object[] { PrincessNoData.BattleMap })!);
    }
}
