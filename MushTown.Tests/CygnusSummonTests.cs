using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class CygnusSummonTests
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
        world.Events.Take<BossStateEvent>();
        world.Events.Take<MobActionEvent>();
        world.Events.Take<AreaWarningEvent>();
        return (world, fight, boss);
    }

    [TestMethod]
    public void Shinsoo_200_223_Heals21M_Shields10s_AndDeathClearsShield()
    {
        var (world, fight, boss) = SetupCygnus();
        boss.Hp = (long)(boss.MaxHp * 0.75);
        fight.ActionBusyMs = 0;

        // Tick spawns Shinsoo automatically at <= 80% HP.
        world.Tick(100, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.AreNotEqual(0, fight.ShinsooUid);
        var shinsoo = world.FindMob(fight.ShinsooUid)!;
        Assert.AreEqual(CygnusData.ShinsooMaxHp, shinsoo.MaxHp);

        // Next tick triggers 146/1 10s shield on Cygnus.
        world.Tick(100, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(boss.Invincible);
        Assert.AreEqual(CygnusData.FlagShinsooShield, (byte)(fight.BossFlags & CygnusData.FlagShinsooShield));

        // After 30s, 114/42 heals Cygnus by WZ x=21,000,000.
        long beforeHeal = boss.Hp;
        fight.ShinsooHealCdMs = 100;
        world.Tick(150, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.AreEqual(beforeHeal + CygnusData.ShinsooHealAmount, boss.Hp);

        // Killing Shinsoo clears shield and does NOT spawn a Grave.
        shinsoo.Hp = 1;
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        var hits = world.Strike(CygnusData.BattleMap, shinsoo.X - 20, shinsoo.Y, true, new Random(1), build, attacker: 1);
        Assert.IsTrue(hits.Any(h => h.Uid == shinsoo.Uid && h.HpLeft == 0));
        Assert.AreEqual(0, fight.ShinsooUid);
        Assert.IsFalse(boss.Invincible);
        Assert.AreEqual(0, fight.BossFlags & CygnusData.FlagShinsooShield);
    }

    [TestMethod]
    public void SingleChiefKnights_200_221_Limit5_AndKillTriggersDarkGenesis()
    {
        var (world, fight, boss) = SetupCygnus();
        boss.Hp = (long)(boss.MaxHp * 0.65);

        // Spawn up to limit=5.
        for (int i = 0; i < 6; i++)
            world.SummonCygnusSingleKnight(fight, boss);
        Assert.AreEqual(CygnusData.SingleSummonLimit, fight.SingleSummonCount);
        Assert.AreEqual(CygnusData.SingleSummonLimit, fight.SingleKnightUids.Count);

        int firstUid = fight.SingleKnightUids[0];
        var knight = world.FindMob(firstUid)!;
        Assert.AreEqual(CygnusData.SingleKnightMaxHp, knight.MaxHp);

        // Killing a single-summon Chief Knight triggers 90% Dark Genesis (attack5) and leaves no Grave.
        world.Events.Take<AreaWarningEvent>();
        knight.Hp = 1;
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        var hits = world.Strike(CygnusData.BattleMap, knight.X - 20, knight.Y, true, new Random(1), build, attacker: 1);
        Assert.IsTrue(hits.Any(h => h.Uid == firstUid && h.HpLeft == 0));
        Assert.IsTrue(world.Events.Take<AreaWarningEvent>().Any(w => w.Action == "attack5"));
        Assert.IsFalse(world.MobsOn(CygnusData.BattleMap).Any(m => m.Uid == firstUid));
    }

    [TestMethod]
    public void GroupChiefKnights_200_222_SummonOnce_AndMihileReflects20k()
    {
        var (world, fight, boss) = SetupCygnus();
        boss.Hp = (long)(boss.MaxHp * 0.18);
        fight.HealCdMs = 60_000;
        fight.ActionBusyMs = 0;

        // Tick spawns all 5 group Chief Knights (6.3B HP each) once.
        world.Tick(100, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(fight.GroupSummoned);
        Assert.AreEqual(5, fight.GroupKnightUids.Count);
        Assert.AreEqual(0, world.SummonCygnusGroupKnights(fight, boss), "summonOnce must block repeat summon");

        var mihile = world.FindMob(fight.GroupMihileUid)!;
        Assert.AreEqual(CygnusData.GroupMihileMob, mihile.MobId);
        Assert.AreEqual(CygnusData.GroupKnightMaxHp, mihile.MaxHp);

        // Next tick activates Mihile 7s Reflect (20,000 flat damage, CD 70s).
        world.Tick(100, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.IsTrue(mihile.Statuses.Has(MobStatusKind.Reflect));
        Assert.AreEqual(CygnusData.FlagMihileReflect, (byte)(fight.BossFlags & CygnusData.FlagMihileReflect));

        // Hitting Mihile while Reflect is active emits 20,000 flat damage back to attacker.
        world.Events.Take<FixedHurtEvent>();
        var build = Progression.Beginner with { Level = 200, WeaponAtk = 10_000 };
        world.Strike(CygnusData.BattleMap, mihile.X - 20, mihile.Y, true, new Random(1), build, attacker: 1);
        Assert.IsTrue(world.Events.Take<FixedHurtEvent>().Any(h => h.Owner == 1 && h.FlatDamage == CygnusData.MihileReflectDamage));

        // Killing Mihile clears FlagMihileReflect immediately.
        mihile.Hp = 1;
        world.Strike(CygnusData.BattleMap, mihile.X - 20, mihile.Y, true, new Random(1), build, attacker: 1);
        Assert.AreEqual(0, fight.GroupMihileUid);
        Assert.AreEqual(0, fight.BossFlags & CygnusData.FlagMihileReflect);
    }

    [TestMethod]
    public void BattleKnights_200_228_Cap12_BindBlocksSummons_AndEndClearsAll()
    {
        var (world, fight, boss) = SetupCygnus();

        // Wave spawns A*3/B*2/C*2/D*2/E*3 = 12 knights, capped at 12, and does NOT lock banish out00.
        Assert.AreEqual(12, world.SummonCygnusBattleKnights(fight, boss));
        Assert.AreEqual(0, world.SummonCygnusBattleKnights(fight, boss), "active cap of 12 prevents infinite spawns");
        Assert.AreEqual(0, fight.BossFlags & CygnusData.FlagBanishLocked);

        // Bind prevents Cygnus from initiating any new summon wave.
        boss.Hp = (long)(boss.MaxHp * 0.15);
        fight.HealCdMs = 60_000;
        boss.Statuses.Add(MobStatusKind.Bind, 1, 5_000);
        world.Tick(500, [(1, CygnusData.BattleMap, 0, CygnusData.BossGroundY)]);
        Assert.AreEqual(0, fight.ShinsooUid);
        Assert.IsFalse(fight.GroupSummoned);
        Assert.AreEqual(0, fight.SingleSummonCount);

        // Spawn Shinsoo + Group knights then leave room -> EndCygnusFight clears EVERY summon & flag.
        boss.Statuses.Step(5_000);
        world.SummonCygnusShinsoo(fight, boss);
        world.SummonCygnusGroupKnights(fight, boss);
        world.SummonCygnusSingleKnight(fight, boss);
        world.Tick(100, []);
        Assert.IsNull(world.CygnusFightOf(CygnusData.BattleMap));
        Assert.AreEqual(0, world.CygnusBossUid);
        Assert.AreEqual(0, world.MobsOn(CygnusData.BattleMap).Count);
    }

    [TestMethod]
    public void ExportedCygnusShield_Exists()
    {
        string? assets = FindAssetsDir();
        if (assets == null || !File.Exists(Path.Combine(assets, "effect", "cygnus_shield.json")))
            Assert.Inconclusive("exported cygnus_shield.json missing; run: dotnet run --project MushTown.Exporter -- cygnus");
        Assert.IsTrue(File.Exists(Path.Combine(assets, "effect", "cygnus_shield.json")));
    }
}
