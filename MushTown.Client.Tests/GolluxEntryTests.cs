using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class GolluxEntryTests
{
    private const int Town = 10000;
    private const int Lobby = 863010000;
    private const int Head = 863010600;
    private const int Reward = 863010700;

    private static int MapId(MushTownGame game) => TestGame.Get<MapSession>(game, "_mapSession").Id;
    private static MapData MapData(MushTownGame game) => TestGame.Get<MapSession>(game, "_mapSession").Map;

    [TestMethod]
    public void GolluxAssets_MapsAndMobsExportedWithHardOverrides()
    {
        using var game = TestGame.Loaded("gollux-assets.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadQuestData");
        string root = TestGame.Get<string>(game, "_assetsDir");

        // Lobby 863010000
        TestGame.Call(game, "LoadMapData", Lobby);
        var lobby = MapData(game);
        Assert.AreEqual("BgmBT/velludfieldBattle", lobby.Info.Bgm);
        CollectionAssert.AreEquivalent(new[] { 9390120, 9390122, 9390123, 9390126 }, lobby.Npcs.Select(n => n.NpcId).ToArray());
        var out00 = lobby.Portals.Single(p => p.Pn == "out00");
        Assert.IsTrue(out00.Return, "out00 must be the official return door");
        Assert.AreEqual(PortalRules.NoTarget, out00.Tm);

        // Head battle map 863010600
        TestGame.Call(game, "LoadMapData", Head);
        var head = MapData(game);
        Assert.AreEqual("BgmBT/velludBossBattle", head.Info.Bgm);
        // Phase 1 hides P2/P3 dynamic platforms (2 live: ground + anchor); P2 -> 4; P3 -> 5.
        Assert.AreEqual(2, head.Footholds.Count);
        TestGame.Get<MapSession>(game, "_mapSession").SetGolluxPhase(2);
        Assert.AreEqual(4, head.Footholds.Count);
        TestGame.Get<MapSession>(game, "_mapSession").SetGolluxPhase(3);
        Assert.AreEqual(5, head.Footholds.Count);
        Assert.AreEqual(15, head.Info.ConsumeItemCoolTime);
        Assert.IsTrue(head.Info.ReviveCurFieldOfNoTransfer);
        Assert.AreEqual(-345, head.Info.ReviveX);
        Assert.AreEqual(-20, head.Info.ReviveY);
        Assert.AreEqual(2000, head.Info.ReviveNotDamagedMs);
        Assert.AreEqual(Lobby, head.Info.ForcedReturn);
        Assert.IsFalse(head.Life.Any(l => l.MobId == 9390603), "Death Count Dummy must not spawn");
        Assert.IsFalse(head.Portals.Single(p => p.Pn == "out00").Return, "battle out00 is not lobby Return");
        Assert.AreEqual(Lobby, head.Portals.Single(p => p.Pn == "out00").Tm, "battle out00 goes to lobby");
        Assert.AreEqual(GolluxData.P1JawMob, head.Info.BossMobId);
        foreach (string pn in new[] { "cx1_1", "cx2_1", "cx2_2", "cx3_1" })
            Assert.IsTrue(head.Portals.Any(p => p.Pn == pn && p.Tm == Head), $"missing hidden portal {pn}");

        // Reward map 863010700 (T-20261223102909 remaps out00 back to lobby 863010000:sp)
        TestGame.Call(game, "LoadMapData", Reward);
        var reward = MapData(game);
        Assert.AreEqual(Lobby, reward.Info.ReturnMap);
        Assert.AreEqual(Lobby, reward.Info.ForcedReturn);
        var rewardOut = reward.Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual(Lobby, rewardOut.Tm);
        Assert.AreEqual("sp", rewardOut.Tn);

        // Mobs: Hard overrides for 9390600..602 + Veilstone + Corrupted/Purified Heart
        foreach (var (mobId, level, hp, def) in new[]
        {
            (9390600, 190, 75_000_000_000L, 1.50),
            (9390601, 190, 75_000_000_000L, 1.50),
            (9390602, 190, 15_000_000_000L, 1.50),
        })
        {
            var m = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "mob", $"{mobId}.json")))!;
            Assert.AreEqual(level, m.Level, $"level {mobId}");
            Assert.AreEqual(hp, m.MaxHp, $"hp {mobId}");
            Assert.AreEqual(def, m.Def, 0.001, $"pdr {mobId}");
            Assert.AreEqual(def, m.MDef, 0.001, $"mdr {mobId}");
            foreach (var f in m.Actions.SelectMany(a => a.Frames))
                Assert.IsTrue(File.Exists(Path.Combine(root, f.Image)), f.Image);
        }

        foreach (int mobId in new[] { 9390620, 9390621, 9390622, 9390623, 9601461, 9601463 })
        {
            var m = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "mob", $"{mobId}.json")))!;
            Assert.IsTrue(m.Actions.Count > 0, $"mob {mobId} actions");
            foreach (var f in m.Actions.SelectMany(a => a.Frames))
                Assert.IsTrue(File.Exists(Path.Combine(root, f.Image)), f.Image);
        }
        var heart = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "mob", "9601461.json")))!;
        CollectionAssert.Contains(heart.Revive, 9601463);

        // Client LoadMob must succeed for every Gollux mob (including 9390600/9390602 normalized hit -> hit1).
        foreach (int mobId in new[] { 9390600, 9390601, 9390602, 9390620, 9390621, 9390622, 9390623, 9601461, 9601463 })
        {
            var loaded = (MobData)TestGame.Call(game, "LoadMob", mobId)!;
            Assert.IsTrue(loaded.Actions.Any(a => a.Name == "hit1"), $"mob {mobId} missing normalized hit1");
        }

        // Boss Entry illustration exists
        Assert.IsTrue(File.Exists(Path.Combine(root, "ui", "bossenter_mob_16.png")));
    }

    [TestMethod]
    public void GolluxBossUi_MoveToLobbyEnterHeadLeaveAndPotionCd()
    {
        using var game = TestGame.Loaded("gollux-flow.png", new CharaSlot { Level = 200 });
        TestGame.Call(game, "LoadQuestData");
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", Town);

        var gollux = game.BossParty.Family(16)!;
        var hard = MushTownGame.DefaultDifficulty(gollux)!;
        Assert.AreEqual(2, hard.Difficulty);
        Assert.AreEqual(180, hard.LevelMin);
        Assert.AreEqual(Lobby, hard.EnterFieldId);
        Assert.IsTrue(game.BossOpen(gollux));
        Assert.AreEqual("Hard 180", BossWindow.LevelLine(gollux));
        Assert.AreEqual(Head, MushTownGame.BattleMap(gollux, hard));

        // Move to Boss -> lobby 863010000
        game.EnterBossLobby(gollux);
        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
        Assert.IsNull(game.BossRoom);

        // Return door out00 -> back to Town
        game.LeaveBoss();
        Assert.AreEqual(Town, MapId(game));
        Assert.AreEqual(0, game.Chara.BossReturnMap);

        // Re-enter lobby -> open Boss Entry via Heart Tree Guardian (9390120) -> Enter Head 863010600
        game.EnterBossLobby(gollux);
        TestGame.Call(game, "OpenTalk", MushTownGame.GolluxGuardianNpc, true);
        var enterWin = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        Assert.IsTrue(enterWin.Show, "9390120 should open BossEnter window");
        Assert.AreEqual(1, enterWin.Difficulties.Count);
        Assert.AreEqual(2, enterWin.Difficulties[0].Difficulty);

        Assert.IsTrue(game.EnterBossRoom(gollux, hard));
        Assert.AreEqual(Head, MapId(game));
        Assert.AreEqual(new BossRoom(16, 2, Head), game.BossRoom);
        Assert.AreEqual(15, MapData(game).Info.ConsumeItemCoolTime);

        // Head battle map blocks Cash Shop and redirects relog/save back to lobby.
        Assert.IsTrue(MushTownGame.IsBossBattleMap(MapData(game).Info, Head));
        Assert.AreEqual(GolluxData.P1JawMob, MapData(game).Info.BossMobId);
        TestGame.Call(game, "ShowWindow", HotkeyAction.CashShop);
        Assert.IsFalse(UiWindow.List.OfType<CashShopWindow>().Single().Show, "CashShop blocked in 863010600");
        TestGame.Call(game, "ToBossLobby", game.Chara);
        Assert.AreEqual(Lobby, game.Chara.Map);
        Assert.IsNull(game.Chara.X);
        Assert.IsNull(game.Chara.Y);

        // Head out00 links to lobby 863010000 for temporary exit / re-entry.
        var headOut = MapData(game).Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual(Lobby, headOut.Tm);
        Assert.IsFalse(headOut.Return);

        // BossLobbyTarget boundary checks (including PortalRules.NoTarget guard).
        Assert.AreEqual(Lobby, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = Head, ForcedReturn = Lobby }, Head));
        Assert.AreEqual(Head, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = Head, ForcedReturn = 0 }, Head));
        Assert.AreEqual(Head, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = Head, ForcedReturn = PortalRules.NoTarget }, Head));
        Assert.AreEqual(211042300, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = 211042300, ForcedReturn = Lobby }, 280030000));

        // LeaveBossRoom uses ForcedReturn fallback (863010600 -> 863010000) and keeps BossReturnMap.
        game.LeaveBossRoom();
        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(Town, game.Chara.BossReturnMap);
        Assert.IsNull(game.BossRoom);

        // Lobby isolation on FollowLeaderIn: Zakum lobby ignores Gollux call, Gollux lobby follows.
        TestGame.Call(game, "TravelTo", MushTownGame.ZakumLobbyMap);
        TestGame.Call(game, "FollowLeaderIn", new BossCallEvent(Head, 77));
        Assert.AreEqual(MushTownGame.ZakumLobbyMap, MapId(game));

        TestGame.Call(game, "TravelTo", Lobby);
        TestGame.Call(game, "FollowLeaderIn", new BossCallEvent(Head, 77));
        Assert.AreEqual(Head, MapId(game));
    }
}
