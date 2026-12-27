using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CygnusFightTests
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

    private static (MobWorld World, CygnusFight Fight, Mob Boss) SetupCygnus()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "mob", "8850011.json")))
            Assert.Inconclusive("exported Cygnus assets missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        var world = new MobWorld(assets);
        world.EnterMap(CygnusData.BattleMap);
        world.EnterMap(CygnusData.BanishMap);
        world.JoinRoom(CygnusData.BattleMap, 1);
        var fight = world.CygnusFightOf(CygnusData.BattleMap)!;
        var boss = world.FindMob(fight.BossUid)!;
        Assert.IsNotNull(boss);
        // Drain spawn events.
        world.Events.Take<BossStateEvent>();
        world.Events.Take<MobActionEvent>();
        world.Events.Take<AreaWarningEvent>();
        return (world, fight, boss);
    }

    [TestMethod]
    public void CygnusSixAttacks_AndTornadoJumpDodge_AndPhoenixFireDot()
    {
        var (world, fight, boss) = SetupCygnus();
        boss.X = 0;

        // Attack 1 (100% pillars)
        world.StartCygnusAttack(fight, boss, 0, (1, CygnusData.BattleMap, 0, CygnusData.BossGroundY));
        Assert.IsTrue(world.Events.Take<AreaWarningEvent>().Any(w => w.Action == "attack1"));
        Assert.AreEqual(1, fight.PendingAttacks.Count);

        // Attack 2 (100% horizontal Dark Ball via Net.HazardOrb)
        fight.PendingAttacks.Clear();
        world.Events.Take<HazardSpawnEvent>();
        world.StartCygnusAttack(fight, boss, 1, (1, CygnusData.BattleMap, -300, CygnusData.BossGroundY));
        world.Tick(CygnusData.Attack2AfterMs, [(1, CygnusData.BattleMap, -300, CygnusData.BossGroundY)]);
        var orb = world.Events.Take<HazardSpawnEvent>().FirstOrDefault(h => h.Kind == Net.HazardOrb && h.ArtKey == "cygnus_ball");
        Assert.AreNotEqual(0, orb.Uid, "attack2 must spawn horizontal cygnus_ball HazardOrb");
        Assert.AreEqual(1, fight.Orbs.Count);

        // Advance orb until it hits player at x=-300
        world.Events.Take<FixedHurtEvent>();
        world.Tick(1000, [(1, CygnusData.BattleMap, -300, CygnusData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == CygnusData.Attack2DamPct && h.Owner == 1));

        // Attack 3 (Phoenix Flames: 2 ground fires, 10,000 flat damage / sec for 5s)
        fight.Orbs.Clear();
        fight.PendingAttacks.Clear();
        world.Events.Take<HazardSpawnEvent>();
        world.StartCygnusAttack(fight, boss, 2, (1, CygnusData.BattleMap, -100, CygnusData.BossGroundY));
        world.Tick(CygnusData.Attack3AfterMs, [(1, CygnusData.BattleMap, -280, CygnusData.BossGroundY)]);
        Assert.AreEqual(2, fight.Fires.Count);
        Assert.IsTrue(world.Events.Take<HazardSpawnEvent>().Any(h => h.Kind == Net.HazardGround && h.ArtKey == "cygnus_fire"));

        world.Events.Take<FixedHurtEvent>();
        world.Tick(CygnusData.PhoenixFireTickMs, [(1, CygnusData.BattleMap, -280, CygnusData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.FlatDamage == CygnusData.PhoenixFireDamage && h.Owner == 1));

        // Attack 4 (Black Tornado: 10% + DebuffTornado 4s, jump-dodgeable!)
        fight.Fires.Clear();
        fight.PendingAttacks.Clear();
        world.StartCygnusAttack(fight, boss, 3, (1, CygnusData.BattleMap, -200, CygnusData.BossGroundY));
        int tx = fight.PendingAttacks[0].AreaXs![0];

        // Player jumping high above ground dodges tornado.
        world.Events.Take<PlayerDebuffEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.Tick(CygnusData.Attack4AfterMs, [(1, CygnusData.BattleMap, tx, CygnusData.BossGroundY - CygnusData.TornadoDodgeHeightPx - 20)]);
        Assert.IsFalse(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Kind == Net.DebuffTornado));

        // Player standing on ground gets hit with 10% + 4s Tornado trap.
        world.StartCygnusAttack(fight, boss, 3, (1, CygnusData.BattleMap, tx, CygnusData.BossGroundY));
        int tx2 = fight.PendingAttacks[0].AreaXs![0];
        world.Events.Take<PlayerDebuffEvent>();
        world.Events.Take<FixedHurtEvent>();
        world.Tick(CygnusData.Attack4AfterMs, [(1, CygnusData.BattleMap, tx2, CygnusData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Pct == CygnusData.Attack4DamPct && h.Owner == 1));
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Kind == Net.DebuffTornado && d.Ms == CygnusData.TornadoDurationMs && d.Value == CygnusData.TornadoTickDamage));

        // Attack 5 (90% Dark Genesis, 11 pillars) & Attack 6 (100% random pillars)
        world.Events.Take<AreaWarningEvent>();
        world.StartCygnusGenesis(fight, boss);
        Assert.AreEqual(11, world.Events.Take<AreaWarningEvent>().Count(w => w.Action == "attack5"));
        fight.PendingAttacks.Clear();

        world.Events.Take<AreaWarningEvent>();
        world.StartCygnusAttack(fight, boss, 5, (1, CygnusData.BattleMap, 0, CygnusData.BossGroundY));
        Assert.AreEqual(8, world.Events.Take<AreaWarningEvent>().Count(w => w.Action == "attack6"));
    }

    [TestMethod]
    public void CygnusHeal_11Pct_AndReverseBomb_171_1()
    {
        var (world, fight, boss) = SetupCygnus();

        // 114/43: hp <= 11% heals +30,000,000 and sets 30s CD.
        boss.Hp = (long)(boss.MaxHp * 0.10);
        long before = boss.Hp;
        var strikes = new List<(MobWorld.Hit hit, int attacker)>();
        world.TriggerCygnusHeal(fight, boss, strikes);
        Assert.AreEqual(before + CygnusData.HealAmount, boss.Hp);
        Assert.AreEqual(CygnusData.HealCdMs, fight.HealCdMs);
        Assert.IsTrue(strikes.Any(s => s.hit.Uid == boss.Uid && s.hit.HpLeft == boss.Hp && s.hit.Dot));

        // 171/1: 10s countdown -> 20,000 flat damage + 5s Stun.
        world.Events.Take<GolluxBombEvent>();
        world.TriggerCygnusBomb(fight, boss, 1);
        Assert.IsTrue(world.Events.Take<GolluxBombEvent>().Any(b => b.Owner == 1 && b.LeftMs == CygnusData.BombDurationMs));
        Assert.IsTrue(fight.Bombs.ContainsKey(1));

        world.Events.Take<FixedHurtEvent>();
        world.Tick(CygnusData.BombDurationMs, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsFalse(fight.Bombs.ContainsKey(1));
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.FlatDamage == CygnusData.BombDamage && h.Stun && h.StatusMs == CygnusData.BombStunMs));
    }

    [TestMethod]
    public void CygnusSpecialStatuses_Zombify_HalvesPotion_AndPig_AndBanishLocksPortal()
    {
        var (world, fight, boss) = SetupCygnus();

        // 133/8 Zombify event
        world.Events.Take<PlayerDebuffEvent>();
        world.TriggerCygnusZombify(fight, boss, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Kind == Net.DebuffZombify && d.Ms == CygnusData.ZombifyDurationMs && d.Value == CygnusData.ZombifyPotionPct));

        // Fighter potion heal is halved while Zombified.
        var fighter = new Fighter();
        var chara = new CharaSlot { Hp = 1000, Mp = 1000, Use = new Dictionary<int, int> { [2000005] = 2 } };
        var potion = new ItemData { ItemId = 2000005, Hp = 2000, Mp = 1000 };
        fighter.SetStatus(PlayerStatus.Zombify, CygnusData.ZombifyDurationMs);
        Assert.IsTrue(fighter.DrinkPotion(chara, potion, 10_000, 10_000, 0));
        Assert.AreEqual(2000, chara.Hp, "Zombify must halve HP potion healing (1000 + 1000 = 2000)");
        Assert.AreEqual(1500, chara.Mp, "Zombify must halve MP potion healing (1000 + 500 = 1500)");

        // 172/1 Ribbon Pig morph event + Fighter timer/clear
        world.Events.Take<PlayerDebuffEvent>();
        world.TriggerCygnusPigMorph(fight, boss, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<PlayerDebuffEvent>().Any(d => d.Kind == Net.DebuffPig && d.Ms == CygnusData.PigDurationMs));
        fighter.SetStatus(PlayerStatus.Pig, CygnusData.PigDurationMs);
        Assert.IsTrue(fighter.Pigged);
        fighter.Tick(CygnusData.PigDurationMs);
        Assert.IsFalse(fighter.Pigged);

        // 129/13 Banish -> 271040300, spawns 5 Advanced Knights, locks out00 until all slain (no Grave).
        world.Events.Take<BossLeaveEvent>();
        world.Events.Take<BossStateEvent>();
        world.TriggerCygnusBanish(fight, boss, (1, CygnusData.BattleMap, 0, CygnusData.BossGroundY), [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(world.Events.Take<BossLeaveEvent>().Any(l => l.Owner == 1 && l.TargetMap == CygnusData.BanishMap));
        Assert.AreEqual(5, fight.BanishKnightUids.Count);
        Assert.AreEqual(CygnusData.FlagBanishLocked, fight.BossFlags);
        Assert.IsFalse(CygnusData.IsBanishPortalOpen("out00", fight.BossFlags));

        // Kill all 5 banished knights via Strike: no Grave spawned, out00 unlocks immediately.
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        foreach (int uid in fight.BanishKnightUids.ToList())
        {
            var knight = world.FindMob(uid)!;
            knight.Hp = 1;
            var hits = world.Strike(CygnusData.BanishMap, knight.X - 20, knight.Y, true, new Random(1), build, attacker: 1);
            Assert.IsTrue(hits.Any(h => h.Uid == uid && h.HpLeft == 0), $"failed to kill banished knight {uid}");
        }
        Assert.AreEqual(0, fight.BanishKnightUids.Count);
        Assert.AreEqual((byte)0, fight.BossFlags);
        Assert.IsTrue(CygnusData.IsBanishPortalOpen("out00", fight.BossFlags));
        Assert.IsFalse(world.MobsOn(CygnusData.BanishMap).Any(m => CygnusData.IsBanishKnight(m.Mob)));
    }

    [TestMethod]
    public void CygnusBind_ClearsPendingWarnings_AndEndCygnusFightCleansAll()
    {
        var (world, fight, boss) = SetupCygnus();
        world.StartCygnusAttack(fight, boss, 0, (1, CygnusData.BattleMap, 0, CygnusData.BossGroundY));
        world.SpawnCygnusBanishKnights(fight);
        Assert.AreEqual(1, fight.PendingAttacks.Count);
        Assert.AreEqual(5, fight.BanishKnightUids.Count);

        // Bind blocks attacks/heal/banish and clears pending warnings.
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5000);
        fight.HealCdMs = 0;
        boss.Hp = (long)(boss.MaxHp * 0.05);
        long hpWhileBound = boss.Hp;
        world.Tick(1000, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.AreEqual(0, fight.PendingAttacks.Count, "Bind must clear pending Cygnus area warnings");
        Assert.AreEqual(hpWhileBound, boss.Hp, "Bind must block 114/43 self heal");

        // All players leave -> EndCygnusFight cleans banished knights, boss, and resets CygnusBossUid.
        world.Tick(100, []);
        Assert.IsNull(world.CygnusFightOf(CygnusData.BattleMap));
        Assert.AreEqual(0, world.CygnusBossUid);
        Assert.IsFalse(world.IsCygnusBossAlive);
        Assert.IsFalse(world.MobsOn(CygnusData.BanishMap).Any(m => CygnusData.IsBanishKnight(m.Mob)));
    }

    [TestMethod]
    public void ExportedCygnusEffects_AllExist()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "effect", "cygnus_ball.json")))
            Assert.Inconclusive("exported Cygnus effects missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        foreach (string key in new[] { "cygnus_ball", "cygnus_fire", "cygnus_tornado", "cygnus_zombie", "cygnus_pig_stand", "cygnus_pig_walk", "cygnus_pig_jump" })
            Assert.IsTrue(File.Exists(Path.Combine(assets, "effect", $"{key}.json")), $"missing effect/{key}.json");
    }

    [TestMethod]
    public void CygnusBomb_InvincibleKeepsBombUntilExpiryAndBlocksDamage_AndEndBroadcastsBanishMap()
    {
        var (world, fight, boss) = SetupCygnus();
        world.TriggerCygnusBomb(fight, boss, 1);
        world.Players.SetInvincible(1, true);
        world.Events.Take<FixedHurtEvent>();
        world.Events.Take<GolluxBombEvent>();

        // Mid-countdown while invincible: bomb stays active (not cleared prematurely).
        world.Tick(3_000, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(fight.Bombs.ContainsKey(1));

        // Expiry while invincible: bomb clears, zero damage dealt.
        world.Tick(CygnusData.BombDurationMs, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsFalse(fight.Bombs.ContainsKey(1));
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.FlatDamage == CygnusData.BombDamage));

        // Room end broadcasts BossStateEvent(0,0,0) for BOTH BattleMap and BanishMap.
        world.Events.Take<BossStateEvent>();
        world.Tick(100, []);
        var endStates = world.Events.Take<BossStateEvent>().ToList();
        Assert.IsTrue(endStates.Any(s => s.Map == CygnusData.BattleMap && s.MobId == 0 && s.Stage == 0 && s.BossFlags == 0));
        Assert.IsTrue(endStates.Any(s => s.Map == CygnusData.BanishMap && s.MobId == 0 && s.Stage == 0 && s.BossFlags == 0));
    }

    [TestMethod]
    public void CygnusBomb_ClearGolluxBomb_RemovesBombAndPreventsDetonation()
    {
        var (world, fight, boss) = SetupCygnus();
        world.TriggerCygnusBomb(fight, boss, 1);
        Assert.IsTrue(fight.Bombs.ContainsKey(1));
        world.Events.Take<GolluxBombEvent>();
        world.Events.Take<FixedHurtEvent>();

        // Erda's Will calls ClearGolluxBomb: clears Cygnus bomb immediately and emits LeftMs = 0.
        world.ClearGolluxBomb(1, CygnusData.BattleMap);
        Assert.IsFalse(fight.Bombs.ContainsKey(1));
        Assert.IsTrue(world.Events.Take<GolluxBombEvent>().Any(b => b.Owner == 1 && b.LeftMs == 0));

        // After full countdown passes, no damage or stun fires.
        world.Tick(CygnusData.BombDurationMs + 1000, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsFalse(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.FlatDamage == CygnusData.BombDamage));
    }

    [TestMethod]
    public void CygnusBanish_ServerRejectsExitToBattleMapWhileKnightsAlive()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "mob", "8850011.json")))
            Assert.Inconclusive("exported Cygnus assets missing; run: dotnet run --project MushTown.Exporter -- cygnus");

        using var server = new GameServer(_ => { }, assets, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        bool WaitFor(Func<bool> check, int ms = 3000)
        {
            long end = Environment.TickCount64 + ms;
            while (Environment.TickCount64 < end) { if (check()) return true; Thread.Sleep(15); }
            return check();
        }
        Assert.IsTrue(WaitFor(() => a.PlayerId > 0));

        // Enter battle map -> opens Cygnus room & spawns boss.
        a.SendState(CygnusData.BattleMap, 0, CygnusData.BossGroundY, Net.ActStand, 0, false);
        var worldOf = typeof(GameServer).GetMethod("WorldOf", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.IsTrue(WaitFor(() => ((MobWorld)worldOf.Invoke(server, [a.PlayerId])!).CygnusFightOf(CygnusData.BattleMap) != null));
        var roomWorld = (MobWorld)worldOf.Invoke(server, [a.PlayerId])!;
        var fight = roomWorld.CygnusFightOf(CygnusData.BattleMap)!;
        roomWorld.EnterMap(CygnusData.BanishMap);
        roomWorld.SpawnCygnusBanishKnights(fight);
        Assert.AreEqual(5, fight.BanishKnightUids.Count);

        // Move into banish map, then attempt to switch back to battle map while knights remain alive -> rejected & pulled back.
        a.SendState(CygnusData.BanishMap, -499, CygnusData.BanishGroundY, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => roomWorld.Players.TryGetPos(a.PlayerId, out var pos) && pos.map == CygnusData.BanishMap));
        while (a.TryTake<BossLeaveEvent>(out _)) { }
        a.SendState(CygnusData.BattleMap, 0, CygnusData.BossGroundY, Net.ActStand, 0, false);
        Assert.IsTrue(WaitFor(() => a.TryTake<BossLeaveEvent>(out var lv) && lv.Map == CygnusData.BanishMap && lv.TargetMap == CygnusData.BanishMap));
    }
}
