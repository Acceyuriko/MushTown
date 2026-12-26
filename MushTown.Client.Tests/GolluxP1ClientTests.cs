using System.Reflection;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class GolluxP1ClientTests
{
    private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestMethod]
    public void TryApplyStatus_IgnoreResist_SkipsResistanceCutButRespectsInvincibleAndWill()
    {
        var chara = new CharaSlot { Hp = 1000, Mp = 1000 };

        // Status resistance normally cuts duration; ignoreResist=true keeps full baseMs.
        var normal = new Fighter();
        Assert.IsTrue(normal.TryApplyStatus(statusResistance: 100, baseMs: 2000, chara, null, 0, 1000, out int cutMs, ignoreResist: false));
        Assert.IsTrue(cutMs < 2000, $"expected resistance reduction, got {cutMs}");
        Assert.IsTrue(normal.TryApplyStatus(statusResistance: 100, baseMs: 2000, chara, null, 0, 1000, out int fullMs, ignoreResist: true));
        Assert.AreEqual(2000, fullMs);

        // Active invincibility (ReviveInvincibleMs) still blocks even with ignoreResist=true.
        var inv = new Fighter { ReviveInvincibleMs = 2000 };
        Assert.IsFalse(inv.TryApplyStatus(100, 2000, chara, null, 0, 1000, out _, ignoreResist: true));

        // Will of Erda (StatusImmune) still blocks even with ignoreResist=true.
        var will = new Fighter();
        var willWz = new WzSkillData
        {
            SkillId = WzSkillData.WillOfErda,
            Kind = WzSkillData.KindBuff,
            Common = new() { ["time"] = [3] },
        };
        Assert.IsTrue(will.TryCastTimedBuff(new SkillCost(), chara, willWz, 1));
        Assert.IsTrue(will.StatusImmune);
        Assert.IsFalse(will.TryApplyStatus(100, 2000, chara, null, 0, 1000, out _, ignoreResist: true));
    }

    [TestMethod]
    public void StepPull_ClampsToGroundAndKeepsFractionalMs_AndSilentHealRequiresLiveBoss()
    {
        using var game = new MushTownGame(new ShotOptions { Path = "test.jpg" }, false, null, quiet: true);
        var mover = (PlayerMover)typeof(MushTownGame).GetField("_mover", Priv)!.GetValue(game)!;
        mover.Ground = new FootholdItem { X1 = -200, Y1 = 62, X2 = 200, Y2 = 62, Layer = 4 };
        mover.X = -180;
        mover.Y = 62;

        // Start pull past the right platform edge with fractional ms steps.
        game.StartPull(toX: 500, ms: 2000);
        Assert.IsTrue(game.Pulling);
        game.StepPull(0.5f);
        float xAfterHalf = mover.X;
        Assert.IsTrue(xAfterHalf > -180f, "fractional dtMs must advance pull without truncation");
        game.StepPull(5000f);
        Assert.AreEqual(200f, mover.X, 0.001f, "pull must clamp to current Ground right endpoint");

        // Silent boss HP sync via ApplyHit(damage: 0, dot: true): updates live mob, ignores dead mob.
        var mobs = (Dictionary<int, MobArt>)typeof(MushTownGame).GetField("_mobs", Priv)!.GetValue(game)!;
        var art = new MobArt { Mob = GolluxData.P1JawMob, MaxHp = 1000, Hp = 700, Data = new MobData { MobId = GolluxData.P1JawMob, MaxHp = 1000 } };
        mobs[9001] = art;
        var applyHit = typeof(MushTownGame).GetMethod("ApplyHit", Priv)!;
        applyHit.Invoke(game, new object[] { 9001, 0L, 800L, false, 0L, 0, false, true, 0, true });
        Assert.AreEqual(800L, art.Hp);

        art.Hp = 0;
        applyHit.Invoke(game, new object[] { 9001, 0L, 900L, false, 0L, 0, false, true, 0, true });
        Assert.AreEqual(0L, art.Hp, "dead mob must ignore silent heal sync");
    }
}
