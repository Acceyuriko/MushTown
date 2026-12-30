using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// What a player sees after mobs caught him, on the path the game plays on (the menu always hosts or joins): the real server ticking the exported maps and the
// positions a client receives. A mob that caught up goes past him and comes back, so it is seen going to and fro.
[TestClass]
public class MobRoamHostTests
{
    private const int NormalMap = 1010100, BossMap = 280030000;

    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;

    [TestMethod]
    public void CaughtUpMobs_AreSeenGoingToAndFro()
    {
        var assets = Path.Combine(Path.GetDirectoryName(MushTownGame.LayoutsDir)!, "assets");
        if (!File.Exists(Path.Combine(assets, "mob", "8800102.json"))) Assert.Inconclusive("no exported assets");
        using var server = new GameServer(_ => { }, assets, 0);
        server.Start();
        using var walk = new Watcher(server.Port, NormalMap, 0, 0);
        using var boss = new Watcher(server.Port, BossMap, -250, 86);
        void Pump(int ms)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                walk.Pump();
                boss.Pump();
                Thread.Sleep(16);
            }
        }

        Pump(500);
        (walk.X, walk.Y) = (-201, -805); // he stands on the flat floor where the map puts several of its mobs
        var mobs = (MobWorld)typeof(GameServer).GetMethod("WorldOf", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(server, new object[] { boss.Id })!; // his boss room
        var mobLock = Field(server, "_mobLock");
        lock (mobLock)
        {
            mobs.MarkBossReady(BossMap, boss.Id);
            mobs.SummonBossBody(BossMap);
        }
        Pump(2000);
        lock (mobLock) mobs.ForceBossStage2(BossMap); // the small mobs come
        Pump(500);
        for (int i = 0; i < 4 * 25; i++) // the Zakum summons stand while they attack, so they are slow to arrive
        {
            Pump(250);
            walk.Sample();
            boss.Sample();
        }

        Check(walk, 2, "the map's mobs");
        Check(boss, 5, "Zakum's summons");
    }

    // Over 10 s from the moment a mob is within 100 px, the farthest point (and it stays with him: one that walks on by is wandering, not hunting): it is on
    // both sides of him, and it turns back.
    private static void Check(Watcher w, int atLeast, string who)
    {
        int caught = 0;
        foreach (var (uid, xs) in w.Track)
        {
            int start = xs.FindIndex(x => Math.Abs(x) <= 100);
            if (start < 0 || xs.Count - start < 40) continue;
            var seen = xs.Skip(start).Take(40).ToList();
            if (seen.Any(x => Math.Abs(x) > 200)) continue; // the widest summon box ends 101 px from its feet, and a pass goes up to 40 more
            caught++;
            var ways = seen.Zip(seen.Skip(1)).Select(p => Math.Sign(p.Second - p.First)).Where(d => d != 0).ToList();
            Assert.IsTrue(seen.Min() <= -15 && seen.Max() >= 15, $"{who}: {uid} is seen on both sides of him: {string.Join(" ", seen)}");
            Assert.IsTrue(ways.Zip(ways.Skip(1)).Any(p => p.First != p.Second), $"{who}: {uid} turns back: {string.Join(" ", seen)}");
        }
        Assert.IsTrue(caught >= atLeast, $"{who}: {caught} caught up");
    }

    // One joined player: he stands, and keeps the x of each mob of his kind relative to his own.
    private sealed class Watcher : IDisposable
    {
        private readonly NetClient _client = new(_ => { });
        private readonly int _map;
        private readonly Dictionary<int, (float X, float Y)> _last = new();
        public float X, Y;
        public int Id => _client.PlayerId;
        public readonly Dictionary<int, (float X, float Y)> Born = new();
        public readonly Dictionary<int, List<float>> Track = new();

        public Watcher(int port, int map, float x, float y)
        {
            (_map, X, Y) = (map, x, y);
            _client.Connect("127.0.0.1", port);
        }

        public void Pump()
        {
            _client.SendState(_map, X, Y, Net.ActStand, 0, true);
            while (_client.TryTakeMob(out var m))
            {
                if (!m.Spawn) continue;
                if (_map == NormalMap || m.Mob is >= 8800111 and <= 8800116) Born[m.Uid] = (m.X, m.Y);
            }
            while (_client.TryTakeMove(out var mv)) _last[mv.Uid] = (mv.X, mv.Y);
            while (_client.TryTakeHurt(out _)) { }
        }

        public void Sample()
        {
            foreach (var (uid, at) in _last.Where(e => Born.ContainsKey(e.Key)))
            {
                if (!Track.TryGetValue(uid, out var t)) Track[uid] = t = new();
                t.Add(Math.Abs(at.Y - Y) <= 45 ? at.X - X : float.MaxValue); // one on another floor is not beside him
            }
        }

        public void Dispose() => _client.Dispose();
    }
}
