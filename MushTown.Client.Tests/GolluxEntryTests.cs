using System.Text.Json;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class GolluxEntryTests
{
    private const int Town = 10000;
    private const int Lobby = 863010000;
    private const int Heart = 863010500;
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
        var in01 = lobby.Portals.Single(p => p.Pn == "in01");
        Assert.AreEqual(PortalRules.NoTarget, in01.Tm);
        Assert.AreEqual(8, in01.Frames.Count, "lobby in01 must export 8 pv/default swirl frames");
        Assert.IsTrue(MushTownGame.ShowScriptPortalArt(Lobby, "in01"));
        Assert.IsFalse(MushTownGame.ShowScriptPortalArt(Town, "in01"));

        // Heart transition map 863010500
        TestGame.Call(game, "LoadMapData", Heart);
        var heartMap = MapData(game);
        Assert.AreEqual(0, heartMap.Npcs.Count, "heart transition map has no NPCs");
        Assert.AreEqual(0, heartMap.Life.Count, "heart transition map has no mobs");
        CollectionAssert.AreEquivalent(new[] { "sp", "in00", "out00" }, heartMap.Portals.Select(p => p.Pn).ToArray());
        var heartIn = heartMap.Portals.Single(p => p.Pn == "in00");
        Assert.AreEqual(Head, heartIn.Tm);
        Assert.AreEqual("sp", heartIn.Tn);
        Assert.AreEqual(8, heartIn.Frames.Count, "heart in00 must have swirl frames");
        var heartOut = heartMap.Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual(Lobby, heartOut.Tm);
        Assert.AreEqual("sp", heartOut.Tn);
        Assert.AreEqual(8, heartOut.Frames.Count, "heart out00 must have swirl frames");
        Assert.AreEqual(Lobby, heartMap.Info.ForcedReturn);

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
        Assert.AreEqual(Heart, head.Portals.Single(p => p.Pn == "out00").Tm, "battle out00 goes to heart 863010500");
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

        // Mobs: Hellux overrides for 9390600..602 + Veilstone + Corrupted/Purified Hearts
        foreach (var (mobId, level, hp, def) in new[]
        {
            (9390600, 190, 350_000_000_000L, 1.50),
            (9390601, 190, 350_000_000_000L, 1.50),
            (9390602, 190, 70_000_000_000L, 1.50),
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

        foreach (int mobId in new[] { 9390620, 9390621, 9390622, 9390623, 9601461, 9601462, 9601463 })
        {
            var m = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "mob", $"{mobId}.json")))!;
            Assert.IsTrue(m.Actions.Count > 0, $"mob {mobId} actions");
            foreach (var f in m.Actions.SelectMany(a => a.Frames))
                Assert.IsTrue(File.Exists(Path.Combine(root, f.Image)), f.Image);
        }
        var heart = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "mob", "9601462.json")))!;
        CollectionAssert.Contains(heart.Revive, 9601463);

        // Client LoadMob must succeed for every Gollux mob (including 9390600/9390602 normalized hit -> hit1).
        foreach (int mobId in new[] { 9390600, 9390601, 9390602, 9390620, 9390621, 9390622, 9390623, 9601461, 9601462, 9601463 })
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
        Assert.AreEqual(Heart, MushTownGame.BattleMap(gollux, hard));

        // Move to Boss -> lobby 863010000
        game.EnterBossLobby(gollux);
        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(Town, game.Chara!.BossReturnMap);
        Assert.IsNull(game.BossRoom);

        // Return door out00 -> back to Town
        game.LeaveBoss();
        Assert.AreEqual(Town, MapId(game));
        Assert.AreEqual(0, game.Chara.BossReturnMap);

        // Re-enter lobby -> open Boss Entry via Heart Tree Guardian (9390120) -> Enter Heart 863010500 first
        game.EnterBossLobby(gollux);
        TestGame.Call(game, "OpenTalk", MushTownGame.GolluxGuardianNpc, true);
        var enterWin = TestGame.Get<BossEnterWindow>(game, "_bossEnterWindow");
        Assert.IsTrue(enterWin.Show, "9390120 should open BossEnter window");
        Assert.AreEqual(1, enterWin.Difficulties.Count);
        Assert.AreEqual(2, enterWin.Difficulties[0].Difficulty);

        Assert.IsTrue(game.EnterBossRoom(gollux, hard));
        Assert.AreEqual(Heart, MapId(game));
        Assert.AreEqual(new BossRoom(16, 2, Heart), game.BossRoom);

        // Heart blocks Cash Shop and redirects relog/save back to lobby.
        Assert.IsTrue(MushTownGame.IsBossBattleMap(MapData(game).Info, Heart));
        TestGame.Call(game, "ShowWindow", HotkeyAction.CashShop);
        Assert.IsFalse(UiWindow.List.OfType<CashShopWindow>().Single().Show, "CashShop blocked in 863010500");
        TestGame.Call(game, "ToBossLobby", game.Chara);
        Assert.AreEqual(Lobby, game.Chara.Map);
        Assert.IsNull(game.Chara.X);
        Assert.IsNull(game.Chara.Y);

        // Heart -> Head inside local world (single room shared across Heart & Head).
        TestGame.Call(game, "StartLocalWorld");
        TestGame.Call(game, "SwitchMap", Head, "sp");
        Assert.AreEqual(Head, MapId(game));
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

        // Head out00 links to heart 863010500.
        var headOut = MapData(game).Portals.Single(p => p.Pn == "out00");
        Assert.AreEqual(Heart, headOut.Tm);
        Assert.IsFalse(headOut.Return);

        // 0 stacks: Head out00 returns to Heart and clears bomb, re-entering Head preserves same fight.
        var local = TestGame.Get<MapSession>(game, "_mapSession").Local!;
        var fight = local.GolluxOf(Head)!;
        TestGame.Set(game, "_golluxBombLeftMs", 2500f);
        game.LeaveGolluxViaOut00();
        Assert.AreEqual(Heart, MapId(game));
        Assert.AreEqual(0f, TestGame.Get<float>(game, "_golluxBombLeftMs"), "out00 to Heart must clear reverse bomb countdown");
        Assert.AreSame(fight, local.GolluxOf(Head));
        TestGame.Call(game, "SwitchMap", Head, "sp");
        Assert.AreEqual(Head, MapId(game));
        Assert.AreSame(fight, local.GolluxOf(Head));

        // SendBossReadyIfDue only fires once after preload finishes, loadBeat==0, and a real frame has rendered.
        TestGame.Set(game, "_bossReadySentMap", 0);
        TestGame.Set(game, "_mapFrameDrawn", false);
        TestGame.Set(game, "_loadBeat", 0);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        preload.Cancel();
        TestGame.Call(game, "SendBossReadyIfDue");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_bossReadySentMap"), "must not send BossReady before first frame renders");
        TestGame.Set(game, "_mapFrameDrawn", true);
        TestGame.Call(game, "SendBossReadyIfDue");
        Assert.AreEqual(Head, TestGame.Get<int>(game, "_bossReadySentMap"), "must send BossReady once first real frame renders");

        // >=1 stacks: Head out00 blocks exit inside Head.
        fight.RecordCenterHit();
        Assert.AreEqual(1, fight.Stacks);
        game.LeaveGolluxViaOut00();
        Assert.AreEqual(Head, MapId(game), "stacks >= 1 must block leaving Head via out00");

        // LeaveBossRoom returns to lobby and clears Veilstone stacks immediately.
        game.LeaveBossRoom();
        Assert.AreEqual(Lobby, MapId(game));
        Assert.AreEqual(Town, game.Chara.BossReturnMap);
        Assert.IsNull(game.BossRoom);
        Assert.IsNull(local.GolluxOf(Head), "leaving Boss room to lobby must clear fight & stacks");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_bossStacks"));

        // BossLobbyTarget boundary checks (including PortalRules.NoTarget guard).
        Assert.AreEqual(Lobby, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = Head, ForcedReturn = Lobby }, Head));
        Assert.AreEqual(Head, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = Head, ForcedReturn = 0 }, Head));
        Assert.AreEqual(Head, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = Head, ForcedReturn = PortalRules.NoTarget }, Head));
        Assert.AreEqual(211042300, MushTownGame.BossLobbyTarget(new MapInfo { ReturnMap = 211042300, ForcedReturn = Lobby }, 280030000));

        // Lobby isolation on FollowLeaderIn: Zakum lobby ignores Gollux call, Gollux lobby follows to Heart.
        TestGame.Call(game, "TravelTo", MushTownGame.ZakumLobbyMap);
        TestGame.Call(game, "FollowLeaderIn", new BossCallEvent(Heart, 77));
        Assert.AreEqual(MushTownGame.ZakumLobbyMap, MapId(game));

        TestGame.Call(game, "TravelTo", Lobby);
        TestGame.Call(game, "FollowLeaderIn", new BossCallEvent(Heart, 77));
        Assert.AreEqual(Heart, MapId(game));
    }

    [TestMethod]
    public void GolluxPreload_RunsOnHeart_SkipsSecondLoadOnHead()
    {
        using var game = TestGame.Loaded("gollux-preload-heart.png", new CharaSlot { Name = "Hero", Job = StatTables.FirePoisonMage });
        TestGame.Call(game, "EnterMap", Heart);
        var preload = TestGame.Get<BossSpinePreloader>(game, "_bossPreload");
        Assert.IsTrue(preload.Active, "entering Heart must start Gollux preload");
        Assert.AreEqual(0, TestGame.Get<int>(game, "_bossReadySentMap"), "Heart must not send BossReady");
        while (preload.Active) preload.Step();
        Assert.IsFalse(preload.Active);

        TestGame.Call(game, "EnterMap", Head);
        Assert.IsFalse(preload.Active, "entering Head after Heart preload must not trigger a second preload");
    }
}
