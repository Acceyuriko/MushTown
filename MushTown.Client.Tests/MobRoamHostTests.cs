using System.Reflection;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// What a player sees after mobs caught him, on the path the game plays on (the menu always hosts or joins): the real server ticking the exported maps and the
// positions a client receives. A mob that caught up stops beside him, on one side and then the other, so it is seen going to and fro.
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
        var mobs = (MobWorld)Field(server, "_mobs");
        var mobLock = Field(server, "_mobLock");
        lock (mobLock) mobs.SummonBossBody(BossMap);
        Pump(2000);
        lock (mobLock) mobs.ForceBossStage2(BossMap); // the small mobs come
        Pump(500);
        for (int i = 0; i < 4 * 13; i++)
        {
            Pump(250);
            walk.Sample();
            boss.Sample();
        }

        Check(walk, 2, "the map's mobs");
        Check(boss, 5, "Zakum's summons");
    }

    // Over 10 s from the moment a mob is within 100 px, the farthest point (and it stays with him: one that walks on by is wandering, not hunting): where it
    // stood (the same x twice running), its first stop included.
    private static void Check(Watcher w, int atLeast, string who)
    {
        int caught = 0;
        var stops = new List<float>();
        foreach (var (uid, xs) in w.Track)
        {
            int start = xs.FindIndex(x => Math.Abs(x) <= 100);
            if (start < 0 || xs.Count - start < 40) continue;
            var seen = xs.Skip(start).Take(40).ToList();
            if (seen.Any(x => Math.Abs(x) > 120)) continue;
            caught++;
            var own = new List<float>();
            for (int i = 1; i < seen.Count; i++)
                if (seen[i] == seen[i - 1] && (own.Count == 0 || own[^1] != seen[i])) own.Add(seen[i]);
            stops.AddRange(own);
            Assert.IsTrue(seen.Min() <= -15 && seen.Max() >= 15, $"{who}: {uid} is seen on both sides of him: {string.Join(" ", seen)}");
        }
        Assert.IsTrue(caught >= atLeast, $"{who}: {caught} caught up");
        Assert.IsTrue(stops.Count(x => Math.Abs(x) >= 25) >= stops.Count * 0.85f, $"{who} stop beside him, not on him: {string.Join(" ", stops)}");
    }

    // One joined player: he stands, and keeps the x of each mob of his kind relative to his own.
    private sealed class Watcher : IDisposable
    {
        private readonly NetClient _client = new(_ => { });
        private readonly int _map;
        private readonly Dictionary<int, (float X, float Y)> _last = new();
        public float X, Y;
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
