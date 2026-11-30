using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

[TestClass]
public class SkillTests
{
    // Test-only skills: a damaging active and a buff that only relays.
    private const int Slash = 9000001;
    private const int Leap = 9000002;

    // SkillCalc = the panel roll times the skill's percent, then the same
    // defense/min-1 tail. Beginner 2..7 at 150% pins 3..10, a crit 15.
    [TestMethod]
    public void SkillCalc_ScalesPanelRoll()
    {
        Assert.AreEqual(3, Damage.SkillCalc(0.0, 1.0, 0.0, Progression.Beginner, 150, -1));
        Assert.AreEqual(10, Damage.SkillCalc(1.0, 1.0, 0.0, Progression.Beginner, 150, -1));
        Assert.AreEqual(5, Damage.SkillCalc(1.0, 1.0, 0.5, Progression.Beginner, 150, -1));
        Assert.AreEqual(1, Damage.SkillCalc(0.0, 1.0, 0.99, Progression.Beginner, 150, -1));
        Assert.AreEqual(15, Damage.SkillCalc(1.0, 0.0, 0.0, new Build(4, 4, 32, 0, 100), 150, -1));
    }

    [TestMethod]
    public void SkillStrike_Kill_RemovesFromMap()
    {
        using var assets = new TempAssets();
        assets.AddMap(7, """[{"MobId":100000,"X":0,"Cy":100}]""");
        assets.AddMob(100000, 40);
        assets.AddStrikeSkill(Slash);
        var world = new MobWorld(assets.Dir);
        world.EnterMap(7);
        var rng = new Random(4);
        MobWorld.Hit last = world.SkillStrike(7, 0, 100, true, rng, Progression.Beginner, Slash, 150)[0];
        for (int i = 0; i < 10 && last.HpLeft > 0; i++)
            last = world.SkillStrike(7, 0, 100, true, rng, Progression.Beginner, Slash, 150)[0];
        Assert.AreEqual(0, last.HpLeft);
        Assert.AreEqual(0, world.MobsOn(7).Count);
        Assert.AreEqual(0, world.SkillStrike(7, 0, 100, true, rng, Progression.Beginner, Slash, 150).Count);
    }

    // Id routing: a damaging skill judges, a known utility relays, an
    // unknown id fails loud (the client must never send one).
    [TestMethod]
    public void IsDamageSkill_RoutesByTable()
    {
        using var assets = new TempAssets();
        assets.AddStrikeSkill(Slash);
        assets.AddBuffSkill(Leap);
        var world = new MobWorld(assets.Dir);
        Assert.IsTrue(world.IsDamageSkill(Slash));
        Assert.IsFalse(world.IsDamageSkill(Leap));
        Assert.ThrowsException<InvalidDataException>(() => world.IsDamageSkill(999999));
    }

    // Full loop over TCP: a damaging skill is judged (both clients see the
    // skill-tagged hit), and the peer gets the effect relay. The caster
    // plays its own effect live: no echo lands in its queue (it would arrive
    // before its own hit on the same stream, so this read is exact).
    [TestMethod]
    public void Loopback_SkillCast_JudgesAndRelays()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""");
        assets.AddMob(100000, 100000, 0, 35);
        assets.AddStrikeSkill(Slash);
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 9);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 9);
        b.Connect("127.0.0.1", Net.Port + 9);

        a.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.IsTrue(WaitTakeMob(a).Spawn);
        b.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.IsTrue(WaitTakeMob(b).Spawn);
        a.SendSkillCast(Slash, 150);
        var fx = WaitTakeFx(b);
        Assert.AreEqual(a.PlayerId, fx.Attacker);
        Assert.AreEqual(Slash, fx.Skill);
        Assert.AreEqual(9, fx.Map);
        Assert.AreEqual(-50f, fx.X);
        Assert.AreEqual(100f, fx.Y);
        Assert.IsTrue(fx.FacingRight);
        var atA = WaitTakeMob(a);
        var atB = WaitTakeMob(b);
        Assert.IsFalse(atA.Spawn);
        Assert.AreEqual(atA.Uid, atB.Uid);
        Assert.AreEqual(atA.Damage, atB.Damage);
        Assert.AreEqual(Slash, atA.Skill);
        Assert.AreEqual(a.PlayerId, atA.Attacker);
        Assert.AreEqual(35, atA.Exp);
        Assert.IsFalse(a.TryTakeFx(out _)); // no echo for the caster
    }

    // A zero-damage skill moves on the caster's own screen: the server relays the
    // effect and judges nothing. The kill below proves it: a phantom
    // hit would land in the queue ahead of the killing blow.
    [TestMethod]
    public void Loopback_UtilitySkill_RelaysOnly()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""");
        assets.AddMob(100000, 40);
        assets.AddStrikeSkill(Slash);
        assets.AddBuffSkill(Leap); // known id, zero damage: relay-only
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 10);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 10);
        b.Connect("127.0.0.1", Net.Port + 10);

        a.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.IsTrue(WaitTakeMob(a).Spawn);
        b.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.IsTrue(WaitTakeMob(b).Spawn);
        a.SendBuild(new Build(99, 99, 99, 0, 0)); // the slash below one-shots
        a.SendSkillCast(Leap, 0);
        var fx = WaitTakeFx(b);
        Assert.AreEqual(a.PlayerId, fx.Attacker);
        Assert.AreEqual(Leap, fx.Skill);
        a.SendSkillCast(Slash, 150);
        Assert.AreEqual(Slash, WaitTakeFx(b).Skill);
        Assert.AreEqual(0, WaitTakeMob(b).HpLeft); // first hit is the kill: the utility skill judged nothing
        Assert.AreEqual(0, WaitTakeMob(a).HpLeft);
        Assert.IsFalse(a.TryTakeFx(out _)); // no echo for the caster either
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

    private static SkillFxEvent WaitTakeFx(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeFx(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a skill effect");
        throw new InvalidOperationException("unreachable");
    }
}
