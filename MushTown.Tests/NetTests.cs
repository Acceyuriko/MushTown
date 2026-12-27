using System.Net;
using System.Net.Sockets;
using System.Reflection;
using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Tests;

[TestClass]
public sealed class NetTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Encode_State_RoundtripsAllFields()
    {
        byte[] frame = Net.Encode(Net.State, w =>
        {
            w.Write(7);
            w.Write(10000);
            w.Write(12.5f);
            w.Write(-3.25f);
            w.Write(Net.ActWalk);
            w.Write((byte)2);
            w.Write((byte)1);
            w.Write((byte)3);
        });

        Assert.AreEqual(25, frame.Length); // 4 header + 1 type + 20 body
        Assert.AreEqual(21, BitConverter.ToInt32(frame, 0));
        var payload = new NetReader().Feed(frame, frame.Length).Single();
        Assert.AreEqual(Net.State, payload[0]);
        Assert.AreEqual(7, BitConverter.ToInt32(payload, 1));
        Assert.AreEqual(10000, BitConverter.ToInt32(payload, 5));
        Assert.AreEqual(12.5f, BitConverter.ToSingle(payload, 9));
        Assert.AreEqual(-3.25f, BitConverter.ToSingle(payload, 13));
        Assert.AreEqual(Net.ActWalk, payload[17]);
        Assert.AreEqual(2, payload[18]);
        Assert.AreEqual(1, payload[19]);
        Assert.AreEqual(3, payload[20]);
    }

    [TestMethod]
    public void Appearance_RoundtripsAllFields()
    {
        var look = new AppearanceEvent(7, 4, 30020, 20000,
            new[] { 1701000, 1040001 }, new[] { 1302007, 1040015 });
        byte[] frame = Net.AppearanceFrame(look);
        var payload = new NetReader().Feed(frame, frame.Length).Single();
        Assert.AreEqual(Net.Appearance, payload[0]);

        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var r = new BinaryReader(ms);
        int id = r.ReadInt32();
        var got = Net.ReadAppearance(r, id);
        Assert.AreEqual(look.Id, got.Id);
        Assert.AreEqual(look.Skin, got.Skin);
        Assert.AreEqual(look.Hair, got.Hair);
        Assert.AreEqual(look.Face, got.Face);
        CollectionAssert.AreEqual(look.CashWorn, got.CashWorn);
        CollectionAssert.AreEqual(look.Equips, got.Equips);
    }

    [TestMethod]
    public void Reader_SplitHeader_WaitsForRest()
    {
        var reader = new NetReader();
        byte[] frame = Net.Encode(Net.Leave, w => w.Write(3));

        Assert.AreEqual(0, reader.Feed(frame, 2).Count());
        Assert.AreEqual(0, reader.Feed(frame[2..4], 2).Count());
        var payload = reader.Feed(frame[4..], frame.Length - 4).Single();
        Assert.AreEqual(Net.Leave, payload[0]);
        Assert.AreEqual(3, BitConverter.ToInt32(payload, 1));
    }

    [TestMethod]
    public void Reader_TwoFramesInOneFeed_YieldsBoth()
    {
        byte[] a = Net.Encode(Net.Leave, w => w.Write(1));
        byte[] b = Net.Encode(Net.Leave, w => w.Write(2));
        byte[] both = a.Concat(b).ToArray();

        var payloads = new NetReader().Feed(both, both.Length).ToList();
        Assert.AreEqual(2, payloads.Count);
        Assert.AreEqual(1, BitConverter.ToInt32(payloads[0], 1));
        Assert.AreEqual(2, BitConverter.ToInt32(payloads[1], 1));
    }

    [TestMethod]
    public void Reader_BadLength_ThrowsLoud()
    {
        var reader = new NetReader();
        Assert.ThrowsException<InvalidDataException>(() =>
            reader.Feed(BitConverter.GetBytes(5000), 4).ToList());
        Assert.ThrowsException<InvalidDataException>(() =>
            new NetReader().Feed(BitConverter.GetBytes(0), 4).ToList());
    }

    [TestMethod]
    public void Loopback_TwoClientsExchangeStates()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        Assert.AreNotEqual(a.PlayerId, b.PlayerId);

        a.SendState(10000, 10, 20, Net.ActWalk, 1, true);
        var atB = WaitTake(b);
        Assert.IsFalse(atB.Gone);
        Assert.AreEqual(a.PlayerId, atB.Id);
        Assert.AreEqual(10000, atB.Map);
        Assert.AreEqual(10f, atB.X);
        Assert.AreEqual(20f, atB.Y);
        Assert.AreEqual(Net.ActWalk, atB.Action);
        Assert.AreEqual(1, atB.Frame);
        Assert.IsTrue(atB.FacingRight);

        b.SendState(10000, 30, 40, Net.ActJump, 0, false);
        var atA = WaitTake(a);
        Assert.AreEqual(b.PlayerId, atA.Id);
        Assert.AreEqual(10000, atA.Map);
        Assert.AreEqual(30f, atA.X);
        Assert.AreEqual(Net.ActJump, atA.Action);

        // the three swings, the newest last, must pass the filter too (pins the Enqueue bound)
        foreach (byte swing in new[] { Net.ActSwing, Net.ActSwingO2, Net.ActSwingO3 })
        {
            b.SendState(10000, 31, 41, swing, 0, true);
            Assert.AreEqual(swing, WaitTake(a).Action);
        }
    }

    // The see-through flag (Ethereal Form) rides the State, beside the facing: the peer gets both, in every combination, and the server still reads the facing of a State that carries the flag.
    // The State is sent every frame, so a flag that changes (Ethereal over, or the key again) reaches the peer with the next State.
    [TestMethod]
    public void Loopback_StateFlags_DeadFadedAndFacingRemainIndependent()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var sender = new NetClient(_ => { });
        using var receiver = new NetClient(_ => { });
        sender.Connect("127.0.0.1", server.Port);
        receiver.Connect("127.0.0.1", server.Port);
        foreach (bool dead in new[] { false, true })
            foreach (bool faded in new[] { false, true })
                foreach (bool facing in new[] { false, true })
                {
                    sender.SendState(10000, 10, 20, Net.ActJump, 0, facing, faded, dead);
                    var state = WaitTake(receiver);
                    Assert.AreEqual(dead, state.Dead);
                    Assert.AreEqual(faded, state.Faded);
                    Assert.AreEqual(facing, state.FacingRight);
                }
        byte[] frame = Net.Encode(Net.State, w =>
        {
            w.Write(sender.PlayerId); w.Write(10000); w.Write(10f); w.Write(20f);
            w.Write(Net.ActJump); w.Write((byte)0); w.Write((byte)(Net.StateFacing | Net.StateFaded | Net.StateDead)); w.Write((byte)0);
        });
        Assert.AreEqual(25, frame.Length);
        Assert.AreEqual(21, BitConverter.ToInt32(frame, 0));
        Assert.AreEqual(7, frame[^2]);
    }

    [TestMethod]
    public void Loopback_StateFlags_FadedRidesWithTheFacing()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        foreach (var (facing, faded) in new[] { (true, true), (false, true), (true, false), (false, false) })
        {
            a.SendState(10000, 10, 20, Net.ActAlert, 1, facing, faded);
            var seen = WaitTake(b);
            Assert.AreEqual(facing, seen.FacingRight, $"facing {facing}, faded {faded}");
            Assert.AreEqual(faded, seen.Faded, $"facing {facing}, faded {faded}");
            Assert.AreEqual(Net.ActAlert, seen.Action, "the pose of the cast rides the same State");
        }
        a.SendState(10000, 10, 20, Net.ActStand, 0, true);
        Assert.IsFalse(WaitTake(b).Faded, "a State without the flag: opaque again at once");
        foreach (var (stunned, slowed) in new[] { (true, false), (false, true), (true, true), (false, false) }) // T-20261222220531: the head animations
        {
            a.SendState(10000, 10, 20, Net.ActStand, 0, true, stunned: stunned, slowed: slowed);
            var seen = WaitTake(b);
            Assert.AreEqual((stunned, slowed, false, false), (seen.Stunned, seen.Slowed, seen.Faded, seen.Dead));
        }
        foreach (var (poisoned, blinded, hit) in new[] { (true, false, 1), (false, true, 4), (true, true, 0), (false, false, 0) }) // T-20261224201227: the second byte
        {
            int mob = hit == 0 ? 0 : Net.StateHitBase + hit;
            a.SendState(10000, 10, 20, Net.ActStand, 0, true, more: (byte)((poisoned ? Net.StatePoison : 0) | (blinded ? Net.StateBlind : 0) | hit << Net.StateHitShift));
            var seen = WaitTake(b);
            Assert.AreEqual((poisoned, blinded, mob), (seen.Poisoned, seen.Blinded, seen.MinionHit));
        }
    }

    // The server reads only the facing bit of the flags byte: a State that faces left and carries the see-through flag still swings left (the mob stands to the left; read as "faces right" the swing finds no one).
    [TestMethod]
    public void Loopback_FadedState_ServerStillReadsTheFacing()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1_000_000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        a.SendState(9, 50, 100, Net.ActStand, 0, false, faded: true);
        Assert.IsTrue(WaitTakeMob(a).Spawn);
        a.SendAttack();
        var hit = WaitTakeMob(a);
        Assert.IsFalse(hit.Spawn);
        Assert.AreEqual(a.PlayerId, hit.Attacker);
    }

    // Empirical Knowledge on the wire: two players hit the same mob, each proc is a MarkStack that goes only to its own owner.
    [TestMethod]
    public void Loopback_MarkStacks_GoOnlyToTheOwner()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-1000,"Y1":100,"X2":1000,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1_000_000_000, 0.5, 0, speed: 1, level: 200);
        var mark = new WzSkillData { SkillId = WzSkillData.EmpiricalKnowledge, MaxLevel = 9, Kind = WzSkillData.KindPassive };
        mark.Common["x"] = SkillFormula.Levels("3", 9);
        mark.Common["time"] = SkillFormula.Levels("10", 9);
        mark.Common["prop"] = SkillFormula.Levels("13+2*x", 9);
        mark.Common["y"] = SkillFormula.Levels("u(x/2)", 9);
        mark.Common["w"] = SkillFormula.Levels("u(x/2)", 9);
        assets.AddWzSkill(mark);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        var build = new Build(1000, 100, 200, 0, 0, Level: 200, WeaponType: (int)WeaponType.ShortStaff).WithPassive(EmpiricalKnowledge.Prop, 100);
        a.SendBuild(build);
        b.SendBuild(build);
        a.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);
        Assert.IsTrue(WaitTakeMob(a).Spawn); // the mob is planted before the swing
        b.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.AreEqual(b.PlayerId, WaitTake(a).Id);
        Assert.IsTrue(WaitTakeMob(b).Spawn);

        a.SendAttack();
        b.SendAttack();
        MarkEvent markOnA = default, markOnB = default;
        bool gotA = false, gotB = false;
        for (int i = 0; i < 500 && (!gotA || !gotB); i++)
        {
            if (!gotA) gotA = a.TryTake<MarkEvent>(out markOnA);
            if (!gotB) gotB = b.TryTake<MarkEvent>(out markOnB);
            if (!gotA || !gotB) Thread.Sleep(10);
        }
        Assert.IsTrue(gotA, "A must get its own mark");
        Assert.IsTrue(gotB, "B must get its own mark");
        Assert.IsTrue(markOnA.Stacks >= 1);
        Assert.IsTrue(markOnB.Stacks >= 1);
        Assert.IsFalse(a.TryTake<MarkEvent>(out _), "A must not see B's mark");
        Assert.IsFalse(b.TryTake<MarkEvent>(out _), "B must not see A's mark");
    }

    // The Build message on the wire: a client sends a Build with a different number in every field and in every passive number, and the server must hold the same Build
    // (the stats, then the passive numbers as a count and (skill, name, value) each; the server drops a body that does not read to its end, so a layout mismatch fails here).
    // The host and the joiner must be the same version: the layout is the code of Net.WriteBuild and Net.ReadBuild.
    [TestMethod]
    public void Loopback_Build_EveryFieldArrivesAtTheServer()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        var build = new Build(
            Str: 1_000_000_001L, Dex: 2_000_000_002L, WeaponAtk: 3_000_000_003L, DmgPct: 4, CritPct: 5, BossPct: 6, NormalPct: 7, FinalDamagePct: 8.25,
            CritDamage: 9, IedPct: 10.75, Level: 11, WeaponType: 12, SkillMasteryPct: 14, IgnoreElemPct: 21, MagicDmgPct: 22, DotTimePct: 23, DotFinalPct: 24)
            .WithPassive(ElementalWeakness.Prop, 13).WithPassive(MpEater.Prop, 15).WithPassive(MpEater.Pct, 16).WithPassive(MpEater.BossPct, 17).WithPassive(ElementalDrain.Pct, 18)
            .WithPassive(ElementalDrain.Max, 19).WithPassive(EmpiricalKnowledge.Prop, 20).WithPassive(MushTown.Skills.Ignite.Prop, 25).WithPassive(FerventDrain.Pct, 26)
            .WithPassive(MistEruption.PoisonMistDot, 27).WithPassive(MeteorPassive.Prop, 28);
        a.SendBuild(build);
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var players = ((MobWorld)typeof(GameServer).GetField("_mobs", priv)!.GetValue(server)!).Players; // the builds live in the world's players (R3)
        object mobLock = typeof(GameServer).GetField("_mobLock", priv)!.GetValue(server)!; // the server's own lock for the players
        Build got = default;
        for (int i = 0; i < 500; i++)
        {
            lock (mobLock)
                if (players.TryGetBuild(a.PlayerId, out got)) break;
            Thread.Sleep(10);
        }
        Assert.AreEqual(build, got);
        var localCombat = build with { Str = 1000, Dex = 500, WeaponAtk = 1000 };
        var serverCombat = got with { Str = 1000, Dex = 500, WeaponAtk = 1000 };
        var localDamage = DamageChain.Calculate(localCombat, 0.7, 0.4, 0.9, 11);
        Assert.AreEqual(localDamage, DamageChain.Calculate(serverCombat, 0.7, 0.4, 0.9, 11));
        var rounded = localCombat with { FinalDamagePct = 8, IedPct = 11 };
        Assert.AreNotEqual(localDamage.TotalDamage, DamageChain.Calculate(rounded, 0.7, 0.4, 0.9, 11).TotalDamage);
        // every passive number arrives with the value it was sent with
        CollectionAssert.AreEqual(
            new[] { 13, 15, 16, 17, 18, 19, 20, 25, 26, 27, 28 },
            new[]
            {
                got.Passive(ElementalWeakness.Prop), got.Passive(MpEater.Prop), got.Passive(MpEater.Pct), got.Passive(MpEater.BossPct), got.Passive(ElementalDrain.Pct), got.Passive(ElementalDrain.Max),
                got.Passive(EmpiricalKnowledge.Prop), got.Passive(MushTown.Skills.Ignite.Prop), got.Passive(FerventDrain.Pct), got.Passive(MistEruption.PoisonMistDot), got.Passive(MeteorPassive.Prop),
            });
    }

    // Both combat paths have the same fixed damage range: their separate random rolls cannot affect the result.
    [TestMethod]
    public void Loopback_FractionalBuild_LocalAndServerSwingsMatch()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-300,"Y1":100,"X2":300,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1_000_000, 0.5, speed: 1, level: 200);
        var build = new Build(1, 1, 1667, 0, 0, FinalDamagePct: 41.45, IedPct: 52.75, Level: 200, SkillMasteryPct: 79);
        var prepared = DamageChain.Prepare(build, 0.5, 200);
        Assert.AreEqual(prepared.MinPanel, prepared.MaxPanel);
        Assert.IsTrue(prepared.MaxPanel > 0);

        var local = new MobWorld(assets.Dir);
        local.EnterMap(9);
        var localHit = local.Strike(9, -50, 100, true, new Random(1), build).Single();

        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var client = new NetClient(_ => { });
        client.Connect("127.0.0.1", server.Port);
        client.SendBuild(build);
        client.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.IsTrue(WaitTakeMob(client).Spawn);
        client.SendAttack();
        var serverHit = WaitTakeMob(client);
        Assert.IsFalse(serverHit.Spawn);
        Assert.AreEqual(localHit.Damage, serverHit.Damage);
        Assert.AreEqual(118L, serverHit.Damage);
    }

    // Teleport on the wire: the caster sends its new place (State) and then the cast. The position the peer receives
    // and the effect it is told to play are both the landing, not the place the caster left.
    [TestMethod]
    public void Loopback_Teleport_PeerSeesTheLandingAndTheEffectThere()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        var teleport = new WzSkillData { SkillId = WzSkillData.Teleport, MaxLevel = 1, Kind = WzSkillData.KindActive };
        teleport.Common["mpCon"] = SkillFormula.Levels("1", 1);
        assets.AddWzSkill(teleport);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(10000, 100, 215, Net.ActStand, 0, true);
        Assert.AreEqual(100f, WaitTake(b).X);
        a.SendState(10000, 230, 215, Net.ActStand, 0, true); // the landing, 130 px away, in one step
        a.SendSkillCast(WzSkillData.Teleport, 0);
        Assert.AreEqual(230f, WaitTake(b).X);
        SkillFxEvent fx = default;
        for (int i = 0; i < 500 && !b.TryTakeFx(out fx); i++) Thread.Sleep(10);
        Assert.AreEqual(WzSkillData.Teleport, fx.Skill);
        Assert.AreEqual(230f, fx.X);
        Assert.AreEqual(215f, fx.Y);
        Assert.IsFalse(a.TryTakeFx(out _)); // the caster draws its own effect
    }

    // Rope Lift on the wire: the caster sends its target height as the cast's pct, and the peer's cast message carries it (Arg) so the peer can put the hook there.
    [TestMethod]
    public void Loopback_RopeLift_PeerGetsTheTargetHeight()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        var rope = new WzSkillData { SkillId = WzSkillData.RopeLift, MaxLevel = 1, Kind = WzSkillData.KindActive };
        assets.AddWzSkill(rope);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(10000, 100, 215, Net.ActStand, 0, true);
        Assert.AreEqual(215f, WaitTake(b).Y);
        a.SendSkillCast(WzSkillData.RopeLift, -85);
        SkillFxEvent fx = default;
        for (int i = 0; i < 500 && !b.TryTakeFx(out fx); i++) Thread.Sleep(10);
        Assert.AreEqual(WzSkillData.RopeLift, fx.Skill);
        Assert.AreEqual(100f, fx.X);
        Assert.AreEqual(215f, fx.Y);
        Assert.AreEqual(-85, fx.Arg);
        Assert.IsFalse(a.TryTakeFx(out _)); // the caster draws its own
    }

    // Mana Wave over the net: the boost is a SkillCast (the effect at the caster's place) and the flight and the slow fall are
    // the ordinary State messages of every frame, so a peer sees the feet go up and then come down slowly.
    [TestMethod]
    public void Loopback_ManaWave_PeerSeesTheEffectAndTheFlightAndTheSlowFall()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        var wave = new WzSkillData { SkillId = WzSkillData.ManaWave, MaxLevel = 1, Kind = WzSkillData.KindActive };
        wave.Common["mpCon"] = SkillFormula.Levels("10", 1);
        assets.AddWzSkill(wave);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(10000, 100, 215, Net.ActStand, 0, true);
        Assert.AreEqual(215f, WaitTake(b).Y);
        a.SendSkillCast(WzSkillData.ManaWave, 0);
        SkillFxEvent fx = default;
        for (int i = 0; i < 500 && !b.TryTakeFx(out fx); i++) Thread.Sleep(10);
        Assert.AreEqual(WzSkillData.ManaWave, fx.Skill);
        Assert.AreEqual(100f, fx.X);
        Assert.AreEqual(215f, fx.Y);
        Assert.IsFalse(a.TryTakeFx(out _)); // the caster draws its own effect
        a.SendState(10000, 100, 150, Net.ActJump, 0, true); // rising
        Assert.AreEqual(150f, WaitTake(b).Y);
        a.SendState(10000, 100, 80, Net.ActJump, 0, true); // the top
        Assert.AreEqual(80f, WaitTake(b).Y);
        // the slow fall has no message of its own: its pose (fly) is the sign, the bubble and its end are drawn from it
        a.SendState(10000, 100, 81.5f, Net.ActFly, 0, true);
        var floating = WaitTake(b);
        Assert.AreEqual(81.5f, floating.Y);
        Assert.AreEqual(Net.ActFly, floating.Action);
        Assert.AreEqual(0, floating.Frame);
        a.SendState(10000, 100, 90, Net.ActJump, 0, true); // Jump let go: the pose is a jump again
        Assert.AreEqual(Net.ActJump, WaitTake(b).Action);
    }

    [TestMethod]
    public void DropAmount_SplitsAndJoinsLong()
    {
        foreach (long amount in new[] { 1L, 10_000_000_000L, long.MaxValue })
        {
            var (high, low) = Net.SplitDropAmount(amount);
            Assert.AreEqual(amount, Net.JoinDropAmount(high, low));
        }
    }

    [TestMethod]
    public void ActionCode_RoundtripsAll()
    {
        foreach (string name in Net.Actions)
            Assert.AreEqual(name, Net.ActionName(Net.ActionCode(name)));
        for (byte code = 0; code <= Net.ActSit; code++)
            Assert.AreEqual(code, Net.ActionCode(Net.ActionName(code)));
        Assert.AreEqual("fly", Net.ActionName(Net.ActFly)); // the floating pose of Mana Wave's slow fall: peers see it
        Assert.AreEqual(Net.ActFly, Net.ActionCode("fly"));
        Assert.AreEqual("stabO2", Net.ActionName(Net.ActStabO2)); // the stab of the Flame Orb and Explosion scripts
        Assert.AreEqual(Net.ActStabO2, Net.ActionCode("stabO2"));
        Assert.AreEqual("sit", Net.ActionName(Net.ActSit)); // sitting pose on a chair (T-20261227160007)
        Assert.AreEqual(Net.ActSit, Net.ActionCode("sit"));
        Assert.AreEqual(Net.Actions.Length - 1, Net.ActSit);
        Assert.ThrowsException<InvalidDataException>(() => Net.ActionCode("xxx"));
        Assert.ThrowsException<InvalidDataException>(() => Net.ActionName(99));
    }

    [TestMethod]
    public void Loopback_MapsVisible_SwitchSendsLeave()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        assets.AddMap(2);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        using var c = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        c.Connect("127.0.0.1", server.Port);

        // a is on map 1, b on map 2: everyone hears everything, Map tells apart
        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        b.SendState(2, 30, 40, Net.ActStand, 0, false);
        var atB = WaitTake(b);
        Assert.AreEqual(1, atB.Map);
        Assert.AreEqual(a.PlayerId, atB.Id);
        var atA = WaitTake(a);
        Assert.AreEqual(2, atA.Map);
        Assert.AreEqual(b.PlayerId, atA.Id);
        var first = WaitTake(c);
        var second = WaitTake(c);
        var byId = new Dictionary<int, RemoteEvent> { [first.Id] = first, [second.Id] = second };
        Assert.AreEqual(1, byId[a.PlayerId].Map);
        Assert.AreEqual(2, byId[b.PlayerId].Map);

        // a switches to map 2: Leave first (TCP order), then the fresh state
        a.SendState(2, 11, 21, Net.ActWalk, 1, true);
        var selfLeave = WaitTake(a);
        Assert.IsTrue(selfLeave.Gone);
        Assert.AreEqual(a.PlayerId, selfLeave.Id);
        var goneAtB = WaitTake(b);
        Assert.IsTrue(goneAtB.Gone);
        var atB2 = WaitTake(b);
        Assert.IsFalse(atB2.Gone);
        Assert.AreEqual(2, atB2.Map);
        Assert.AreEqual(11f, atB2.X);
        var goneAtC = WaitTake(c);
        Assert.IsTrue(goneAtC.Gone);
        Assert.AreEqual(a.PlayerId, goneAtC.Id);
        var atC2 = WaitTake(c);
        Assert.AreEqual(2, atC2.Map);

        // a disconnect sends Leave to every map
        b.Dispose();
        var goneAtA = WaitTake(a);
        Assert.IsTrue(goneAtA.Gone);
        Assert.AreEqual(b.PlayerId, goneAtA.Id);
        var goneAtC2 = WaitTake(c);
        Assert.IsTrue(goneAtC2.Gone);
        Assert.AreEqual(b.PlayerId, goneAtC2.Id);
    }

    // The cash shop removes the player from the map (Leave to everyone); the
    // State after it re-enters at the saved spot and peers see it again.
    [TestMethod]
    public void Loopback_CashShop_LeavesAndReturns()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);

        a.SendCashShop();
        a.SendCashShop();
        var goneAtA = WaitTake(a);
        Assert.IsTrue(goneAtA.Gone);
        Assert.AreEqual(a.PlayerId, goneAtA.Id);
        var goneAtB = WaitTake(b);
        Assert.IsTrue(goneAtB.Gone);
        Assert.AreEqual(a.PlayerId, goneAtB.Id);
        AssertNo(() => b.TryTake(out _)); // the second CashShop frame sends no second Leave

        a.SendState(1, 11, 21, Net.ActStand, 0, false);
        var backAtB = WaitTake(b);
        Assert.IsFalse(backAtB.Gone);
        Assert.AreEqual(a.PlayerId, backAtB.Id);
        Assert.AreEqual(1, backAtB.Map);
        Assert.AreEqual(11f, backAtB.X);
        Assert.AreEqual(21f, backAtB.Y);
    }

    // Returning from the cash shop is a first entry at the server: the saved
    // map's live mob snapshot is pushed again.
    [TestMethod]
    public void Loopback_CashShop_ReentryPushesMobs()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""");
        assets.AddMob(100000, 40);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);

        a.SendState(9, -50, 100, Net.ActStand, 0, true);
        var first = WaitTakeMob(a);
        Assert.IsTrue(first.Spawn);

        a.SendCashShop();
        Assert.IsTrue(WaitTake(a).Gone);
        a.SendState(9, -50, 100, Net.ActStand, 0, true);
        var back = WaitTakeMob(a);
        Assert.IsTrue(back.Spawn);
        Assert.AreEqual(first.Uid, back.Uid);
        Assert.AreEqual(first.HpLeft, back.HpLeft);
    }

    // A player in the cash shop is not in the server's map: a swing has no body
    // to judge from, so no hit reaches the other client.
    [TestMethod]
    public void Loopback_CashShop_BlocksAttack()
    {
        using var assets = new TempAssets();
        assets.AddMap(9, """[{"MobId":100000,"X":0,"Cy":100}]""");
        assets.AddMob(100000, 1000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);
        Assert.IsTrue(WaitTakeMob(a).Spawn);
        b.SendState(9, -50, 100, Net.ActStand, 0, true);
        Assert.AreEqual(b.PlayerId, WaitTake(a).Id);
        Assert.IsTrue(WaitTakeMob(b).Spawn);

        a.SendAttack();
        Assert.IsFalse(WaitTakeMob(a).Spawn);
        Assert.IsFalse(WaitTakeMob(b).Spawn);

        a.SendCashShop();
        Assert.IsTrue(WaitTake(a).Gone);
        Assert.IsTrue(WaitTake(b).Gone);
        a.SendAttack();
        AssertNo(() => b.TryTakeMob(out _));
    }

    // Names relay to peers with the sender id attached; a newcomer gets
    // the existing names on connect; a re-send overwrites (ring change).
    [TestMethod]
    public void Loopback_NameRelaysToPeer()
    {
        using var assets = new TempAssets();
        assets.AddMap(10000);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendName("hero", 58);
        var atB = WaitTakeName(b);
        Assert.AreEqual(a.PlayerId, atB.Id);
        Assert.AreEqual("hero", atB.Name);
        Assert.AreEqual(58, atB.Plate);

        using var c = new NetClient(_ => { });
        c.Connect("127.0.0.1", server.Port);
        var atC = WaitTakeName(c); // the newcomer learns a's tag
        Assert.AreEqual(a.PlayerId, atC.Id);
        Assert.AreEqual("hero", atC.Name);

        a.SendName("hero", 0); // ring taken off
        var atB2 = WaitTakeName(b);
        Assert.AreEqual(0, atB2.Plate);
    }

    // Looks beat the first State on the wire; a map entry replays every look
    // on that map, and a later look change relays to the peers already there.
    [TestMethod]
    public void Loopback_Appearance_ReplaysToNewcomerAndRelaysChanges()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendAppearance(Look(4, 30020, 20000, new[] { 1701000, 1040001 }, new[] { 1302007, 1040015 }));
        a.SendState(1, 10, 20, Net.ActStand, 0, true);
        b.SendAppearance(Look(2, 33580, 20053, new[] { 1040027 }, new[] { 1040015 }));
        b.SendState(1, 30, 40, Net.ActStand, 0, false);

        var atB = WaitTakeAppearance(b);
        Assert.AreEqual(a.PlayerId, atB.Id);
        Assert.AreEqual(4, atB.Skin);
        Assert.AreEqual(30020, atB.Hair);
        Assert.AreEqual(20000, atB.Face);
        CollectionAssert.AreEqual(new[] { 1701000, 1040001 }, atB.CashWorn);
        CollectionAssert.AreEqual(new[] { 1302007, 1040015 }, atB.Equips);

        var atA = WaitTakeAppearance(a);
        Assert.AreEqual(b.PlayerId, atA.Id);
        Assert.AreEqual(2, atA.Skin);
        Assert.AreEqual(33580, atA.Hair);
        CollectionAssert.AreEqual(new[] { 1040027 }, atA.CashWorn);

        var stateAtB = WaitTake(b);
        Assert.AreEqual(a.PlayerId, stateAtB.Id);
        var stateAtA = WaitTake(a);
        Assert.AreEqual(b.PlayerId, stateAtA.Id);

        int[] gear = { ItemData.StarterHat, 1012478, 1022231, 1032020, ItemData.StarterGloves, ItemData.StarterShoes, ItemData.DemoCape, ItemData.DemoShield };
        int[] invisible = { ItemData.SkinItem(4), 1002186, 1012057, 1022048, 1032024, 1082102, 1072153, 1102039, 1092067 };
        a.SendAppearance(Look(4, 30020, 20000, invisible, gear));
        var covered = WaitTakeAppearance(b);
        CollectionAssert.AreEqual(invisible, covered.CashWorn);
        CollectionAssert.AreEqual(gear, covered.Equips);

        using var c = new NetClient(_ => { });
        c.Connect("127.0.0.1", server.Port);
        c.SendState(1, 50, 60, Net.ActStand, 0, true);
        var seen = new Dictionary<int, AppearanceEvent>();
        for (int i = 0; i < 2; i++)
        {
            var look = WaitTakeAppearance(c);
            seen[look.Id] = look;
        }
        Assert.AreEqual(4, seen[a.PlayerId].Skin);
        Assert.AreEqual(2, seen[b.PlayerId].Skin);
        CollectionAssert.AreEqual(invisible, seen[a.PlayerId].CashWorn);
        CollectionAssert.AreEqual(gear, seen[a.PlayerId].Equips);
        a.SendAppearance(Look(0, 30020, 20000, Array.Empty<int>(), gear));
        var restored = WaitTakeAppearance(b);
        Assert.AreEqual(0, restored.Skin);
        Assert.AreEqual(0, restored.CashWorn.Length);
        CollectionAssert.AreEqual(gear, restored.Equips);

        a.SendAppearance(Look(5, 36680, 23017, new[] { 1702522 }, new[] { 1040015, 1302015 }));
        var changed = WaitTakeAppearance(b);
        Assert.AreEqual(a.PlayerId, changed.Id);
        Assert.AreEqual(5, changed.Skin);
        Assert.AreEqual(36680, changed.Hair);

        // The special coupon and the last new hair (above UInt16) travel with the hat.
        foreach (var (id, hair) in new[] { (5150210, 60880), (5157453, 71540) })
        {
            a.SendAppearance(Look(5, hair, 23017, new[] { id }, new[] { ItemData.StarterHat }));
            var peer = WaitTakeAppearance(b);
            Assert.AreEqual(hair, peer.Hair);
            CollectionAssert.AreEqual(new[] { id }, peer.CashWorn);
            CollectionAssert.AreEqual(new[] { ItemData.StarterHat }, peer.Equips);
        }

        // The last new cash top and bottom travel together over the starter overall.
        int[] topsBottoms = { 1042232, 1062145 };
        a.SendAppearance(Look(5, 30020, 20000, topsBottoms, new[] { ItemData.StarterOverall, ItemData.StarterShoes }));
        var dressed = WaitTakeAppearance(b);
        CollectionAssert.AreEqual(topsBottoms, dressed.CashWorn);
        CollectionAssert.AreEqual(new[] { ItemData.StarterOverall, ItemData.StarterShoes }, dressed.Equips);

        // The last expanded skin (42 / body 2052) travels cleanly as a byte.
        int lastSkin = CharaSlot.SkinCount - 1;
        int lastSkinItem = ItemData.SkinItem(lastSkin);
        a.SendAppearance(Look(lastSkin, 30020, 20000, new[] { lastSkinItem }, new[] { ItemData.StarterOverall }));
        var skinned = WaitTakeAppearance(b);
        Assert.AreEqual(lastSkin, skinned.Skin);
        CollectionAssert.AreEqual(new[] { lastSkinItem }, skinned.CashWorn);
    }

    // A dropped meso pile uses the last State for map/x/y and its long amount
    // crosses the wire through the two DropItem ints.
    [TestMethod]
    public void Loopback_DropMesos_ReachesPeersWithAmount()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);

        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);

        Assert.IsTrue(a.SendDropMesos(10_000_000_000L));
        var drop = WaitDrop(b);
        Assert.IsTrue(drop.Spawn);
        Assert.AreEqual(1, drop.Map);
        Assert.AreEqual(10f, drop.X);
        Assert.AreEqual(20f, drop.Y);
        Assert.AreEqual(DropKind.Mesos, drop.Kind);
        Assert.AreEqual(10_000_000_000L, drop.Amount);
        Assert.AreEqual("", drop.Tab);
    }

    // T-20261220213451: a priced drop (Intense Power Crystal) keeps its price from the joiner's drop to the peer's spawn and take, and the server learns each
    // player's job from his build.
    [TestMethod]
    public void Loopback_APricedDrop_KeepsItsPrice_AndTheBuildCarriesTheJob()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        b.SendBuild(Progression.Beginner with { Job = StatTables.FirePoisonMage });
        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);
        b.SendState(1, 10, 20, Net.ActStand, 0, false);
        Assert.AreEqual(b.PlayerId, WaitTake(a).Id);

        Assert.IsTrue(a.SendDropItem(ItemData.WeeklyPowerCrystal, 3, "etc", sacrifice: true, price: 40500000));
        var spawn = WaitDrop(b);
        Assert.AreEqual((ItemData.WeeklyPowerCrystal, 3, 40500000L, "etc"), (spawn.Id, spawn.Count, spawn.Amount, spawn.Tab));
        b.SendPickup(spawn.Uid);
        var take = WaitDrop(b);
        Assert.IsFalse(take.Spawn);
        Assert.AreEqual(40500000L, take.Amount);

        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(server)!;
        Assert.IsTrue(mobs.Players.TryGetBuild(b.PlayerId, out var build), "sent before b's State, which the server has read");
        Assert.AreEqual(StatTables.FirePoisonMage, build.Job);
    }

    // The client's pet pickup: another player's pet and a far pet get no reply; the owner's pet takes a drop at its widest box,
    // and a manual pickup and a pet pickup of one drop together give one DropTake.
    [TestMethod]
    public void Loopback_PetPickup_ChecksOwnerAndBox_AndOneTake()
    {
        using var assets = new TempAssets();
        assets.AddMap(1, """[{"MobId":100000,"X":100,"Cy":100},{"MobId":100000,"X":150,"Cy":100}]""",
            """[{"X1":0,"Y1":100,"X2":200,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 1);
        assets.AddDrops(100000, "[]", 1, 1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        b.SendState(1, 12, 20, Net.ActStand, 0, false);
        WaitTake(a);
        WaitTake(b);
        a.SendPartyMake();
        Assert.AreEqual(1, WaitParty(a).Members.Length);
        a.SendPartyInvite(b.PlayerId);
        WaitAsk(b);
        b.SendPartyAnswer(true);
        Assert.AreEqual(2, WaitParty(a).Members.Length);
        Assert.AreEqual(2, WaitParty(b).Members.Length);

        var mobs = (MobWorld)typeof(GameServer).GetField("_mobs", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        object mobLock = typeof(GameServer).GetField("_mobLock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        lock (mobLock)
        {
            mobs.Strike(1, 100, 100, true, new Random(0), Progression.Beginner, attacker: a.PlayerId);
            mobs.Strike(1, 150, 100, true, new Random(0), Progression.Beginner, attacker: a.PlayerId);
        }
        var d1 = WaitDrop(a);
        var d2 = WaitDrop(a);
        Assert.IsTrue(d1.Spawn && d2.Spawn);
        Assert.AreEqual(a.PlayerId, d1.Owner);
        Assert.AreEqual(a.PlayerId, d2.Owner);
        var b1 = WaitDrop(b);
        var b2 = WaitDrop(b);
        Assert.IsTrue(b1.Spawn && b2.Spawn);

        b.SendPetPickup(d1.Uid, d1.X, d1.Y);
        AssertNo(() => b.TryTakeDrop(out _));
        AssertNo(() => a.TryTakeDrop(out _));
        a.SendPetPickup(d2.Uid, d2.X + 301, d2.Y);
        AssertNo(() => b.TryTakeDrop(out _));
        AssertNo(() => a.TryTakeDrop(out _));
        a.SendPetPickup(d2.Uid, d2.X + 300, d2.Y);
        var taken = WaitDrop(b);
        Assert.IsFalse(taken.Spawn);
        Assert.AreEqual(a.PlayerId, taken.Taker);
        Assert.AreEqual(d2.Uid, taken.Uid);
        WaitDrop(a);
        AssertNo(() => b.TryTakeDrop(out _));
        AssertNo(() => a.TryTakeDrop(out _));

        a.SendState(1, d1.X, d1.Y, Net.ActStand, 0, false);
        WaitTake(b);
        a.SendPickup(d1.Uid);
        a.SendPetPickup(d1.Uid, d1.X, d1.Y);
        var race = WaitDrop(b);
        Assert.IsFalse(race.Spawn);
        Assert.AreEqual(a.PlayerId, race.Taker);
        Assert.AreEqual(d1.Uid, race.Uid);
        WaitDrop(a);
        AssertNo(() => b.TryTakeDrop(out _));
        AssertNo(() => a.TryTakeDrop(out _));
    }

    // The client refuses the old 48-byte DropSpawn (no owner) and reads the new one with its owner.
    [TestMethod]
    public void NetClient_RejectsOld48ByteDropSpawn_AndReadsTheOwner()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var log = new List<string>();
        using var client = new NetClient(line => { lock (log) log.Add(line); });
        var accept = listener.AcceptTcpClientAsync();
        var connect = Task.Run(() => client.Connect("127.0.0.1", port));
        using var server = accept.Result;
        var stream = server.GetStream();
        stream.Write(Net.Encode(Net.Welcome, w => w.Write(1)));
        connect.Wait();
        stream.Write(Net.Frame(Convert.FromHexString("0D8D130000070000000000C942004048430000B5420080A0420100000080841E0003000000FF0FA5D4E8000000010200")));
        stream.Write(Net.Frame(new MobWorld.Drop(5006, 7, 100.5f, 200.25f, 1, 2000002, 3, 0, 90.5f, 80.25f, true, "use", Owner: 7)));
        var drop = WaitDrop(client);
        Assert.AreEqual(5006, drop.Uid);
        Assert.AreEqual(7, drop.Owner);
        AssertNo(() => client.TryTakeDrop(out _));
        lock (log) Assert.IsTrue(log.Any(m => m.StartsWith("bad message (type 13")));
        listener.Stop();
    }

    private static EquipEnhance StrongGlove() => new()
    {
        Stars = 17,
        Grade = PotentialGrade.Epic,
        Flame = new List<EnhanceLine> { new(StatKey.INT, StatValueType.FLAT, 24, 4), new(StatKey.MAX_HP, StatValueType.FLAT, 180, 5) },
        Potential = new List<EnhanceLine> { new(StatKey.INT, StatValueType.PERCENT, 6, 2), new(StatKey.MAX_HP, StatValueType.PERCENT, 3, 2) },
    };

    // A dropped piece of equipment carries its enhancement over the server to the other player (the server keeps the bytes as they are): a drop with a state, one without,
    // and a player who enters the map later gets the state in the entry snapshot too.
    [TestMethod]
    public void Loopback_DropWithEnhancement_ReachesPeersAndTheEntrySnapshot()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        Assert.AreEqual(a.PlayerId, WaitTake(b).Id);

        Assert.IsTrue(a.SendDropItem(1040012, 1, "equip", StrongGlove()));
        var strong = WaitDrop(b);
        Assert.IsTrue(strong.Spawn);
        Assert.AreEqual(1040012, strong.Id);
        Assert.AreEqual("equip", strong.Tab);
        Assert.AreEqual(17, strong.State!.Stars);
        Assert.AreEqual(PotentialGrade.Epic, strong.State.Grade);
        CollectionAssert.AreEqual(StrongGlove().Flame, strong.State.Flame);
        CollectionAssert.AreEqual(StrongGlove().Potential, strong.State.Potential);

        Assert.IsTrue(a.SendDropItem(1040015, 1, "equip")); // never enhanced: no state
        var plain = WaitDrop(b);
        Assert.AreEqual(1040015, plain.Id);
        Assert.IsNull(plain.State);

        Assert.IsTrue(a.SendDropItem(2000002, 5, "use")); // a stack: no state
        Assert.IsNull(WaitDrop(b).State);

        using var c = new NetClient(_ => { });
        c.Connect("127.0.0.1", server.Port);
        c.SendState(1, 50, 60, Net.ActStand, 0, true);
        var seen = new Dictionary<int, DropEvent>();
        for (int i = 0; i < 3; i++)
        {
            var d = WaitDrop(c);
            seen[d.Id] = d;
        }
        Assert.IsFalse(seen[1040012].Fresh); // the snapshot
        Assert.AreEqual(17, seen[1040012].State!.Stars);
        CollectionAssert.AreEqual(StrongGlove().Flame, seen[1040012].State!.Flame);
        Assert.IsNull(seen[1040015].State);
        Assert.IsNull(seen[2000002].State);
    }

    // The whole trip of the ticket, without the windows: A takes a 17-star glove out of its bag and drops it, B (next to it) picks it up, and B's bag holds a glove of 17 stars with
    // the flame and the potential, under B's own Uid. A's bag no longer has it. (--host and --join with two windows do the same through the same calls; see the ticket report.)
    [TestMethod]
    public void Loopback_ADroppedStrongGlove_IsTheSameStrongGloveInThePickersBag()
    {
        const int Glove = 1040012;
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        b.SendState(1, 12, 20, Net.ActStand, 0, false);
        WaitTake(a);
        WaitTake(b);

        var charaA = new CharaSlot { Name = "a" }.Bag(Glove, Glove);
        var piece = Inventory.PieceAt(charaA, 1)!;
        piece.Enhance = StrongGlove();
        var charaB = new CharaSlot { Name = "b" };
        int uidAtA = piece.Uid;

        // A's drop (HudInventory.DropFromBag): send the state, then take the piece out of the bag
        Assert.IsTrue(a.SendDropItem(Glove, 1, "equip", piece.Enhance));
        Assert.IsTrue(Inventory.RemovePiece(charaA, piece.Uid));
        Assert.IsNull(Inventory.FindBagPiece(charaA, uidAtA));
        Assert.AreEqual(1, Inventory.Used(charaA, "equip")); // the other glove stays

        // B sees the drop (ApplyDropSpawn: the drop holds a piece with Uid 0 and the state), walks to it and picks it up
        var spawn = WaitDrop(b);
        var onGround = new EquipPiece { ItemId = spawn.Id, Enhance = spawn.State };
        b.SendPickup(spawn.Uid);
        var take = WaitDrop(b);
        Assert.IsFalse(take.Spawn);
        Assert.AreEqual(b.PlayerId, take.Taker);

        // B's client claims it (ApplyDropTake)
        Assert.IsTrue(Inventory.TakeIn(charaB, "equip", take.Id, take.Count, onGround));
        var got = Inventory.PieceAt(charaB, 0)!;
        Assert.AreEqual(Glove, got.ItemId);
        Assert.AreEqual(17, got.Enhance!.Stars);
        Assert.AreEqual(PotentialGrade.Epic, got.Enhance.Grade);
        CollectionAssert.AreEqual(StrongGlove().Flame, got.Enhance.Flame);
        CollectionAssert.AreEqual(StrongGlove().Potential, got.Enhance.Potential);
        Assert.AreEqual(1, got.Uid); // B's own first piece
        TestContext.WriteLine($"A dropped uid {uidAtA} ({piece.Enhance.Stars} stars); B picked up uid {got.Uid}: {got.Enhance.Stars} stars, {got.Enhance.Flame.Count} flame lines, {got.Enhance.Grade} potential with {got.Enhance.Potential.Count} lines");
    }

    [TestMethod]
    public void Loopback_CashPiece_DropsOneAndAnotherPlayerPicksItUp()
    {
        const int pet = 5002197;
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        a.SendState(1, 10, 20, Net.ActStand, 0, false);
        b.SendState(1, 12, 20, Net.ActStand, 0, false);
        WaitTake(a);
        WaitTake(b);
        var owner = new CharaSlot();
        var taker = new CharaSlot();
        Inventory.Add(owner, "cash", pet, 3);
        int selected = Inventory.CashPieceAt(owner, 1)!.Uid;
        Assert.IsTrue(a.SendDropItem(pet, 1, "cash"));
        Assert.IsTrue(Inventory.RemoveCashPiece(owner, selected));
        var spawn = WaitDrop(b);
        Assert.AreEqual("cash", spawn.Tab);
        Assert.AreEqual(1, spawn.Count);
        Assert.IsNull(spawn.State);
        b.SendPickup(spawn.Uid);
        var take = WaitDrop(b);
        Assert.IsFalse(take.Spawn);
        Assert.AreEqual(b.PlayerId, take.Taker);
        Assert.IsTrue(Inventory.TakeIn(taker, spawn.Tab, take.Id, take.Count, null));
        Assert.AreEqual(2, Inventory.Count(owner, "cash", pet));
        Assert.IsNull(Inventory.FindCashPiece(owner, selected));
        Assert.AreEqual(1, Inventory.Count(taker, "cash", pet));
        Assert.IsNotNull(Inventory.CashPieceAt(taker, 0));
    }

    // The old fixed 10-byte DropItem (no state length) is not accepted: the host reads the new shape only (host and joiners run one build, Net.cs), and a frame it does not know
    // closes that connection like any bad message. A raw socket sends the old frame: no drop appears and the host closes the connection.
    [TestMethod]
    public void Loopback_TheOldTenByteDropItem_IsNotAccepted()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var b = new NetClient(_ => { });
        b.Connect("127.0.0.1", server.Port);
        b.SendState(1, 10, 20, Net.ActStand, 0, false);

        using var raw = new System.Net.Sockets.TcpClient("127.0.0.1", server.Port);
        var stream = raw.GetStream();
        var welcome = new byte[9];
        for (int got = 0; got < welcome.Length;) got += stream.Read(welcome, got, welcome.Length - got);
        int id = BitConverter.ToInt32(welcome, 5);
        var state = Net.Encode(Net.State, w => { w.Write(id); w.Write(1); w.Write(10f); w.Write(20f); w.Write(Net.ActStand); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); });
        stream.Write(state);
        WaitTake(b); // the raw player's State reached the server and B

        stream.Write(Net.Encode(Net.DropItem, w => { w.Write(2000002); w.Write(5); w.Write(DropBagRule.Code("use")); })); // the old shape: 10 bytes
        AssertNo(() => b.TryTakeDrop(out _));

        stream.ReadTimeout = 3000;
        try
        {
            while (stream.Read(new byte[256]) > 0) { } // the host's own frames first, then the end of the stream
        }
        catch (IOException ex) when (ex.InnerException is System.Net.Sockets.SocketException { SocketErrorCode: not System.Net.Sockets.SocketError.TimedOut }) { } // a reset also ends it
        AssertNo(() => b.TryTakeDrop(out _));
    }

    // A DropSpawn whose state cannot be decoded is dropped by the receiver; the connection stays and later drops still arrive.
    [TestMethod]
    public void Loopback_ABadDropState_IsIgnored_AndTheConnectionStays()
    {
        using var assets = new TempAssets();
        assets.AddMap(1);
        var log = new List<string>();
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var b = new NetClient(m => { lock (log) log.Add(m); });
        b.Connect("127.0.0.1", server.Port);
        b.SendState(1, 10, 20, Net.ActStand, 0, false);

        using var raw = new System.Net.Sockets.TcpClient("127.0.0.1", server.Port);
        var stream = raw.GetStream();
        var welcome = new byte[9];
        for (int got = 0; got < welcome.Length;) got += stream.Read(welcome, got, welcome.Length - got);
        int id = BitConverter.ToInt32(welcome, 5);
        stream.Write(Net.Encode(Net.State, w => { w.Write(id); w.Write(1); w.Write(10f); w.Write(20f); w.Write(Net.ActStand); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); }));
        WaitTake(b);

        // 4 state bytes that say 200 flame lines and then end (the trailing 0 is the sacrifice flag)
        stream.Write(Net.Encode(Net.DropItem, w => { w.Write(1040012); w.Write(1); w.Write(DropBagRule.Code("equip")); w.Write((byte)4); w.Write(new byte[] { 0, 0, 200, 0 }); w.Write((byte)0); w.Write(0L); }));
        stream.Write(Net.Encode(Net.DropItem, w => { w.Write(2000002); w.Write(5); w.Write(DropBagRule.Code("use")); w.Write((byte)0); w.Write((byte)0); w.Write(0L); }));

        var drop = WaitDrop(b); // the first event is the good one: the bad frame was dropped
        Assert.AreEqual(2000002, drop.Id);
        AssertNo(() => b.TryTakeDrop(out _));
        Assert.IsTrue(b.Connected);
        lock (log) Assert.IsTrue(log.Any(m => m.StartsWith("bad message (type")));
    }

    // T-20261224201227: the server reads a lying player from his State's action: at the same place a mob whose box ends 30 over the floor touches him standing
    // (50 high) and not prone (25 high).
    [TestMethod]
    public void Loopback_AProneState_IsTouchedByItsProneBox()
    {
        using var assets = new TempAssets();
        assets.AddMap(1, """[{"MobId":100000,"X":0,"Cy":100}]""", """[{"X1":-500,"Y1":100,"X2":500,"Y2":100,"Layer":0}]""");
        assets.AddMob(100000, 40, speed: 1, aggro: 1); // it barely moves
        string mob = Path.Combine(assets.Dir, "mob", "100000.json");
        File.WriteAllText(mob, File.ReadAllText(mob).TrimEnd('}') + ",\"TouchBox\":{\"Left\":-20,\"Top\":-100,\"Right\":20,\"Bottom\":-30}}");
        using var server = new GameServer(_ => { }, assets.Dir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        bool Hurt(int withinMs)
        {
            for (int waited = 0; waited < withinMs; waited += 10)
            {
                if (a.TryTakeHurt(out _)) return true;
                Thread.Sleep(10);
            }
            return false;
        }

        a.SendState(1, 0, 100, Net.ActStand, 0, false);
        Assert.IsTrue(Hurt(5000), "standing");
        a.SendState(1, 0, 100, Net.ActProne, 0, false);
        Thread.Sleep(300); // the State is in, what was on its way has come
        while (a.TryTakeHurt(out _)) { }
        Assert.IsFalse(Hurt(1500), "prone: under its box, past the touch's cooldown");
        a.SendState(1, 0, 100, Net.ActStand, 0, false);
        Assert.IsTrue(Hurt(5000), "standing again");
    }

    private static PartyEvent WaitParty(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeParty(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a party event");
        throw new InvalidOperationException("unreachable");
    }

    private static PartyAskEvent WaitAsk(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakePartyAsk(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a party invite");
        throw new InvalidOperationException("unreachable");
    }

    private static RemoteEvent WaitTake(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTake(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a net event");
        throw new InvalidOperationException("unreachable");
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

    private static void AssertNo(Func<bool> came)
    {
        Thread.Sleep(300);
        Assert.IsFalse(came(), "an event arrived that should not have");
    }

    private static DropEvent WaitDrop(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeDrop(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a drop event");
        throw new InvalidOperationException("unreachable");
    }

    private static NameEvent WaitTakeName(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeName(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for a name event");
        throw new InvalidOperationException("unreachable");
    }

    private static AppearanceEvent WaitTakeAppearance(NetClient client)
    {
        for (int i = 0; i < 500; i++)
        {
            if (client.TryTakeAppearance(out var e)) return e;
            Thread.Sleep(10);
        }
        Assert.Fail("timed out waiting for an appearance event");
        throw new InvalidOperationException("unreachable");
    }

    private static CharaSlot Look(int skin, int hair, int face, int[] cashWorn, int[] equips) => new CharaSlot
    {
        Skin = skin,
        Hair = hair,
        Face = face,
        CashWorn = cashWorn.ToList(),
    }.Wear(equips);
}
