using System.Collections;
using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The picture of the Zakum body's explosion (T-20261224000523): its 11 bust_N events raise 11 statues, each with its own player at its own place, and the
// hit shows on the character it lands on.
[TestClass]
public class ZakumExplosionTests
{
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
    }

    // A game on the altar map with a new character, outside the net.
    private static MushTownGame InAltar(SaveData save)
    {
        UiWindow.List.Clear();
        var data = Directory.CreateTempSubdirectory("mt-explosion-");
        var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, data.FullName, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        save.Slots[0] = new CharaSlot { Name = "hero" };
        TestGame.Get<CharaSession>(game, "_session").Save = save;
        TestGame.Get<CharaSession>(game, "_session").Slot = 0;
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", 280030000);
        return game;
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
        other.SendState(280030000, -300, 86, Net.ActStand, 0, true);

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
