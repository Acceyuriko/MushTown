using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class MoveEffectTests
{
    private static readonly int[] MoveEffectItems = { 1062114, 1062116, 1062119, 1082588, 1082581, 1032324 };
    private static readonly (int Id, long Price)[] ListedBottoms =
    {
        (1062114, 31_000_000L),
        (1062116, 19_000_000L),
        (1062119, 20_000_000L),
    };

    [TestMethod]
    public void ExportedMoveEffects_MetadataImagesAndBottomsCatalogValid()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        using var game = TestGame.Loaded("movefx-export.png", chara);
        TestGame.Call(game, "LoadCashShop");

        foreach (int id in MoveEffectItems)
        {
            var def = game.Items[id];
            Assert.IsTrue(def.Cash, $"cash {id}");
            Assert.IsTrue(def.HasArt, $"hasArt {id}");
            Assert.IsNotNull(def.MoveEffect, $"moveEffect {id}");
            var eff = def.MoveEffect!;
            Assert.IsTrue(eff.GenOnMove, $"genOnMove {id}");
            Assert.IsFalse(eff.Follow, $"follow {id}");
            Assert.AreEqual(1200, eff.Delay, $"delay {id}");
            Assert.AreEqual(-1, eff.Z, $"z {id}");
            Assert.IsTrue(eff.Interval > 0, $"interval {id}");
            Assert.IsTrue(eff.Groups.Count > 0, $"groups {id}");
            foreach (var g in eff.Groups)
            {
                Assert.IsTrue(g.Frames.Count > 0);
                foreach (var f in g.Frames)
                    Assert.IsTrue(File.Exists(Path.Combine(TestGame.Get<string>(game, "_assetsDir"), f.Image)), $"missing png {f.Image}");
            }
        }

        // Ordinary items without info/effect stay null.
        Assert.IsNull(game.Items[1062145].MoveEffect);
        Assert.IsNull(game.Items[ItemData.StarterOverall].MoveEffect);

        // Only the 3 deferred bottoms are listed in Fashion / Bottoms at exact prices.
        foreach (var (id, price) in ListedBottoms)
        {
            var entry = game.CashShop.Items.Single(x => x.Id == id);
            Assert.AreEqual("Fashion", entry.Group);
            Assert.AreEqual("Bottoms", entry.Tab);
            Assert.AreEqual(price, entry.Price);
        }
        // Royal 3 items are now listed in cashshop.json (T-20261225233937).
        foreach (var (id, tab, price) in new[]
        {
            (1082588, "Gloves", 36_000_000L),
            (1082581, "Gloves", 30_000_000L),
            (1032324, "Accessories", 35_000_000L),
        })
        {
            var entry = game.CashShop.Items.Single(x => x.Id == id);
            Assert.AreEqual("Fashion", entry.Group);
            Assert.AreEqual(tab, entry.Tab);
            Assert.AreEqual(price, entry.Price);
        }
    }

    [TestMethod]
    public void Component_GenOnMoveFollowLayerAlphaAndCleanup()
    {
        var behindDef = new MoveEffectDef
        {
            GenOnMove = true,
            Follow = false,
            Left = -5,
            Right = 5,
            Top = -10,
            Bottom = -10,
            Dx = 10,
            Dy = -20,
            Delay = 500,
            Interval = 100,
            Z = -1,
            Groups = new() { new MoveEffectGroup { Frames = new() { new MoveEffectFrame { Image = "a.png", Ox = 5, Oy = 5, Delay = 500, A0 = 200, A1 = 100 } } } },
        };
        var followFrontDef = new MoveEffectDef
        {
            GenOnMove = false,
            Follow = true,
            Left = 0,
            Right = 0,
            Top = 0,
            Bottom = 0,
            Delay = 400,
            Interval = 100,
            Z = 2,
            Groups = new() { new MoveEffectGroup { Frames = new() { new MoveEffectFrame { Image = "b.png", Ox = 2, Oy = 2, Delay = 400, A0 = 255, A1 = 255 } } } },
        };

        var fx = new MoveEffectFx(42);
        // Standing with GenOnMove=true spawns nothing.
        fx.Sync(new[] { (1, behindDef) }, moving: false, feetX: 100, feetY: 200, facingRight: false, alive: true);
        fx.Update(0.3f);
        Assert.AreEqual(0, fx.ParticleCount);

        // Moving spawns 3 particles in 300ms at 100ms interval.
        fx.Sync(new[] { (1, behindDef) }, moving: true, feetX: 100, feetY: 200, facingRight: false, alive: true);
        fx.Update(0.3f);
        Assert.AreEqual(3, fx.ParticleCount);

        // Stopping stops spawning while existing particles finish their delay ms lifetime.
        fx.Sync(new[] { (1, behindDef) }, moving: false, feetX: 250, feetY: 200, facingRight: false, alive: true);
        var behindDraws = new List<(string img, int x, int y, byte a)>();
        fx.Draw(front: false, (img, x, y, _, _, _, a) => behindDraws.Add((img, x, y, a)));
        Assert.AreEqual(3, behindDraws.Count);
        Assert.IsTrue(behindDraws.All(d => d.x >= 95 && d.x <= 105), "non-follow stays near spawn feetX=100");
        Assert.IsTrue(behindDraws.All(d => d.a == 200), "alpha starts at A0");
        fx.Update(0.25f);
        Assert.AreEqual(3, fx.ParticleCount);
        behindDraws.Clear();
        fx.Draw(front: false, (img, x, y, _, _, _, a) => behindDraws.Add((img, x, y, a)));
        Assert.IsTrue(behindDraws.All(d => d.a < 200 && d.a >= 100), "alpha interpolates toward A1");
        fx.Update(0.3f);
        Assert.AreEqual(0, fx.ParticleCount);

        // Follow=true and Z>=0 draws in front bucket and moves with feet.
        fx.Sync(new[] { (2, followFrontDef) }, moving: false, feetX: 100, feetY: 200, facingRight: false, alive: true);
        fx.Update(0.15f);
        fx.Sync(new[] { (2, followFrontDef) }, moving: false, feetX: 300, feetY: 220, facingRight: false, alive: true);
        var frontDraws = new List<(int x, int y)>();
        fx.Draw(front: true, (_, x, y, _, _, _, _) => frontDraws.Add((x, y)));
        Assert.AreEqual(1, frontDraws.Count);
        Assert.AreEqual((300, 220), frontDraws[0]);

        // Unequip removes that item's live particles immediately.
        fx.Sync(Array.Empty<(int, MoveEffectDef)>(), moving: false, feetX: 300, feetY: 220, facingRight: false, alive: true);
        Assert.AreEqual(0, fx.ParticleCount);
    }

    [TestMethod]
    public void Game_LocalAndPeerMoveEffects_SyncAndCleanup()
    {
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        chara.Mesos = 100_000_000;
        using var game = TestGame.Loaded("movefx-game.png", chara);
        TestGame.Call(game, "LoadCashShop");
        TestGame.Call(game, "LoadDollAssets", new List<int>());
        TestGame.Set(game, "_screen", Enum.Parse(TestGame.Get<object>(game, "_screen").GetType(), "Game"));

        Assert.IsTrue(CashShop.Buy(chara, 1062114, 31_000_000L, game.Items[1062114], 1, decorative: true));
        Assert.IsTrue(Progression.WearCash(chara, 1062114, game.Items));

        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        var fx = TestGame.Get<MoveEffectFx>(game, "_moveFx");
        mover.X = 500; mover.Y = 300; mover.Action = "stand1";
        TestGame.Call(game, "SyncMoveEffects");
        fx.Update(0.3f);
        Assert.AreEqual(0, fx.ParticleCount);

        mover.Action = "walk1";
        TestGame.Call(game, "SyncMoveEffects");
        fx.Update(0.35f);
        Assert.IsTrue(fx.ParticleCount >= 3);

        // Cash shop clears live particles.
        game.EnterCashShop();
        Assert.AreEqual(0, fx.ParticleCount);

        // Peer wearing 1062114 spawns move effects when walking.
        TestGame.Call(game, "ApplyRemote", new RemoteEvent(false, 2, 100000000, 400, 300, Net.ActWalk, 0, false));
        var remotes = TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes");
        var peer = remotes[2];
        peer.SetAppearance(new AppearanceEvent(2, 0, chara.Hair, chara.Face, new[] { 1062114 }, chara.WornIds().ToArray()));
        TestGame.Call(game, "SyncMoveEffects");
        peer.MoveFx.Update(0.35f);
        Assert.IsTrue(peer.MoveFx.ParticleCount >= 3);

        // Map/FX clear wipes both local and peer particles.
        TestGame.Call(game, "DropFx");
        Assert.AreEqual(0, fx.ParticleCount);
        Assert.AreEqual(0, peer.MoveFx.ParticleCount);
    }

    [TestMethod]
    public void TravelTo_LocalModeClearsMoveEffects()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Call(game, "StartLocalWorld");
        var fx = TestGame.Get<MoveEffectFx>(game, "_moveFx");
        fx.Sync(new[] { (1062114, game.Items[1062114].MoveEffect!) }, moving: true, feetX: 100, feetY: 200, facingRight: true, alive: true);
        fx.Update(0.35f);
        Assert.IsTrue(fx.ParticleCount >= 3);
        TestGame.Call(game, "TravelTo", 10000);
        Assert.AreEqual(0, fx.ParticleCount);
    }
}
