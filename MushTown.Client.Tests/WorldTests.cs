using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The world objects step themselves: a mob plays its anim and ends its own
// life, a portal loops, a damage number ages out, a skill effect plays once
// (or wraps while a buff holds it), and the tree skips whatever is already
// dead.
[TestClass]
public class WorldTests
{
    private sealed class Count : Component
    {
        public int Ticks;
        public override void Update(float dt) => Ticks++;
    }

    // A mob file with one action per name, one frame each unless told otherwise.
    private static MobData Data(params (string Name, int Frames)[] actions)
    {
        var data = new MobData();
        foreach (var (name, count) in actions)
        {
            var a = new MobAction { Name = name };
            for (int i = 0; i < count; i++) a.Frames.Add(new MobFrame { Image = $"{name}{i}", Delay = 100 });
            data.Actions.Add(a);
        }
        return data;
    }

    private static MobArt Mob(MobData data, string action)
    {
        var o = new GameObject();
        var m = o.Add(new MobArt { Data = data, Mob = 1 });
        m.SetAction(action);
        return m;
    }

    [TestMethod]
    public void MobTick_AdvancesOnTheFrameDelay()
    {
        var m = Mob(Data(("stand", 2), ("hit1", 1), ("die1", 1)), "stand");
        m.Update(0.099f); // 99ms: not yet
        Assert.AreEqual(0, m.Frame);
        m.Update(0.002f); // 101ms: the first frame is spent
        Assert.AreEqual(1, m.Frame);
        m.Update(0.1f); // the second frame loops back to the first
        Assert.AreEqual(0, m.Frame);
        Assert.AreEqual("stand", m.Action);
    }

    [TestMethod]
    public void MobTick_FlinchReturnsToIdle()
    {
        var m = Mob(Data(("stand", 2), ("hit1", 1), ("die1", 1)), "hit1");
        m.Update(0.1f);
        Assert.AreEqual("stand", m.Action);
        Assert.AreEqual(0, m.Frame);
        Assert.AreEqual(2, m.Frames.Count); // the frames moved with the name: the draw reads this list
        Assert.IsFalse(m.Owner.Dead);
    }

    [TestMethod]
    public void MobTick_BoundFreezesOnHit1Frame0_AndComesBackToIdle()
    {
        var m = Mob(Data(("stand", 2), ("hit1", 1), ("die1", 1)), "stand");
        m.SetBound(true);
        Assert.IsTrue(m.Bound);
        Assert.AreEqual("hit1", m.Action);
        Assert.AreEqual(0, m.Frame);
        m.Update(1f); // a long tick does not advance the bound frame
        Assert.AreEqual("hit1", m.Action);
        Assert.AreEqual(0, m.Frame);
        Assert.AreEqual(0f, m.Timer);
        m.SetBound(false);
        Assert.IsFalse(m.Bound);
        Assert.AreEqual("stand", m.Action);
        Assert.AreEqual(0, m.Frame);
    }

    [TestMethod]
    public void BindBox_UsesCurrentFrameForNormalMobs_AndBodyWidthForSpine()
    {
        var data = new MobData();
        data.Actions.Add(new MobAction
        {
            Name = "stand",
            Frames = { new MobFrame { Image = "stand", Delay = 100, OriginX = 20 } },
        });
        data.Actions.Add(new MobAction
        {
            Name = "hit1",
            Frames = { new MobFrame { Image = "hit", Delay = 300, OriginX = 45 } },
        });
        var mob = new GameObject().Add(new MobArt { Mob = 8641000, Data = data, X = 100.7f });
        mob.SetAction("stand");
        mob.SetBound(true);
        Assert.AreEqual("hit1", mob.Action);
        Assert.AreEqual(0, mob.Frame);
        var box = MushTownGame.BindBox(mob, (int)Math.Floor(mob.X), mob.Frames[mob.Frame], 150);
        Assert.AreEqual(55, box.Left, "the bind ring follows hit1 frame 0, not the idle frame");
        Assert.AreEqual(150, box.Width);
        Assert.AreEqual(0, box.Bottom, "no box: the ring is on the feet");
        // A normal mob's screen places stay by its feet and body height, box or none; what is aimed at it goes by the box, not under the feet.
        data.Actions[1].Frames[0].Box = new MobTouchBox(-10, -40, 30, 300);
        Assert.AreEqual(0, MushTownGame.BindBox(mob, (int)Math.Floor(mob.X), mob.Frames[mob.Frame], 150).Bottom);
        Assert.AreEqual((mob.X, mob.Y - mob.BodyHeight), mob.Head);
        Assert.AreEqual((mob.X - 10, mob.Y - 40, mob.X + 30, mob.Y), mob.AimBounds);

        var spine = new GameObject().Add(new MobArt { Mob = 8800102, X = -330.6f, BodyWidth = 460 });
        spine.Spine = new BossSpineAnimator(new SpineRigData()); // a rig with no box: the ring stays on the feet
        var spineBox = MushTownGame.BindBox(spine, (int)Math.Floor(spine.X), null, 0);
        Assert.AreEqual(-561, spineBox.Left);
        Assert.AreEqual(460, spineBox.Width);
    }

    [TestMethod]
    public void MobTick_DeathMarksTheOwnerDeadOnTheLastFrame()
    {
        var m = Mob(Data(("stand", 2), ("hit1", 1), ("die1", 2)), "die1");
        m.Update(0.1f); // the first death frame is spent: not over yet
        Assert.IsFalse(m.Owner.Dead);
        Assert.AreEqual(1, m.Frame);
        m.Update(0.1f); // the last one ends the life
        Assert.IsTrue(m.Owner.Dead);
        Assert.AreEqual(2, m.Frame); // Frame == Frames.Count: the corpse has to be collected before the draw
    }

    [TestMethod]
    public void MobTick_NoStandFallsBackToMove()
    {
        var m = Mob(Data(("move", 1), ("hit1", 1), ("die1", 1)), "hit1");
        m.Update(0.1f);
        Assert.AreEqual("move", m.Action);
    }

    [TestMethod]
    public void CollectDead_DropsTheBodyAndTheEntry()
    {
        var world = new GameObject();
        var mobs = new Dictionary<int, MobArt>();
        var marks = new Dictionary<int, int> { [1] = 2, [2] = 3 };
        var dots = new Dictionary<int, List<int>> { [1] = new() { 2111003 }, [2] = new() { 2111003 } };
        var live = Mob(Data(("stand", 1), ("hit1", 1), ("die1", 1)), "stand");
        world.AddChild(live.Owner);
        mobs[1] = live;
        var dying = Mob(Data(("stand", 1), ("hit1", 1), ("die1", 1)), "die1");
        world.AddChild(dying.Owner);
        mobs[2] = dying;
        dying.Update(0.1f); // the death anim is one frame: it ends here
        Assert.IsTrue(dying.Owner.Dead);
        MobArt.CollectDead(mobs, world, marks, dots);
        Assert.AreEqual(1, world.Children.Count);
        Assert.IsTrue(mobs.ContainsKey(1));
        Assert.IsFalse(mobs.ContainsKey(2));
        Assert.IsTrue(marks.ContainsKey(1));
        Assert.IsFalse(marks.ContainsKey(2)); // a dead mob's mark stacks go with it
        Assert.IsTrue(dots.ContainsKey(1));
        Assert.IsFalse(dots.ContainsKey(2)); // and its poison
    }

    [TestMethod]
    public void TreeUpdate_SkipsADeadNodeAndItsChildren()
    {
        var dead = new GameObject { Dead = true };
        var tick = dead.Add(new Count());
        var child = new GameObject();
        var childTick = child.Add(new Count());
        dead.AddChild(child);
        TreeUpdate.UpdateObject(dead, 0.1f);
        Assert.AreEqual(0, tick.Ticks);
        Assert.AreEqual(0, childTick.Ticks);
    }

    [TestMethod]
    public void NumberTick_DiesAtTheEndOfItsLife()
    {
        var n = new GameObject().Add(new FloatingNumber { Text = "12" });
        n.Update(0.9f); // 900 ms: still there (LifeMs is 1000)
        Assert.IsFalse(n.Owner.Dead);
        n.Update(0.2f); // 1100 ms: past LifeMs, over
        Assert.IsTrue(n.Owner.Dead);
    }

    // A number of a multi-hit cast waits for its turn: not there before DelayMs, there from it, over DelayMs + LifeMs later.
    [TestMethod]
    public void NumberDelay_WaitsThenShowsThenDies()
    {
        var n = new GameObject().Add(new FloatingNumber { Text = "12", DelayMs = 200 });
        Assert.IsFalse(n.Visible);
        n.Update(0.15f); // 150 ms
        Assert.IsFalse(n.Visible);
        n.Update(0.15f); // 300 ms: past DelayMs (200), its turn
        Assert.IsTrue(n.Visible);
        n.Update(0.8f); // 1100 ms: 900 ms of its own life
        Assert.IsFalse(n.Owner.Dead);
        n.Update(0.2f); // 1300 ms: past DelayMs + LifeMs (1200)
        Assert.IsTrue(n.Owner.Dead);
    }

    // Two numbers of one cast, the upper one AppearStepMs (120) later: at the same moment the lower one has faded more.
    [TestMethod]
    public void NumberFade_GoesFromTheBottomUp()
    {
        var lower = new GameObject().Add(new FloatingNumber { Text = "1", DelayMs = 0 });
        var upper = new GameObject().Add(new FloatingNumber { Text = "2", DelayMs = FloatingNumber.AppearStepMs });
        lower.Update(0.5f); // 500 ms: the lower one is 500 ms into its life (past HoldMs = 420), the upper one 380 ms (before it)
        upper.Update(0.5f);
        Assert.AreEqual(255, upper.Alpha); // the upper one is still full
        Assert.IsTrue(lower.Alpha is > 0 and < 255);
    }

    // Solid for HoldMs, then linear to nothing over FadeMs: halfway through the fade it is about half.
    [TestMethod]
    public void NumberAlpha_HoldsThenFadesLinearly()
    {
        var n = new GameObject().Add(new FloatingNumber { Text = "1" });
        n.Update(0.3f); // 300 ms: well inside the hold
        Assert.AreEqual(255, n.Alpha);
        n.Update(0.12f + FloatingNumber.FadeMs / 2000f); // 420 + 290 = 710 ms: half of the fade
        Assert.AreEqual(127, n.Alpha, 4);
        n.Update(0.4f); // 1110 ms: past the end
        Assert.AreEqual(0, n.Alpha);
    }

    // The number floats up steadily at RisePxPerSec from its own start (not from the spawn), in game px.
    [TestMethod]
    public void NumberRise_IsSteadyFromItsOwnStart()
    {
        var n = new GameObject().Add(new FloatingNumber { Text = "1", DelayMs = 100 });
        n.Update(0.1f); // its turn: it has not floated yet
        Assert.AreEqual(0f, n.Rise, 0.1f);
        n.Update(0.5f); // 500 ms after its start
        Assert.AreEqual(FloatingNumber.RisePxPerSec * 0.5f, n.Rise, 0.1f);
        n.Update(0.5f); // 1000 ms after its start
        Assert.AreEqual(FloatingNumber.RisePxPerSec, n.Rise, 0.2f);
    }

    // The jagged digits: the first character of a number takes the big WZ set, every later one the small set.
    [TestMethod]
    public void DigitSet_FirstBigTheRestSmall()
    {
        var dmg = new DmgData
        {
            Digits = { new DmgDigit { Image = "red0" } },
            Red1 = { new DmgDigit { Image = "red1" } },
            Cri0 = { new DmgDigit { Image = "cri0" } },
            Cri1 = { new DmgDigit { Image = "cri1" } },
        };
        Assert.AreEqual("red1", MushTownGame.DigitSet(dmg, false, 0)[0].Image);
        Assert.AreEqual("cri1", MushTownGame.DigitSet(dmg, true, 0)[0].Image);
        for (int i = 1; i < 5; i++)
        {
            Assert.AreEqual("red0", MushTownGame.DigitSet(dmg, false, i)[0].Image);
            Assert.AreEqual("cri0", MushTownGame.DigitSet(dmg, true, i)[0].Image);
        }
    }

    // Every mob has its own stack: the layer counts only the numbers of that mob taken in this frame.
    [TestMethod]
    public void NumberLayer_CountsOnlyTheSameMobAndTheSameFrame()
    {
        var numbers = new List<FloatingNumber>
        {
            new() { MobUid = 1 }, new() { MobUid = 1 }, new() { MobUid = 2 },
            new() { MobUid = 1, Age = 500 }, // an older attack
            new(), // a number of no mob (hurt)
        };
        Assert.AreEqual(2, FloatingNumber.Layer(numbers, 1));
        Assert.AreEqual(1, FloatingNumber.Layer(numbers, 2));
        Assert.AreEqual(0, FloatingNumber.Layer(numbers, 3));
    }

    // The numbers are drawn in list order: a number that dies is taken out without moving the others, and a new one
    // is added last, so the newest number is drawn over the older ones.
    [TestMethod]
    public void NumberSweep_KeepsTheOrderAndANewNumberComesLast()
    {
        var world = new GameObject();
        var live = new List<FloatingNumber>();
        var pool = new Stack<FloatingNumber>();
        for (int i = 0; i < 3; i++)
        {
            var n = new GameObject().Add(new FloatingNumber { Text = i.ToString() });
            world.AddChild(n.Owner);
            live.Add(n);
        }
        live[1].Owner.Dead = true;
        PoolSweep.CollectDead(live, world, pool);
        live.Add(new GameObject().Add(new FloatingNumber { Text = "3" }));
        CollectionAssert.AreEqual(new[] { "0", "2", "3" }, live.Select(n => n.Text).ToArray());
    }

    [TestMethod]
    public void NumberReset_BringsANumberBack()
    {
        var n = new GameObject().Add(new FloatingNumber { Text = "12", Age = 900, Skin = 3, MobUid = 7 });
        n.Owner.Dead = true;
        n.Reset();
        Assert.AreEqual(FloatingNumber.NoMob, n.MobUid);
        Assert.AreEqual(0f, n.Age);
        Assert.AreEqual(0, n.Skin);
        Assert.IsFalse(n.Owner.Dead);
        n.Update(0.1f); // it ticks again
        Assert.AreEqual(100f, n.Age, 0.01f);
    }

    [TestMethod]
    public void PoolSweepCollectDead_ReturnsTheNumberToThePool()
    {
        var world = new GameObject();
        var pool = new Stack<FloatingNumber>();
        var live = new List<FloatingNumber>();
        var a = new GameObject().Add(new FloatingNumber { Text = "1" });
        var b = new GameObject().Add(new FloatingNumber { Text = "2" });
        world.AddChild(a.Owner);
        world.AddChild(b.Owner);
        live.Add(a);
        live.Add(b);
        a.Owner.Dead = true;
        PoolSweep.CollectDead(live, world, pool);
        Assert.AreEqual(1, world.Children.Count);
        Assert.AreEqual(1, live.Count);
        Assert.AreSame(a, pool.Pop());
        Assert.AreSame(b, live[0]);
    }

    [TestMethod]
    public void PoolSweepDropAll_ClearsTheTreeAndTheList()
    {
        var world = new GameObject();
        var pool = new Stack<FloatingNumber>();
        var live = new List<FloatingNumber>();
        var a = new GameObject().Add(new FloatingNumber { Text = "1" });
        var b = new GameObject().Add(new FloatingNumber { Text = "2" });
        world.AddChild(a.Owner);
        world.AddChild(b.Owner);
        live.Add(a);
        live.Add(b);
        PoolSweep.DropAll(live, world, pool);
        Assert.AreEqual(0, world.Children.Count);
        Assert.AreEqual(0, live.Count);
        Assert.AreEqual(2, pool.Count);
    }

    // The hook and chain of a Rope Lift cast live as long as the cast (hook flight + rise) and die at its end; a pooled one comes back clean.
    [TestMethod]
    public void RopeFx_LivesForTheWholeCastThenDies()
    {
        var r = new GameObject().Add(new RopeFx());
        r.Start(100, 215, -85); // 300 px up: 250 ms of hook + 400 ms of rise
        Assert.AreEqual(650f, r.TotalMs);
        r.Update(0.6f);
        Assert.IsFalse(r.Owner.Dead);
        r.Update(0.05f); // 650 ms
        Assert.IsTrue(r.Owner.Dead);
        r.Start(100, 215, -85);
        Assert.IsFalse(r.Owner.Dead);
        Assert.AreEqual(0f, r.AgeMs);
    }

    [TestMethod]
    public void FxTick_PlaysOnceAndDies()
    {
        var f = new GameObject().Add(new SkillFx { Frames = new List<string> { "a", "b" } });
        f.Update(0.05f); // 50ms: the first frame still shows
        Assert.AreEqual(0, f.Frame);
        f.Update(0.05f); // 100ms: next frame
        Assert.AreEqual(1, f.Frame);
        Assert.IsFalse(f.Owner.Dead);
        f.Update(0.1f); // past the last frame: done
        Assert.IsTrue(f.Owner.Dead);
        Assert.AreEqual(2, f.Frame); // one past the end: the collect must run before the draw
        f.Reset(); // a pooled effect comes back clean
        Assert.IsFalse(f.Owner.Dead);
        Assert.AreEqual(0, f.Frame);
    }

    [TestMethod]
    public void FxTick_LoopWrapsForever()
    {
        var f = new GameObject().Add(new SkillFx { Loop = true, Frames = new List<string> { "a", "b" } });
        f.Update(0.1f);
        Assert.AreEqual(1, f.Frame);
        f.Update(0.1f); // the second frame wraps back to the first
        Assert.AreEqual(0, f.Frame);
        Assert.IsFalse(f.Owner.Dead);
        f.Reset(); // the pool hands a loop back as a one-shot: no wrap
        Assert.IsFalse(f.Loop);
        Assert.AreEqual(0f, f.Timer, 0.001f);
    }

    [TestMethod]
    public void PortalTick_LoopsItsFrames()
    {
        var portal = new PortalItem { Frames = { new PortalFrame(), new PortalFrame() } };
        var o = new GameObject();
        var p = o.Add(new PortalComp { Portal = portal, Delays = new List<int> { 100, 100 } });
        p.Update(0.1f);
        Assert.AreEqual(1, p.Frame);
        p.Update(0.1f); // the second frame wraps back to the first
        Assert.AreEqual(0, p.Frame);
    }

    [TestMethod]
    public void PeerArt_NewFromLookTable_KeepsLookBeforeState()
    {
        var look = new AppearanceEvent(7, 4, 30020, 20000,
            new[] { 1701000, 1040001 }, new[] { 1302007, 1040015 });
        var p = new PeerArt(7, new Dictionary<int, AppearanceEvent> { [7] = look });
        Assert.AreEqual(7, p.Id);
        Assert.AreEqual(4, p.Skin);
        Assert.AreEqual(30020, p.Hair);
        Assert.AreEqual(20000, p.Face);
        CollectionAssert.AreEqual(new[] { 1701000, 1040001 }, p.CashWorn);
        CollectionAssert.AreEqual(new[] { 1302007, 1040015 }, p.Equips);
    }

    [TestMethod]
    public void AddGearParts_UnknownId_AddsNothing()
    {
        var parts = new List<CharaPart>();
        MushTownGame.AddGearParts(parts, 999999, "stand1", 0, new Dictionary<(string, string), CharaData>());
        Assert.AreEqual(0, parts.Count);
    }

    // The pet's teleport burst (T-20261214104050): Effect/PetEff.img/Basic/Teleport's five frames at the WZ's 80/80/90/100/110 ms. The
    // component is on for exactly those 460 ms and then off; it plays once, not until the next teleport.
    [TestMethod]
    public void PetTeleportFx_LastsTheFiveWzFramesAndThenGoes()
    {
        var art = MushTownGame.LoadJson<UiFramesData>(Path.Combine(MushTownGame.AssetsDir, "effect", "petteleport.json"));
        CollectionAssert.AreEqual(new[] { 80, 80, 90, 100, 110 }, art.Frames.Select(f => f.Delay).ToArray(), "the WZ frame delays");
        Assert.AreEqual(PetTeleportFx.TotalMs, (float)art.Frames.Sum(f => f.Delay), "the five frames add up to 460 ms");
        var fx = new GameObject().Add(new PetTeleportFx());
        Assert.IsFalse(fx.Playing, "it waits until a teleport starts it");
        fx.Start();
        fx.Update(0.459f);
        Assert.IsTrue(fx.Playing, "the last frame still shows at 459 ms");
        fx.Update(0.001f);
        Assert.IsFalse(fx.Playing, "it is gone at 460 ms");
        fx.Start();
        fx.Update(0.1f);
        Assert.IsTrue(fx.Playing, "a new burst plays");
        fx.Stop();
        Assert.IsFalse(fx.Playing, "a placement that is not a teleport stops it");
    }
}
