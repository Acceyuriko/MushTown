using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Tests;

// What the server does when a tick throws (T-20261129214016): it tells onFatal and stops ticking (it used to end the tick task without a word, so the mobs just stopped).
// The throw is made with a bad Ifrit file: it has no attack1 art, which only the tick reads when Ifrit first sees a mob.
public partial class FirePoisonCombatTests
{
    private static void StartBrokenIfrit(NetClient client, TempAssets assets, int port)
    {
        var ifrit = IfritData();
        ifrit.Art.Remove("attack1");
        assets.AddWzSkill(ifrit);
        assets.AddMap(9, """[{"MobId":100000,"X":-100,"Cy":100}]""", Floor);
        assets.AddMob(100000, 2_000_000_000, 0.1, 0, speed: 1, level: 200);
        client.Connect("127.0.0.1", port);
        client.SendState(9, 0, 100, Net.ActStand, 0, true);
        WaitSpawn(client);
        client.SendSkillCast(Ifrit, 150); // Ifrit is up after its wait; then it sees the mob and reads the missing art in the tick
    }

    // The tick throws: onFatal gets that exception once, and the mob moves stop for good.
    [TestMethod]
    public void Loopback_TickThrows_OnFatalIsCalled_AndTheServerStopsTicking()
    {
        using var assets = new TempAssets();
        var fatal = new List<Exception>();
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 120, ex => { lock (fatal) fatal.Add(ex); });
        server.Start();
        using var a = new NetClient(_ => { });
        StartBrokenIfrit(a, assets, Net.Port + 120);
        for (int i = 0; i < 300; i++)
        {
            lock (fatal) if (fatal.Count > 0) break;
            Thread.Sleep(10);
        }
        lock (fatal)
        {
            Assert.AreEqual(1, fatal.Count);
            Assert.IsNotNull(fatal[0]);
        }
        Thread.Sleep(300); // what was sent before the throw arrives; after that nothing moves
        while (a.TryTakeMove(out _)) { }
        Thread.Sleep(600);
        Assert.IsFalse(a.TryTakeMove(out _), "the server still ticks after onFatal");
        lock (fatal) Assert.AreEqual(1, fatal.Count);
    }

    // No onFatal given: the default rethrows inside the tick task (nobody awaits it, so the process stays up), and the server stops ticking just the same.
    [TestMethod]
    public void Loopback_TickThrows_WithoutOnFatal_TheServerStopsTicking()
    {
        using var assets = new TempAssets();
        using var server = new GameServer(_ => { }, assets.Dir, Net.Port + 121);
        server.Start();
        using var a = new NetClient(_ => { });
        StartBrokenIfrit(a, assets, Net.Port + 121);
        Thread.Sleep(3000); // the tick has thrown by now
        while (a.TryTakeMove(out _)) { }
        Thread.Sleep(600);
        Assert.IsFalse(a.TryTakeMove(out _), "the server still ticks after the throw");
    }
}
