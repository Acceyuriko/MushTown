using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The look of Poison Nova's clouds (GroundZoneFx.StartClouds): one zone event draws the whole ring from the zone's age, with NovaFlight, the function the server judges by. The art here is dummy (the frame
// counts and times are the WZ ones: s1 and c1 6 frames of 90 ms, b1 and c2 11 of 120 ms): only the choice of layer, frame and place is looked at.
[TestClass]
public class PoisonNovaFxTests
{
    private const int WaitMs = 640;

    private static WzArt Art(int frames, int ms) => new() { Origins = Enumerable.Repeat(new[] { 0, 0 }, frames).ToArray(), Delays = Enumerable.Repeat(ms, frames).ToArray(), Frames = Enumerable.Repeat("frame", frames).ToList() };

    private static WzSkillData Nova()
    {
        var wz = new WzSkillData { SkillId = WzSkillData.PoisonNova, MaxLevel = 30 };
        wz.Common["w"] = SkillFormula.Levels("1", 30);
        wz.Art["s1"] = Art(6, 90);
        wz.Art["b1"] = Art(11, 120);
        wz.Art["c1"] = Art(6, 90);
        wz.Art["c2"] = Art(11, 120);
        wz.Vectors["start"] = new[] { 0, -170 };
        wz.Vectors["bodyWH"] = new[] { 120, 120 };
        for (int i = 0; i < NovaFlight.Clouds; i++)
        {
            double a = i * 2 * Math.PI / NovaFlight.Clouds;
            wz.Vectors[$"p{i + 1}"] = new[] { (int)(550 * Math.Sin(a)), (int)(-170 - 550 * Math.Cos(a)) };
            wz.Info[$"p{i + 1}v"] = (3 + i % 3).ToString();
        }
        return wz;
    }

    private static GroundZoneFx Start(WzSkillData wz, int ageMs = 0)
    {
        int life = NovaFlight.ZoneLifeMs(wz);
        var fx = new GameObject().Add(new GroundZoneFx());
        fx.Start(new ZoneEvent(1, WzSkillData.PoisonNova, 7, -607, 607, 100, life - ageMs, WaitMs - Math.Min(ageMs, WaitMs), false, 0, 0, ageMs), wz);
        return fx;
    }

    private static void Run(GroundZoneFx fx, int ms)
    {
        for (int t = 0; t < ms; t += 10) fx.Update(0.01f);
    }

    private static bool Shown(GroundZoneFx fx, int cloud, int slot) => fx.Shown[cloud * 2 + slot];

    // At the cast the clouds are on the caster's chest: the start art (s1) of each cloud, at the WZ start point (the feet 100 + (-170)), from the first frame.
    [TestMethod]
    public void AtTheCast_EachCloudShowsTheStartArtOnTheChest()
    {
        var wz = Nova();
        var fx = Start(wz);
        Assert.AreEqual(NovaFlight.Clouds * 2, fx.Count);
        for (int c = 0; c < NovaFlight.Clouds; c++)
        {
            Assert.IsTrue(Shown(fx, c, 0));
            Assert.IsFalse(Shown(fx, c, 1));
            Assert.AreSame(wz.Art["s1"], fx.Arts[c * 2]);
            Assert.AreEqual((0f, -70f), (fx.X[c * 2], fx.Y[c * 2]));
        }
    }

    // Once the zone is up the teal body (b1) shows on the place NovaFlight gives for the zone's age, and the clouds are apart.
    [TestMethod]
    public void AfterTheWait_EachCloudShowsTheBodyArtWhereTheServerHasIt_Teal()
    {
        var wz = Nova();
        var fx = Start(wz);
        Run(fx, WaitMs + 500);
        const float age = 500; // the zone has been up for 500 ms
        for (int c = 0; c < NovaFlight.Clouds; c++)
        {
            Assert.IsTrue(Shown(fx, c, 0));
            Assert.IsFalse(Shown(fx, c, 1), "not yellow before w");
            Assert.AreSame(wz.Art["b1"], fx.Arts[c * 2]);
            var (x, y) = NovaFlight.Center(wz, c, 0, 100, age);
            Assert.AreEqual(x, fx.X[c * 2], 1f);
            Assert.AreEqual(y, fx.Y[c * 2], 1f);
        }
        Assert.AreNotEqual((fx.X[0], fx.Y[0]), (fx.X[2], fx.Y[2]));
    }

    // From WZ w (1 s) of the zone's age the clouds turn yellow: c1 grows over the teal body for its 540 ms (both layers), then c2 loops alone, on the cloud.
    [TestMethod]
    public void FromW_TheCloudsTurnYellow_C1GrowsOverTheTeal_ThenC2()
    {
        var wz = Nova();
        var fx = Start(wz);
        Run(fx, WaitMs + 990);
        Assert.IsFalse(Shown(fx, 0, 1));
        Run(fx, 110); // age 1100
        Assert.IsTrue(Shown(fx, 0, 0));
        Assert.AreSame(wz.Art["b1"], fx.Arts[0]);
        Assert.AreSame(wz.Art["c1"], fx.Arts[1]);
        Assert.AreEqual((fx.X[0], fx.Y[0]), (fx.X[1], fx.Y[1]));
        Run(fx, 700); // age 1800, past 1000 + 540
        Assert.IsFalse(Shown(fx, 0, 0));
        Assert.AreSame(wz.Art["c2"], fx.Arts[1]);
        Assert.IsTrue(Shown(fx, 0, 1));
    }

    // A cloud is gone after its flight and NovaFlight.LingerMs: a client that enters when the zone is 4500 ms old draws the v 3 and v 4 clouds (every third cloud is v 5: gone since 4367 ms) where they are, yellow.
    [TestMethod]
    public void ALateClient_DrawsTheCloudsThatAreLeft_WhereTheyAre_Yellow()
    {
        var wz = Nova();
        var fx = Start(wz, 4500);
        for (int c = 0; c < NovaFlight.Clouds; c++)
        {
            bool gone = c % 3 == 2; // v 5: 3667 + 700 ms
            Assert.AreEqual(!gone, Shown(fx, c, 1), $"cloud {c}");
            Assert.IsFalse(Shown(fx, c, 0));
            if (gone) continue;
            Assert.AreSame(wz.Art["c2"], fx.Arts[c * 2 + 1]);
            var (x, y) = NovaFlight.Center(wz, c, 0, 100, 4500); // a v 4 cloud is on its end from 4583 ms, a v 3 one is flying
            Assert.AreEqual((x, y), (fx.X[c * 2 + 1], fx.Y[c * 2 + 1]));
        }
    }

    // The zone is over when the last cloud is gone (ZoneLifeMs: the v 3 clouds, 6111 + 700 ms).
    [TestMethod]
    public void TheZoneIsOverWhenTheLastCloudIsGone()
    {
        var wz = Nova();
        var fx = Start(wz, 4500);
        Run(fx, NovaFlight.ZoneLifeMs(wz) - 4500 - 100);
        Assert.IsFalse(fx.Owner.Dead);
        Assert.IsTrue(Enumerable.Range(0, NovaFlight.Clouds).Any(c => Shown(fx, c, 1)));
        Run(fx, 200);
        Assert.IsTrue(fx.Owner.Dead);
    }

    // A Mist Eruption blows a cloud up where it is (the server froze it at the cast): the blast event's place names the cloud that flies nearest to it, and that cloud is taken out of the zone at once, so no flying ball
    // goes on past the blast (its c3 plays on the place). The others fly on. Before this a blown cloud kept flying for the 0.5 s up to the judge.
    [TestMethod]
    public void ABlownCloud_StopsAtOnce_NoFlyingBallGoesOn_TheOthersFlyOn()
    {
        var wz = Nova();
        var fx = Start(wz);
        Run(fx, WaitMs + 1500); // age 1500: yellow, flying
        const int cloud = 4;
        var (x, y) = NovaFlight.Center(wz, cloud, 0, 100, 1500);
        Assert.IsTrue(Shown(fx, cloud, 1));
        float moved = fx.X[3 * 2 + 1];
        var near = fx.NearestCloud(x + 6, y - 4); // the server's place, a little off the client's flight
        Assert.AreEqual(cloud, near.Cloud);
        fx.Blow(near.Cloud);
        Assert.IsFalse(Shown(fx, cloud, 0));
        Assert.IsFalse(Shown(fx, cloud, 1));
        Run(fx, 500);
        Assert.IsFalse(Shown(fx, cloud, 0), "not drawn 500 ms later");
        Assert.IsFalse(Shown(fx, cloud, 1), "not drawn 500 ms later");
        Assert.IsTrue(Shown(fx, 3, 1));
        Assert.AreNotEqual(moved, fx.X[3 * 2 + 1], "the other clouds fly on");
        Assert.AreNotEqual(cloud, fx.NearestCloud(x, y).Cloud, "a blown cloud is not picked again: the next blast gets another cloud");
    }

    // The 15 blast events of a Mist Eruption come one after another: each takes the cloud that flies nearest to its place, never one that is taken, so after the 15th every cloud is out of the zone.
    [TestMethod]
    public void EachBlastTakesAnotherCloud_AllFifteenGoneAfterFifteenBlasts()
    {
        var wz = Nova();
        var fx = Start(wz);
        Run(fx, WaitMs + 1500);
        var taken = new HashSet<int>();
        for (int c = 0; c < NovaFlight.Clouds; c++)
        {
            var (x, y) = NovaFlight.Center(wz, c, 0, 100, 1500); // the places the server froze the clouds at
            var near = fx.NearestCloud(x, y);
            Assert.AreEqual(c, near.Cloud, $"blast {c}");
            Assert.IsTrue(taken.Add(near.Cloud), $"cloud {near.Cloud} was taken twice");
            fx.Blow(near.Cloud);
        }
        Assert.AreEqual(-1, fx.NearestCloud(0, 0).Cloud, "no cloud is left");
        Assert.IsFalse(Enumerable.Range(0, NovaFlight.Clouds * 2).Any(i => fx.Shown[i]));
    }
}
