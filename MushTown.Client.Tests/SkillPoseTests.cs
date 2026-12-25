using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261222221008: the body pose of the casts that had none, run through the real frame step (UpdateWorld). The action and
// the frame read here are the ones the State message carries, so the others see the same pose. Needs the exported skills
// (run: dotnet run --project MushTown.Exporter -- export).
[TestClass]
public class SkillPoseTests
{
    private const float FrameMs = 1000f / 60;

    private static MushTownGame Game(string shot)
    {
        var chara = new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage, Hp = 30000, Mp = 1_000_000 };
        var game = TestGame.Loaded(shot, chara);
        try
        {
            var map = new MapData
            {
                Info = new MapInfo { VrLeft = -1000, VrTop = -1000, VrRight = 1000, VrBottom = 500 },
                Footholds = { new FootholdItem { X1 = -900, Y1 = 0, X2 = 900, Y2 = 0 }, new FootholdItem { X1 = -900, Y1 = -300, X2 = 900, Y2 = -300 } },
            };
            TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000, map);
            TestGame.Call(game, "LoadDollAssets", new List<int>()); // the real frame times of the body actions
            TestGame.Call(game, "StartLocalWorld");
            TestGame.Call(game, "RefreshStats");
            var mover = TestGame.Get<PlayerMover>(game, "_mover");
            mover.Map = map;
            mover.X = 0;
            mover.Y = 0;
            mover.Ground = map.Footholds[0];
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    private static WzSkillData Skill(MushTownGame game, int id)
    {
        var wz = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills")[id];
        wz.VSkill = false; // a V skill would need a node
        return wz;
    }

    // One game frame with these keys held: the action and the frame after it.
    private static (string Action, int Frame) Step(MushTownGame game, params Keys[] held)
    {
        TestGame.Call(game, "UpdateWorld", FrameMs / 1000, FrameMs, new KeyboardState(held), false);
        return (TestGame.Get<PlayerMover>(game, "_mover").Action, TestGame.Get<CombatSession>(game, "_combat").Frame);
    }

    // The poses of the frames since the cast: frame n is n x 16.7 ms after it.
    private static List<(string, int)> Run(MushTownGame game, int frames, params Keys[] held) =>
        Enumerable.Range(0, frames).Select(_ => Step(game, held)).ToList();

    [TestMethod]
    public void FlameHaze_CreepingToxin_Ifrit_PlayTheirWzActions()
    {
        foreach (var (id, expected) in new (int, (int Ms, string Action, int Frame)[])[]
        {
            (WzSkillData.FlameHaze, new[] { (100, "swingO2", 0), (500, "swingO2", 0), (600, "stabO2", 1) }),
            (WzSkillData.CreepingToxin, new[] { (100, "alert", 0), (360, "alert", 1), (600, "alert", 2) }),
            (WzSkillData.Ifrit, new[] { (100, "alert", 0), (300, "alert", 1), (500, "alert", 2) }),
        })
        {
            using var game = Game($"pose-{id}.png");
            var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
            var wz = Skill(game, id);
            TestGame.Call(game, "CastWzActive", wz);
            float scale = fighter.AttackScale;
            Assert.AreEqual(wz.Script.Sum(s => s.DelayMs) * scale, fighter.AttackLock, 0.5f, $"{id}: the lock is the action's time");
            var seen = Run(game, 40);
            foreach (var (ms, action, frame) in expected) // the action's own time, so a faster attack speed comes sooner
                Assert.AreEqual((action, frame), seen[(int)(ms * scale / FrameMs)], $"{id} at {ms} ms");
        }
    }

    // The server times Flame Haze's mist by the Build's attack speed (FirePoisonFlameHazeTests): it must be the speed the client plays the action with.
    [TestMethod]
    public void TheBuild_CarriesTheAttackSpeedOfTheAction()
    {
        using var game = Game("pose-speed.png");
        var chara = TestGame.Get<CharaSession>(game, "_session").Save!.Slots[0]!;
        chara.AbilityLines = new List<AbilityLine> { new() { Kind = AbilityKind.AttackSpeed, Value = 1, Grade = PotentialGrade.Legendary } };
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "CastWzActive", Skill(game, WzSkillData.FlameHaze));
        float scale = TestGame.Get<CombatSession>(game, "_combat").Fighter.AttackScale;
        Assert.IsTrue(scale < 1f, "a fast attack speed");
        var build = (Build)TestGame.Call(game, "CurrentBuild")!;
        Assert.AreEqual(scale, (float)StatTables.DelayScale(build.Passive(StatTables.AttackSpeedKey)));
    }

    [TestMethod]
    [DataRow(WzSkillData.ArcaneOverdrive, 240)]
    [DataRow(WzSkillData.MapleWorldGoddessBlessing, 210)]
    public void TheTwoBuffs_PoseOnTheStand_AndNotWhileWalking(int id, int stepMs)
    {
        using (var game = Game($"pose-{id}.png"))
        {
            TestGame.Call(game, "CastTimedBuff", Skill(game, id));
            var seen = Run(game, 60);
            int At(int ms) => (int)(ms / FrameMs);
            for (int step = 0; step < 3; step++)
                Assert.AreEqual(("alert", step), seen[At(step * stepMs + 100)], $"step {step}");
            Assert.AreEqual("stand1", seen[At(3 * stepMs + 60)].Item1, "over: the plain stand");
        }

        using var walking = Game($"pose-{id}-walk.png");
        TestGame.Call(walking, "CastTimedBuff", Skill(walking, id));
        Assert.IsTrue(Run(walking, 10, Keys.Right).All(p => p.Item1 == "walk1"), "a walk covers it");
        Assert.AreEqual("stand1", Step(walking).Action, "and stopping does not bring it back");
    }

    [TestMethod]
    public void BlinkInTheAir_ShowsAlert2_ThenJump()
    {
        using var game = Game("pose-blink.png");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        mover.Ground = null;
        mover.Y = -150;
        TestGame.Call(game, "CastBlink", Skill(game, WzSkillData.Blink));
        var seen = Run(game, 48);
        Assert.AreEqual(("alert", 0), seen[5]); // 100 ms
        Assert.AreEqual(("alert", 1), seen[17]); // 300 ms
        Assert.AreEqual(("alert", 2), seen[29]); // 500 ms
        Assert.AreEqual("jump", seen[41].Item1); // 700 ms
        Assert.AreEqual(-150, mover.Y, 0.01f, "still hovering");
    }

    // Rope Lift from the floor to the platform 300 px up, then the frame it lands on.
    private static MushTownGame Landed(string shot, params Keys[] held)
    {
        var game = Game(shot);
        try
        {
            TestGame.Call(game, "CastRopeLift", Skill(game, WzSkillData.RopeLift));
            for (int i = 0; TestGame.Get<bool>(game, "_ropeLift"); i++)
            {
                Assert.IsTrue(i < 120, "the rise ends");
                Step(game, held);
            }
            Assert.AreEqual(-300, TestGame.Get<PlayerMover>(game, "_mover").Y, 0.01f);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    [TestMethod]
    public void RopeLift_Landing_ShowsAlertZeroFor150Ms_ThenStands()
    {
        using var game = Landed("pose-rope.png");
        var combat = TestGame.Get<CombatSession>(game, "_combat");
        Assert.AreEqual(("alert", 0), (TestGame.Get<PlayerMover>(game, "_mover").Action, combat.Frame), "the landing frame");
        var seen = Run(game, 12);
        Assert.IsTrue(seen.Take(8).All(p => p == ("alert", 0)), "the next 133 ms");
        Assert.IsTrue(seen.Skip(9).All(p => p.Item1 == "stand1"), "from 167 ms on");
    }

    [TestMethod]
    public void RopeLift_Landing_WithADirectionHeld_WalksAtOnce()
    {
        using var game = Landed("pose-rope-walk.png", Keys.Right);
        Assert.AreNotEqual("alert", TestGame.Get<PlayerMover>(game, "_mover").Action, "no pose on the landing frame");
        Assert.AreEqual("walk1", Step(game, Keys.Right).Action);
        Assert.IsFalse(TestGame.Get<CombatSession>(game, "_combat").CastPose.Active);
    }
}
