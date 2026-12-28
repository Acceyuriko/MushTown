using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PinkBeanEntryTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return Path.Combine(d.FullName, "assets");
        Assert.Inconclusive("repo root not found");
        return "";
    }

    [TestMethod]
    public void ExportedAssets_HaveAllMapsNpcs9Mobs_AndBodyAreaWarning29f()
    {
        string assets = AssetsDir();
        foreach (int mapId in PinkBeanData.AllMaps)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "maps", $"{mapId}.json")), $"missing map {mapId}");
        foreach (int npcId in PinkBeanData.NpcIds)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "npc", $"{npcId}.json")), $"missing npc {npcId}");

        // Static placeholder statues 8820019..023 must NOT be in 270051100.json.
        var battleMap = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", $"{PinkBeanData.BattleMap}.json")))!;
        Assert.IsFalse(battleMap.Life.Any(s => PinkBeanData.IsIgnoredStaticStatue(s.MobId)));
        Assert.AreEqual(PinkBeanData.BodyMob, battleMap.Info.BossMobId);

        // Banish map in00 returns directly to BattleMap.
        var banishMap = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", $"{PinkBeanData.BanishMap}.json")))!;
        var in00 = banishMap.Portals.Single(p => p.Pn == "in00");
        Assert.AreEqual(PinkBeanData.BattleMap, in00.Tm);

        // Lobby out00 is return portal.
        var lobbyMap = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", $"{PinkBeanData.LobbyMap}.json")))!;
        Assert.IsTrue(lobbyMap.Portals.Single(p => p.Pn == "out00").Return);

        // All 9 mobs exported, including 8820212 attack3 areaWarning (29 frames, 4950ms total).
        foreach (int mobId in PinkBeanData.MobIds)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "mob", $"{mobId}.json")), $"missing mob {mobId}");
        var body = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", $"{PinkBeanData.BodyMob}.json")))!;
        Assert.AreEqual(PinkBeanData.BodyPhaseHps[0], body.MaxHp);
        var warn3 = body.AreaWarnings?.SingleOrDefault(w => w.Name == "attack3");
        Assert.IsNotNull(warn3, "8820212 must export attack3/info/areaWarning");
        Assert.AreEqual(29, warn3.Frames.Count, "8820212 attack3 areaWarning must have 29 frames");
        Assert.AreEqual(4950, warn3.Frames.Sum(f => f.Delay), "8820212 attack3 areaWarning must total 4950ms");

        // Statue Wiki HPs.
        foreach (int sid in PinkBeanData.StatueIds)
        {
            var st = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", $"{sid}.json")))!;
            Assert.AreEqual(PinkBeanData.StatueMaxHp(sid), st.MaxHp, $"statue {sid} HP mismatch");
        }
        Assert.IsTrue(File.Exists(Path.Combine(assets, "ui", $"bossenter_mob_{PinkBeanData.Family}.png")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "sound", "bgm16_duskofgod.wav")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "sound", "bgm16_fightingpinkbeen.wav")));
    }

    [TestMethod]
    public void SharedRoom_SpawnsThroneAnd5Statues_SharesBanishMap_AndCleansOnEmptyOrTimeout()
    {
        var world = new MobWorld(AssetsDir()) { RequireBossReady = true };
        world.EnterMap(PinkBeanData.BattleMap);
        var room = world.JoinRoom(PinkBeanData.BattleMap, 1)!;
        Assert.AreEqual(PinkBeanData.TimeLimitMs, room.LeftMs);
        Assert.AreEqual(PinkBeanData.MaxDeaths, room.Deaths[1]);
        Assert.IsFalse(room.Started, "must wait for BossReady handshake");

        // Throne + 5 statues spawned at (5, -46) with firstAction="stand".
        var mobs = world.MobsOn(PinkBeanData.BattleMap);
        Assert.AreEqual(6, mobs.Count);
        Assert.IsTrue(mobs.Any(m => m.Mob == PinkBeanData.ThroneMob && m.FirstAction == "stand"));
        foreach (int sid in PinkBeanData.StatueIds)
            Assert.IsTrue(mobs.Any(m => m.Mob == sid && m.MaxHp == PinkBeanData.StatueMaxHp(sid) && m.FirstAction == "stand"));
        Assert.IsTrue(world.FindMob(world.PinkBeanThroneUid)!.Invincible, "throne must be invincible while statues guard");

        // Ready on BattleMap starts the fight; then banishing player 1 to 270051200 shares the same room and timer keeps ticking.
        world.MarkBossReady(PinkBeanData.BattleMap, 1);
        world.Tick(100, [(1, PinkBeanData.BattleMap, 0, -42)]);
        Assert.IsTrue(room.Started);
        var sameRoom = world.JoinRoom(PinkBeanData.BanishMap, 1)!;
        Assert.AreSame(room, sameRoom);
        world.Tick(1_000, [(1, PinkBeanData.BanishMap, -500, PinkBeanData.BanishReturnY)]);
        Assert.AreEqual(PinkBeanData.TimeLimitMs - 1_100, room.LeftMs);
        Assert.IsTrue(world.IsPinkBeanThroneAlive);

        // CountDeath on BanishMap mirrors BossStateEvent to both BattleMap and BanishMap.
        world.Events.Take<BossStateEvent>();
        world.CountDeath(PinkBeanData.BanishMap, 1);
        var evs = world.Events.Take<BossStateEvent>();
        Assert.IsTrue(evs.Any(e => e.Map == PinkBeanData.BattleMap));
        Assert.IsTrue(evs.Any(e => e.Map == PinkBeanData.BanishMap));

        // Timeout marks room Ended = true.
        room.LeftMs = 500;
        world.Tick(500, [(1, PinkBeanData.BattleMap, 0, -42)]);
        Assert.IsTrue(room.Ended);

        // All players leave -> room destroyed & mobs cleared.
        world.Tick(100, new List<(int id, int map, float x, float y)>());
        Assert.IsFalse(world.HasRoomMap(PinkBeanData.BattleMap));
        Assert.IsFalse(world.IsPinkBeanThroneAlive);
        Assert.AreEqual(0, world.PinkBeanStatueUids.Count);
    }
}
