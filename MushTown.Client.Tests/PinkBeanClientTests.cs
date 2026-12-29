using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class PinkBeanClientTests
{
    [TestMethod]
    public void StatueHeads_FollowTheirOwnStandBoxes_AtTheSharedSpawn()
    {
        foreach (var (id, x, y) in new[]
        {
            (PinkBeanData.SolomonMob, -677f, -540f), (PinkBeanData.RexMob, 692.5f, -538f),
            (PinkBeanData.HuginMob, -318.5f, -339f), (PinkBeanData.MuninMob, 326.5f, -339f),
            (PinkBeanData.ArielMob, 5.5f, -488f)
        })
        {
            var data = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(MushTownGame.AssetsDir, "mob", $"{id}.json")))!;
            var art = new MobArt { Data = data, Mob = id, X = PinkBeanData.StatueSpawnX, Y = PinkBeanData.StatueSpawnY };
            art.SetAction("stand");
            Assert.IsFalse(art.Data.Gage);
            Assert.AreEqual((x, y), art.Head, $"statue {id}");
            art.KeepHitBox();
            art.SetAction("die1");
            Assert.AreEqual((x, y), art.Head, $"last hit on statue {id}");
        }
    }

    [TestMethod]
    public void BossWindow_And_LobbyNpc_OpenChaosPinkBean_AndPreloadSharesBanishManifest()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        // Boss UI includes Chaos Pink Bean (family 11, difficulty 3).
        var families = MushTownGame.ImplementedFamilies(game.BossParty);
        var pb = families.SingleOrDefault(f => f.Id == PinkBeanData.Family);
        Assert.IsNotNull(pb, "BossWindow must list Chaos Pink Bean (family 11)");
        Assert.AreEqual(PinkBeanData.ChaosDifficulty, MushTownGame.DefaultDifficulty(pb)!.Difficulty);

        // Lobby NPC 2141001 opens BossEnterWindow for family 11.
        TestGame.Call(game, "EnterMap", PinkBeanData.LobbyMap);
        TestGame.Call(game, "OpenTalk", PinkBeanData.LobbyNpc, true);
        var enterWin = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        Assert.IsTrue(enterWin.Show);
        Assert.AreEqual(PinkBeanData.ChaosDifficulty, enterWin.Difficulties.Single().Difficulty,
            "BossEnterWindow opened by 2141001 must show Chaos (3) difficulty for Pink Bean");

        // Enter battle map -> preload runs once and blocks BossReady until done; banish map skips second preload.
        TestGame.Call(game, "EnterMap", PinkBeanData.BattleMap);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        Assert.IsTrue(preload.Active, "270051100 must start cpb preload");
        while (preload.Active) preload.Step();

        TestGame.Call(game, "EnterMap", PinkBeanData.BanishMap);
        Assert.IsFalse(preload.Active, "banish map 270051200 shares cpb manifest and must not reload");

        // Exit NPC 2141002 has Leave option.
        Assert.IsTrue((bool)TestGame.Call(game, "NpcHasLeave", PinkBeanData.GateNpc)!);
    }
}
