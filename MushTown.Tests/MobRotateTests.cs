using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261230002333: normal ground mobs' WZ type-7 instant range attack (project rule:
// the mirrored lt/rb range meets the player's box and his box centre is at least
// rotateMinDistance from sp), the 0+0 pair with 8643007's Stun slot (MobSkill 123/4),
// the real 8644404 S3 elemAttr and the six specialDieAction mobs' data and one reward.
[TestClass]
public class MobRotateTests
{
    private const string Flat = """[{"X1":0,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""";

    private static readonly int[] Type7Ids =
    {
        8641053, 8641054, 8641055, 8641056, 8641057, 8641066, 8641067, 8641068, 8641069, 8641070, 8642055, 8642065
    };

    private static readonly int[] SpecialDieIds = { 8645011, 8645022, 8645023, 8645070, 8645071, 8645072 };

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static List<(int id, int map, float x, float y)> Solo(float x, float y = 100, int map = 7) =>
        new() { (1, map, x, y) };

    private static MobSkillTable StunTable() => new()
    {
        Skills = { new MobSkillData { SkillId = 123, Level = 4, Time = 3, Prop = 100 } },
    };

    private static MobData LoadMob(string dir, int id) =>
        JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(dir, "mob", $"{id}.json")))!;

    // The real mob JSON in a fresh temp assets dir, spawned at x 500 on the flat test map.
    private static MobWorld WorldWithRealMob(TempAssets assets, int mobId, out Mob mob)
    {
        assets.AddMap(7, $$"""[{"MobId":{{mobId}},"X":500,"Cy":100}]""", Flat);
        File.Copy(Path.Combine(Root, "assets", "mob", $"{mobId}.json"), Path.Combine(assets.Dir, "mob", $"{mobId}.json"));
        assets.AddDrops(mobId, "[]");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        mob = world.Lives.Single();
        mob.Speed = 0;
        mob.Rooted = true; // the wander never flips the facing
        mob.Harmless = true; // the body touch is not the attack under test
        world.Events.Take<MobActionEvent>();
        return world;
    }

    // Read accepts the valid type-7 fixture and rejects a missing/empty effect under
    // the action name, a missing sp, a zero box, invalid rotate fields and a type-7 slot
    // beside another slot.
    [TestMethod]
    public void Read_Type7_AcceptsTheKit_AndRejectsBrokenShapes()
    {
        using var assets = new TempAssets();
        assets.AddRotateMob(100000, 100000);
        string path = Path.Combine(assets.Dir, "mob", "100000.json");
        MobData Fresh() => JsonSerializer.Deserialize<MobData>(File.ReadAllText(path))!;
        var valid = MobAttackKit.Read(Fresh());
        Assert.IsNotNull(valid, "sanity: the valid type-7 fixture reads a kit");
        Assert.AreEqual(MobAttackKind.Rotate, valid!.Moves[0].Kind);
        Assert.AreEqual(15, Fresh().Attacks![0].RotateMinAngle, "the fixture carries the WZ rotate fields");

        var noEffect = Fresh();
        noEffect.AttackEffects = null;
        Assert.IsNull(MobAttackKit.Read(noEffect), "missing AttackEffects rejects the kit");

        var otherName = Fresh();
        otherName.AttackEffects![0].Name = "attack9";
        Assert.IsNull(MobAttackKit.Read(otherName), "a missing AttackEffects entry under attack1 rejects the kit");

        var emptyEffect = Fresh();
        emptyEffect.AttackEffects![0].Frames.Clear();
        Assert.IsNull(MobAttackKit.Read(emptyEffect), "empty AttackEffects frames reject the kit");

        var noSp = Fresh();
        noSp.Attacks![0].Range!.SpX = null;
        Assert.IsNull(MobAttackKit.Read(noSp), "missing sp rejects the kit");

        var noSpY = Fresh();
        noSpY.Attacks![0].Range!.SpY = null;
        Assert.IsNull(MobAttackKit.Read(noSpY), "missing spY rejects the kit");

        var zeroBox = Fresh();
        var box = zeroBox.Attacks![0].Range!;
        box.LtX = 0;
        box.LtY = 0;
        box.RbX = 0;
        box.RbY = 0;
        Assert.IsNull(MobAttackKit.Read(zeroBox), "an all-zero range box rejects the kit");

        var zeroMinAngle = Fresh();
        zeroMinAngle.Attacks![0].RotateMinAngle = 0;
        Assert.IsNull(MobAttackKit.Read(zeroMinAngle), "rotateMinAngle 0 rejects the kit");

        var reversed = Fresh();
        reversed.Attacks![0].RotateMaxAngle = reversed.Attacks[0].RotateMinAngle - 1;
        Assert.IsNull(MobAttackKit.Read(reversed), "rotateMaxAngle below rotateMinAngle rejects the kit");

        var negativeDistance = Fresh();
        negativeDistance.Attacks![0].RotateMinDistance = -1;
        Assert.IsNull(MobAttackKit.Read(negativeDistance), "a negative rotateMinDistance rejects the kit");

        // A type-7 slot only stands alone: 7+7 and 0+7 are both rejected.
        var pair = Fresh();
        pair.Attacks!.Add(new MobAttackDef
        {
            Index = 1,
            Action = 1,
            Type = 7,
            AttackRatio = 100,
            AttackAfter = 300,
            RotateMinAngle = 15,
            RotateMaxAngle = 30,
            RotateMinDistance = 50,
            Range = new MobAttackRange { LtX = -200, LtY = -100, RbX = 20, RbY = 20, SpX = -20, SpY = -40 },
        });
        Assert.IsNull(MobAttackKit.Read(pair), "7+7 rejects the kit");
        pair.Attacks[0].Type = 0; // 0+7: the first slot is a valid melee box
        Assert.IsNull(MobAttackKit.Read(pair), "0+7 rejects the kit");
    }

    // A slot without a disease never reads the MobSkill table.
    [TestMethod]
    public void Read_NoDiseaseSlot_DoesNotReadTheMobSkillTable()
    {
        using var assets = new TempAssets();
        assets.AddRotateMob(100000, 100000);
        int calls = 0;
        var kit = MobAttackKit.Read(LoadMob(assets.Dir, 100000), () =>
        {
            calls++;
            return StunTable();
        });
        Assert.IsNotNull(kit, "the type-7 kit reads without a disease");
        Assert.AreEqual(0, calls, "a slot without a disease does not ask for the table");
    }

    // Acceptance: the 12 real type-7 mobs read a kit from their exported JSON (the
    // rotate fields are 15/30/50), attack a player 150 px to the left, land Touch x
    // attackRatio/100 once at attackAfter, and carry no status.
    [TestMethod]
    public void Rotate_AllTwelveRealType7Mobs_HitTheRangeBoxOutsideTheDeadZone()
    {
        Assert.AreEqual(12, Type7Ids.Length, "the 12 type-7 mobs of the ticket");
        foreach (int id in Type7Ids)
        {
            using var assets = new TempAssets();
            var world = WorldWithRealMob(assets, id, out var mob);
            var data = LoadMob(assets.Dir, id);
            var attack = data.Attacks!.Single();
            Assert.AreEqual(7, attack.Type, $"mob {id} type 7");
            Assert.AreEqual(15, attack.RotateMinAngle, $"mob {id} rotateMinAngle");
            Assert.AreEqual(30, attack.RotateMaxAngle, $"mob {id} rotateMaxAngle");
            Assert.AreEqual(50, attack.RotateMinDistance, $"mob {id} rotateMinDistance");
            Assert.IsNotNull(MobAttackKit.Read(data), $"mob {id} attack kit");

            var start = world.Tick(100, Solo(350)); // 150 px left: in every WZ box, centre 74+ px from sp
            var action = world.Events.Take<MobActionEvent>().Single(a => a.Uid == mob.Uid);
            Assert.AreEqual("attack1", action.Action, $"mob {id} attack");
            Assert.AreEqual(-1, action.Facing, $"mob {id} faces the player on the left");
            Assert.AreEqual(0, start.Hurts.Count, $"mob {id}: no blow before attackAfter");

            MobWorld.Hurt? hit = null;
            for (int i = 0; i < 12 && hit == null; i++)
                hit = world.Tick(100, Solo(350)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
            Assert.IsNotNull(hit, $"mob {id} type-7 attack lands at attackAfter");
            Assert.AreEqual(1, hit.Victim);
            Assert.AreEqual(mob.Touch, hit.Damage, $"mob {id}: Touch x attackRatio 100 / 100");
            Assert.IsNull(hit.Status, $"mob {id}: no disease");
            Assert.AreEqual(0, world.Tick(100, Solo(350)).Hurts.Count, $"mob {id}: one blow per attack");
        }
    }

    // Project rule: the mirrored range box hits AND the player's box centre must be at
    // least rotateMinDistance from sp. Inside the dead zone (in the box, 19 px from sp)
    // no attack starts; a player far outside the box is not a target either.
    [TestMethod]
    public void Rotate_RangeBoxAloneIsNotEnough_DeadZoneAndOutsideMiss()
    {
        using var assets = new TempAssets();
        var world = WorldWithRealMob(assets, 8641053, out _);
        // 20 px left of the mob: in the WZ box (-225..20 left-facing), box centre (-20,-25) is 19 px from sp (-23,-44).
        for (int i = 0; i < 15; i++)
        {
            var ev = world.Tick(100, Solo(480));
            Assert.AreEqual(0, ev.Hurts.Count, $"dead zone tick {i}: no blow");
            Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count, $"dead zone tick {i}: no attack starts");
        }

        // 300 px left: outside the WZ box (-225..20).
        using var farAssets = new TempAssets();
        var farWorld = WorldWithRealMob(farAssets, 8641053, out _);
        for (int i = 0; i < 15; i++)
        {
            var ev = farWorld.Tick(100, Solo(200));
            Assert.AreEqual(0, ev.Hurts.Count, $"out of range tick {i}: no blow");
            Assert.AreEqual(0, farWorld.Events.Take<MobActionEvent>().Count, $"out of range tick {i}: no attack starts");
        }
    }

    // Real 8643007 (0+0): a player only in slot 1's box starts attack2, which lands
    // ratio 5 % of PADamage and Stun 3000 ms (MobSkill 123/4 time 3 s); a player only
    // in slot 0's box starts attack1, which lands ratio 95 % and no status; a player in
    // both boxes starts slot 0 first.
    [TestMethod]
    public void DualZero_Real8643007_BothSlotsComeOut_AndOnlySlot1Stuns()
    {
        foreach (var (x, action, ratio, stun) in new[]
        {
            (495f, "attack2", 5, true),   // 5 px left: outside attack1's box (-282..-26), inside attack2's (-63..80)
            (400f, "attack1", 95, false), // 100 px left: inside attack1's box, outside attack2's
            (450f, "attack1", 95, false), // in both boxes: slot 0 comes first
        })
        {
            using var assets = new TempAssets();
            assets.AddMobSkills(new MobSkillData { SkillId = 123, Level = 4, Time = 3, Prop = 100 });
            var world = WorldWithRealMob(assets, 8643007, out var mob);
            world.Tick(100, Solo(x));
            var started = world.Events.Take<MobActionEvent>().Single(a => a.Uid == mob.Uid);
            Assert.AreEqual(action, started.Action, $"x {x}: the ready slot that reaches the player");

            MobWorld.Hurt? hit = null;
            for (int i = 0; i < 15 && hit == null; i++)
                hit = world.Tick(100, Solo(x)).Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
            Assert.IsNotNull(hit, $"x {x}: the blow lands at attackAfter");
            Assert.AreEqual(mob.Touch * ratio / 100, hit.Damage, $"x {x}: attackRatio {ratio} % of PADamage");
            if (stun)
            {
                Assert.AreEqual(PlayerStatus.Stun, hit.Status, $"x {x}: attack2 stuns");
                Assert.AreEqual(3000, hit.StatusMs, $"x {x}: WZ MobSkill 123/4 time 3 s");
            }
            else
            {
                Assert.IsNull(hit.Status, $"x {x}: attack1 carries no status");
                Assert.AreEqual(0, hit.StatusMs);
            }
        }
    }

    // A disease slot is read only with MobSkill 123 level 4 and its Time > 0 in the
    // table; the table is a callback, so a mob without the table reads no kit.
    [TestMethod]
    public void Read_DiseaseSlot_NeedsMobSkill123Level4WithTime()
    {
        using var assets = new TempAssets();
        File.Copy(Path.Combine(Root, "assets", "mob", "8643007.json"), Path.Combine(assets.Dir, "mob", "8643007.json"));
        var mob = LoadMob(assets.Dir, 8643007);
        Assert.IsNull(MobAttackKit.Read(mob), "no table: the kit is not read");
        Assert.IsNull(MobAttackKit.Read(mob, () => new MobSkillTable()), "123/4 missing from the table");
        Assert.IsNull(MobAttackKit.Read(mob, () => new MobSkillTable { Skills = { new MobSkillData { SkillId = 123, Level = 4, Time = 0, Prop = 100 } } }), "time 0: the kit is not read");
        Assert.IsNull(MobAttackKit.Read(mob, () => new MobSkillTable { Skills = { new MobSkillData { SkillId = 122, Level = 4, Time = 3, Prop = 100 } } }), "another disease id alone does not stand in for 123/4");

        var otherDisease = LoadMob(assets.Dir, 8643007);
        otherDisease.Attacks![1].Disease = 122;
        Assert.IsNull(MobAttackKit.Read(otherDisease, () => StunTable()), "disease 122 is rejected even with the 123/4 table");
        var otherLevel = LoadMob(assets.Dir, 8643007);
        otherLevel.Attacks![1].Level = 3;
        Assert.IsNull(MobAttackKit.Read(otherLevel, () => StunTable()), "disease 123 level 3 is rejected even with the 123/4 table");

        var good = MobAttackKit.Read(mob, () => StunTable());
        Assert.IsNotNull(good, "the real 8643007 reads with its MobSkill 123/4");
        Assert.AreEqual(2, good!.Moves.Count, "both 0+0 slots read");
        Assert.IsTrue(good.Moves.All(m => m.Kind == MobAttackKind.Melee), "both slots are melee");
        Assert.IsNull(good.Moves[0].Status, "slot 0 carries no status");
        Assert.AreEqual(PlayerStatus.Stun, good.Moves[1].Status, "slot 1 = Stun");
        Assert.AreEqual(3000, good.Moves[1].StatusMs, "slot 1 = 3 s");
    }

    // Acceptance: 8644404's root elemAttr is S3 (poison weak x1.5, the existing
    // player-to-mob DamageChain rule); its attack slots carry no element, and the
    // mob-to-player element is not supported.
    [TestMethod]
    public void ElemAttr_Real8644404_IsS3_AndThePlayerSideWeaknessIs1_5()
    {
        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", "8644404.json")))!;
        Assert.AreEqual("S3", mob.ElemAttr, "8644404 root elemAttr");
        Assert.IsTrue(mob.Attacks!.All(a => a.ElemAttr == ""), "no attack-level elemAttr");
        Assert.AreEqual(1.5, MobElemAttr.Multiplier(mob.ElemAttr, AttackElement.Poison), 1e-9, "S3 poison weak x1.5");
        Assert.AreEqual(1.0, MobElemAttr.Multiplier(mob.ElemAttr, AttackElement.Physical), 1e-9, "physical stays x1");
    }

    // Acceptance: each of the six specialDieAction mobs exports SpecialDieAction 1
    // and non-empty dieF frames; their death rewards settle once (one Exp, one drop
    // set; no delayed second payout).
    [TestMethod]
    public void SpecialDie_SixRealMobs_CarryDieF_AndOneDeathPaysOnce()
    {
        Assert.AreEqual(6, SpecialDieIds.Length, "the six specialDieAction mobs of the ticket");
        foreach (int id in SpecialDieIds)
        {
            var data = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(Root, "assets", "mob", $"{id}.json")))!;
            Assert.AreEqual(1, data.SpecialDieAction, $"mob {id} SpecialDieAction");
            Assert.IsTrue(data.Actions.Any(a => a.Name == "dieF" && a.Frames.Count > 0), $"mob {id} has dieF frames");
            Assert.IsTrue(data.Actions.Any(a => a.Name == "die1" && a.Frames.Count > 0), $"mob {id} keeps die1");
        }

        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":8645011,"X":500,"Cy":100}]""", Flat);
        File.Copy(Path.Combine(Root, "assets", "mob", "8645011.json"), Path.Combine(assets.Dir, "mob", "8645011.json"));
        assets.AddDrops(8645011, "[]");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Hp = 1;
        var hit = world.Strike(7, 460, 100, true, new Random(0), Progression.Beginner, attacker: 1).Single();
        Assert.AreEqual(0, hit.HpLeft);
        Assert.AreEqual(mob.Exp, hit.Exp, "one death pays its Exp once");
        Assert.IsTrue(world.TakeDrops().Count >= 1, "one death rolls its drops once");
        Assert.AreEqual(0, world.TakeDrops().Count, "no second drop roll for the same death");
        world.Tick(2000, Solo(900));
        Assert.AreEqual(0, world.TakeDrops().Count, "no delayed payout after the death");
    }

    // The 26-byte Hurt frame carries the slot's Stun to the victim only: a real
    // 8643007 over TCP lands attack2's blow with Stun 3000 ms (MobSkill 123/4).
    [TestMethod]
    public void Loopback_Slot1Hurt_CarriesStun3000()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":8643007,"X":500,"Cy":100}]""",
            """[{"X1":0,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""");
        File.Copy(Path.Combine(Root, "assets", "mob", "8643007.json"), Path.Combine(assets.Dir, "mob", "8643007.json"));
        assets.AddMobSkills(new MobSkillData { SkillId = 123, Level = 4, Time = 3, Prop = 100 });
        assets.AddDrops(8643007, "[]");
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        a.SendState(9, 495, 100, Net.ActStand, 0, true); // 5 px left: only slot 1 (attack2) reaches him
        HurtEvent? stun = null;
        for (int i = 0; i < 500 && stun == null; i++)
        {
            while (a.TryTakeHurt(out var e))
                if (e.Status != null) { stun = e; break; }
            if (stun == null) Thread.Sleep(10);
        }
        Assert.IsNotNull(stun, "the slot 1 blow arrives over the wire");
        Assert.AreEqual(8643007, stun.Value.Mob);
        Assert.AreEqual(PlayerStatus.Stun, stun.Value.Status, "disease 123 level 4 = Stun");
        Assert.AreEqual(3000, stun.Value.StatusMs, "MobSkill 123/4 time 3 s");
    }
}
