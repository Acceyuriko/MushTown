using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PrincessNoTrigramClientTests
{
    [TestMethod]
    public void EventRouter_TogglesDynamicPlatforms_ClearsGroundOnVanish_AndShowsNotice()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);

        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        while (preload.Active) preload.Step();

        var session = TestGame.Get<MapSession>(game, "_mapSession");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var router = TestGame.Get<EventRouter>(game, "_events");

        // Initially all 5 NH0..NH4 footholds & dynamic objs are hidden.
        Assert.AreEqual(2, session.Map.Footholds.Count, "only main ground segments (sn 1, 2) should be active initially");
        Assert.IsFalse(session.Map.Objs.Any(o => o.Dynamic));

        // Activate NH1 (index 1, sn 3) via EventRouter.
        var states = new byte[5];
        states[1] = PrincessNoData.TrigramStopable;
        router.Route(new IWorldEvent[] { new PnoTrigramEvent(PrincessNoData.BattleMap, PrincessNoData.PackTrigramStates(states), 1, 1, 1500, 3000, 0) });

        var nh1Fh = session.Map.Footholds.SingleOrDefault(f => f.Sn == 3);
        Assert.IsNotNull(nh1Fh, "NH1 foothold sn=3 must be active when Stopable");
        Assert.IsTrue(session.Map.Objs.Any(o => o.Dynamic && o.Sn == 3), "NH1 obj must be visible when Stopable");
        string? notice = (string?)TestGame.Call(game, "CurrentNotice");
        Assert.IsFalse(string.IsNullOrEmpty(notice));

        // Stand on NH1, then turn all trigrams Inactive -> platform hides and mover.Ground clears so player falls naturally.
        mover.Ground = nh1Fh;
        router.Route(new IWorldEvent[] { new PnoTrigramEvent(PrincessNoData.BattleMap, 0, -1, -1, 0, 3000, 3) });

        Assert.IsFalse(session.Map.Footholds.Any(f => f.Sn == 3));
        Assert.IsFalse(session.Map.Objs.Any(o => o.Dynamic));
        Assert.IsNull(mover.Ground, "standing player must lose Ground when dynamic platform disappears");
        Assert.AreEqual(PrincessNoData.TrigramDispelledNotice, TestGame.Call(game, "CurrentNotice"));
    }

    [TestMethod]
    public void SpaceHold_RespectsInputCapture_AndTracksPressReleaseEdges()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        while (preload.Active) preload.Step();
        TestGame.Call(game, "StartLocalWorld");

        var local = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        var fight = local.PrincessNoFightOf(PrincessNoData.BattleMap)!;
        var hud = TestGame.Get<HudSession>(game, "_hud");

        // Capture=true blocks Space hold even when Space is physically down.
        game.UseInput(() => new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.Space), () => default);
        hud.Input.Capture = true;
        TestGame.Call(game, "StepPrincessNoTrigrams", 16f, true);
        Assert.IsFalse(fight.HoldingPlayers.Contains(0), "Capture=true must block PnoHold(true)");

        // Capture=false sends press edge -> HoldingPlayers contains local id 0.
        hud.Input.Capture = false;
        TestGame.Call(game, "StepPrincessNoTrigrams", 16f, true);
        Assert.IsTrue(fight.HoldingPlayers.Contains(0));

        // Releasing Space sends release edge -> removed from HoldingPlayers.
        game.UseInput(() => new Microsoft.Xna.Framework.Input.KeyboardState(), () => default);
        TestGame.Call(game, "StepPrincessNoTrigrams", 16f, true);
        Assert.IsFalse(fight.HoldingPlayers.Contains(0));
    }
}
