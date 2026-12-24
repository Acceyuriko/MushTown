using System.Diagnostics;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// Zakum on the path the game is played on (T-20261224104736): a hosted game, its own server beside it, frames in real time.
[TestClass]
public class ZakumHostedTests
{
    private const int Map = 280030000, Elixir = 2000005;

    private static object? Call(object o, string method, params object?[] args) =>
        o.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);

    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    [TestMethod]
    public void Hosted_SummonsAreDrawnGliding_AndTheExplosionHitsBeforeThePetRefills()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "effect", "explosionhit.json"))) Assert.Inconclusive("no exported assets");

        // a new character with a pet that refills his HP, standing in the altar of his own room
        UiWindow.List.Clear();
        var data = Directory.CreateTempSubdirectory("mt-hosted-");
        using var game = new MushTownGame(new ShotOptions(), false, null, false, false, 0, data.FullName, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        var chara = new CharaSlot
        {
            Name = "hero",
            PetSlots = new List<CashPiece?> { new() { ItemId = 5002197, Uid = 1 }, null, null },
            PetHpPotion = Elixir,
            PetHpThreshold = 70
        };
        Assert.IsTrue(Inventory.Add(chara, "use", Elixir, 5));
        var session = TestGame.Get<CharaSession>(game, "_session");
        session.Save = new SaveData();
        session.Save.Slots[0] = chara;
        session.Slot = 0;
        TestGame.Call(game, "LoadBossParty");
        TestGame.Call(game, "LoadMapData", Map);
        var mover = TestGame.Get<PlayerMover>(game, "_mover");
        (mover.X, mover.Y) = (-250, 86);
        var net = TestGame.Get<NetworkSession>(game, "_network");
        net.Start(true, null, _ => { }, assets, port: 0);
        TestGame.Call(game, "PushBuild");
        TestGame.Call(game, "PushName");
        TestGame.Call(game, "PushAppearance");
        session.PendingMode = "host";
        Call(Field(game, "_loading"), "StartRandom");
        TestGame.Call(game, "FinishEnterGame");

        var world = (MobWorld)Field(net.Server!, "_mobs");
        var mobLock = Field(net.Server!, "_mobLock");
        var mobs = TestGame.Get<Dictionary<int, MobArt>>(game, "_mobs");
        var fighter = TestGame.Get<CombatSession>(game, "_combat").Fighter;
        var clock = Stopwatch.StartNew();
        double last = 0;
        bool Frames(int ms, Func<bool>? until = null, Action? each = null)
        {
            var end = clock.Elapsed.TotalMilliseconds + ms;
            while (clock.Elapsed.TotalMilliseconds < end)
            {
                double now = clock.Elapsed.TotalMilliseconds, elapsed = now - last;
                if (elapsed < 16.6) { Thread.Sleep(1); continue; }
                last = now;
                game.UpdateFrame(new GameTime(TimeSpan.FromMilliseconds(now), TimeSpan.FromMilliseconds(elapsed)),
                    () => new KeyboardState(), () => new MouseState());
                each?.Invoke();
                if (until?.Invoke() == true) return true;
            }
            return false;
        }

        fighter.ReviveInvincibleMs = 600000; // nothing hurts him until the explosion is looked at
        long max = (long)TestGame.Call(game, "MaxHpNow")!;
        chara.Hp = max; // full, so the pet drinks nothing yet (a drink starts the altar's 10 s potion cooldown)
        Frames(500);
        lock (mobLock) world.SummonBossBody(Map);
        Frames(2500);
        lock (mobLock) world.ForceBossStage2(Map); // the small mobs come, and the first charge
        Frames(1000);

        // every drawn summon goes a little each frame, not a server step at a time
        var drawn = new Dictionary<int, (float X, float Y)>();
        var steps = new List<float>();
        Frames(3000, each: () =>
        {
            foreach (var (uid, m) in mobs)
            {
                if (m.Mob is < 8800111 or > 8800116) continue;
                if (drawn.TryGetValue(uid, out var was))
                {
                    float step = Vector2.Distance(new Vector2(was.X, was.Y), new Vector2(m.X, m.Y));
                    if (step > 0.01f) steps.Add(step);
                }
                drawn[uid] = (m.X, m.Y);
            }
        });
        steps.Sort();
        Assert.IsTrue(steps.Count > 200, $"the summons walk and fly: {steps.Count} moving frames");
        Assert.IsTrue(steps[steps.Count * 95 / 100] < 5f, $"19 of 20 frames move under 5 px: {steps[steps.Count * 95 / 100]}");

        // the explosion takes his HP through the real server, and the pet's Elixir has it back a frame later
        Assert.AreEqual((max, 5), (chara.Hp, Inventory.Count(chara, "use", Elixir)));
        fighter.ReviveInvincibleMs = 0;
        lock (mobLock)
        {
            world.ForceBossStage2(Map); // the two arms the charge brought back slam for all of his HP
            var server = (Phase)Field(world, "_mobs");
            foreach (var m in server.Live<Mob>().Where(m => m.MobId is >= 8800111 and <= 8800116).ToList())
                server.Owner.RemoveChild(m.Owner); // one touch would kill this character, with nothing on him
            ((BossFight)Call(world, "FightOf", Map)!).TickClock(BossFight.ChargeMs);
        }
        Assert.IsTrue(Frames(3000, until: () => chara.Hp <= max / 50), $"hit: {chara.Hp} of {max}");
        var hit = TestGame.Get<List<AreaWarningArt>>(game, "_areaWarnings").Single(a => a.Follow != null);
        Assert.AreEqual((mover.X, mover.Y - 40), hit.Place);
        Assert.IsTrue(Frames(500, until: () => chara.Hp == max), $"refilled: {chara.Hp} of {max}");
        Assert.AreEqual(4, Inventory.Count(chara, "use", Elixir));
    }
}
