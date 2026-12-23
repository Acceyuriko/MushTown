using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// MobArt's optional Spine path: the rig's own actions and loops, a missing
// hit1/move fallback, bind freezing, death, page selection and hidden slots.
[TestClass]
public sealed class MobSpineTests
{
    private static (MobArt Mob, BossSpineAnimator Animator) Make()
    {
        var rig = new SpineRigData { Width = 460, Height = 401, NoFlip = true };
        rig.Bones.Add(new SpineRigBone { Name = "root", Parent = -1 });
        rig.Slots.Add(new SpineRigSlot { Name = "body", Bone = 0 });
        rig.Animations["01_stand"] = new SpineRigAnimation { Duration = 1f };
        rig.Animations["06_attack_bust"] = new SpineRigAnimation { Duration = 30f };
        rig.Animations["07_die"] = new SpineRigAnimation { Duration = 1.9f };
        rig.Actions["stand"] = "01_stand";
        rig.Actions["attack4"] = "06_attack_bust";
        rig.Actions["die1"] = "07_die";
        var data = new MobData
        {
            MobId = 8800102,
            Spine = new MobSpine
            {
                Rig = "spineboss/8800102/rig.json",
                Actions = new Dictionary<string, string>(rig.Actions),
                Idle = "stand",
                Width = 460,
                Height = 401,
                NoFlip = true,
                Looks = new List<string> { "", "3", "4" },
            },
        };
        var animator = new BossSpineAnimator(rig);
        var mob = new GameObject().Add(new MobArt { Mob = 8800102, Data = data });
        mob.InitSpine(animator);
        return (mob, animator);
    }

    [TestMethod]
    public void Idle_LoopsAndFillsTheRigSize()
    {
        var (mob, animator) = Make();
        Assert.AreEqual("stand", mob.Action);
        Assert.AreEqual("01_stand", animator.AnimationName);
        Assert.AreEqual(460f, mob.BodyWidth);
        Assert.AreEqual(401f, mob.BodyHeight);
        mob.Update(2.5f);
        Assert.AreEqual(0.5f, animator.Time, 1e-5f);
        Assert.AreEqual("stand", mob.Action);
        Assert.IsFalse(animator.Ended);
    }

    [TestMethod]
    public void Hit1_Missing_KeepsTheCurrentAnimation()
    {
        var (mob, animator) = Make();
        mob.Update(0.3f);
        mob.SetAction("hit1");
        Assert.AreEqual("stand", mob.Action);
        Assert.AreEqual("01_stand", animator.AnimationName);
        Assert.AreEqual(0.3f, animator.Time, 1e-5f);
        mob.Update(0.2f);
        Assert.AreEqual(0.5f, animator.Time, 1e-5f);
    }

    [TestMethod]
    public void Move_Missing_PlaysTheIdleWithoutRestartingEveryTick()
    {
        var (mob, animator) = Make();
        mob.SetAction("move");
        Assert.AreEqual("move", mob.Action);
        Assert.AreEqual("01_stand", animator.AnimationName);
        mob.Update(0.25f);
        mob.Update(0.25f);
        Assert.AreEqual(0.5f, animator.Time, 1e-5f);
    }

    [TestMethod]
    public void Attack_EndsBackAtIdle()
    {
        var (mob, animator) = Make();
        mob.SetAction("attack4");
        Assert.AreEqual("06_attack_bust", animator.AnimationName);
        Assert.IsFalse(animator.Loop);
        mob.Update(29f);
        Assert.AreEqual("attack4", mob.Action);
        mob.Update(1.5f);
        Assert.AreEqual("stand", mob.Action);
        Assert.AreEqual("01_stand", animator.AnimationName);
    }

    [TestMethod]
    public void UnknownAction_FallsBackToIdle()
    {
        var (mob, animator) = Make();
        mob.Update(0.4f);
        mob.SetAction("skill9");
        Assert.AreEqual("stand", mob.Action);
        Assert.AreEqual("01_stand", animator.AnimationName);
        Assert.AreEqual(0f, animator.Time, 1e-6f);
    }

    [TestMethod]
    public void Die1_EndsTheOwner()
    {
        var (mob, animator) = Make();
        mob.SetAction("die1");
        Assert.AreEqual("07_die", animator.AnimationName);
        mob.Update(1f);
        Assert.IsFalse(mob.Owner.Dead);
        mob.Update(1f);
        Assert.IsTrue(animator.Ended);
        Assert.IsTrue(mob.Owner.Dead);
        Assert.AreEqual("die1", mob.Action);
    }

    [TestMethod]
    public void Bind_FreezesAndResumesTheCurrentAnimation()
    {
        var (mob, animator) = Make();
        mob.Update(0.25f);
        mob.SetBound(true);
        Assert.AreEqual("stand", mob.Action);
        Assert.AreEqual("01_stand", animator.AnimationName);
        mob.Update(5f);
        Assert.AreEqual(0.25f, animator.Time, 1e-5f);
        Assert.AreEqual(5000f, mob.BoundMs, 1e-3f);
        mob.SetBound(false);
        mob.Update(0.25f);
        Assert.AreEqual(0.5f, animator.Time, 1e-5f);
    }

    // The Zakum body's explosion goes on through a bind (WZ: no stopByBind; the server still lands it), so its picture runs on; the bind's aura counts as always.
    [TestMethod]
    public void Bind_DoesNotStopTheZakumBodysCharge()
    {
        var (mob, animator) = Make();
        mob.SetAction("attack4");
        mob.Update(1f);
        mob.SetBound(true);
        Assert.AreEqual("06_attack_bust", animator.AnimationName);
        mob.Update(5f);
        Assert.AreEqual(6f, animator.Time, 1e-5f);
        Assert.AreEqual(5000f, mob.BoundMs, 1e-3f);
    }

    [TestMethod]
    public void PageAndSlots_FollowTheMobState()
    {
        var (mob, animator) = Make();
        mob.Update(0.25f);
        string animation = animator.AnimationName!;
        float time = animator.Time;
        mob.SetSpinePage("4");
        Assert.AreEqual("4", mob.SpinePage);
        Assert.AreEqual(animation, animator.AnimationName, "a page switch must not change the animation");
        Assert.AreEqual(time, animator.Time, 1e-6f, "a page switch must not move the animation time");
        mob.SetSpineSlot("body", false);
        Assert.IsTrue(animator.IsSlotHidden(0));
        Assert.AreEqual(time, animator.Time, 1e-6f);
        Assert.ThrowsException<InvalidDataException>(() => mob.SetSpinePage("2"));
        Assert.ThrowsException<InvalidDataException>(() => mob.SetSpineSlot("missing", false));
    }

    [TestMethod]
    public void HitBlend_ThreeWindowsStartImmediately()
    {
        var (mob, _) = Make();
        mob.Data.Spine!.HitBlend = new MobHitBlend
        {
            Alpha = 80,
            Red = 255,
            Green = 255,
            Blue = 255,
            LoopCount = 3,
            DelayMs = 200,
            Slots = { "body" },
        };
        mob.TriggerHitBlend();
        Assert.IsTrue(mob.HitBlendOn, "first flash is immediate");
        Assert.AreEqual(600f, mob.HitBlendMs, 1e-4f);
        mob.Update(0.099f);
        Assert.IsTrue(mob.HitBlendOn);
        mob.Update(0.002f);
        Assert.IsFalse(mob.HitBlendOn);
        mob.Update(0.099f);
        Assert.IsTrue(mob.HitBlendOn, "second flash starts at 200 ms");
        mob.Update(0.1f);
        Assert.IsFalse(mob.HitBlendOn);
        mob.Update(0.1f);
        Assert.IsTrue(mob.HitBlendOn, "third flash starts at 400 ms");
        mob.Update(0.1f);
        Assert.IsFalse(mob.HitBlendOn);
        mob.Update(0.1f);
        Assert.IsFalse(mob.HitBlendOn);
        Assert.AreEqual(0f, mob.HitBlendMs, 1e-4f);
    }

    // The generic anchor fallback (T-20261222101454): a Spine mob whose exported
    // skeleton height is 0 (the seven Zakum arms) reads its height from the rig's
    // setup-pose top instead of pinning bars and numbers to its feet. The regen
    // opening rides the generic end-of-action rule back to the idle.
    [TestMethod]
    public void ZeroSpineHeight_FallsBackToTheRigSetupTop_AndRegenEndsAtIdle()
    {
        var rig = new SpineRigData { NoFlip = true };
        rig.Bones.Add(new SpineRigBone { Name = "root", Parent = -1 });
        rig.Bones.Add(new SpineRigBone { Name = "arm", Parent = 0, X = 0, Y = 100 });
        rig.Slots.Add(new SpineRigSlot { Name = "arm", Bone = 1, Attachment = "q" });
        rig.Skins["default"] = new()
        {
            ["arm"] = new()
            {
                ["q"] = new SpineRigAttachment { Type = 0, Vertices = new float[] { 0, 0, 10, 0, 10, 250, 0, 250 } },
            },
        };
        rig.Animations["01_stand"] = new SpineRigAnimation { Duration = 1f };
        rig.Animations["01_create"] = new SpineRigAnimation { Duration = 2f };
        rig.Actions["stand"] = "01_stand";
        rig.Actions["regen"] = "01_create";
        var data = new MobData
        {
            MobId = 8800103,
            Spine = new MobSpine
            {
                Rig = "spineboss/8800103/rig.json",
                Actions = new Dictionary<string, string>(rig.Actions),
                Idle = "stand",
                Width = 100,
                Height = 0,
                NoFlip = true,
                Looks = new List<string> { "" },
            },
        };
        var mob = new GameObject().Add(new MobArt { Mob = 8800103, Data = data });
        mob.InitSpine(new BossSpineAnimator(rig));
        Assert.AreEqual(350f, mob.BodyHeight, 1e-3f, "the setup top (bone 100 + quad 250) stands in for the missing skeleton height");

        mob.SetAction("regen");
        Assert.AreEqual("regen", mob.Action);
        mob.Update(2.1f);
        Assert.AreEqual("stand", mob.Action, "the shaping ends back at the idle");
    }

    // The Type 3 (weighted mesh) branch of the same setup-top walk: every
    // vertex is a count followed by that many (bone, x, y, weight) influences.
    // The loop must advance past every vertex — a vertex that never advances
    // the cursor runs off the end of the array.
    [TestMethod]
    public void SetupTopY_WeightedMesh_WalksEveryVertex()
    {
        var rig = new SpineRigData { NoFlip = true };
        rig.Bones.Add(new SpineRigBone { Name = "root", Parent = -1 });
        rig.Bones.Add(new SpineRigBone { Name = "arm", Parent = 0, X = 0, Y = 100 });
        rig.Slots.Add(new SpineRigSlot { Name = "arm", Bone = 1, Attachment = "m" });
        rig.Skins["default"] = new()
        {
            ["arm"] = new()
            {
                // Vertex 0: one influence, bone 1 at (0, 250) -> y = 100 + 250 = 350.
                // Vertex 1: bone 1 at (0, 100) w=0.5 plus bone 0 at (0, 0) w=0.5
                //           -> y = 200*0.5 + 0*0.5 = 100.
                ["m"] = new SpineRigAttachment
                {
                    Type = 3,
                    Vertices = new float[] { 1, 1, 0, 250, 1, 2, 1, 0, 100, 0.5f, 0, 0, 0, 0.5f },
                },
            },
        };
        Assert.AreEqual(350f, BossSpineRig.SetupTopY(rig), 1e-3f);
    }

    [TestMethod]
    public void FacingRight_MainAndEffectUseTheSameFlipDecision()
    {
        var (mob, _) = Make();
        mob.FacingRight = true;
        // 8800102 has NoFlip=true; the body_attack and puple rigs have NoFlip=false.
        // The effect rig follows the main rig, so both stay unflipped.
        var flips = MushTownGame.MobFlips(mob);
        Assert.IsFalse(flips.Main);
        Assert.AreEqual(flips.Main, flips.Effect);
    }

    [TestMethod]
    public void Effect_PlaysThenClearsWhenEnded()
    {
        var (mob, _) = Make();
        var rig = new SpineRigData();
        rig.Bones.Add(new SpineRigBone { Name = "root", Parent = -1 });
        rig.Animations["fx"] = new SpineRigAnimation { Duration = 2f };
        var effect = new BossSpineAnimator(rig);
        effect.PlayAnimation("fx", false);
        mob.Effect = effect;
        mob.EffectName = "fx";
        mob.Update(1f);
        Assert.IsNotNull(mob.Effect);
        Assert.AreEqual(1f, effect.Time, 1e-4f);
        mob.Update(1f);
        Assert.IsNull(mob.Effect);
        Assert.IsNull(mob.EffectName);
    }
}
