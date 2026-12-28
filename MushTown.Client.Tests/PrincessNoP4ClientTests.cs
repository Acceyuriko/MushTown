using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PrincessNoP4ClientTests
{
    [TestMethod]
    public void WeaknessDebuff_BlocksJump_ViaEventRouter_AndExpires()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var save = new SaveData();
        save.Slots[0] = new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage, Level = 200, Hp = 50_000, Mp = 50_000 };
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = save;
        session.Slot = 0;
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        while (preload.Active) preload.Step();

        float normalJump = (float)TestGame.Call(game, "OwnJump")!;
        Assert.IsTrue(normalJump < 0f, $"expected negative JumpV0, got {normalJump}");

        var router = TestGame.Get<EventRouter>(game, "_events");
        router.Route(new IWorldEvent[] { new PlayerDebuffEvent(PrincessNoData.BattleMap, Net.DebuffWeakness, 0, 4000, 0, Owner: 0) });

        var combat = TestGame.Get<CombatSession>(game, "_combat");
        Assert.IsTrue(combat.Fighter.Weakened);
        Assert.AreEqual(0f, (float)TestGame.Call(game, "OwnJump")!, "Weakness must block jumping");

        combat.Fighter.Tick(4000f);
        Assert.IsFalse(combat.Fighter.Weakened);
        Assert.AreEqual(normalJump, (float)TestGame.Call(game, "OwnJump")!);
    }

    [TestMethod]
    public void Preload_LoadsGoldfishBallAndSakuraSheets_IntoSingleEffectCache()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "EnterMap", PrincessNoData.BattleMap);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        while (preload.Active) preload.Step();

        var cache = TestGame.Get<Dictionary<string, (UiFramesData Raw, List<MobFrame> Frames)>>(game, "_effectSheetCache");
        Assert.IsTrue(cache.ContainsKey("pno/fx_004_screen"));
        Assert.IsTrue(cache.ContainsKey("pno/fx_004_hit"));
        Assert.IsTrue(cache.ContainsKey(PrincessNoData.GoldfishBallArt));
        Assert.IsTrue(cache[PrincessNoData.GoldfishBallArt].Frames.Count > 0);
    }
}
