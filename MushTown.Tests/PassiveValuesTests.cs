using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

// R11 (T-20261130154409): the passive numbers of the Build are one list of (skill, name, value): the container, the wire and the proof that a new passive needs no change in Build, NetClient or GameStats.
[TestClass]
public class PassiveValuesTests
{
    // A passive that exists only in this test: its main class gives its number, and nothing else in the game knows it.
    private const int FakeId = 9990101;
    private const int FakeOtherJobId = 9990102;
    private const int FakeNoJobId = 9990103;

    [Skill(FakeId, StatTables.FirePoisonMage, Hidden = true)]
    private sealed class FakePassive : SkillDef
    {
        public static readonly PassiveKey Chance = new(FakeId, "chance");
        public static readonly PassiveKey Power = new(FakeId, "power");

        public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) =>
            new[] { (Chance, (int)wz.Value("prop", wz.MaxLevel)), (Power, (int)wz.Value("x", wz.MaxLevel)) };
    }

    [Skill(FakeOtherJobId, 999, Hidden = true)]
    private sealed class FakeOtherJobPassive : SkillDef
    {
        public static readonly PassiveKey Chance = new(FakeOtherJobId, "chance");

        public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (Chance, 7) };
    }

    [Skill(FakeNoJobId, 0, Hidden = true)]
    private sealed class FakeLinkPassive : SkillDef
    {
        public static readonly PassiveKey Chance = new(FakeNoJobId, "chance");

        public override IEnumerable<(PassiveKey Key, int Value)> Passives(WzSkillData wz) => new[] { (Chance, 9) };
    }

    private static SkillRegistry FakeRegistry() => SkillRegistry.From(new[] { typeof(FakePassive), typeof(FakeOtherJobPassive), typeof(FakeLinkPassive) });

    private static Dictionary<int, WzSkillData> FakeTable()
    {
        var fake = new WzSkillData { SkillId = FakeId, MaxLevel = 5 };
        fake.Common["prop"] = SkillFormula.Levels("10*x", 5);
        fake.Common["x"] = SkillFormula.Levels("x+1", 5);
        return new() { [FakeId] = fake, [FakeOtherJobId] = new WzSkillData { SkillId = FakeOtherJobId, MaxLevel = 1 }, [FakeNoJobId] = new WzSkillData { SkillId = FakeNoJobId, MaxLevel = 1 } };
    }

    [TestMethod]
    public void Get_OfANumberThatIsNotThere_Is0()
    {
        Assert.AreEqual(0, default(PassiveValues).Get(Ignite.Prop));
        Assert.AreEqual(0, new Build().Passive(Ignite.Prop));
        Assert.AreEqual(0, new Build().WithPassive(MeteorPassive.Prop, 5).Passive(Ignite.Prop));
    }

    // With sets, replaces and (value 0) takes away; the Builds that hold the same numbers are equal whatever order the numbers were put in.
    [TestMethod]
    public void With_SetsReplacesAndRemoves_AndEqualityIgnoresTheOrder()
    {
        var a = new Build().WithPassive(Ignite.Prop, 50).WithPassive(MeteorPassive.Prop, 60);
        var b = new Build().WithPassive(MeteorPassive.Prop, 60).WithPassive(Ignite.Prop, 50);
        Assert.AreEqual(a, b);
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        Assert.AreEqual(100, a.WithPassive(Ignite.Prop, 100).Passive(Ignite.Prop));
        Assert.AreEqual(new Build().WithPassive(MeteorPassive.Prop, 60), a.WithPassive(Ignite.Prop, 0));
        Assert.AreEqual(new Build(), new Build().WithPassive(Ignite.Prop, 0));
        Assert.AreNotEqual(a, a.WithPassive(Ignite.Prop, 51));
    }

    [TestMethod]
    public void Wire_WriteThenRead_GivesTheSameBuild()
    {
        var build = new Build(1_000_000_001L, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17).WithPassive(Ignite.Prop, 25).WithPassive(FakePassive.Chance, 3).WithPassive(MistEruption.PoisonMistDot, 300);
        foreach (var sent in new[] { build, new Build(4, 4, 32, 0, 0) })
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) Net.WriteBuild(w, sent);
            ms.Position = 0;
            using var r = new BinaryReader(ms);
            Assert.AreEqual(sent, Net.ReadBuild(r));
            Assert.AreEqual(ms.Length, ms.Position, "the read ends where the write ended");
        }
    }

    // Each skill gives its own numbers from its WZ node; only the skills of the character's job (or job 0) count.
    [TestMethod]
    public void SkillPassives_GatherTheNumbersOfTheSkillsOfTheJob()
    {
        var mage = SkillPassives.For(FakeRegistry(), StatTables.FirePoisonMage, FakeTable());
        Assert.AreEqual(50, mage.Get(FakePassive.Chance)); // prop 10 x 5
        Assert.AreEqual(6, mage.Get(FakePassive.Power)); // x + 1 at level 5
        Assert.AreEqual(9, mage.Get(FakeLinkPassive.Chance)); // job 0: every job has it
        Assert.AreEqual(0, mage.Get(FakeOtherJobPassive.Chance)); // another job's skill is not the mage's
        var other = SkillPassives.For(FakeRegistry(), 1, FakeTable());
        Assert.AreEqual(0, other.Get(FakePassive.Chance));
        Assert.AreEqual(9, other.Get(FakeLinkPassive.Chance));
    }

    // The proof that a new passive changes nothing in Build, NetClient or GameStats: a skill that only gives its numbers in its own class (the fake above) has them gathered the way the client
    // gathers them (SkillPassives.For), sent by SendBuild and held by the server, which reads them by the key.
    [TestMethod]
    public void Loopback_ANewPassive_ReachesTheServer_WithNoChangeInBuildOrTheWire()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 131);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", Net.Port + 131);
        var build = new Build(99, 99, 99, 0, 0) with { Passives = SkillPassives.For(FakeRegistry(), StatTables.FirePoisonMage, FakeTable()) };
        a.SendBuild(build);
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var players = ((MobWorld)typeof(GameServer).GetField("_mobs", priv)!.GetValue(server)!).Players;
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!;
        Build got = default;
        for (int i = 0; i < 500; i++)
        {
            lock (mobLock)
                if (players.TryGetBuild(a.PlayerId, out got)) break;
            Thread.Sleep(10);
        }
        Assert.AreEqual(build, got);
        Assert.AreEqual((50, 6, 9), (got.Passive(FakePassive.Chance), got.Passive(FakePassive.Power), got.Passive(FakeLinkPassive.Chance)));
    }
}
