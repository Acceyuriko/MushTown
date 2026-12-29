using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// T-20261230002331: normal ground mobs with one WZ type-0 attack (the X3
// melee set), and 8641007's death child 8641008.
[TestClass]
public class MobMeleeTests
{
    private const string Flat = """[{"X1":0,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""";

    private static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    private static List<(int id, int map, float x, float y)> Solo(float x, int map = 7) =>
        new() { (1, map, x, 100) };

    // The WZ range, not the touch box, starts the attack and decides the blow;
    // the action event carries the facing the client needs to mirror attack1.
    [TestMethod]
    public void Melee_AttackStartsFacesPlayerAndHitsAtAttackAfter()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        // WZ lt/rb is left-only; the player is 100 px left, outside the fallback touch box.
        assets.AddMeleeMob(100000, 1000, touch: 12345, attackAfter: 500, attackMs: 600, ltX: -200, ltY: -100, rbX: 0, rbY: 0);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0; // no walk: the attack alone moves nothing

        var first = world.Tick(100, Solo(400));
        var actions = world.Events.Take<MobActionEvent>();
        Assert.AreEqual(1, actions.Count);
        Assert.AreEqual(mob.Uid, actions[0].Uid);
        Assert.AreEqual("attack1", actions[0].Action);
        Assert.AreEqual(-1, actions[0].Facing, "facing left");
        Assert.AreEqual(0, first.Hurts.Count, "no blow before attackAfter");
        Assert.IsTrue(mob.Acting);

        MobWorld.Hurt? hit = null;
        int tick = 0;
        for (; tick < 10 && hit == null; tick++)
        {
            var ev = world.Tick(100, Solo(400));
            hit = ev.Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        }
        Assert.IsNotNull(hit, "attackAfter must land the blow");
        Assert.AreEqual(5, tick, "500 ms attackAfter lands on the fifth tick after the start"); // the start tick is not in this loop
        Assert.AreEqual(1, hit.Victim);
        Assert.AreEqual(100000, hit.Mob);
        Assert.AreEqual(12345L, hit.Damage, "PADamage x attackRatio / 100");
    }

    // A player who leaves the WZ range before attackAfter is not hit.
    [TestMethod]
    public void Melee_PlayerOutsideRangeAtAttackAfterTakesNoDamage()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddMeleeMob(100000, 1000, touch: 12345, attackAfter: 500, attackMs: 600, ltX: -200, ltY: -100, rbX: 0, rbY: 0);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;

        world.Tick(100, Solo(400)); // the attack starts with the player inside the range
        Assert.AreEqual(1, world.Events.Take<MobActionEvent>().Count);

        for (int i = 0; i < 20; i++)
            Assert.AreEqual(0, world.Tick(100, Solo(50)).Hurts.Count, $"blow must miss (tick {i})");
    }

    // A mob without a WZ cooldown attacks again only after the animation plus
    // one second; there is no second blow inside one second.
    [TestMethod]
    public void Melee_NoSecondBlowWithinOneSecond_NextStartsAfterAnimationPlusGap()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddMeleeMob(100000, 100000, touch: 777, attackAfter: 300, attackMs: 400, ltX: -200, ltY: -100, rbX: 0, rbY: 0);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;

        var starts = new List<int>();
        var hurts = new List<int>();
        for (int t = 1; t <= 32; t++)
        {
            var ev = world.Tick(100, Solo(350));
            if (world.Events.Take<MobActionEvent>().Any(a => a.Uid == mob.Uid && a.Action == "attack1")) starts.Add(t);
            if (ev.Hurts.Any(h => h.Uid == mob.Uid)) hurts.Add(t);
        }
        Assert.AreEqual(3, starts.Count, "three attacks in 3.2 s (400 ms + 1 s each)");
        Assert.AreEqual(3, hurts.Count);
        Assert.AreEqual(starts[0] + 3, hurts[0], "300 ms attackAfter on the fourth tick");
        Assert.IsTrue(hurts[1] - hurts[0] >= 10, "no second blow within 1 s");
        Assert.IsTrue(starts[1] - starts[0] >= 14, "animation 400 ms + 1 s gap");
        Assert.IsTrue(starts[2] - starts[1] >= 14, "the gap repeats");
    }

    // A stun or bind blocks the start and drops a blow not yet struck; the status
    // does not need any special case in the melee code.
    [TestMethod]
    public void Melee_StunnedOrBoundMobDoesNotAttack()
    {
        foreach (var kind in new[] { MobStatusKind.Stun, MobStatusKind.Bind })
        {
            using var startAssets = new TempAssets();
            startAssets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
            startAssets.AddMeleeMob(100000, 1000, touch: 12345, attackAfter: 300, attackMs: 500, ltX: -200, ltY: -100, rbX: 0, rbY: 0);
            var startWorld = new MobWorld(startAssets.Dir);
            startWorld.EnterMap(7);
            var startMob = startWorld.Lives.Single();
            startMob.Speed = 0;
            startMob.Statuses.Add(kind, 1234, 2000);
            for (int i = 0; i < 5; i++)
            {
                var ev = startWorld.Tick(100, Solo(350));
                Assert.AreEqual(0, ev.Hurts.Count, $"{kind} start tick {i}: no blow");
                Assert.AreEqual(0, startWorld.Events.Take<MobActionEvent>().Count, $"{kind} start tick {i}: no attack");
            }

            using var assets = new TempAssets();
            assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
            assets.AddMeleeMob(100000, 1000, touch: 12345, attackAfter: 300, attackMs: 500, ltX: -200, ltY: -100, rbX: 0, rbY: 0);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            var mob = world.Lives.Single();
            mob.Speed = 0;

            world.Tick(100, Solo(350)); // attack starts first
            Assert.AreEqual(1, world.Events.Take<MobActionEvent>().Count);
            mob.Statuses.Add(kind, 1234, 2000);
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(0, world.Tick(100, Solo(350)).Hurts.Count, $"{kind} tick {i}: no blow");
            Assert.IsFalse(mob.Acting, $"{kind} cancels the action");
            Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count, $"{kind}: no new attack while immobilized");
        }
    }

    // The WZ lt/rb range is mirrored when the mob faces right: the same
    // left-only box hits a player on either side, and 80 px is outside the
    // fallback touch box (the blow is not a contact hurt).
    [TestMethod]
    public void Melee_FacingRightMirrorsTheWzRange()
    {
        foreach (int side in new[] { -1, 1 })
        {
            using var assets = new TempAssets();
            assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
            assets.AddMeleeMob(100000, 1000, touch: 12345, attackAfter: 300, attackMs: 400, ltX: -100, ltY: -100, rbX: 0, rbY: 0);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            var mob = world.Lives.Single();
            mob.Speed = 0;
            world.Events.Take<MobActionEvent>();

            world.Tick(100, Solo(500 + side * 80));
            var actions = world.Events.Take<MobActionEvent>();
            Assert.AreEqual(1, actions.Count, $"side {side}: attack starts");
            Assert.AreEqual(side, actions[0].Facing, $"side {side}: facing follows the player");
            bool hit = false;
            for (int i = 0; i < 6 && !hit; i++)
                hit = world.Tick(100, Solo(500 + side * 80)).Hurts.Any(h => h.Uid == mob.Uid);
            Assert.IsTrue(hit, $"side {side}: mirrored WZ range hits");
        }
    }

    // The attack box is the WZ lt/rb, not the contact box: a player inside the
    // touch box but outside lt/rb gets the contact hurt only, never attack1.
    [TestMethod]
    public void Melee_WzRangeIsNotTheTouchBox_AndTouchStays()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddMeleeMob(100000, 1000, touch: 5, attackAfter: 300, attackMs: 400, ltX: -250, ltY: -100, rbX: -150, rbY: 0);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        mob.Speed = 0;

        var first = world.Tick(100, Solo(460)); // 40 px left: inside touch, outside the WZ range (250..350 from x=500)
        Assert.AreEqual(1, first.Hurts.Count, "contact hurt still lands");
        Assert.AreEqual(5, first.Hurts[0].Damage);
        Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count, "no attack from the touch box");
        for (int i = 0; i < 10; i++)
        {
            world.Tick(100, Solo(460));
            Assert.AreEqual(0, world.Events.Take<MobActionEvent>().Count, $"no attack (tick {i})");
        }
    }

    // Two normal-mob blows in the same frame: the passive hurt guard applies the
    // first and blocks the second, as the client's ApplyHurt does for every Hurt.
    [TestMethod]
    public void Melee_TwoBlowsSameTick_PassiveGuardBlocksTheSecond()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":400,"Cy":100},{"MobId":100000,"X":500,"Cy":100}]""", Flat);
        assets.AddMeleeMob(100000, 100000, touch: 1000, attackAfter: 300, attackMs: 400, ltX: -200, ltY: -100, rbX: 200, rbY: 0);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mobs = world.Lives.ToList();
        foreach (var m in mobs) m.Speed = 0;
        world.Events.Take<MobActionEvent>();

        world.Tick(100, Solo(450));
        Assert.AreEqual(2, world.Events.Take<MobActionEvent>().Count, "both start attack1");
        List<MobWorld.Hurt> hits = new();
        for (int i = 0; i < 6 && hits.Count == 0; i++)
            hits = world.Tick(100, Solo(450)).Hurts.ToList();
        Assert.AreEqual(2, hits.Count, "both blows land in the same tick");

        var chara = new CharaSlot { Hp = 100000 };
        var guard = new HurtGuard();
        long first = guard.Apply(chara, hits[0].Damage);
        long second = guard.Apply(chara, hits[1].Damage);
        Assert.AreEqual(1000L, first);
        Assert.AreEqual(0L, second, "the passive invincible window blocks the second blow");
        Assert.AreEqual(99000L, chara.Hp);
    }

    // 450001010 has 8641000. The real map's first 8641000 attacks a player in
    // its WZ range and lands PADamage; it does not blow again within one second.
    [TestMethod]
    public void Melee_RealMap450001010_8641000HitsInRange()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"));
        world.EnterMap(450001010);
        var mob = world.Lives.First(m => m.Map == 450001010 && m.MobId == 8641000);
        Isolate(world, mob);
        var players = new List<(int id, int map, float x, float y)> { (1, 450001010, mob.X - 150, mob.Y) };

        world.Events.Take<MobActionEvent>();
        var first = world.Tick(100, players);
        var actions = world.Events.Take<MobActionEvent>().Where(a => a.Uid == mob.Uid).ToList();
        Assert.AreEqual(1, actions.Count, "8641000 starts attack1");
        Assert.AreEqual("attack1", actions[0].Action);
        Assert.AreEqual(-1, actions[0].Facing, "faces the player on the left");
        Assert.AreEqual(0, first.Hurts.Count, "no blow before attackAfter");

        MobWorld.Hurt? hit = null;
        int ticks = 0;
        for (; ticks < 12 && hit == null; ticks++)
        {
            var ev = world.Tick(100, players);
            hit = ev.Hurts.FirstOrDefault(h => h.Uid == mob.Uid);
        }
        Assert.IsNotNull(hit, "8641000 blows at 840 ms");
        Assert.AreEqual(1, hit.Victim);
        Assert.AreEqual(mob.Touch, hit.Damage, "attackRatio 100 is PADamage");
        Assert.IsTrue(ticks is >= 8 and <= 10, $"blow landed {ticks} ticks after the start");

        for (int i = 0; i < 10; i++)
            Assert.IsFalse(world.Tick(100, players).Hurts.Any(h => h.Uid == mob.Uid), "no second blow within 1 s");
    }

    // The same real-map 8641000 misses a player who leaves its WZ range before
    // attackAfter, because the player's current box is judged at that moment.
    [TestMethod]
    public void Melee_RealMap450001010_8641000MissesMovedPlayer()
    {
        var world = new MobWorld(Path.Combine(Root, "assets"));
        world.EnterMap(450001010);
        var mob = world.Lives.First(m => m.Map == 450001010 && m.MobId == 8641000);
        Isolate(world, mob);
        var players = new List<(int id, int map, float x, float y)> { (1, 450001010, mob.X - 150, mob.Y) };

        world.Events.Take<MobActionEvent>();
        world.Tick(100, players);
        Assert.AreEqual(1, world.Events.Take<MobActionEvent>().Count(a => a.Uid == mob.Uid), "attack starts");
        for (int i = 0; i < 7; i++)
            Assert.AreEqual(0, world.Tick(100, players).Hurts.Count, $"before attackAfter (tick {i})");
        players[0] = (1, 450001010, mob.X - 700, mob.Y); // far outside the 300 px range
        for (int i = 0; i < 20; i++)
            Assert.IsFalse(world.Tick(100, players).Hurts.Any(h => h.Uid == mob.Uid), $"moved player must not be hit (tick {i})");
    }

    private static void Isolate(MobWorld world, Mob keep)
    {
        foreach (var m in world.Lives.Where(m => m.Uid != keep.Uid).ToList())
        {
            m.Rooted = true; // stay put, off the map
            m.Harmless = true;
            m.X = 100000;
            m.HomeX = 100000;
            m.Speed = 0;
        }
        keep.Speed = 0; // the WZ range alone decides; no walk, no touch
    }

    // 8641007 dies into exactly one 8641008 at the death spot. The child has no
    // grave and no spawn point; the parent still respawns at home after 2 s.
    // Killing the child gives its EXP once and its own drops once, and it never
    // makes another child.
    [TestMethod]
    public void Revive_8641007DiesIntoOne8641008_NoGraveOrSpawnCountDouble()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":8641007,"X":300,"Cy":100}]""", Flat);
        assets.AddMeleeMob(8641007, 1, touch: 100, attackAfter: 300, attackMs: 400, exp: 118598, revive: 8641008);
        assets.AddMob(8641008, 1, exp: 121453, touch: 100, bodyAttack: true);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var parent = world.Lives.Single();
        parent.X = 200; // the death spot is not the spawn point, so the respawn is apart

        var parentHit = world.Strike(7, 160, 100, true, new Random(0), Progression.Beginner, attacker: 1).Single();
        Assert.AreEqual(0, parentHit.HpLeft);
        Assert.AreEqual(118598L, parentHit.Exp, "parent EXP once");
        Assert.IsTrue(world.TakeDrops().Count >= 1, "parent drops once");
        Assert.AreEqual(0, world.TakeDrops().Count);

        var afterDeath = world.MobsOn(7);
        Assert.AreEqual(1, afterDeath.Count, "one child");
        Assert.AreEqual(8641008, afterDeath[0].Mob);
        Assert.AreEqual(200f, afterDeath[0].X, "the child is at the death spot");
        Assert.AreEqual(1, afterDeath[0].Uid - parent.Uid, "the child is the next mob uid");
        var child = world.Lives.Single(m => m.Uid == afterDeath[0].Uid);
        child.Speed = 0; // no wander before the child is struck

        var spawns = world.Tick(100, Solo(900)).Spawns;
        Assert.AreEqual(1, spawns.Count, "one child Spawn this tick");
        Assert.AreEqual(8641008, spawns[0].Mob);

        var respawns = world.Tick(1900, Solo(900)).Spawns; // 2000 ms after the parent's death
        Assert.AreEqual(1, respawns.Count, "parent respawns once");
        Assert.AreEqual(8641007, respawns[0].Mob);
        Assert.AreEqual(300f, respawns[0].X, "parent's home spawn point, not the death spot");
        Assert.AreEqual(2, world.MobsOn(7).Count, "one parent + one child, no extra child");
        Assert.AreEqual(1, world.MobsOn(7).Count(s => s.Mob == 8641008));

        Assert.AreEqual(200f, world.MobsOn(7).First(s => s.Mob == 8641008).X, "the child did not wander");
        var childHit = world.Strike(7, 160, 100, true, new Random(0), Progression.Beginner, attacker: 1).Single();
        Assert.AreEqual(child.Uid, childHit.Uid);
        Assert.AreEqual(0, childHit.HpLeft);
        Assert.AreEqual(121453L, childHit.Exp, "child EXP 121,453 once");
        Assert.IsTrue(world.TakeDrops().Count >= 1, "child drops once");
        Assert.AreEqual(0, world.TakeDrops().Count);

        Assert.AreEqual(1, world.MobsOn(7).Count, "the child leaves no corpse and no respawn");
        Assert.AreEqual(8641007, world.MobsOn(7)[0].Mob);
        Assert.AreEqual(0, world.Tick(100, Solo(900)).Spawns.Count, "no child Spawn after its death");
        Assert.AreEqual(1, world.MobsOn(7).Count, "no extra 8641008");
    }
}
