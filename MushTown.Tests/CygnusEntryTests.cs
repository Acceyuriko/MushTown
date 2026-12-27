using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CygnusEntryTests
{
    private static string? FindAssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            string candidate = Path.Combine(d.FullName, "assets");
            if (Directory.Exists(candidate)) return candidate;
            if (d.Parent == null) return null;
        }
    }

    [TestMethod]
    public void ExportedCygnusAssets_Complete_AndBossIgnoresDirtyVonLeonRevive()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "mob", "8850011.json")))
            Assert.Inconclusive("exported Cygnus assets missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        // All 3 maps exist with expected BGM, potion CD, revive point, and portals.
        var lobby = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "271040000.json")))!;
        Assert.AreEqual("Bgm25/knightsStronghold", lobby.Info.Bgm);
        Assert.IsTrue(lobby.Npcs.Any(n => n.NpcId == CygnusData.LobbyNpc));
        Assert.IsTrue(lobby.Portals.Any(p => p.Pn == "in00"));
        Assert.IsTrue(lobby.Portals.Any(p => p.Pn == "out00" && p.Return));

        var battle = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "271040100.json")))!;
        Assert.AreEqual("Bgm25/CygnusGarden", battle.Info.Bgm);
        Assert.AreEqual(CygnusData.PotionCooldownSec, battle.Info.ConsumeItemCoolTime);
        Assert.IsTrue(battle.Info.ReviveCurFieldOfNoTransfer);
        Assert.AreEqual(CygnusData.ReviveX, battle.Info.ReviveX);
        Assert.AreEqual(CygnusData.ReviveY, battle.Info.ReviveY);
        Assert.AreEqual(CygnusData.ReviveInvincibleMs, battle.Info.ReviveNotDamagedMs);
        Assert.IsTrue(battle.Npcs.Any(n => n.NpcId == CygnusData.GateNpc));
        Assert.IsTrue(battle.Portals.Any(p => p.Pn == "out_cygnus" && p.Tm == CygnusData.LobbyMap));

        var banish = JsonSerializer.Deserialize<MapData>(File.ReadAllText(Path.Combine(assets, "maps", "271040300.json")))!;
        Assert.AreEqual(0, banish.Info.ConsumeItemCoolTime, "banish map must have no potion CD");
        Assert.IsTrue(banish.Portals.Any(p => p.Pn == "out00" && p.Tm == CygnusData.BattleMap));

        // 8850011 has 63B HP and MUST NOT contain dirty revive=8840006 (Von Leon).
        var boss = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets, "mob", "8850011.json")))!;
        Assert.AreEqual(CygnusData.BossMaxHp, boss.MaxHp);
        Assert.IsFalse(boss.Revive?.Contains(CygnusData.IgnoredReviveMob) == true, "8850011 must ignore dirty Von Leon revive node 8840006");
        Assert.IsTrue(boss.AreaWarnings?.Any(w => w.Name == "attack5") == true, "8850011 missing attack5 areaWarning");
        Assert.IsTrue(boss.AreaWarnings?.Any(w => w.Name == "attack6") == true, "8850011 missing attack6 areaWarning");

        // All 17 Cygnus mobs exported.
        foreach (int mobId in CygnusData.MobIds)
            Assert.IsTrue(File.Exists(Path.Combine(assets, "mob", $"{mobId}.json")), $"missing mob/{mobId}.json");

        // Set 26 Dragon Tail Mage items + pieces 2434588/2434589 exported.
        Assert.IsTrue(File.Exists(Path.Combine(assets, "set", "26.json")));
        foreach (int id in CygnusData.Set26MageIds.Concat(CygnusData.PieceIds))
            Assert.IsTrue(File.Exists(Path.Combine(assets, "item", $"{id}.json")), $"missing item/{id}.json");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "ui", "bossenter_mob_12.png")));
    }

    [TestMethod]
    public void CygnusRoom_SharedKey_30Min_5Deaths_AndSpawns8850011()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "mob", "8850011.json")))
            Assert.Inconclusive("exported Cygnus assets missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        var world = new MobWorld(assets);
        Assert.IsTrue(world.IsBossBattleMap(CygnusData.BattleMap));
        Assert.IsTrue(world.IsBossBattleMap(CygnusData.BanishMap));
        world.EnterMap(CygnusData.BattleMap);
        world.EnterMap(CygnusData.BanishMap);

        var r1 = world.JoinRoom(CygnusData.BattleMap, 1);
        var r2 = world.JoinRoom(CygnusData.BanishMap, 2);
        Assert.IsNotNull(r1);
        Assert.AreSame(r1, r2, "banish map 271040300 must share the same room instance as battle map 271040100");
        Assert.AreEqual(CygnusData.TimeLimitMs, r1.LeftMs);
        Assert.AreEqual(CygnusData.MaxDeaths, r1.Deaths[1]);
        Assert.AreEqual(CygnusData.MaxDeaths, r1.Deaths[2]);
        Assert.IsTrue(world.MobsOn(CygnusData.BattleMap).Any(m => m.Mob == CygnusData.BossMob && m.MaxHp == CygnusData.BossMaxHp));
    }

    [TestMethod]
    public void CygnusRoom_PlayerOnlyInBanishMap_StaysAliveTicksDown_ThenDestroysOnAllLeave()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "mob", "8850011.json")))
            Assert.Inconclusive("exported Cygnus assets missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        var world = new MobWorld(assets);
        world.EnterMap(CygnusData.BattleMap);
        world.EnterMap(CygnusData.BanishMap);
        var room = world.JoinRoom(CygnusData.BattleMap, 1)!;
        Assert.AreNotEqual(0, world.CygnusBossUid);
        int initialLeft = room.LeftMs;

        // Player is ONLY on the banish map 271040300: room must stay alive and timer must tick down.
        world.Events.Take<BossStateEvent>();
        world.Events.Take<BossLeaveEvent>();
        world.Tick(1000, [(1, CygnusData.BanishMap, -499f, 113f)]);
        Assert.IsTrue(world.HasRoomMap(CygnusData.BattleMap));
        Assert.IsTrue(world.HasRoomMap(CygnusData.BanishMap));
        Assert.AreEqual(initialLeft - 1000, room.LeftMs);
        var banishStates = world.Events.Take<BossStateEvent>().Where(e => e.Map == CygnusData.BanishMap).ToList();
        Assert.IsTrue(banishStates.Any(s => s.MobId == CygnusData.BossMob && s.Stage == 1));

        // Timeout while player is on 271040300 emits BossLeaveEvent with p.map == 271040300.
        world.Tick(room.LeftMs, [(1, CygnusData.BanishMap, -499f, 113f)]);
        var leaves = world.Events.Take<BossLeaveEvent>().ToList();
        Assert.IsTrue(leaves.Any(l => l.Map == CygnusData.BanishMap && l.Owner == 1));

        // All players leave: room is destroyed, boss mob removed, and CygnusBossUid resets to 0.
        world.Tick(100, []);
        Assert.IsFalse(world.HasRoomMap(CygnusData.BattleMap));
        Assert.IsFalse(world.HasRoomMap(CygnusData.BanishMap));
        Assert.AreEqual(0, world.CygnusBossUid);
        Assert.IsFalse(world.IsCygnusBossAlive);
        Assert.IsFalse(world.MobsOn(CygnusData.BattleMap).Any(m => m.Mob == CygnusData.BossMob));
    }

    [TestMethod]
    public void CygnusRoom_CountDeathInBanishMap_EmitsStateForBothMaps()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "mob", "8850011.json")))
            Assert.Inconclusive("exported Cygnus assets missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        var world = new MobWorld(assets);
        world.EnterMap(CygnusData.BattleMap);
        world.EnterMap(CygnusData.BanishMap);
        var room = world.JoinRoom(CygnusData.BattleMap, 1)!;
        Assert.IsTrue(world.MobsOn(CygnusData.BattleMap).Any(m => m.Mob == CygnusData.BossMob && m.MaxHp == CygnusData.BossMaxHp));
        world.Events.Take<BossStateEvent>();

        world.CountDeath(CygnusData.BanishMap, 1);
        Assert.AreEqual(CygnusData.MaxDeaths - 1, room.Deaths[1]);
        var states = world.Events.Take<BossStateEvent>().ToList();
        Assert.IsTrue(states.Any(s => s.Map == CygnusData.BattleMap && s.MobId == CygnusData.BossMob && s.Stage == 1));
        Assert.IsTrue(states.Any(s => s.Map == CygnusData.BanishMap && s.MobId == CygnusData.BossMob && s.Stage == 1));
    }
}
