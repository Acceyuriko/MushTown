using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// The box of the moment that every hit and touch is judged with (T-20261224200151): MobBox, MobPose and Mob.
[TestClass]
public sealed class MobPoseTests
{
    private static MobFrame Frame(MobTouchBox? box, int delay = 100) => new() { Delay = delay, Box = box };

    private static MobData Data(params (string Name, MobFrame[] Frames)[] actions) =>
        new() { Actions = actions.Select(a => new MobAction { Name = a.Name, Frames = a.Frames.ToList() }).ToList() };

    // A mob whose standing frame has this box.
    internal static Mob Boxed(float x, float y, MobTouchBox box) => new() { X = x, Y = y, Pose = new MobPose(Data(("stand", new[] { Frame(box) })), null) };

    // A pose whose standing frame has no box.
    internal static MobPose NoBox() => new(Data(("stand", new[] { Frame(null) })), null);

    // A pose whose standing frame has this box.
    internal static MobPose WithBox(MobTouchBox box) => new(Data(("stand", new[] { Frame(box) })), null);

    // A right triangle 100 wide and tall on the feet: its upper right half is outside, though inside its frame.
    private static readonly float[] Triangle = [0, 0, 0, -100, 100, 0];

    [TestMethod]
    [DataRow(10, -20, 20, -10, true, "wholly inside the polygon")]
    [DataRow(-50, -150, 150, 50, true, "the polygon wholly inside the rectangle")]
    [DataRow(-30, -60, 0, -40, true, "touching its left edge")]
    [DataRow(40, -60, 90, -55, true, "across its slope")]
    [DataRow(70, -90, 90, -60, false, "in its frame, outside the polygon")]
    [DataRow(101, -10, 120, 0, false, "beside it")]
    public void Meets_ThePolygon(int left, int top, int right, int bottom, bool meets, string why)
    {
        Assert.AreEqual(meets, MobBox.Meets(true, Triangle, 0, 0, 0, false, left, top, right, bottom), why);
        Assert.AreEqual(meets, MobBox.Meets(true, Triangle, 500, 30, 0, true, 500 - right, top + 30, 500 - left, bottom + 30), "mirrored: " + why);
    }

    [TestMethod]
    public void Meets_NoBoxThisMoment_NothingDoes_WithoutBoxesAtAll_TheLineAtTheFeet()
    {
        Assert.IsFalse(MobBox.Meets(true, null, 0, 0, 100, false, -500, -500, 500, 500));
        Assert.IsTrue(MobBox.Meets(false, null, 0, 0, 100, false, -10, -100, 10, -90));
        Assert.IsFalse(MobBox.Meets(false, null, 0, 0, 100, false, 1, -100, 10, 0));
    }

    [TestMethod]
    public void Mob_IsHitAimedAtAndMeasuredByTheBox()
    {
        var mob = Boxed(500, 100, new MobTouchBox(-149, -372, 128, -8));
        Assert.IsTrue(mob.Overlaps(628, 0, 700, 50), "its right edge");
        Assert.IsFalse(mob.Overlaps(629, 0, 700, 50));
        Assert.IsFalse(mob.Overlaps(500, 93, 600, 200), "the box ends 8 px over the feet");
        Assert.IsTrue(mob.OverlapsFeet(500, 0, 600, 99), "by the box, not by the feet");
        Assert.AreEqual((489.5f, -90f), mob.Aim);
        Assert.AreEqual(0f, mob.DistanceTo(600, 70), "inside");
        Assert.AreEqual(5f, mob.DistanceTo(631, 96), "from its corner");
        mob.FacingRight = true; // the art is mirrored, and its box with it
        Assert.IsTrue(mob.Overlaps(649, 0, 700, 50));
        Assert.IsFalse(mob.Overlaps(650, 0, 700, 50));
    }

    [TestMethod]
    public void Pose_TheBoxFollowsTheFrame_AndAFrameWithoutOneCannotBeHitOrTouch()
    {
        var box = new MobTouchBox(-20, -40, 20, 0);
        var pose = new MobPose(Data(
            ("stand", new[] { Frame(box) }),
            ("move", new[] { Frame(new MobTouchBox(-30, -50, 30, 0)) }),
            ("attack1", new[] { Frame(null, 200), Frame(new MobTouchBox(-90, -40, 20, 0), 100) }),
            ("hit1", new[] { Frame(new MobTouchBox(-25, -45, 25, 0), 300) })), null);
        var mob = new Mob { Y = 100, Pose = pose };
        float Width() => mob.Bounds!.Value.Right - mob.Bounds!.Value.Left;

        Assert.AreEqual(40f, Width());
        pose.Step(100, moved: true, bound: false);
        Assert.AreEqual(60f, Width(), "walking");
        pose.Step(100, false, false);
        pose.Step(100, false, false);
        Assert.AreEqual(40f, Width(), "two steps without moving: idle");

        pose.Play("attack1");
        Assert.IsTrue(mob.Boxless);
        Assert.IsFalse(mob.Overlaps(-500, -500, 500, 500));
        Assert.IsFalse(mob.TryTouch(0, 100), "it touches nobody");
        pose.Flinch();
        Assert.AreEqual("attack1", pose.Action, "a flinch does not cut its attack");
        pose.Step(200, false, false);
        Assert.AreEqual(110f, Width());
        pose.Step(100, false, false);
        Assert.AreEqual("stand", pose.Action, "once");

        pose.Flinch();
        Assert.AreEqual(50f, Width());
        pose.Step(100, false, bound: true);
        pose.Step(1000, false, true);
        Assert.AreEqual(50f, Width(), "bound: the first hit frame stays");
        pose.Step(100, false, false);
        Assert.AreEqual(40f, Width());
    }

    // A box that reaches under the feet (the dug down Zakum body): what aims at it stays at or over the feet, what is judged does not change.
    [TestMethod]
    public void Mob_ABoxUnderTheFeet_IsAimedAtOverThem_AndStillHitThere()
    {
        var mob = Boxed(500, 100, new MobTouchBox(-50, -40, 50, 325));
        Assert.AreEqual((500f, 80f), mob.Aim);
        Assert.AreEqual(100f, mob.AimBounds!.Value.Bottom);
        Assert.AreEqual(425f, mob.Bounds!.Value.Bottom);
        Assert.IsTrue(mob.Overlaps(490, 400, 510, 410), "hit under the ground");
    }

    // Touched by the box of this frame, not by the standing one. The player is a line from his feet 64 px up.
    [TestMethod]
    public void Mob_TouchesByTheBoxOfNow()
    {
        var pose = new MobPose(Data(("stand", new[] { Frame(new MobTouchBox(-90, -40, 90, 0)) }), ("attack1", new[] { Frame(new MobTouchBox(-20, -40, 20, 0), 5000) })), null);
        var mob = new Mob { Y = 100, Pose = pose };
        pose.Play("attack1");
        Assert.IsFalse(mob.TryTouch(50, 100), "in the standing box, outside this frame's");
        Assert.IsTrue(mob.TryTouch(20, 100), "on its edge");
    }

    // In the world: an attack frame without a box takes the mob out of every attack, and a DoT already on it goes on.
    [TestMethod]
    public void World_ABoxlessMomentIsNotHit_ButTheDotGoesOn()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-500,"Y1":100,"X2":500,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1_000_000, speed: 1, aggro: 0);
        string path = Path.Combine(assets.Dir, "mob", "100000.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"Actions\":[]",
            """
            "Actions":[{"Name":"stand","Frames":[{"Delay":100,"Box":{"Left":-20,"Top":-40,"Right":20,"Bottom":0}}]},
                       {"Name":"move","Frames":[{"Delay":100,"Box":{"Left":-20,"Top":-40,"Right":20,"Bottom":0}}]},
                       {"Name":"attack1","Frames":[{"Delay":5000}]}]
            """));
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var mob = world.Lives.Single();
        List<MobWorld.Hit> Swing() => world.Strike(7, mob.X, mob.Y, false, new Random(1), Progression.Beginner);
        Assert.AreEqual(1, Swing().Count);

        mob.Statuses.AddDot(new Dot { Skill = 2101004, Build = Progression.Beginner, Pct = 100, Element = AttackElement.Poison, Rng = new Random(1), Map = 7, IntervalMs = 1000, MsLeft = 3000 });
        world.PlayMobAction(mob.Uid, "attack1");
        Assert.AreEqual(0, world.Lives.Count(), "nothing picks it");
        Assert.AreEqual(0, Swing().Count);
        long before = mob.Hp;
        for (int i = 0; i < 30; i++) world.Tick(100, new() { (1, 7, 400f, 100f) });
        Assert.IsTrue(mob.Hp < before, "the DoT ticked");
    }
}
