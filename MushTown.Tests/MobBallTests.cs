using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261230002332: normal ground mobs' WZ type-2 shots and the 0+2 pair.
[TestClass]
public class MobBallTests
{
    private const string Flat = """[{"X1":0,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""";

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static List<(int id, int map, float x, float y)> Solo(float x, float y = 100, int map = 7) =>
        new() { (1, map, x, y) };

    // First shot event with that ArtKey prefix since the last take (null when none):
    // HazardSpawnEvent is a struct, so FirstOrDefault alone never gives null.
    private static HazardSpawnEvent? MobBall(MobWorld world, string prefix = "mobball/") =>
        world.Events.Take<HazardSpawnEvent>().Cast<HazardSpawnEvent?>()
            .FirstOrDefault(h => h!.Value.ArtKey.StartsWith(prefix, StringComparison.Ordinal));

    // The shot leaves at WZ sp mirroring for the facing, carries r as its target X
    // at bulletSpeed, and hurts the first player its swept segment meets at r/sp.
    [TestMethod]
    public void Ball_ShootsAtSp_FliesAtBulletSpeedAndHits()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddBallMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 600,
            spX: -100, spY: -40, range: 600, bulletSpeed: 300);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        var start = world.Tick(100, Solo(200));
        var action = world.Events.Take<MobActionEvent>().Single();
        Assert.AreEqual("attack1", action.Action);
        Assert.AreEqual(-1, action.Facing, "faces the player on the left");
        Assert.AreEqual(0, start.Hurts.Count, "no blow before attackAfter");

        HazardSpawnEvent? shot = null;
        int launchTick = 0;
        for (int i = 0; i < 5 && shot == null; i++)
        {
            world.Tick(100, Solo(200));
            shot = MobBall(world);
            if (shot != null) launchTick = i + 2;
        }
        Assert.IsNotNull(shot, "the shot leaves at attackAfter");
        Assert.AreEqual(4, launchTick, "attackAfter 300 ms starts the action on tick 1 and fires on tick 4");
        Assert.AreEqual(Net.HazardOrb, shot!.Value.Kind);
        Assert.AreEqual("mobball/100000/attack1", shot.Value.ArtKey);
        Assert.AreEqual(400f, shot.Value.X, "mob 500 + sp -100 facing left");
        Assert.AreEqual(60f, shot.Value.Y, "mob 100 + spY -40");
        Assert.AreEqual(-200f, shot.Value.StartY, "target X = 400 - r 600");
        Assert.AreEqual(300f, shot.Value.FallSpeed, "bulletSpeed");

        MobWorld.Hurt? hit = null;
        int hitTick = 0;
        for (int i = 0; i < 12 && hit == null; i++)
        {
            var ev = world.Tick(100, Solo(200));
            hit = ev.Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
            if (hit != null) hitTick = i + 1;
        }
        Assert.IsNotNull(hit, "the shot hits the standing player");
        Assert.AreEqual(1, hit.Victim);
        Assert.AreEqual(1000, hit.Damage, "Touch x attackRatio / 100");
        Assert.IsTrue(hitTick is >= 5 and <= 8, $"the hit is a flight of 300 px/s, {hitTick} ticks after the launch tick");
        Assert.IsTrue(world.Events.Take<HazardClearEvent>().Any(c => c.Uid == shot.Value.Uid), "the hit clears the drawn shot");
        Assert.AreEqual(0, world.Tick(100, Solo(200)).Hurts.Count, "one shot, one victim");
    }

    // Facing right mirrors sp: the shot starts at mob.X - spX and flies right for r.
    [TestMethod]
    public void Ball_FacingRightMirrorsSp()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddBallMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 600,
            spX: -100, spY: -40, range: 500, bulletSpeed: 250);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.Lives.Single().Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        world.Tick(100, Solo(700));
        Assert.AreEqual(1, world.Events.Take<MobActionEvent>().Count(a => a.Facing == 1), "faces the player on the right");
        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 5 && shot == null; i++)
        {
            world.Tick(100, Solo(700));
            shot = MobBall(world);
        }
        Assert.IsNotNull(shot);
        Assert.AreEqual(600f, shot.Value.X, "mob 500 - sp -100 facing right");
        Assert.AreEqual(1100f, shot.Value.StartY, "target X = 600 + r 500");
        Assert.AreEqual(250f, shot.Value.FallSpeed);
    }

    // WZ gives no shot hit box. The project band (+-80 y) lets the tallest normal
    // sp (-118, 8641002) meet a standing player on the same ground and misses one 200 px above.
    [TestMethod]
    public void Ball_HighShotHitsStandingPlayer_ButMissesOneFarAbove()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddBallMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 600,
            spX: 34, spY: -118, range: 1000, bulletSpeed: 300);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        world.Tick(100, Solo(200));
        MobWorld.Hurt? hit = null;
        for (int i = 0; i < 30 && hit == null; i++)
            hit = world.Tick(100, Solo(200)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(hit, "spY -118 still hits a standing player on the same ground");

        using var high = new TempAssets();
        high.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        high.AddBallMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 600,
            spX: 34, spY: -118, range: 1000, bulletSpeed: 300);
        var w2 = new MobWorld(high.Dir);
        w2.EnterMap(7);
        w2.Lives.Single().Speed = 0;
        w2.Events.Take<MobActionEvent>();
        w2.Events.Take<HazardSpawnEvent>();
        for (int i = 0; i < 20; i++)
        {
            var ev = w2.Tick(100, Solo(200, -100));
            Assert.AreEqual(0, ev.Hurts.Count, $"a player 200 px above is outside the band (tick {i})");
        }
        Assert.AreEqual(0, w2.Events.Take<HazardSpawnEvent>().Count, "no shot at a player outside the band");
    }

    // A player outside the WZ r is not a target: no shot is started.
    [TestMethod]
    public void Ball_OutOfRangeStartsNoShot()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddBallMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 600,
            spX: -100, spY: -40, range: 300, bulletSpeed: 300);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        world.Lives.Single().Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();
        for (int i = 0; i < 6; i++)
        {
            var ev = world.Tick(100, Solo(50));
            Assert.AreEqual(0, ev.Hurts.Count);
            Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count, $"no attack (tick {i})");
            Assert.AreEqual(0, world.Events.Take<HazardSpawnEvent>().Count);
        }
    }

    // Real 8641002 (Sad Erda): its own JSON fires at sp (34,-118), r 1000, speed 300.
    [TestMethod]
    public void Ball_Real8641002_UsesItsWzShotAndHits()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":8641002,"X":500,"Cy":100}]""", Flat);
        File.Copy(Path.Combine(Root, "assets", "mob", "8641002.json"), Path.Combine(assets.Dir, "mob", "8641002.json"));
        assets.AddDrops(8641002, "[]");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        var start = world.Tick(100, Solo(200));
        var action = world.Events.Take<MobActionEvent>().Single();
        Assert.AreEqual("attack1", action.Action);
        Assert.AreEqual(-1, action.Facing, "faces the player on the left");
        Assert.AreEqual(0, start.Hurts.Count, "8641002 fires after 1260 ms");

        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 20 && shot == null; i++)
        {
            world.Tick(100, Solo(200));
            shot = MobBall(world, "mobball/8641002/attack1");
        }
        Assert.IsNotNull(shot, "8641002 real shot");
        Assert.AreEqual(534f, shot.Value.X, "mob.X + sp 34");
        Assert.AreEqual(-18f, shot.Value.Y, "mob.Y - 118");
        Assert.AreEqual(-466f, shot.Value.StartY, "534 - r 1000");
        Assert.AreEqual(300f, shot.Value.FallSpeed, "bulletSpeed 300");

        MobWorld.Hurt? hit = null;
        for (int i = 0; i < 30 && hit == null; i++)
            hit = world.Tick(100, Solo(200)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(hit, "8641002's high shot meets a standing player on the same ground");
        Assert.AreEqual(mob.Touch, hit.Damage, "attackRatio 100 is PADamage");
    }

    // 8641007's death child 8641008 (real JSON): attack1 fires at sp (2,-35), r 400, speed 300.
    [TestMethod]
    public void Ball_Real8641008_AfterDeathChildShootsItsWzBall()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":8641007,"X":300,"Cy":100}]""", Flat);
        File.Copy(Path.Combine(Root, "assets", "mob", "8641007.json"), Path.Combine(assets.Dir, "mob", "8641007.json"));
        File.Copy(Path.Combine(Root, "assets", "mob", "8641008.json"), Path.Combine(assets.Dir, "mob", "8641008.json"));
        assets.AddDrops(8641007, "[]");
        assets.AddDrops(8641008, "[]");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var parent = world.Lives.Single();
        parent.Hp = 1; // a real 8641007 has 55M HP; the strike must kill it
        var parentHit = world.Strike(7, 160, 100, true, new Random(0), Progression.Beginner, attacker: 1).Single();
        Assert.AreEqual(0, parentHit.HpLeft);
        var afterDeath = world.MobsOn(7);
        Assert.AreEqual(8641008, afterDeath.Single().Mob, "8641007 dies into one 8641008");
        world.Tick(100, Solo(900));
        var child = world.Lives.Single(m => m.MobId == 8641008);
        child.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        var start = world.Tick(100, Solo(100));
        var action = world.Events.Take<MobActionEvent>().Single(a => a.Uid == child.Uid);
        Assert.AreEqual("attack1", action.Action);
        Assert.AreEqual(-1, action.Facing, "faces the player on the left");
        Assert.AreEqual(0, start.Hurts.Count, "8641008 fires after 1200 ms");

        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 20 && shot == null; i++)
        {
            world.Tick(100, Solo(100));
            shot = MobBall(world, "mobball/8641008/attack1");
        }
        Assert.IsNotNull(shot, "8641008 real shot");
        Assert.AreEqual(302f, shot.Value.X, "child.X + sp 2");
        Assert.AreEqual(65f, shot.Value.Y, "child.Y - 35");
        Assert.AreEqual(-98f, shot.Value.StartY, "302 - r 400");
        Assert.AreEqual(300f, shot.Value.FallSpeed, "bulletSpeed 300");

        MobWorld.Hurt? hit = null;
        for (int i = 0; i < 20 && hit == null; i++)
            hit = world.Tick(100, Solo(100)).Hurts.FirstOrDefault(h => h.Uid == child.Uid);
        Assert.IsNotNull(hit, "8641008's shot hits the player");
        Assert.AreEqual(child.Touch, hit.Damage, "attackRatio 100 is PADamage");
    }

    // The 0+2 pair: the player inside the melee box gets attack1; farther away
    // but inside the shot corridor gets attack2 and the shot's damage.
    [TestMethod]
    public void DualSlot_MeleeThenShot_BothAttacksComeOut()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddDualSlotMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 400,
            ltX: -200, ltY: -100, rbX: 0, rbY: 0, spX: -50, spY: -30, range: 600, bulletSpeed: 300);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        world.Tick(100, Solo(400));
        Assert.AreEqual("attack1", world.Events.Take<MobActionEvent>().Single().Action, "slot 0 melee");
        MobWorld.Hurt? melee = null;
        for (int i = 0; i < 5 && melee == null; i++)
            melee = world.Tick(100, Solo(400)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(melee, "the melee slot hits");
        Assert.AreEqual(1000, melee.Damage, "slot 0 damage");
        Assert.AreEqual(0, world.Events.Take<HazardSpawnEvent>().Count, "no shot while the player is in the melee box");

        world.Events.Take<MobActionEvent>();
        var actions = new List<string>();
        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 25 && shot == null; i++)
        {
            world.Tick(100, Solo(250));
            actions.AddRange(world.Events.Take<MobActionEvent>().Select(a => a.Action));
            shot = MobBall(world, "mobball/100000/attack2");
        }
        Assert.IsTrue(actions.Contains("attack2"), "slot 1 attack2 comes out when the player leaves the melee box");
        Assert.IsNotNull(shot, "the second slot fires its ball");
        Assert.AreEqual(450f, shot.Value.X, "mob.X + sp -50");
        Assert.AreEqual(70f, shot.Value.Y, "mob.Y - 30");
        Assert.AreEqual(-150f, shot.Value.StartY, "450 - r 600");
        Assert.AreEqual(300f, shot.Value.FallSpeed, "slot 1 bulletSpeed");

        MobWorld.Hurt? ballHit = null;
        for (int i = 0; i < 15 && ballHit == null; i++)
            ballHit = world.Tick(100, Solo(250)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(ballHit, "the second slot's shot hits");
        Assert.AreEqual(1000, ballHit.Damage, "slot 1 damage");
    }

    // Real dual-slot 8642012 (its own JSON): attack1 melee inside its lt/rb box,
    // attack2 shot at sp (-1,-31), r 1000, bulletSpeed 400 once the player leaves it.
    [TestMethod]
    public void DualSlot_Real8642012_MeleeThenShot()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":8642012,"X":500,"Cy":100}]""", Flat);
        File.Copy(Path.Combine(Root, "assets", "mob", "8642012.json"), Path.Combine(assets.Dir, "mob", "8642012.json"));
        assets.AddDrops(8642012, "[]");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;
        world.Events.Take<MobActionEvent>();
        world.Events.Take<HazardSpawnEvent>();

        world.Tick(100, Solo(400));
        Assert.AreEqual("attack1", world.Events.Take<MobActionEvent>().Single().Action, "slot 0 melee");
        MobWorld.Hurt? melee = null;
        for (int i = 0; i < 10 && melee == null; i++)
            melee = world.Tick(100, Solo(400)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(melee, "the melee slot hits at attackAfter 960");
        Assert.AreEqual(mob.Touch, melee.Damage, "slot 0 damage (attackRatio 100)");
        Assert.AreEqual(0, world.Events.Take<HazardSpawnEvent>().Count, "no shot while the player is in the melee box");

        world.Events.Take<MobActionEvent>();
        var actions = new List<string>();
        HazardSpawnEvent? shot = null;
        for (int i = 0; i < 30 && shot == null; i++)
        {
            world.Tick(100, Solo(250));
            actions.AddRange(world.Events.Take<MobActionEvent>().Select(a => a.Action));
            shot = MobBall(world, "mobball/8642012/attack2");
        }
        Assert.IsTrue(actions.Contains("attack2"), "slot 1 attack2 comes out when the player leaves the melee box");
        Assert.IsNotNull(shot, "the second slot fires its WZ ball");
        Assert.AreEqual(499f, shot.Value.X, "mob.X + sp -1");
        Assert.AreEqual(69f, shot.Value.Y, "mob.Y - 31");
        Assert.AreEqual(-501f, shot.Value.StartY, "499 - r 1000");
        Assert.AreEqual(400f, shot.Value.FallSpeed, "slot 1 bulletSpeed 400");

        MobWorld.Hurt? ballHit = null;
        for (int i = 0; i < 20 && ballHit == null; i++)
            ballHit = world.Tick(100, Solo(250)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        Assert.IsNotNull(ballHit, "the second slot's shot hits");
        Assert.AreEqual(mob.Touch, ballHit.Damage, "slot 1 damage");
    }

    // Acceptance: all 12 real type-2 mobs read a kit from their exported JSON,
    // fire their own shot and hit a player 300 px to the left (every WZ sp/r
    // corridor covers that spot; every spY band meets a standing CharaBox).
    [TestMethod]
    public void Ball_AllTwelveRealType2Mobs_ShootTheirWzBall()
    {
        int[] ids = { 8641002, 8641008, 8642050, 8642060, 8644001, 8644005, 8644008, 8644010, 8644403, 8644404, 8644412, 8644709 };
        foreach (int id in ids)
        {
            using var assets = new TempAssets();
            assets.AddMap(7, $$"""[{"MobId":{{id}},"X":500,"Cy":100}]""", Flat);
            File.Copy(Path.Combine(Root, "assets", "mob", $"{id}.json"), Path.Combine(assets.Dir, "mob", $"{id}.json"));
            assets.AddDrops(id, "[]");
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            var mob = world.Lives.Single();
            mob.Speed = 0;
            world.Events.Take<MobActionEvent>();
            world.Events.Take<HazardSpawnEvent>();

            world.Tick(100, Solo(200));
            var action = world.Events.Take<MobActionEvent>().Single(a => a.Uid == mob.Uid);
            Assert.AreEqual("attack1", action.Action, $"mob {id} attack");
            Assert.AreEqual(-1, action.Facing, $"mob {id} faces the player on the left");

            HazardSpawnEvent? shot = null;
            for (int i = 0; i < 20 && shot == null; i++)
            {
                world.Tick(100, Solo(200));
                shot = MobBall(world, $"mobball/{id}/");
            }
            Assert.IsNotNull(shot, $"mob {id} fired");
            Assert.AreEqual(Net.HazardOrb, shot.Value.Kind, $"mob {id} kind");

            MobWorld.Hurt? hit = null;
            for (int i = 0; i < 20 && hit == null; i++)
                hit = world.Tick(100, Solo(200)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
            Assert.IsNotNull(hit, $"mob {id} shot hits the player");
            Assert.AreEqual(mob.Touch, hit.Damage, $"mob {id} shot damage (attackRatio 100)");
        }
    }

    // Read rejects a type-2 slot whose AttackBalls lacks a non-empty frame list
    // under the action's name: the client draws mobball/<mobId>/<action>.
    [TestMethod]
    public void Read_Type2WithoutMatchingAttackBalls_ReturnsNull()
    {
        using var assets = new TempAssets();
        assets.AddBallMob(100000, 100000, attackAfter: 300, attackMs: 400);
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets.Dir, "mob", "100000.json")))!;
        Assert.IsNotNull(MobAttackKit.Read(mob), "sanity: the fixture reads a kit");

        mob.AttackBalls![0].Name = "attack9";
        Assert.IsNull(MobAttackKit.Read(mob), "a ball under another name rejects the kit");

        mob.AttackBalls = null;
        Assert.IsNull(MobAttackKit.Read(mob), "missing AttackBalls rejects the kit");
    }

    // X5: the real 8643007 is a 0+0 pair; its second slot's disease 123 level 4
    // is the Stun MobSkill (time 3 s), read from the MobSkill table.
    [TestMethod]
    public void Read_8643007_ReadsTheDualMeleeWithStunSlot()
    {
        using var assets = new TempAssets();
        File.Copy(Path.Combine(Root, "assets", "mob", "8643007.json"), Path.Combine(assets.Dir, "mob", "8643007.json"));
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(assets.Dir, "mob", "8643007.json")))!;
        Assert.AreEqual(2, mob.Attacks!.Count, "8643007 has two slots");
        Assert.AreEqual(0, mob.Attacks[0].Type, "the first slot is a melee slot");
        Assert.AreEqual(0, mob.Attacks[1].Type, "the second slot is a melee slot, not 0+2");
        Assert.AreEqual(123, mob.Attacks[1].Disease, "and it carries disease 123");
        Assert.AreEqual(4, mob.Attacks[1].Level, "at level 4");
        Assert.IsNull(MobAttackKit.Read(mob), "without the MobSkill table the disease slot is not read");
        var table = new MobSkillTable { Skills = { new MobSkillData { SkillId = 123, Level = 4, Time = 3, Prop = 100 } } };
        var kit = MobAttackKit.Read(mob, () => table);
        Assert.IsNotNull(kit, "the 8643007 shape reads with its table");
        Assert.AreEqual(2, kit!.Moves.Count);
        Assert.IsTrue(kit.Moves.All(m => m.Kind == MobAttackKind.Melee), "both slots are melee");
        Assert.IsNull(kit.Moves[0].Status, "attack1 carries no disease");
        Assert.AreEqual(PlayerStatus.Stun, kit.Moves[1].Status, "attack2 stuns");
        Assert.AreEqual(3000, kit.Moves[1].StatusMs, "attack2 stuns for 3 s");
    }

    // The other rejected shapes: a 2+0 pair, a disease slot and an elemental slot.
    [TestMethod]
    public void Read_Rejects2Plus0DiseaseAndElemAttr()
    {
        using var assets = new TempAssets();
        assets.AddDualSlotMob(100000, 100000);
        string path = Path.Combine(assets.Dir, "mob", "100000.json");
        Assert.IsNotNull(MobAttackKit.Read(JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!), "sanity: the 0+2 default fixture reads a kit");

        var swapped = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        swapped.Attacks![0].Type = 2;
        swapped.Attacks[1].Type = 0;
        Assert.IsNull(MobAttackKit.Read(swapped), "a 2+0 pair is rejected");

        // The table carries 123/4: an illegal disease on the mob must be rejected on its own, not just read as "no table".
        var table = new MobSkillTable { Skills = { new MobSkillData { SkillId = 123, Level = 4, Time = 3, Prop = 100 } } };
        var diseased = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        diseased.Attacks![0].Disease = 122;
        Assert.IsNull(MobAttackKit.Read(diseased, () => table), "a disease slot other than 123/4 is rejected even with the 123/4 table");

        var wrongLevel = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        wrongLevel.Attacks![0].Disease = 123;
        wrongLevel.Attacks[0].Level = 3;
        Assert.IsNull(MobAttackKit.Read(wrongLevel, () => table), "disease 123 at another level is rejected even with the 123/4 table");

        var elemental = JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        elemental.Attacks![1].ElemAttr = "F2I3";
        Assert.IsNull(MobAttackKit.Read(elemental), "an elemental slot is rejected");
    }
}
