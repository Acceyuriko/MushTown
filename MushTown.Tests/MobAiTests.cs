using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class MobAiTests
{
    private const string Flat = """[{"X1":0,"Y1":100,"X2":200,"Y2":100,"Layer":0}]""";

    private static List<(int id, int map, float x, float y)> Solo(float x) =>
        new() { (1, 7, x, 100) };

    // These old movement tests pin the wander state to the constant-speed,
    // instant-start body they were written for, so they keep testing walk/edge/touch.
    private static void PinWander(MobWorld world)
    {
        var m = world.Lives.First();
        m.StartWaitMs = 0;
        m.PauseMs = 0;
        m.TurnMs = int.MaxValue;
        m.SpeedPct = 1f;
        m.FacingRight = false;
    }

    private static MapData FlatMap()
    {
        var map = new MapData { Info = new MapInfo { VrLeft = -1000, VrRight = 1000 } };
        map.Footholds.Add(new FootholdItem { X1 = -500, Y1 = 100, X2 = 500, Y2 = 100 });
        return map;
    }

    // T-20261224104736, T-20261224201227: a mob with a WZ box hurts a player whose hit box (29 x 50 over his feet; prone 56 x 25) meets it; facing right mirrors the box.
    [TestMethod]
    public void Touch_WzBox_ThePlayersBoxMeetsIt_MirroredFacingRight()
    {
        var mob = new Mob { X = 500, Y = 100, Boss = true, TouchBox = new MobTouchBox(-20, -100, 70, -30) };
        bool Hits(float px, float py)
        {
            mob.TouchMs = 0;
            return mob.TryTouch(px, py);
        }

        Assert.IsTrue(Hits(466, 100) && Hits(584, 100), "his box's edge on the mob's");
        Assert.IsFalse(Hits(465, 100) || Hits(585, 100), "past them");
        Assert.IsTrue(Hits(500, 120), "his head just reaches the box's bottom");
        Assert.IsFalse(Hits(500, 121));
        Assert.IsTrue(Hits(500, 0), "his feet on the box's top");
        Assert.IsFalse(Hits(500, -1));

        mob.TouchMs = 0;
        Assert.IsTrue(mob.TryTouch(452, 90, prone: true), "lying down he is 56 wide");
        mob.TouchMs = 0;
        Assert.IsFalse(mob.TryTouch(451, 90, prone: true));
        mob.TouchMs = 0;
        Assert.IsTrue(mob.TryTouch(500, 95, prone: true), "and 25 high");
        mob.TouchMs = 0;
        Assert.IsFalse(mob.TryTouch(500, 96, prone: true));

        mob.FacingRight = true;
        Assert.IsTrue(Hits(416, 100) && Hits(534, 100), "mirrored");
        Assert.IsFalse(Hits(415, 100) || Hits(535, 100));

        mob.TouchBox = new MobTouchBox(-72, -200, 79, -81); // a flyer whose box ends high over its feet (8800115)
        Assert.IsFalse(Hits(500, 100), "not the player standing on the same floor");
    }

    [TestMethod]
    public void SlowMob_16msStep_TurnsAtRightEdgeWithoutWalkingPast()
    {
        var map = new MapData { Info = new MapInfo { VrLeft = -100, VrRight = 500 } };
        map.Footholds.Add(new FootholdItem { X1 = 0, Y1 = 100, X2 = 100, Y2 = 100 });
        var mob = new Mob
        {
            Map = 1,
            X = 99.7f,
            Y = 100f,
            Speed = 40, // 0.64 px per 16ms tick
            SpeedPct = 1f,
            FacingRight = true,
            StartWaitMs = 0,
            PauseMs = 0,
            TurnMs = int.MaxValue,
        };
        mob.Step(16, map, new());
        Assert.IsFalse(mob.FacingRight, "slow mob stepping past right edge at 16ms must turn around");
        Assert.IsTrue(mob.X <= 100f, $"mob must stay on foothold edge <= 100, got {mob.X}");
    }

    // Two worlds with the same uids give the same wander: the same seed, delay,
    // speed scale and decisions, tick after tick.
    [TestMethod]
    public void Wander_SeededByUid_TwoWorldsMoveAlike()
    {
        using var assetsA = new TempAssets();
        using var assetsB = new TempAssets();
        foreach (var assets in new[] { assetsA, assetsB })
        {
            assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
            assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        }
        var a = new MobWorld(assetsA.Dir);
        var b = new MobWorld(assetsB.Dir);
        a.EnterMap(7);
        b.EnterMap(7);

        int seen = 0;
        for (int t = 0; t < 120; t++)
        {
            var ea = a.Tick(100, Solo(900));
            var eb = b.Tick(100, Solo(900));
            CollectionAssert.AreEqual(ea.Moves, eb.Moves, $"moves of tick {t}");
            seen += ea.Moves.Count;
        }
        Assert.IsTrue(seen > 0);
    }

    // The same uid seeds the same state; different uids give both initial facings.
    [TestMethod]
    public void SeedWander_SameUidSameState_DifferentUidsVary()
    {
        var a = new Mob();
        a.SeedWander(7);
        var b = new Mob();
        b.SeedWander(7);
        Assert.AreEqual(a.StartWaitMs, b.StartWaitMs);
        Assert.AreEqual(a.SpeedPct, b.SpeedPct);
        Assert.AreEqual(a.TurnMs, b.TurnMs);
        Assert.AreEqual(a.FacingRight, b.FacingRight);

        bool left = false, right = false;
        for (int uid = 1; uid <= 20; uid++)
        {
            var m = new Mob();
            m.SeedWander(uid);
            left |= !m.FacingRight;
            right |= m.FacingRight;
        }
        Assert.IsTrue(left);
        Assert.IsTrue(right);
    }

    // The spawn delay holds the body, then the walk starts.
    [TestMethod]
    public void Wander_StartDelayHoldsThenWalks()
    {
        var mob = new Mob { Map = 7, X = 0, Y = 100, FacingRight = true, Speed = 140, StartWaitMs = 1000, TurnMs = int.MaxValue };
        mob.Step(400, FlatMap(), Solo(900));
        Assert.AreEqual(0f, mob.X);
        Assert.AreEqual(600, mob.StartWaitMs);
        mob.Step(600, FlatMap(), Solo(900));
        Assert.AreEqual(0f, mob.X); // the tick that spends the last delay still does not walk
        mob.Step(100, FlatMap(), Solo(900));
        Assert.AreEqual(14f, mob.X, 0.01f);
    }

    // The speed scale is fixed per mob and multiplies the walk.
    [TestMethod]
    public void Wander_SpeedScaleMultipliesTheWalk()
    {
        var slow = new Mob { Map = 7, X = 0, Y = 100, FacingRight = true, Speed = 140, SpeedPct = 0.5f, TurnMs = int.MaxValue };
        slow.Step(1000, FlatMap(), Solo(900));
        Assert.AreEqual(70f, slow.X, 0.01f);
        var fast = new Mob { Map = 7, X = 0, Y = 100, FacingRight = true, Speed = 140, SpeedPct = 1f, TurnMs = int.MaxValue };
        fast.Step(1000, FlatMap(), Solo(900));
        Assert.AreEqual(140f, fast.X, 0.01f);
    }

    // A due wander decision either starts a pause (seed 1 rolls under the
    // chance) or turns right away (seed 0 rolls over it); neither walks that tick.
    [TestMethod]
    public void Wander_DecisionPausesOrTurns()
    {
        var pausing = new Mob { Map = 7, X = 0, Y = 100, FacingRight = false, Speed = 140, TurnMs = 50, Rng = new Random(1) };
        pausing.Step(100, FlatMap(), Solo(900));
        Assert.AreEqual(0f, pausing.X);
        Assert.IsTrue(pausing.PauseMs is >= 500 and <= 2500);
        Assert.IsFalse(pausing.FacingRight);

        var turning = new Mob { Map = 7, X = 0, Y = 100, FacingRight = false, Speed = 140, TurnMs = 50, Rng = new Random(0) };
        turning.Step(100, FlatMap(), Solo(900));
        Assert.AreEqual(0f, turning.X);
        Assert.AreEqual(0, turning.PauseMs);
        Assert.IsTrue(turning.FacingRight);
        Assert.IsTrue(turning.TurnMs is >= 1500 and < 4000);
    }

    // A pause keeps the feet still; when it ends the mob turns and spaces the next decision.
    [TestMethod]
    public void Wander_PauseHoldsTheFeetThenTurns()
    {
        var mob = new Mob { Map = 7, X = 0, Y = 100, FacingRight = false, Speed = 140, PauseMs = 800, TurnMs = int.MaxValue };
        mob.Step(300, FlatMap(), Solo(900));
        Assert.AreEqual(0f, mob.X);
        Assert.AreEqual(500, mob.PauseMs);
        mob.Step(300, FlatMap(), Solo(900));
        Assert.AreEqual(0f, mob.X);
        Assert.AreEqual(200, mob.PauseMs);
        mob.Step(300, FlatMap(), Solo(900));
        Assert.AreEqual(0f, mob.X);
        Assert.AreEqual(0, mob.PauseMs);
        Assert.IsTrue(mob.FacingRight);
        Assert.IsTrue(mob.TurnMs is >= 1500 and < 4000);
        mob.Step(100, FlatMap(), Solo(900));
        Assert.AreEqual(14f, mob.X, 0.01f); // now walks the other way
    }

    // A player in range overrides a spawn delay and a pause: no idle, no turn, walk straight at him.
    [TestMethod]
    public void Wander_ChaseIgnoresDelayPauseAndOwnTurning()
    {
        var mob = new Mob { Map = 7, X = 0, Y = 100, FacingRight = false, Speed = 140, Aggro = 200, StartWaitMs = 5000, PauseMs = 5000, TurnMs = 0 };
        mob.Step(100, FlatMap(), Solo(100));
        Assert.AreEqual(14f, mob.X, 0.01f);
        Assert.IsTrue(mob.FacingRight);
        Assert.AreEqual(0, mob.StartWaitMs);
        Assert.AreEqual(0, mob.PauseMs);
    }

    // Where a chasing mob reversed, over `ticks` steps of 100 ms against a player standing at (px, 100): the place, and the touches it landed on the way.
    private static (List<(float X, float Y)> Turns, int Hurts) Chase(Mob mob, float px, int ticks)
    {
        var turns = new List<(float X, float Y)>();
        int hurts = 0;
        float way = 0;
        for (int i = 0; i < ticks; i++)
        {
            var was = (mob.X, mob.Y);
            mob.Step(100, FlatMap(), Solo(px));
            if (mob.TryTouch(px, 100)) hurts++;
            float moved = Math.Sign(mob.X - was.X);
            if (moved == 0) continue;
            Assert.AreEqual(moved > 0, mob.FacingRight, $"tick {i}: it faces the way it goes");
            if (way != 0 && moved != way) turns.Add(was);
            way = moved;
        }
        return (turns, hurts);
    }

    // T-20261224152013: a walker goes past its player until its touch box is just clear of him (the box's back end plus up to 40 px), comes straight back, and so on.
    [TestMethod]
    public void Chase_WalkerGoesPastThePlayerUntilClearAndBack()
    {
        var mob = new Mob { Map = 7, X = -200, Y = 100, Speed = 140, Aggro = 1000, TouchBox = new MobTouchBox(-20, -50, 30, 0) };
        float last = mob.X;
        int still = 0;
        for (int i = 0; i < 10; i++, last = mob.X)
        {
            mob.Step(100, FlatMap(), Solo(0));
            if (mob.X == last) still++;
        }
        var (turns, hurts) = Chase(mob, 0, 200);

        Assert.AreEqual(0, still);
        Assert.IsTrue(turns.Count >= 15, $"{turns.Count} passes in 20 s");
        Assert.IsTrue(turns.All(t => Math.Abs(t.X) is > 44.5f and <= 84.5f), $"just clear of him: {string.Join(' ', turns.Select(t => t.X))}");
        Assert.IsTrue(turns.Zip(turns.Skip(1)).All(p => p.First.X * p.Second.X < 0), "on his other side each time");
        Assert.IsTrue(turns.Select(t => t.X).Distinct().Count() >= 8, "not the same place each time");
        Assert.IsTrue(hurts >= 10, $"{hurts} touches in 20 s");

        float from = mob.X;
        mob.Step(100, FlatMap(), Solo(400)); // he got away: after him at once
        Assert.AreEqual(from + 14f, mob.X, 0.01f);
    }

    // Mobs that set out together from one place each draw how far past him they go: they do not run as one.
    [TestMethod]
    public void Chase_MobsSetOutTogetherTurnAtTheirOwnPlaces()
    {
        var first = new List<float>();
        for (int uid = 1; uid <= 10; uid++)
        {
            var mob = new Mob { Map = 7, X = -200, Y = 100, Speed = 140, Aggro = 1000 };
            mob.SeedWander(uid);
            first.Add(Chase(mob, 0, 60).Turns[0].X);
        }
        Assert.IsTrue(first.All(x => x is > 49.5f and <= 89.5f), $"past him: {string.Join(' ', first)}"); // no WZ box: 35 either way, and half his box
        Assert.IsTrue(first.Distinct().Count() >= 6, $"their own places: {string.Join(' ', first)}");
    }

    // A ledge before the far side: it turns there, goes back past him as far as ever, and comes again. With him out past the ledge it paces at the end.
    [TestMethod]
    public void Chase_WalkerTurnsAtALedge()
    {
        foreach (float px in new[] { 500f, 600f }) // the floor ends at 500
        {
            var mob = new Mob { Map = 7, X = 400, Y = 100, Speed = 140, Aggro = 1000 };
            var turns = Chase(mob, px, 200).Turns;

            Assert.IsTrue(mob.Y == 100 && turns.All(t => t.X <= 500), "never past the floor's end");
            Assert.IsTrue(turns.Count is >= 10 and <= 50, $"him at {px}: {turns.Count} turns in 20 s");
            var left = turns.Where((_, i) => i % 2 == 1).Select(t => t.X).ToList();
            Assert.IsTrue(turns.Where((_, i) => i % 2 == 0).All(t => t.X == 500), $"at the ledge: {string.Join(' ', turns.Select(t => t.X))}");
            Assert.IsTrue(left.All(x => x is >= 410 and <= 451), $"a pass back: {string.Join(' ', left)}");
        }
    }

    // A flyer passes at a height where its box reaches him: one whose box ends high over its feet goes below his (8800115's box), the others stay at or above them.
    [TestMethod]
    public void Chase_FlyerPassesAtAHeightItsBoxReachesHim()
    {
        foreach (var (box, lowest, highest) in new[]
        {
            (new MobTouchBox(-72, -252, 79, -81), 31f, 31f), // box bottom 81 over its feet, his head 50 over his: 31 below
            (new MobTouchBox(-83, -209, 86, -32), -18f, 0f),
        })
        {
            var mob = new Mob { Map = 7, X = -300, Y = -100, Speed = 140, Aggro = 1000, Flies = true, TouchBox = box };
            var (turns, hurts) = Chase(mob, 0, 300);

            Assert.IsTrue(turns.All(t => t.Y - 100 >= lowest - 0.01f && t.Y - 100 <= highest + 0.01f), $"{string.Join(' ', turns.Select(t => t.Y - 100))}");
            Assert.IsTrue(turns.All(t => Math.Abs(t.X) > box.Right), "clear of him at each turn");
            Assert.IsTrue(hurts >= 10, $"{hurts} touches in 30 s");
        }
    }

    // T-20261224201227: lying down he is only 25 high and 56 wide: the chase aims at that box. A flyer whose box ends high over its feet (8800115) comes lower
    // and reaches him, and a walker goes as far past him as that box needs.
    [TestMethod]
    public void Chase_MobsReachAProneHim()
    {
        var flyer = new Mob { Map = 7, X = -300, Y = -100, Speed = 140, Aggro = 1000, Flies = true, TouchBox = new MobTouchBox(-72, -252, 79, -81) };
        var walker = new Mob { Map = 7, X = -200, Y = 100, Speed = 140, Aggro = 1000, TouchBox = new MobTouchBox(-20, -50, 30, 0) };
        int hurts = 0;
        float far = 0;
        for (int i = 0; i < 300; i++)
        {
            flyer.Step(100, FlatMap(), Solo(0), _ => true);
            walker.Step(100, FlatMap(), Solo(0), _ => true);
            if (flyer.TryTouch(0, 100, prone: true)) hurts++;
            if (i > 100) far = Math.Max(far, Math.Abs(walker.X));
        }
        Assert.IsTrue(hurts >= 10, $"{hurts} touches in 30 s");
        Assert.IsTrue(far is > 84.5f and <= 98, $"past a box of 28 each way: {far}"); // 30 + 28 + up to 40
    }

    // Wander: no player in aggro range, so the mob paces left at 40px/s and
    // turns at the platform edge (last good feet, facing flipped).
    [TestMethod]
    public void Tick_WanderWalksAndTurnsAtEdge()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        PinWander(world);

        var m1 = world.Tick(1000, Solo(900)).Moves;
        Assert.AreEqual(1, m1.Count);
        Assert.AreEqual(60f, m1[0].X);
        Assert.AreEqual(100f, m1[0].Y);
        Assert.IsFalse(m1[0].FacingRight);
        world.Tick(1000, Solo(900));
        var m3 = world.Tick(1000, Solo(900)).Moves;
        Assert.AreEqual(0f, m3[0].X); // ran out of platform: turned here
        Assert.IsTrue(m3[0].FacingRight);
    }

    // Chase: a player inside aggro range pulls the mob (facing flips to it).
    // The player stands past touch range, so no hurt lands.
    [TestMethod]
    public void Tick_ChaseMovesTowardPlayer()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        PinWander(world);

        var ev = world.Tick(1000, Solo(200));
        Assert.AreEqual(140f, ev.Moves[0].X);
        Assert.IsTrue(ev.Moves[0].FacingRight);
        Assert.AreEqual(0, ev.Hurts.Count);
    }

    // Touch: contact hurts once, then the 1s cooldown blocks, then it lands
    // again (the mob has walked up to the player and stays on him).
    [TestMethod]
    public void Tick_TouchHurtsOncePerCooldown()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        var first = world.Tick(100, Solo(110)).Hurts;
        Assert.AreEqual(1, first.Count);
        Assert.AreEqual(1, first[0].Victim);
        Assert.AreEqual(100000, first[0].Mob);
        Assert.AreEqual(5, first[0].Damage);
        Assert.AreEqual(0, world.Tick(100, Solo(110)).Hurts.Count); // cooling
        Assert.AreEqual(0, world.Tick(500, Solo(110)).Hurts.Count); // still cooling
        Assert.AreEqual(1, world.Tick(500, Solo(110)).Hurts.Count); // cooldown spent
    }

    // Empty maps sleep: the mob still walks, but no moves go out (nobody watches).
    [TestMethod]
    public void Tick_EmptyMapSendsNoMoves()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        PinWander(world);

        var ev = world.Tick(1000, new List<(int id, int map, float x, float y)>());
        Assert.AreEqual(0, ev.Moves.Count);
        Assert.AreEqual(60f, world.MobsOn(7)[0].X); // still walked
    }

    // A mob that stands off the edge (no ground anywhere under x=250): it falls straight down, and the void
    // pops it back home.
    [TestMethod]
    public void Tick_MobOffTheEdgeFallsThenVoidPopsHome()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":250,"Cy":100}]""", Flat);
        assets.AddMob(100000, 100000);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        world.Tick(100, new List<(int id, int map, float x, float y)>());
        Assert.AreEqual(250f, world.MobsOn(7)[0].X);
        Assert.AreEqual(170f, world.MobsOn(7)[0].Y); // 700px/s for 100ms
        world.Tick(20000, new List<(int id, int map, float x, float y)>());
        Assert.AreEqual(250f, world.MobsOn(7)[0].X); // void pop: back home
        Assert.AreEqual(100f, world.MobsOn(7)[0].Y);
    }

    // A kill plants a grave and mesos (600-1800 at the default rates). The grave re-plants a
    // fresh body at home after 2 s, under a new uid.
    [TestMethod]
    public void Kill_DropsMesosAndRespawnsAfter2s()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        var hits = world.Strike(7, 60, 100, true, new Random(0), Progression.Beginner);
        Assert.AreEqual(0, hits[0].HpLeft);
        var fresh = world.TakeDrops();
        Assert.IsTrue(fresh.Count >= 1);
        Assert.AreEqual(DropKind.Mesos, fresh[0].Kind);
        Assert.IsTrue(fresh[0].Amount is >= 600 and <= 1_800);
        Assert.AreEqual(1, fresh[0].Count);
        Assert.AreEqual(7, fresh[0].Map);
        Assert.AreEqual(0, world.TakeDrops().Count); // drained: second take is empty
        Assert.AreEqual(0, world.MobsOn(7).Count);
        Assert.AreEqual(0, world.Tick(1999, Solo(900)).Spawns.Count);
        Assert.AreEqual(0, world.MobsOn(7).Count);
        var spawns = world.Tick(1, Solo(900)).Spawns;
        Assert.AreEqual(1, spawns.Count);
        Assert.AreEqual(2, spawns[0].Uid); // the kill was uid 1
        Assert.AreEqual(100f, spawns[0].X);
        Assert.AreEqual(100f, spawns[0].Y);
        Assert.AreEqual(1, spawns[0].Hp);
    }

    // --final-ratio x is one more final damage factor: with the same dice, x = 2 gives exactly the hit with +100% extra final damage, and x = 1 (default) changes nothing.
    [TestMethod]
    public void FinalRatio_MultipliesTheFinalDamage()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1_000_000);
        var plain = new MobWorld(assets.Dir);
        plain.EnterMap(7);
        var tuned = new MobWorld(assets.Dir);
        tuned.EnterMap(7);
        tuned.FinalRatio = 2;
        var dice = new Random(5);
        double roll = dice.NextDouble(), crit = dice.NextDouble();
        long plainHit = plain.Strike(7, 60, 100, true, new Random(5), Progression.Beginner)[0].Damage;
        long tunedHit = tuned.Strike(7, 60, 100, true, new Random(5), Progression.Beginner)[0].Damage;
        Assert.AreEqual(Damage.CalcResult(roll, crit, 0, Progression.Beginner, 0).TotalDamage, plainHit);
        Assert.AreEqual(Damage.CalcResult(roll, crit, 0, Progression.Beginner, 0, extraFinalPct: 100).TotalDamage, tunedHit);
    }

    // --final-ratio on the host server: the constructor passes it to the MobWorld that judges every hit.
    [TestMethod]
    public void GameServer_FinalRatioReachesItsMobWorld()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0, finalRatio: 2);
        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(server)!;
        Assert.AreEqual(2, mobs.FinalRatio);
    }

    // Boss kill: a fat purse (9000-18000 mesos) and a 5-min grave. Its three 100% items each pay ten times at the default 10x
    // drop rate (the 2026-12-19 drop rule: 2 reds, 1 blue and the mop per pay).
    [TestMethod]
    public void Boss_KillDropsPurseAndRespawnsAfter5Min()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":9990101,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(9990101, 1, boss: true);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        var hits = world.Strike(7, 60, 100, true, new Random(0), Progression.Beginner);
        Assert.AreEqual(0, hits[0].HpLeft);
        var fresh = world.TakeDrops();
        Assert.AreEqual(31, fresh.Count);
        Assert.AreEqual(DropKind.Mesos, fresh[0].Kind);
        Assert.IsTrue(fresh[0].Amount is >= 9_000 and <= 18_000);
        Assert.AreEqual(DropKind.Item, fresh[1].Kind);
        Assert.AreEqual(ItemData.RedPotion, fresh[1].Id);
        Assert.AreEqual(2, fresh[1].Count);
        Assert.AreEqual(10, fresh.Count(d => d.Kind == DropKind.Item && d.Id == ItemData.RedPotion && d.Count == 2));
        Assert.AreEqual(10, fresh.Count(d => d.Kind == DropKind.Item && d.Id == ItemData.BluePotion && d.Count == 1));
        Assert.AreEqual(10, fresh.Count(d => d.Kind == DropKind.Item && d.Id == ItemData.Mop && d.Count == 1));
        Assert.AreEqual(0, world.Tick(299999, Solo(900)).Spawns.Count);
        var spawns = world.Tick(1, Solo(900)).Spawns;
        Assert.AreEqual(1, spawns.Count);
        Assert.AreEqual(9990101, spawns[0].Mob);
        Assert.AreEqual(100f, spawns[0].X);
    }

    // Boss touch reaches wide: the player stands at dx 55 (touch sees 51
    // after the pace step): the small box (35) misses but the boss box
    // (60) lands (both mobs pace the same flat, so only the box differs).
    [TestMethod]
    public void Boss_TouchReachesWide()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40);
        var normal = new MobWorld(assets.Dir);
        normal.EnterMap(7);
        Assert.AreEqual(0, normal.Tick(100, Solo(155)).Hurts.Count);

        using var assets2 = new TempAssets();
        assets2.AddMap(7, """[{"MobId":9990101,"X":100,"Cy":100}]""", Flat);
        assets2.AddMob(9990101, 40, boss: true);
        var boss = new MobWorld(assets2.Dir);
        boss.EnterMap(7);
        Assert.AreEqual(1, boss.Tick(100, Solo(155)).Hurts.Count);
    }

    // Orange rare: seed 0 pays the sergeant coat (the 5% roll; the
    // potion seeds pin their drops the same way).
    [TestMethod]
    public void Orange_KillMayDropSergeantCoat()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100004,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100004, 1);
        assets.AddDrops(100004, """[{"Item":2000000,"Chance":0.1,"Count":1},{"Item":2000003,"Chance":0.04,"Count":1},{"Item":1040039,"Chance":0.05,"Count":1}]""");
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        var hits = world.Strike(7, 60, 100, true, new Random(0), Progression.Beginner);
        Assert.AreEqual(0, hits[0].HpLeft);
        var coat = world.TakeDrops().Find(d => d.Kind == DropKind.Item && d.Id == ItemData.Sergeant);
        Assert.IsNotNull(coat);
        Assert.AreEqual(1, coat.Count);
    }

    // Same seed, wrong mob: the snail never pays the sergeant coat (the
    // drop is gated on mob 100004, not on luck).
    [TestMethod]
    public void Snail_KillNeverDropsSergeantCoat()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        var hits = world.Strike(7, 60, 100, true, new Random(4), Progression.Beginner);
        Assert.AreEqual(0, hits[0].HpLeft);
        Assert.IsNull(world.TakeDrops().Find(d => d.Kind == DropKind.Item && d.Id == ItemData.Sergeant));
    }

    // A spawned mob without a table fails loud at EnterMap (no silent mesos-only).
    [TestMethod]
    public void EnterMap_MissingDropTable_Throws()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        File.Delete(Path.Combine(Path.GetDirectoryName(assets.Dir)!, "drops", "100000.json"));
        var world = new MobWorld(assets.Dir);
        Assert.ThrowsException<FileNotFoundException>(() => world.EnterMap(7));
    }

    // R3: a drop table that fails to load must leave nothing half cached: once the file is back, the retry loads it, and a kill then rolls its drops (it used to fail with a missing table).
    [TestMethod]
    public void EnterMap_DropTableRestoredAfterAFailure_RetryWorks_AndAKillDrops()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        File.Delete(Path.Combine(Path.GetDirectoryName(assets.Dir)!, "drops", "100000.json"));
        var world = new MobWorld(assets.Dir);
        Assert.ThrowsException<FileNotFoundException>(() => world.EnterMap(7));
        assets.AddDrops(100000, "[]");
        world.EnterMap(7);
        Assert.AreEqual(0, world.Strike(7, 110, 100, true, new Random(0), Progression.Beginner)[0].HpLeft);
        Assert.IsTrue(world.TakeDrops().Count > 0); // the meso drop of the table
    }

    // A bad chance fails loud at EnterMap (rolls never see it).
    [TestMethod]
    public void EnterMap_BadDropChance_Throws()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        assets.AddDrops(100000, """[{"Item":2000000,"Chance":2,"Count":1}]""");
        var world = new MobWorld(assets.Dir);
        Assert.ThrowsException<InvalidDataException>(() => world.EnterMap(7));
    }

    // Pickup: the drop must exist, sit on the taker's map, and be near. Gone
    // means gone (the second grab misses), far and wrong-map miss too.
    [TestMethod]
    public void Pickup_ClaimsOnceAndValidatesReach()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100000,"X":150,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        world.Strike(7, 110, 100, true, new Random(0), Progression.Beginner);
        var fresh = world.TakeDrops();
        Assert.IsTrue(fresh.Count >= 2);
        var first = world.Pickup(fresh[0].Uid, 7, fresh[0].X, fresh[0].Y);
        Assert.IsNotNull(first);
        Assert.AreEqual(fresh[0].Uid, first!.Uid);
        Assert.IsNull(world.Pickup(fresh[0].Uid, 7, fresh[0].X, fresh[0].Y)); // already taken
        Assert.IsNull(world.Pickup(fresh[1].Uid, 7, fresh[1].X + 500, fresh[1].Y)); // too far
        Assert.IsNull(world.Pickup(fresh[1].Uid, 8, fresh[1].X, fresh[1].Y)); // wrong map
        Assert.IsNull(world.Pickup(fresh[1].Uid, 7, fresh[1].X + MobWorld.PickDx + 1, fresh[1].Y)); // one past: out
        Assert.IsNotNull(world.Pickup(fresh[1].Uid, 7, fresh[1].X + MobWorld.PickDx, fresh[1].Y + MobWorld.PickDy)); // box edge: in
        Assert.AreEqual(fresh.Count - 2, world.DropsOn(7).Count);
    }

    // Unclaimed drops fade after 60s (the take list clears client views).
    [TestMethod]
    public void Drop_ExpiresAfter60s()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        world.Strike(7, 60, 100, true, new Random(0), Progression.Beginner);
        int drops = world.TakeDrops().Count;
        Assert.AreEqual(0, world.Tick(59999, Solo(900)).Takes.Count);
        Assert.AreEqual(drops, world.Tick(1, Solo(900)).Takes.Count);
        Assert.AreEqual(0, world.DropsOn(7).Count);
    }

    // Potions drop sometimes (fixed seeds: the first red lands on seed 7,
    // the first blue on seed 4 — the test fails if the rolls ever drift).
    [TestMethod]
    public void Kill_DropsPotionsSometimes()
    {
        int red = -1, blue = -1;
        for (int seed = 0; seed < 60 && (red < 0 || blue < 0); seed++)
        {
            using var assets = new TempAssets();
            assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
            assets.AddMob(100000, 1);
            assets.AddDrops(100000, """[{"Item":2000000,"Chance":0.01,"Count":1},{"Item":2000003,"Chance":0.004,"Count":1}]"""); // 10% and 4% at the default Drop rate
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            world.Strike(7, 60, 100, true, new Random(seed), Progression.Beginner);
            foreach (var d in world.TakeDrops())
            {
                if (red < 0 && d.Kind == DropKind.Item && d.Id == ItemData.RedPotion) red = seed;
                if (blue < 0 && d.Kind == DropKind.Item && d.Id == ItemData.BluePotion) blue = seed;
            }
        }
        Assert.AreEqual(7, red);
        Assert.AreEqual(4, blue);
    }

    // VR walls turn the mob in place (no slide past, no teleport onto the
    // wall): the next tick walks away.
    [TestMethod]
    public void Tick_VrWallTurnsInPlace()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":10,"Cy":100}]""", Flat, 0, -1000, 1000, 1000);
        assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        PinWander(world);

        var hit = world.Tick(1000, Solo(900)).Moves;
        Assert.AreEqual(10f, hit[0].X); // clamped stride (10-40): stayed, turned
        Assert.IsTrue(hit[0].FacingRight);
        var away = world.Tick(1000, Solo(900)).Moves;
        Assert.AreEqual(50f, away[0].X);
    }

    // 16ms local ticks keep their fractions (60 x 0.64px = 38.4px): no freeze.
    [TestMethod]
    public void Tick_SmallStepsKeepFractions()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        PinWander(world);

        int moves = 0;
        for (int i = 0; i < 60; i++)
            moves += world.Tick(16, Solo(900)).Moves.Count;
        Assert.AreEqual(60, moves);
        Assert.AreEqual(61.6, world.MobsOn(7)[0].X, 0.01);
    }

    // A mob killed mid-fall leaves its loot on the ground below, not hanging.
    [TestMethod]
    public void Kill_MidFall_DropsLandOnGround()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":50}]""", Flat);
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        world.Tick(10, Solo(900)); // airborne: y 50 -> 57
        world.Strike(7, 60, 57, true, new Random(0), Progression.Beginner);
        var fresh = world.TakeDrops();
        Assert.IsTrue(fresh.Count >= 1);
        Assert.AreEqual(100f, fresh[0].Y);
    }

    // Drops never land past the VR walls (a kill at the edge clamps them in).
    [TestMethod]
    public void Kill_AtVrEdge_DropsClampInside()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":5,"Cy":100}]""", Flat, 0, -1000, 1000, 1000);
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        world.Strike(7, -40, 100, true, new Random(0), Progression.Beginner);
        var fresh = world.TakeDrops();
        Assert.IsTrue(fresh.Count >= 1);
        Assert.AreEqual(0f, fresh[0].X); // row shifted to the wall: the meso anchor clamps
        Assert.IsTrue(fresh.All(d => d.X >= 0));
    }

    // Over the void there is no ground: the drop keeps the kill height.
    [TestMethod]
    public void Kill_OverVoid_DropsKeepKillHeight()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""");
        assets.AddMob(100000, 1);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        world.Tick(10, Solo(900)); // no ground: y 100 -> 107
        world.Strike(7, 60, 107, true, new Random(0), Progression.Beginner);
        var fresh = world.TakeDrops();
        Assert.IsTrue(fresh.Count >= 1);
        Assert.AreEqual(107f, fresh[0].Y);
    }

    // A mob standing on a VR wall turns in place and then walks away (Walk would flip in place).
    [TestMethod]
    public void Tick_MobOnVrWall_TurnsThenWalksAway()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":0,"Cy":100}]""", Flat, 0, -1000, 1000, 1000);
        assets.AddMob(100000, 99999, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        PinWander(world);

        world.Tick(100, Solo(900)); // wall: turns in place
        Assert.AreEqual(0f, world.MobsOn(7)[0].X);
        world.Tick(100, Solo(900)); // walks away: no flip loop
        Assert.AreEqual(4f, world.MobsOn(7)[0].X);
    }

    // Two mobs on one player: one tick lands two hurts (the client drops the
    // extras after death; the world just reports every touch).
    [TestMethod]
    public void Tick_TwoMobsTwoHurts()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100000,"X":120,"Cy":100}]""", Flat);
        assets.AddMob(100000, 40, 0, 35, 5, 40, 200);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);

        var hurts = world.Tick(100, Solo(110)).Hurts;
        Assert.AreEqual(2, hurts.Count);
        Assert.AreEqual(1, hurts[0].Victim);
        Assert.AreEqual(1, hurts[1].Victim);
        Assert.AreNotEqual(hurts[0].Uid, hurts[1].Uid);
    }

    // Bad AI stats fail loud at load (zero speed, negative touch/aggro).
    [TestMethod]
    public void EnterMap_BadAiStats_Throws()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
        foreach ((int touch, int speed, int aggro) in new[] { (5, 0, 200), (-1, 40, 200), (5, 40, -1) })
        {
            assets.AddMob(100000, 40, 0, 35, touch, speed, aggro);
            Assert.ThrowsException<InvalidDataException>(() => new MobWorld(assets.Dir).EnterMap(7));
        }
    }

    // ApplyHurt only takes HP (DEF and the damage-taken zone are already in the number): HP floors at 0.
    // Returns the damage dealt (the client shows it; Hp 0 means dead).
    [TestMethod]
    public void ApplyHurt_TakesHpAndFloorsAtZero()
    {
        var chara = new CharaSlot { Hp = 50 };
        Assert.AreEqual(10, Progression.ApplyHurt(chara, 10));
        Assert.AreEqual(40, chara.Hp);
        chara.Hp = 3;
        Assert.AreEqual(100, Progression.ApplyHurt(chara, 100));
        Assert.AreEqual(0, chara.Hp);
    }

    // WZ info/bodyAttack: only a mob with it hurts by touching.
    [TestMethod]
    public void Tick_WithoutBodyAttack_ATouchHurtsNobody()
    {
        foreach (bool bodyAttack in new[] { false, true })
        {
            using var assets = new TempAssets();
            assets.AddMap(7, """[{"MobId":100000,"X":100,"Cy":100}]""", Flat);
            assets.AddMob(100000, 40, aggro: 0, bodyAttack: bodyAttack);
            var world = new MobWorld(assets.Dir);
            world.EnterMap(7);
            var mob = world.Lives.Single();
            int hurts = 0;
            for (int i = 0; i < 30; i++) hurts += world.Tick(100, new() { (1, 7, mob.X, 100f) }).Hurts.Count;
            Assert.AreEqual(bodyAttack, hurts > 0, $"bodyAttack {bodyAttack}: {hurts} hurts");
        }
    }

    // A Touch-0 mob is harmless (0 in, 0 out, HP untouched).
    [TestMethod]
    public void ApplyHurt_ZeroTouchIsHarmless()
    {
        var chara = new CharaSlot { Hp = 50 };
        Assert.AreEqual(0, Progression.ApplyHurt(chara, 0));
        Assert.AreEqual(50, chara.Hp);
    }

    // Full loop over TCP: moves flow at 10Hz, the touch lands on the victim
    // only, the kill drops mesos on both screens, and the pickup takes on
    // both (first grab wins: the take carries the loot to the taker).
    [TestMethod]
    public void Loopback_MovesHurtsDropsAndPickup()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""",
            """[{"X1":-500,"Y1":100,"X2":500,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 40);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(9, 10, 100, Net.ActStand, 0, true); // in touch range
        int uid = WaitTakeMob(a).Uid;
        b.SendState(9, 400, 100, Net.ActStand, 0, true); // far: sees moves, never hurts
        Assert.AreEqual(uid, WaitTakeMob(b).Uid);

        var mv = WaitTakeMove(a);
        Assert.AreEqual(uid, mv.Uid);
        Assert.AreEqual(9, mv.Map);
        var hurt = WaitTakeHurt(a);
        Assert.AreEqual(uid, hurt.Uid);
        Assert.AreEqual(100000, hurt.Mob);
        Assert.AreEqual(5, hurt.Damage);
        Thread.Sleep(300);
        Assert.IsFalse(b.TryTakeHurt(out _)); // victim-only: b never hears it

        a.SendBuild(new Build(99, 99, 99, 0, 0)); // the swings below one-shot
        MobEvent hit = default;
        for (int i = 0; i < 10; i++)
        {
            a.SendAttack();
            hit = WaitTakeMob(a);
            if (hit.HpLeft == 0) break;
        }
        Assert.AreEqual(0, hit.HpLeft);
        // The kill left its piles (mesos always, a potion sometimes): let
        // them all land, then drain them (only spawns sit queued so far).
        Thread.Sleep(300);
        var piles = new List<DropEvent>();
        while (a.TryTakeDrop(out var p)) piles.Add(p);
        Assert.IsTrue(piles.Count >= 1 && piles.All(p => p.Spawn));
        var mesos = piles.First(p => p.Kind == DropKind.Mesos);
        var pilesB = new List<DropEvent>();
        while (b.TryTakeDrop(out var p)) pilesB.Add(p);
        Assert.AreEqual(piles.Count, pilesB.Count); // both screens see the loot
        a.SendPickup(mesos.Uid);
        var takeA = WaitTakeDrop(a);
        Assert.IsFalse(takeA.Spawn);
        Assert.AreEqual(a.PlayerId, takeA.Taker);
        Assert.AreEqual(DropKind.Mesos, takeA.Kind);
        Assert.AreEqual(mesos.Amount, takeA.Amount); // the take carries the loot
        var takeB = WaitTakeDrop(b);
        Assert.AreEqual(a.PlayerId, takeB.Taker);
    }

    private static MobEvent WaitTakeMob(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeMob(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a mob event");
        throw new InvalidOperationException("unreachable");
    }

    private static MoveEvent WaitTakeMove(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeMove(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a mob move");
        throw new InvalidOperationException("unreachable");
    }

    private static HurtEvent WaitTakeHurt(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeHurt(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a hurt");
        throw new InvalidOperationException("unreachable");
    }

    private static DropEvent WaitTakeDrop(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeDrop(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a drop event");
        throw new InvalidOperationException("unreachable");
    }
}
