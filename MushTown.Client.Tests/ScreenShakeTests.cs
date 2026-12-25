using System.Reflection;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The screen shake (T-20261223111659): its curve, the moves that trigger it (the "shake" event of a spine effect: the Zakum arms' slam and clap) and the switch.
[TestClass]
public class ScreenShakeTests
{
    private const int Uid = 910400;

    [TestMethod]
    public void Offset_IsAtMost15_JumpsFromFrameToFrame_AndIsGoneAt600ms()
    {
        var shake = new ScreenShake();
        Assert.AreEqual(0, shake.Offset, "no shake before a trigger");
        shake.Trigger();
        var offsets = new List<int>();
        for (float ms = 0; ms < 600; ms += 1000f / 60)
        {
            Assert.IsTrue(shake.Offset >= 0 && shake.Offset <= Math.Ceiling(15 * (1 - ms / 600)), $"{ms} ms: {shake.Offset} is over the straight fall");
            offsets.Add(shake.Offset);
            shake.Update(1f / 60);
        }
        Assert.AreEqual(15, offsets[0]);
        Assert.IsTrue(offsets[1] < offsets[2] && offsets[2] > offsets[3], "big and small frame by frame");
        shake.Update(0.001f);
        Assert.AreEqual(0, shake.Offset);
    }

    [TestMethod]
    public void TwoShakesDoNotAdd_TheNewOneStartsTheFallAgain()
    {
        var shake = new ScreenShake();
        shake.Trigger();
        shake.Update(0.3f);
        Assert.IsTrue(shake.Offset < 15);
        shake.Trigger();
        Assert.AreEqual(15, shake.Offset, "the bigger of the two, never 15 plus the rest of the first");
    }

    // The arm slam shakes when the hand lands (1.733 s, the 2.5 s art 2.733 s); each of the three rows' claps at 2.1 s, the upper row too though its WZ art has no shake event.
    [TestMethod]
    public void ArmSlamAndAllThreeClaps_ShakeAtTheirBlow()
    {
        foreach (int mob in Enumerable.Range(8800103, 8))
        {
            using var game = Game();
            float at = FirstShake(game, mob, "skill1");
            Assert.IsTrue(MathF.Abs(at - 1.733f) < 0.03f || MathF.Abs(at - 2.733f) < 0.03f, $"{mob} slam: {at} s");
        }
        foreach (int mob in new[] { 8800107, 8800108, 8800109 })
        {
            using var game = Game();
            Assert.AreEqual(2.1f, FirstShake(game, mob, "skill3"), 0.03f, $"{mob} clap");
        }
    }

    // The body's main rig: it shakes when it lands (0.167 s into the landing) and all along its dive (T-20261222220534).
    [TestMethod]
    [DataRow("attackAfter7", 0.167f)]
    [DataRow("attack9", 0.033f)]
    [DataRow("skillAfter7", 0f)]
    public void BodyMoves_ShakeFromTheMainRig(string action, float at)
    {
        using var game = Game();
        Assert.AreEqual(at, FirstShake(game, 8800102, action), 0.03f);
    }

    // A bind stops neither the body's dive nor the coming down of a jump that had left the ground: the pictures run on. The dive shakes as ever; the landing lands no
    // blow, so it does not.
    [TestMethod]
    [DataRow("attack9", true)]
    [DataRow("skillAfter7", true)]
    [DataRow("attackAfter7", false)]
    public void BoundBody_ItsMoveRunsOn(string action, bool shakes)
    {
        using var game = Game();
        var body = Spawn(game, 8800102, action);
        body.SetBound(true);
        bool shook = false;
        for (int i = 0; i < 50; i++)
        {
            Step(game, body, 0.01f);
            shook |= ShakeY(game) > 0;
        }
        Assert.AreEqual(action, body.Action);
        Assert.AreEqual(0.5f, body.Spine!.Time, 0.03f, "the animation ran");
        Assert.AreEqual(shakes, shook);
    }

    [TestMethod]
    public void BoundOrDestroyedArm_DoesNotShake()
    {
        using (var game = Game())
        {
            var arm = Spawn(game, 8800107, "skill3");
            Step(game, arm, 1f);
            arm.SetBound(true); // the clap's art keeps playing: the bound arm lands no blow
            for (int i = 0; i < 300; i++)
            {
                Step(game, arm, 0.01f);
                Assert.AreEqual(0, ShakeY(game));
            }
        }
        using (var game = Game())
        {
            var arm = Spawn(game, 8800103, "skill1");
            Step(game, arm, 1f);
            TestGame.Call(game, "ApplyHit", Uid, 10500000000L, 0L, false, 0L, 0, false, true, 0, false);
            for (int i = 0; i < 300; i++)
            {
                Step(game, arm, 0.01f);
                Assert.AreEqual(0, ShakeY(game));
            }
        }
    }

    // The shake is a component of the camera node (the world ticks it); with the setting off the picture does not move.
    [TestMethod]
    public void TheWorldTicksTheShake_AndTheSwitchTurnsItOff()
    {
        using var game = Game();
        var shake = TestGame.Get<ScreenShake>(game, "_shake");
        shake.Trigger();
        Assert.AreEqual(15, ShakeY(game));
        TestGame.Set(game, "_shakeOn", false);
        Assert.AreEqual(0, ShakeY(game));
        TestGame.Set(game, "_shakeOn", true);
        TreeUpdate.UpdateObject(TestGame.Get<GameObject>(game, "_world"), 0.6f);
        Assert.AreEqual(0, ShakeY(game), "600 ms later it is over");
    }

    // A map change drops the pictures (DropFx): a shake that runs does not go on over the new map.
    [TestMethod]
    public void DroppingThePictures_StopsARunningShake()
    {
        using var game = Game();
        TestGame.Get<ScreenShake>(game, "_shake").Trigger();
        Assert.AreEqual(15, ShakeY(game));
        TestGame.Call(game, "DropFx");
        Assert.AreEqual(0, ShakeY(game));
    }

    private static MushTownGame Game()
    {
        var game = TestGame.Loaded("screen-shake.png", new CharaSlot());
        try
        {
            game.RunOneFrame();
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static MobArt Spawn(MushTownGame game, int mob, string action)
    {
        TestGame.Call(game, "ApplySpawnFull", Uid, mob, 10f, 86f, 10500000000L, 10500000000L, false, "", 0);
        TestGame.Get<EventRouter>(game, "_events").Route(new IWorldEvent[] { new MobActionEvent(Uid, action) });
        var arm = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[Uid];
        arm.Update(0);
        return arm;
    }

    private static void Step(MushTownGame game, MobArt arm, float dt)
    {
        TestGame.Get<ScreenShake>(game, "_shake").Update(dt);
        arm.Update(dt);
    }

    // The action time (s) at which the picture first moves.
    private static float FirstShake(MushTownGame game, int mob, string action)
    {
        var arm = Spawn(game, mob, action);
        for (int i = 1; i <= 350; i++)
        {
            Step(game, arm, 0.01f);
            if (ShakeY(game) > 0) return i * 0.01f;
        }
        return -1;
    }

    private static int ShakeY(MushTownGame game) => (int)typeof(MushTownGame).GetProperty("ShakeY", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
}
