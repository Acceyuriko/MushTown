using System.Collections;
using System.Reflection;
using MushTown.Server;
using MushTown.Shared;
using MushTown.Skills;

namespace MushTown.Client.Tests;

// The picture of the Zakum body's explosion (T-20261224000523): its 11 bust_N events raise 11 statues, each with its own player at its own place, and the
// hit shows on the character it lands on.
[TestClass]
public class ZakumExplosionTests
{
    private readonly List<DirectoryInfo> _tempDirs = new();

    [TestCleanup]
    public void CleanupTempDirs()
    {
        foreach (var d in _tempDirs)
            try { d.Delete(true); } catch { }
        _tempDirs.Clear();
    }
    [TestMethod]
    public void Explosion_RaisesElevenStatues_AndShowsTheHit()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        for (; !File.Exists(Path.Combine(root.FullName, "assets", "effect", "explosionhit.json")); root = root.Parent!)
            if (root.Parent == null) Assert.Inconclusive("no exported assets above the test output");
        var save = new SaveData();
        using var game = InAltar(save);
        TestGame.Call(game, "ApplySpawn", 1, 8800102, 10f, 86f, 100L, 100L);
        var body = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[1];
        void Run(int ms) { for (int t = 0; t < ms; t += 16) body.Update(0.016f); }

        TestGame.Call(game, "ApplyMobAction", new MobActionEvent(1, "attack4"));
        Run(18500);
        Assert.AreEqual(0, body.Statues.Count);
        Run(900); // the last event is at 19.233 s
        Assert.AreEqual(11, body.Statues.Count);
        Assert.AreEqual(11, body.Statues.Select(s => s.Animator).Distinct().Count(), "each has its own player");
        CollectionAssert.AreEquivalent(new[] { 1, 3, 4, 3 },
            body.Statues.GroupBy(s => s.Animator.AnimationName).OrderBy(g => g.Key).Select(g => g.Count()).ToArray());
        // three in each outer column, two in each inner one, one in the middle
        int[] columns = [-370, -120, 15, 150, 400];
        CollectionAssert.AreEqual(new[] { 3, 2, 1, 2, 3 }, columns.Select(c => body.Statues.Count(s => Math.Abs(s.X - c) <= 30)).ToArray());
        Run(6000);
        Assert.AreEqual(0, body.Statues.Count, "gone when played");

        // stage 3 cuts the next charge off while the statues stand
        TestGame.Call(game, "ApplyMobAction", new MobActionEvent(1, "attack4"));
        Run(19400);
        Assert.AreEqual(11, body.Statues.Count);
        TestGame.Call(game, "ApplyMobAction", new MobActionEvent(1, "stand"));
        Assert.AreEqual(0, body.Statues.Count);

        // the hit on the character: at his body's centre; none while he is invincible
        var warnings = (ICollection)game.GetType().GetField("_areaWarnings", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        (mover.X, mover.Y) = (100, 86);
        TestGame.Call(game, "RefreshStats");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        fighter.ReviveInvincibleMs = 1000;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 50, Stun: true));
        Assert.AreEqual(0, warnings.Count);
        fighter.ReviveInvincibleMs = 0;
        save.Slots[0]!.Hp = 100000;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 50, Stun: true));
        var hit = warnings.Cast<AreaWarningArt>().Single();
        Assert.AreEqual((100f, 46f, 6), (hit.Place.X, hit.Place.Y, hit.Frames.Count));
        (mover.X, mover.Y) = (160, -19); // it goes where he goes
        Assert.AreEqual((160f, -59f), hit.Place);

        // a falling rock's hit is the same pictures; a summon's slowing hit draws its own, not this one
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 30, Status: PlayerStatus.Slow));
        var rock = warnings.Cast<AreaWarningArt>().Last();
        Assert.AreEqual((2, (160f, -59f), 6), (warnings.Count, rock.Place, rock.Frames.Count));
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 30, Status: PlayerStatus.Slow, NormalMob: 8800113));
        Assert.AreNotSame(rock.Frames, warnings.Cast<AreaWarningArt>().Last().Frames);
    }

    // A hit's number stands on the box it met, not over the feet: an arm's feet are in the middle of the altar, its box far to one side.
    [TestMethod]
    public void Hit_NumberStandsOnTheArmsBox()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        for (; !File.Exists(Path.Combine(root.FullName, "assets", "mob", "8800103.json")); root = root.Parent!)
            if (root.Parent == null) Assert.Inconclusive("no exported assets above the test output");
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800103, -10f, 86f, 100L, 100L);
        var arm = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[1];
        arm.Update(0.016f);
        var box = MobBox.Bounds(arm.Box!, arm.X, arm.Y, arm.BoxMirrored);

        TestGame.Call(game, "ApplyHit", 1, 5L, 95L, true, 0L, 0, false, true, 0, false);

        var number = TestGame.Get<List<FloatingNumber>>(game, "_numbers").Single();
        Assert.AreEqual(((box.Left + box.Right) / 2, box.Top), (number.X, number.Y));
        Assert.IsTrue(number.X < -100 && number.Y < -100, $"over the left arm: {number.X},{number.Y}");
    }

    // Every number of one hit stands on the same box, also when the hit kills (die1 has none), and so does a DoT tick while the arm has none (its slam).
    [TestMethod]
    public void Hit_EverySegmentAndATickWithoutABox_StandOnTheLastHitBox()
    {
        NeedArm();
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800103, -10f, 86f, 100L, 100L);
        TestGame.Call(game, "ApplySpawn", 2, 8800103, -10f, 86f, 100L, 100L);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var numbers = TestGame.Get<List<FloatingNumber>>(game, "_numbers");

        var killed = mobs[1];
        killed.Update(0.016f);
        var box = killed.Bounds!.Value;
        TestGame.Call(game, "ApplyHit", 1, 60L, 0L, true, 0L, 0, false, true, 0, false);
        Assert.IsNull(killed.Box, "die1 has no box");
        TestGame.Call(game, "ApplyHit", 1, 40L, 0L, true, 0L, 0, false, false, 0, false);
        Assert.AreEqual(2, numbers.Count);
        float x = (box.Left + box.Right) / 2;
        CollectionAssert.AreEqual(new[] { (x, box.Top), (x, box.Top - FloatingNumber.StackPx) }, numbers.Select(n => (n.X, n.Y)).ToArray());

        var slamming = mobs[2];
        slamming.Update(0.016f);
        TestGame.Call(game, "ApplyHit", 2, 5L, 95L, true, 0L, 0, false, true, 0, false);
        var hit = slamming.HitBounds!.Value;
        slamming.SetAction("skill1");
        for (int t = 0; t < 2000; t += 16) slamming.Update(0.016f);
        Assert.IsNull(slamming.Box, "the slam has no box then");
        numbers.Clear();
        TestGame.Call(game, "ApplyHit", 2, 5L, 90L, true, 0L, 0, false, true, 0, true);
        Assert.AreEqual(((hit.Left + hit.Right) / 2, hit.Top), (numbers.Single().X, numbers.Single().Y));
    }

    // What goes with an arm is on its box, not on the feet all arms share: the HP bar, icons and marks (Head), the bind ring, Flame Haze's bursts, Poison Chain's burst,
    // Meteor Shower's meteors. A mob without any box data gets no meteor.
    [TestMethod]
    public void WhatGoesWithAnArm_IsOnItsBox()
    {
        NeedArm();
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800103, -10f, 86f, 100L, 100L);
        TestGame.Call(game, "ApplySpawn", 2, 8800130, -10f, 86f, 100L, 100L);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var arm = mobs[1];
        arm.Update(0.016f);
        var box = arm.Bounds!.Value;
        var middle = ((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2);

        Assert.AreEqual((middle.Item1, box.Top), arm.Head);
        var ring = MushTownGame.BindBox(arm, -10, null, 0);
        Assert.AreEqual((int)Math.Floor(middle.Item1 - arm.BodyWidth / 2), ring.Left);
        Assert.AreEqual((int)Math.Floor(box.Bottom), ring.Bottom);

        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        var haze = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills")[WzSkillData.FlameHaze];
        ClientSkills.Default.For(WzSkillData.FlameHaze).Landed(fx, middle.Item1, middle.Item2, SkillFx.LocalActor);
        var bursts = fx.Haze.Single();
        for (int t = 0; t < 1300; t += 16) bursts.Update(0.016f);
        Assert.IsTrue(bursts.Bursts.Count > 0 && bursts.Bursts.All(b => b.X >= box.Left && b.X <= box.Right && b.Y >= box.Top && b.Y <= box.Bottom));

        TestGame.Call(game, "ApplyChainPoison", new ChainPoisonEvent(1, 1, 1, 0));
        Assert.AreEqual(middle, (fx.Fx[^1].X, fx.Fx[^1].Y));

        var shower = TestGame.Get<Dictionary<int, WzSkillData>>(game, "_wzSkills")[WzSkillData.MeteorShower];
        int before = fx.Fx.Count;
        ClientSkills.Default.For(WzSkillData.MeteorShower).AfterCastFx(fx, shower, -10, 0, true, SkillFx.LocalActor);
        var meteors = fx.Fx.Skip(before).ToList();
        Assert.AreEqual(WzSkillData.MeteorTiles, meteors.Count);
        (float, float) Anchored(int tile, float x, float y)
        {
            var art = shower.Art[$"tile{tile}"];
            var picture = fx.Textures[art.Frames[WzSkillData.MeteorImpactFrame]];
            return MeteorLayout.Anchor(art.Origins[WzSkillData.MeteorImpactFrame], picture.Width, picture.Height, x, y, true);
        }
        Assert.AreEqual(Anchored(0, middle.Item1, box.Bottom), (meteors[0].X, meteors[0].Y)); // the only target
        for (int i = 1; i < meteors.Count; i++) Assert.AreEqual(Anchored(i, 0, 0).Item2, meteors[i].Y, "a random place at the caster's feet, none on the placeholder");
    }

    // The hit that kills an arm comes before what it sets off (the server sends the hits first): the chain burst and Flame Haze's fire stand on the box that hit met.
    [TestMethod]
    public void KillingHit_TheChainBurstAndTheHaze_StandOnTheLastHitBox()
    {
        NeedArm();
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800103, -10f, 86f, 100L, 100L);
        var arm = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[1];
        arm.Update(0.016f);
        var box = arm.Bounds!.Value;
        var middle = ((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2);
        TestGame.Call(game, "ApplyHit", 1, 100L, 0L, true, 0L, 0, false, true, 0, false);
        Assert.IsNull(arm.Box, "die1 has no box");

        var fx = TestGame.Get<SkillEffects>(game, "_effects");
        TestGame.Call(game, "ApplyChainPoison", new ChainPoisonEvent(1, 1, 1, 0));
        Assert.AreEqual(middle, (fx.Fx[^1].X, fx.Fx[^1].Y));

        ClientSkills.Default.For(WzSkillData.FlameHaze).Landed(fx, middle.Item1, middle.Item2, SkillFx.LocalActor);
        var bursts = fx.Haze.Single();
        for (int t = 0; t < 1300; t += 16) bursts.Update(0.016f);
        Assert.IsTrue(bursts.Bursts.Count > 0 && bursts.Bursts.All(b => b.X >= box.Left && b.X <= box.Right && b.Y >= box.Top && b.Y <= box.Bottom));
    }

    // A Spine mob's HP bar, icons and ring follow the box it has now, not the one of the last hit; a normal mob's numbers stand over its feet, not on its box.
    [TestMethod]
    public void TheBarFollowsTheBoxOfNow_AndANormalMobsNumberStandsOverItsFeet()
    {
        NeedArm();
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800103, -10f, 86f, 100L, 100L);
        TestGame.Call(game, "ApplySpawn", 2, 8800111, -10f, 86f, 100L, 100L);
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var arm = mobs[1];
        arm.Update(0.016f);
        TestGame.Call(game, "ApplyHit", 1, 5L, 95L, true, 0L, 0, false, true, 0, false);
        var hit = arm.HitBounds!.Value;
        arm.SetAction("skill1");
        for (int t = 0; t < 2000 && (arm.Bounds is not { } now || Math.Abs(now.Top - hit.Top) < 20); t += 16) arm.Update(0.016f);
        var box = arm.Bounds!.Value; // the slam has moved it: another box than the one the hit met
        Assert.IsTrue(Math.Abs(box.Top - hit.Top) >= 20);
        Assert.AreEqual(((box.Left + box.Right) / 2, box.Top), arm.Head);
        for (int t = 0; t < 2000; t += 16) arm.Update(0.016f);
        Assert.IsNull(arm.Box);
        Assert.AreEqual(((arm.HitBounds!.Value.Left + arm.HitBounds.Value.Right) / 2, arm.HitBounds.Value.Top), arm.Head);

        var statue = mobs[2];
        var numbers = TestGame.Get<List<FloatingNumber>>(game, "_numbers");
        numbers.Clear();
        Assert.IsNotNull(statue.Box, "it has one, 18 px over its feet");
        TestGame.Call(game, "ApplyHit", 2, 5L, 95L, true, 0L, 0, false, true, 0, false);
        Assert.AreEqual((statue.X, statue.Y - statue.BodyHeight), (numbers.Single().X, numbers.Single().Y));
        Assert.AreEqual((statue.X, statue.Y - statue.BodyHeight), statue.Head);
    }

    // The dug down body's box reaches under the ground: its bind ring stays at its feet.
    [TestMethod]
    public void TheBindRingOfADugDownBody_StaysAtItsFeet()
    {
        NeedArm();
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800102, -10f, 86f, 100L, 100L);
        var body = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[1];
        body.SetAction("attack9");
        for (int t = 0; t < 1000; t += 16) body.Update(0.016f);
        Assert.IsTrue(body.Bounds!.Value.Bottom > body.Y + 100);
        Assert.AreEqual(86, MushTownGame.BindBox(body, -10, null, 0).Bottom);
    }

    // The same box under the ground: the hit spark stays above its feet.
    [TestMethod]
    public void TheHitSparkOfADugDownBody_StaysAboveItsFeet()
    {
        NeedArm();
        using var game = InAltar(new SaveData());
        TestGame.Call(game, "ApplySpawn", 1, 8800102, -10f, 86f, 100L, 100L);
        var body = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs")[1];
        body.SetAction("attack9");
        for (int t = 0; t < 1000; t += 16) body.Update(0.016f);
        Assert.IsTrue(body.Bounds!.Value.Top + body.Bounds!.Value.Bottom > 2 * body.Y, "the middle of the box is under the ground");

        TestGame.Call(game, "ApplyHit", 1, 5L, 95L, true, 0L, 2001008, false, true, 0, false); // Energy Bolt has hit art

        var spark = TestGame.Get<SkillEffects>(game, "_effects").Fx.Single();
        Assert.IsTrue(spark.Y <= body.Y, $"spark at {spark.Y}, feet at {body.Y}");
    }

    private static void NeedArm()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        for (; !File.Exists(Path.Combine(root.FullName, "assets", "mob", "8800130.json")); root = root.Parent!)
            if (root.Parent == null) Assert.Inconclusive("no exported assets above the test output");
    }

    // A game on the altar map with a new character, outside the net.
    private MushTownGame InAltar(SaveData save)
    {
        UiWindow.List.Clear();
        var data = Directory.CreateTempSubdirectory("mt-explosion-");
        _tempDirs.Add(data);
        var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, data.FullName, quiet: true);
        try
        {
            TestGame.EmptyInput(game);
            game.RunOneFrame();
            save.Slots[0] = new CharaSlot { Name = "hero" };
            TestGame.Get<CharaSession>(game, "_session").Save = save;
            TestGame.Get<CharaSession>(game, "_session").Slot = 0;
            TestGame.Call(game, "LoadBossParty");
            TestGame.Call(game, "LoadMapData", 280030000);
            return game;
        }
        catch { game.Dispose(); throw; }
    }

    // The others see the hit on him: his State says it while his hit picture plays (through the real server), and a peer's State that says it raises the picture
    // on that peer, once. A stun alone does not.
    [TestMethod]
    public void Explosion_HitShowsOnTheOtherPlayersScreen()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "effect", "explosionhit.json"))) Assert.Inconclusive("no exported assets");
        using var server = new GameServer(_ => { }, assets, 0);
        server.Start();
        using var link = new NetClient(_ => { });
        using var other = new NetClient(_ => { });
        link.Connect("127.0.0.1", server.Port);
        other.Connect("127.0.0.1", server.Port);
        // one boss room for the two (T-20261220213452): in the lobby he joins the other's party, the other goes in, and he goes after the call
        static void Wait(Func<bool> done) => Assert.IsTrue(SpinWait.SpinUntil(done, 5000), "timed out");
        other.SendState(211042300, 0, 86, Net.ActStand, 0, true);
        link.SendState(211042300, 0, 86, Net.ActStand, 0, true);
        Wait(() => link.TryTake(out _)); // the server has both places
        Wait(() => other.TryTake(out _));
        other.SendPartyMake();
        other.SendPartyInvite(link.PlayerId);
        Wait(() => link.TryTakePartyAsk(out _));
        link.SendPartyAnswer(true);
        Wait(() => other.TryTakeParty(out var party) && party.Members.Length == 2);
        other.SendState(280030000, -300, 86, Net.ActStand, 0, true);
        BossCallEvent call = default;
        Wait(() => link.TryTakeBossCall(out call));
        link.SendBossJoin(call.Room);

        var save = new SaveData();
        using var game = InAltar(save);
        var chara = save.Slots[0]!;
        TestGame.Get<NetworkSession>(game, "_network").Client = link;
        TestGame.Call(game, "RefreshStats");
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        var warnings = (List<AreaWarningArt>)game.GetType().GetField("_areaWarnings", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        (mover.X, mover.Y) = (100, 86);

        // what the other player receives of our next frame
        RemoteEvent Sent()
        {
            while (other.TryTake(out _)) { }
            TestGame.Call(game, "PumpNet");
            var until = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < until)
                if (other.TryTake(out var e) && !e.Gone && e.Id == link.PlayerId) return e;
                else Thread.Sleep(5);
            throw new AssertFailedException("no State came");
        }
        void PlayOut()
        {
            foreach (var a in warnings) a.Update(1f);
            TestGame.Call(game, "CollectDeadAreaWarnings");
        }

        fighter.ReviveInvincibleMs = 1000;
        chara.Hp = 100000;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 50, Stun: true));
        Assert.IsFalse(Sent().Blasted, "an invincible player is not hit");
        fighter.ReviveInvincibleMs = 0;
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 50, Stun: true));
        var hit = Sent();
        Assert.IsTrue(hit.Blasted);
        PlayOut();
        Assert.IsFalse(Sent().Blasted, "over when the picture is");
        chara.Hp = 1; // the hit that kills stuns nobody, and shows all the same
        TestGame.Call(game, "ApplyFixedHurt", new FixedHurtEvent(280030000, 50, Stun: true));
        var killed = Sent();
        Assert.IsTrue(killed.Blasted && killed.Dead && !killed.Stunned);
        PlayOut();

        // the other side: the same States, as a peer's
        var peer = hit with { Id = 99, Blasted = false, Stunned = true, X = -200 };
        TestGame.Call(game, "ApplyRemote", peer);
        Assert.AreEqual(0, warnings.Count, "a stun alone shows no hit");
        TestGame.Call(game, "ApplyRemote", peer with { Blasted = true });
        TestGame.Call(game, "ApplyRemote", peer with { Blasted = true });
        Assert.AreEqual((-200f, peer.Y - 40), warnings.Single().Place);
        TestGame.Call(game, "ApplyRemote", peer with { Blasted = true, X = -150 }); // and goes where the peer goes
        Assert.AreEqual((-150f, peer.Y - 40), warnings.Single().Place);
        TestGame.Call(game, "ApplyRemote", peer);
        TestGame.Call(game, "ApplyRemote", peer with { Blasted = true });
        Assert.AreEqual(2, warnings.Count, "the next explosion shows again");
    }
}
