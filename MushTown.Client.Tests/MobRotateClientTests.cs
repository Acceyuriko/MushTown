using System.Text.Json;
using MushTown.Client;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261230002333: a type-7 attack effect turns around its origin from
// rotateMinAngle to rotateMaxAngle over its play; specialDieAction 1 plays dieF
// and its end kills the view; a Hurt carrying a status stuns through ApplyHurt.
[TestClass]
public sealed class MobRotateClientTests
{
    private static MobData RealMob(int id) =>
        JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(MushTownGame.AssetsDir, "mob", $"{id}.json")))!;

    // AreaWarningArt's type-7 turn: the angle starts at the min, is the middle at
    // half the play, and an effect without the rotate fields does not turn.
    [TestMethod]
    public void AreaWarningArt_Type7Turn_AdvancesFromMinToMax()
    {
        var frames = Enumerable.Range(0, 12).Select(_ => new MobFrame { Image = "", Delay = 90 }).ToList();
        var art = new GameObject().Add(new AreaWarningArt { Frames = frames, RotateFromDeg = 15, RotateToDeg = 30 });
        Assert.AreEqual(15f, art.AngleDeg(), 1e-4);
        art.Update(0.54f); // 540 of the 1080 ms play
        Assert.AreEqual(22.5f, art.AngleDeg(), 1e-3);
        art.Update(0.54f); // the play ends
        Assert.IsTrue(art.Owner.Dead, "the effect goes when its frames end");
        var plain = new GameObject().Add(new AreaWarningArt { Frames = frames });
        Assert.AreEqual(0f, plain.AngleDeg(), "an effect without the rotate fields does not turn");
    }

    // The game's effect for a real type-7 attack1 takes the mob JSON's rotate fields
    // (15 -> 30) and turns with the played time; the effect waits effectAfter first.
    [TestMethod]
    public void ApplyMobAction_Type7_SetsTheTurn_FromTheMobJson()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        mobs[1] = new GameObject().Add(new MobArt { Mob = 8641053, Data = RealMob(8641053), X = 100, Y = 200, Hp = 100, MaxHp = 100 });
        TestGame.Call(game, "ApplyMobAction", new MobActionEvent(1, "attack1", -1));
        var art = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings").Single(a => a.Uid == 1);
        Assert.IsFalse(art.FacingRight, "the action faces left");
        Assert.AreEqual(15f, art.RotateFromDeg);
        Assert.AreEqual(30f, art.RotateToDeg);
        Assert.AreEqual(720f, art.WaitMs, "WZ effectAfter 720");
        Assert.AreEqual(15f, art.AngleDeg(), 1e-4);
        art.Update(0.72f); // the wait ends and the play starts
        art.Update(0.54f); // 540 of the 1080 ms play
        Assert.AreEqual(22.5f, art.AngleDeg(), 1e-3, "the angle advances with the play");
    }

    // SpecialDieAction 1 and dieF frames select dieF at a lethal hit; an ordinary mob
    // keeps die1; playing dieF to its end kills the view.
    [TestMethod]
    public void ApplyHit_Death_PlaysDieF_OnlyForSpecialDieMob()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        foreach (var (uid, mobId) in new[] { (1, 8645011), (2, 8641053) })
        {
            var m = new GameObject().Add(new MobArt { Mob = mobId, Data = RealMob(mobId), Hp = 100, MaxHp = 100 });
            m.SetAction(m.Idle);
            mobs[uid] = m;
            TestGame.Call(game, "ApplyHit", uid, 100L, 0L, false, 0L, 0, false, true, 0, false);
        }
        Assert.AreEqual("dieF", mobs[1].Action, "specialDieAction 1 with dieF plays dieF");
        Assert.AreEqual("die1", mobs[2].Action, "an ordinary mob keeps die1");
        Assert.IsFalse(mobs[1].Owner.Dead, "dieF is still playing");
        for (int i = 0; i < 400 && !mobs[1].Owner.Dead; i++) mobs[1].Update(0.016f);
        Assert.IsTrue(mobs[1].Owner.Dead, "playing dieF to its end kills the view");
    }

    // The type-7 frame turns around its WZ origin, mirrored around the picture when the effect faces right:
    // MonoGame's flip turns the texture only, not the anchor.
    [TestMethod]
    public void AreaWarningArt_DrawOrigin_MirrorsForTheRightFacing()
    {
        var frame = new MobFrame { Image = "", Delay = 90, OriginX = 20, OriginY = 30 };
        var art = new GameObject().Add(new AreaWarningArt { Frames = new List<MobFrame> { frame }, FacingRight = true });
        var right = art.DrawOrigin(frame, 100);
        Assert.AreEqual(80f, right.X, "right-facing: the origin is mirrored around the picture");
        Assert.AreEqual(30f, right.Y, "the Y origin is not mirrored");
        art.FacingRight = false;
        var left = art.DrawOrigin(frame, 100);
        Assert.AreEqual(20f, left.X, "left-facing: the WZ origin as it is");
        Assert.AreEqual(30f, left.Y);
    }

    // A Hurt carrying Stun 3000 (8643007's second slot) stuns the character through
    // the real ApplyHurt: the blow lands and the status follows it.
    [TestMethod]
    public void ApplyHurt_WithStunStatus_StunsThePlayer()
    {
        var chara = new CharaSlot { Name = "hero", Level = 200, Job = StatTables.FirePoisonMage, Hp = 1_000_000, Mp = 1_000_000 };
        using var game = TestGame.Loaded("mob-rotate-stun.png", chara);
        var map = new MapData
        {
            Info = new MapInfo { VrLeft = -1000, VrTop = -1000, VrRight = 1000, VrBottom = 500 },
            Footholds = { new FootholdItem { X1 = -900, Y1 = 0, X2 = 900, Y2 = 0 } },
        };
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(2000000, map);
        TestGame.Call(game, "RefreshStats");
        TestGame.Call(game, "LoadMob", 8643007);
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        long hp = chara.Hp;
        bool dead = (bool)TestGame.Call(game, "ApplyHurt", 1000L, 1, 8643007, 1.0, PlayerStatus.Stun, 3000)!;
        Assert.IsFalse(dead, "the hit is not lethal");
        Assert.IsTrue(chara.Hp < hp, "the blow lands");
        Assert.IsTrue(fighter.Stunned, "the Stun status lands with the blow");
        int cut = StatDisplay.StatusReductionPct((int)TestGame.Get<StatSnapshot>(game, "_stats").Additive(StatKey.STATUS_RESISTANCE));
        Assert.AreEqual(3000f * (100 - cut) / 100f, fighter.StunLeftMs, 1e-3, "3 s cut by the character's status resistance");
    }
}
