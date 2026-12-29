using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public sealed class PrincessNoEntryTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "assets")) && File.Exists(Path.Combine(d.FullName, "MushTown.sln")))
                return d.FullName;
        Assert.Inconclusive("repo root not found");
        return "";
    }

    private static string AssetsDir() => Path.Combine(RepoRoot(), "assets");

    private static MapData LoadMap(int mapId) =>
        JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(AssetsDir(), "maps", $"{mapId}.json")))!;

    [TestMethod]
    public void ExportedAssets_MatchPrincessNoTicketSpec()
    {
        string assets = AssetsDir();

        // Maps: Plaza (811000999), Waiting Room (811002000), 5th Floor (811000500).
        var plaza = LoadMap(PrincessNoData.LobbyMap);
        Assert.IsTrue(plaza.Portals.Single(p => p.Pn == "out00").Return);
        Assert.IsTrue(plaza.Npcs.Any(n => n.NpcId == PrincessNoData.LobbyNpc));

        var waiting = LoadMap(PrincessNoData.WaitingMap);
        Assert.IsTrue(waiting.Info.NoChair);
        Assert.AreEqual(PrincessNoData.LobbyMap, waiting.Info.ReturnMap);
        Assert.AreEqual(PrincessNoData.LobbyMap, waiting.Portals.Single(p => p.Pn == "out00").Tm);
        Assert.AreEqual(PrincessNoData.BattleMap, waiting.Portals.Single(p => p.Pn == "in00").Tm);
        Assert.IsTrue(waiting.Npcs.Any(n => n.NpcId == PrincessNoData.WaitingNpc));
        Assert.AreEqual(0, waiting.Life.Count, "waiting room straw dummies 9834610 must be skipped");

        var battle = LoadMap(PrincessNoData.BattleMap);
        Assert.IsTrue(battle.Info.NoChair);
        Assert.IsTrue(battle.Info.HideMinimap);
        Assert.AreEqual(PrincessNoData.PotionCooldownSec, battle.Info.ConsumeItemCoolTime);
        Assert.IsTrue(battle.Info.ReviveCurFieldOfNoTransfer);
        Assert.AreEqual(PrincessNoData.ReviveInvincibleMs, battle.Info.ReviveNotDamagedMs);
        Assert.AreEqual(PrincessNoData.ReviveX, battle.Info.ReviveX);
        Assert.AreEqual(PrincessNoData.ReviveY, battle.Info.ReviveY);
        Assert.AreEqual(PrincessNoData.BossMob, battle.Info.BossMobId);
        Assert.AreEqual(PrincessNoData.LobbyMap, battle.Portals.Single(p => p.Pn == "pt_nohimeOut").Tm);
        Assert.IsTrue(battle.Npcs.Any(n => n.NpcId == PrincessNoData.GateNpc));

        // Dynamic platforms NH0..NH4 and SN0 -> foothold/4/* linkage.
        var dynObjs = battle.Objs.Where(o => o.Dynamic).ToDictionary(o => o.Name ?? "", o => o.Sn);
        Assert.AreEqual(5, dynObjs.Count);
        var fhBySn = battle.Footholds.Where(f => f.Sn > 0).ToDictionary(f => f.Sn);
        foreach (var tp in PrincessNoData.TrigramPlatforms)
        {
            Assert.IsTrue(dynObjs.TryGetValue(tp.Name, out int sn), $"missing dynamic obj {tp.Name}");
            Assert.AreEqual(tp.Sn, sn, $"{tp.Name} SN0 mismatch");
            Assert.IsTrue(fhBySn.TryGetValue(sn, out var fh), $"missing foothold SN {sn}");
            Assert.AreEqual(tp.X1, fh.X1);
            Assert.AreEqual(tp.X2, fh.X2);
            Assert.AreEqual(tp.Y, fh.Y1);
        }

        // 6 mobs exported; Princess No HP = 500B (Wiki); Goldfish fixDamR = 20 (WZ).
        foreach (int id in PrincessNoData.MobIds)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "mob", $"{id}.json")), $"missing mob/{id}.json");
        var boss = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", $"{PrincessNoData.BossMob}.json")))!;
        Assert.AreEqual(PrincessNoData.BossMaxHp, boss.MaxHp);
        Assert.IsTrue(boss.Gage);
        var fish = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", $"{PrincessNoData.GoldfishMob}.json")))!;
        Assert.AreEqual(PrincessNoData.GoldfishFixDamR, fish.Attacks![0].FixDamR);

        // Pattern data, trigrams, pattern effects, chair 3010864, boss UI, and SoundKey wavs.
        Assert.IsTrue(File.Exists(Path.Combine(assets, "pno", "trigrams.json")));
        string patternsPath = Path.Combine(assets, "pno", "patterns.json");
        Assert.IsTrue(File.Exists(patternsPath));
        using (var patDoc = JsonDocument.Parse(File.ReadAllText(patternsPath)))
        {
            var patterns = patDoc.RootElement.GetProperty("Patterns").EnumerateArray().ToList();
            Assert.AreEqual(5, patterns.Count);
            foreach (var p in patterns)
                Assert.IsTrue(p.GetProperty("Actions").GetArrayLength() > 0, $"pattern {p.GetProperty("Code").GetString()} missing Actions");
            var p002Delays = patterns.Single(p => p.GetProperty("Code").GetString() == "002")
                .GetProperty("SeSounds").EnumerateArray().Select(s => s.GetProperty("DelayMs").GetInt32()).ToArray();
            CollectionAssert.AreEqual(new[] { 0, 1500, 3000, 4500 }, p002Delays);
            var p003Delays = patterns.Single(p => p.GetProperty("Code").GetString() == "003")
                .GetProperty("SeSounds").EnumerateArray().Select(s => s.GetProperty("DelayMs").GetInt32()).ToArray();
            CollectionAssert.AreEqual(new[] { 0, 800 }, p003Delays);
        }
        foreach (string f in new[] { "fx_000_hit", "fx_001_hit", "fx_002_hit", "fx_002_pre", "fx_002_attack", "fx_003_hit", "fx_004_hit", "fx_004_screen" })
            Assert.IsTrue(File.Exists(Path.Combine(assets, "pno", $"{f}.json")), $"missing pno/{f}.json");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "chair", $"{PrincessNoData.ChairId}.json")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "ui", "bossenter_mob_18.png")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "ui", "boss_icon_18.png")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "sound", "bgmjp3_hieijan.wav")));
        Assert.IsTrue(File.Exists(Path.Combine(assets, "sound", "bgmjp3_hieijannohime.wav")));
        foreach (string sfx in new[] { "pno_die", "pno_000_atk", "pno_001_atk", "pno_002_atk", "pno_002_end", "pno_003_pre", "pno_003_atk", "pno_004_atk" })
        {
            CollectionAssert.Contains(SoundKey.Sfx, sfx);
            Assert.IsTrue(File.Exists(Path.Combine(assets, "sound", $"{sfx}.wav")), $"missing sound/{sfx}.wav");
        }
    }

    [TestMethod]
    public void WaitingAndBattle_ShareRoom_ResetClockTo30m_AndEnforceBossReady()
    {
        var world = new MobWorld(AssetsDir()) { RequireBossReady = true };
        Assert.IsTrue(world.IsBossBattleMap(PrincessNoData.WaitingMap));
        Assert.IsTrue(world.IsBossBattleMap(PrincessNoData.BattleMap));

        // Enter waiting room: 10m countdown ticks without BossReady and without spawning Princess No.
        world.EnterMap(PrincessNoData.WaitingMap);
        var room = world.JoinRoom(PrincessNoData.WaitingMap, 1)!;
        Assert.AreEqual(PrincessNoData.WaitingTimeLimitMs, room.LeftMs);
        Assert.AreEqual(PrincessNoData.MaxDeaths, room.Deaths[1]);
        Assert.AreEqual(0, world.PrincessNoBossUid);
        Assert.AreEqual(0, world.MobsOn(PrincessNoData.BattleMap).Count);

        world.Tick(2_000, [(1, PrincessNoData.WaitingMap, -900, 44)]);
        Assert.AreEqual(PrincessNoData.WaitingTimeLimitMs - 2_000, room.LeftMs);

        // Stale MarkBossReady in waiting room must be cleared when entering 5th floor.
        world.MarkBossReady(PrincessNoData.WaitingMap, 1);

        // Move into 5th floor: same room instance, clock resets to full 30m, 9450022 spawns with 500B HP, waits for BossReady.
        world.EnterMap(PrincessNoData.BattleMap);
        var sameRoom = world.JoinRoom(PrincessNoData.BattleMap, 1)!;
        Assert.AreSame(room, sameRoom);
        Assert.AreEqual(PrincessNoData.TimeLimitMs, sameRoom.LeftMs);
        Assert.IsFalse(sameRoom.Started);
        Assert.AreEqual(0, sameRoom.ReadyPlayers.Count);
        var boss = world.MobsOn(PrincessNoData.BattleMap).Single(m => m.Mob == PrincessNoData.BossMob);
        Assert.AreEqual(PrincessNoData.BossMaxHp, boss.MaxHp);
        Assert.AreEqual("stand", boss.FirstAction, "initial 9450022 spawn must start solid (not fade from alpha 0)");

        world.Tick(1_000, [(1, PrincessNoData.BattleMap, PrincessNoData.ReviveX, PrincessNoData.BossGroundY)]);
        Assert.AreEqual(PrincessNoData.TimeLimitMs, sameRoom.LeftMs, "clock must stay paused until BossReady");

        world.MarkBossReady(PrincessNoData.BattleMap, 1);
        world.Tick(1_000, [(1, PrincessNoData.BattleMap, PrincessNoData.ReviveX, PrincessNoData.BossGroundY)]);
        Assert.IsTrue(sameRoom.Started);
        Assert.AreEqual(PrincessNoData.TimeLimitMs - 1_000, sameRoom.LeftMs);
    }

    [TestMethod]
    public void KillAndEmptyLeave_EndAndCleanupRoom()
    {
        var world = new MobWorld(AssetsDir());
        world.EnterMap(PrincessNoData.BattleMap);
        var room = world.JoinRoom(PrincessNoData.BattleMap, 1)!;
        var boss = world.MobsOn(PrincessNoData.BattleMap).Single(m => m.Mob == PrincessNoData.BossMob);

        // Kill 9450022 with overwhelming strike (set HP=1 like CygnusSummonTests): Ended=true, LeftMs=ClearedMs, boss cleared, no respawn grave.
        var liveBoss = world.FindMob(boss.Uid)!;
        liveBoss.Hp = 1;
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        var hits = world.Strike(PrincessNoData.BattleMap, boss.X - 20, boss.Y, true, new Random(1), build, attacker: 1);
        Assert.IsTrue(hits.Any(h => h.Mob == PrincessNoData.BossMob && h.HpLeft == 0));
        Assert.IsTrue(room.Ended);
        Assert.AreEqual(BossRoomState.ClearedMs, room.LeftMs);
        Assert.IsFalse(world.IsPrincessNoBossAlive);
        Assert.AreEqual(0, world.PrincessNoBossUid);

        // Rejoining an ended room does not respawn Princess No.
        world.JoinRoom(PrincessNoData.BattleMap, 1);
        Assert.AreEqual(0, world.PrincessNoBossUid);

        // Empty room destroys the room state cleanly.
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(PrincessNoData.BattleMap));
        Assert.IsNull(world.PrincessNoFightOf(PrincessNoData.BattleMap));
    }

    [TestMethod]
    public void WaitingRoomTimeout_AndLastDeathKeepsFight()
    {
        var world = new MobWorld(AssetsDir());
        world.EnterMap(PrincessNoData.WaitingMap);
        var room = world.JoinRoom(PrincessNoData.WaitingMap, 1)!;
        world.Tick(PrincessNoData.WaitingTimeLimitMs, [(1, PrincessNoData.WaitingMap, -900, 44)]);
        Assert.AreEqual(0, room.LeftMs);
        Assert.IsTrue(room.Ended, "waiting room timeout must mark room.Ended so a same-frame transition cannot spawn 9450022");
        Assert.IsTrue(world.Events.Take<BossLeaveEvent>().Any(e => e.Map == PrincessNoData.WaitingMap && e.Owner == 1));
        world.EnterMap(PrincessNoData.BattleMap);
        world.JoinRoom(PrincessNoData.BattleMap, 1);
        Assert.AreEqual(0, world.PrincessNoBossUid);

        // Leave empty room: cleans up.
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(PrincessNoData.WaitingMap));

        world.EnterMap(PrincessNoData.BattleMap);
        var fightRoom = world.JoinRoom(PrincessNoData.BattleMap, 1)!;
        for (int i = 0; i < PrincessNoData.MaxDeaths; i++)
            world.CountDeath(PrincessNoData.BattleMap, 1);
        int uid = world.PrincessNoBossUid;
        world.SetDead(1, true);
        Assert.AreEqual(0, fightRoom.Deaths[1]);
        world.Tick(100, [(1, PrincessNoData.BattleMap, PrincessNoData.ReviveX, PrincessNoData.BossGroundY)]);
        Assert.IsFalse(fightRoom.Ended);
        Assert.IsTrue(world.IsPrincessNoBossAlive);
        Assert.AreEqual(uid, world.PrincessNoBossUid);
        world.Tick(100, []);
        Assert.IsFalse(world.IsPrincessNoBossAlive);
        Assert.AreEqual(0, world.PrincessNoBossUid);
    }
}
