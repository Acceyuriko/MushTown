using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PrincessNoHazardClientTests
{
    [TestMethod]
    public void PatternEffects_ShareSingleCache_RouteHazardSpawn_AndExpire()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);

        var cache = TestGame.Get<Dictionary<string, (UiFramesData Raw, List<MobFrame> Frames)>>(game, "_effectSheetCache");
        int before = cache.Count;
        var sheet = TestGame.Call(game, "LoadCraStatusArt", "pno/fx_002_pre");
        Assert.IsNotNull(sheet);
        Assert.IsTrue(cache.ContainsKey("pno/fx_002_pre"));
        Assert.AreEqual(before + 1, cache.Count);

        // Route HazardSpawnEvent via real EventRouter.
        var router = TestGame.Get<EventRouter>(game, "_events");
        var ev = new HazardSpawnEvent(8801, PrincessNoData.BattleMap, Net.HazardGround, "pno/fx_002_pre", -100, PrincessNoData.BossGroundY, PrincessNoData.BossGroundY, 0f, 1500, 40, -1, 0);
        router.Route(new IWorldEvent[] { ev });

        var list = (System.Collections.IList)TestGame.Get<object>(game, "_clientHazards")!;
        Assert.AreEqual(1, list.Count);

        // pno/fx_002_pre stays visible past WarnMs (1500ms) while paused (e.g. Bind) until HazardClearEvent arrives.
        TestGame.Call(game, "StepHazardsAndDebuffs", 1600f, false);
        Assert.AreEqual(1, list.Count);
        router.Route(new IWorldEvent[] { new HazardClearEvent(8801, PrincessNoData.BattleMap) });
        TestGame.Call(game, "StepHazardsAndDebuffs", 16f, false);
        Assert.AreEqual(0, list.Count);

        // Verify one-shot blast fx_002_attack (660ms) expires cleanly too.
        router.Route(new IWorldEvent[] { new HazardSpawnEvent(8802, PrincessNoData.BattleMap, Net.HazardGround, "pno/fx_002_attack", -100, PrincessNoData.BossGroundY, PrincessNoData.BossGroundY, 0f, 660, 0, -1, 0) });
        Assert.AreEqual(1, list.Count);
        TestGame.Call(game, "StepHazardsAndDebuffs", 700f, false);
        Assert.AreEqual(0, list.Count);
    }

    [TestMethod]
    public void PrincessNoMobAction_SwitchesAnimation_AndEverySfxKeyExists()
    {
        foreach (string action in new[] { "skill1", "skill2", "skill3", "skill4", "skillAfter4", "skill5" })
            CollectionAssert.Contains(SoundKey.Sfx, PrincessNoData.ActionSfxKey(action));
        CollectionAssert.Contains(SoundKey.Sfx, PrincessNoData.PatternSfxKey("002", "End"));
        CollectionAssert.Contains(SoundKey.Sfx, "pno_die");

        var ev = new HazardSpawnEvent(8803, PrincessNoData.BattleMap, Net.HazardGround, "pno/fx_000_hit", 0, 0, 0, 0f, 600, 0, -1, 0);
        Assert.AreEqual(IWorldEvent.Everyone, ((IWorldEvent)ev).Audience);

        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        while (preload.Active) preload.Step();
        TestGame.Call(game, "StartLocalWorld");
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var boss = mobs.First(kv => kv.Value.Mob == PrincessNoData.BossMob);
        TestGame.Call(game, "ApplyMobAction", new MobActionEvent(boss.Key, "skill4", -1));
        Assert.AreEqual("skill4", boss.Value.Action);
        TestGame.Call(game, "ApplyMobAction", new MobActionEvent(boss.Key, "skillAfter4", 1));
        Assert.AreEqual("skillAfter4", boss.Value.Action);
        Assert.IsTrue(boss.Value.FacingRight);
    }
}
