using MushTown.Shared;

namespace MushTown.Tests;

// The flight of an orb of a force atom (T-20261202212423): a pure function of the motion numbers, the two places and a seed (the numbers are ForceAtomInfo 28: first impact 40..45, second 3..5, angle 0..360), and
// the OrbEvent that carries the seeds over the wire.
[TestClass]
public class AtomFlightTests
{
    private static readonly AtomMotion Motion = new(40, 45, 3, 5, 0, 360, 720);

    private static (float X, float Y)[] Fly(int seed, float toX = 400, float toY = 0) => AtomFlight.Path(Motion, 0, -300, toX, toY, seed);

    // The same numbers give the same path and the same landing time (what the server counts and the client draws), another seed another path; the orb ends on the target and starts where it was made.
    [TestMethod]
    public void Path_SameSeedSamePath_EndsOnTheTarget()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var a = Fly(seed);
            CollectionAssert.AreEqual(a, Fly(seed));
            Assert.AreEqual(AtomFlight.LandMs(a), AtomFlight.LandMs(Motion, 0, -300, 400, 0, seed));
            Assert.AreEqual((0f, -300f), a[0]);
            Assert.AreEqual((400f, 0f), a[^1]);
        }
        Assert.IsTrue(Enumerable.Range(0, 50).Select(seed => string.Join(";", Fly(seed))).Distinct().Count() > 40, "the paths are not all alike");
        Assert.IsTrue(Enumerable.Range(0, 50).Select(seed => AtomFlight.LandMs(Fly(seed))).Distinct().Count() > 3, "the landing times are not all alike");
    }

    // Slow first, fast at the end: over many seeds the steps of the last third of the ticks are longer than the steps of the first third (the last step, which stops on the target, is left out).
    [TestMethod]
    public void Path_SpeedsUp()
    {
        double first = 0, last = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var p = Fly(seed, 600, 100);
            var steps = Enumerable.Range(1, p.Length - 2).Select(i => Math.Sqrt(Math.Pow(p[i].X - p[i - 1].X, 2) + Math.Pow(p[i].Y - p[i - 1].Y, 2))).ToList();
            int third = Math.Max(1, steps.Count / 3);
            first += steps.Take(third).Average();
            last += steps.Skip(steps.Count - third).Average();
        }
        Assert.IsTrue(last > first * 1.5, $"first third {first / 200:F1} px a tick, last third {last / 200:F1}");
    }

    // A target that is near, or behind the orb, is hit too (never an endless flight), and the orb is on the path between ticks.
    [TestMethod]
    public void Path_AlwaysHits_AndAtInterpolates()
    {
        for (int seed = 0; seed < 300; seed++)
            foreach (var (tx, ty) in new[] { (0f, -290f), (-700f, 100f), (900f, -450f), (0f, -300f) })
            {
                var p = AtomFlight.Path(Motion, 0, -300, tx, ty, seed);
                Assert.IsTrue(p.Length >= 2 && p.Length < 200, $"seed {seed} to {tx},{ty}: {p.Length} ticks");
                Assert.AreEqual((tx, ty), p[^1]);
            }
        var path = Fly(3);
        Assert.AreEqual(path[0], AtomFlight.At(path, 0));
        Assert.AreEqual(path[1], AtomFlight.At(path, AtomFlight.TickMs));
        Assert.AreEqual(path[^1], AtomFlight.At(path, AtomFlight.LandMs(path) + 500));
        var mid = AtomFlight.At(path, AtomFlight.TickMs / 2f);
        Assert.AreEqual((path[0].X + path[1].X) / 2, mid.X, 0.001);
    }

    // OrbEvent over the wire format: the encoded bytes decode to the same event, whatever the number of orbs.
    [TestMethod]
    public void OrbEvent_RoundTrips()
    {
        foreach (int count in new[] { 0, 1, 25 })
        {
            var e = new OrbEvent(400021001, 7, Enumerable.Range(0, count).Select(i => new OrbEvent.Orb(i * 1.5f, -i, 100 + i, 50f, 1000 + i, 1080 + i, 40 + i, 9000 + i)).ToArray());
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) e.Encode(w);
            ms.Position = 0;
            var back = OrbEvent.Decode(new BinaryReader(ms));
            Assert.AreEqual(e.Skill, back.Skill);
            Assert.AreEqual(e.Map, back.Map);
            CollectionAssert.AreEqual(e.Orbs, back.Orbs);
            Assert.AreEqual(ms.Length, ms.Position, "the whole body is read");
        }
    }

    // OrbSpawnEvent over the wire format: the encoded bytes decode to the same event, whatever the number of orbs.
    [TestMethod]
    public void OrbSpawnEvent_RoundTrips()
    {
        foreach (int count in new[] { 0, 1, 25 })
        {
            var e = new OrbSpawnEvent(400021001, 7, Enumerable.Range(0, count).Select(i => new OrbSpawnEvent.Spawn(i + 1, i * 1.5f, -i, 1080, 20000 - i)).ToArray());
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) e.Encode(w);
            ms.Position = 0;
            var back = OrbSpawnEvent.Decode(new BinaryReader(ms));
            Assert.AreEqual(e.Skill, back.Skill);
            Assert.AreEqual(e.Map, back.Map);
            CollectionAssert.AreEqual(e.Orbs, back.Orbs);
            Assert.AreEqual(ms.Length, ms.Position, "the whole body is read");
        }
    }
}
