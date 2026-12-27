using System.Reflection;
using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class VonBonClientTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void VonBonEffects_AndBossGageIcon_AreExported()
    {
        string root = RepoRoot();
        foreach (string key in new[] { "vonbon_ball", "vonbon_crack_plus", "vonbon_crack_minus", "vonbon_shadow", "vonbon_collapse" })
        {
            string json = Path.Combine(root, "assets", "effect", $"{key}.json");
            Assert.IsTrue(File.Exists(json), $"missing assets/effect/{key}.json (run: dotnet run --project MushTown.Exporter -- cra)");
            var seq = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(json))!;
            Assert.IsTrue(seq.Frames.Count > 0, $"empty {key}.json");
            foreach (var f in seq.Frames)
                Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");
        }

        var mob = JsonSerializer.Deserialize<MobData>(File.ReadAllText(Path.Combine(root, "assets", "mob", "8910000.json")))!;
        Assert.IsTrue(mob.Gage);
        Assert.IsFalse(string.IsNullOrEmpty(mob.GageIcon));
        Assert.IsTrue(File.Exists(Path.Combine(root, "assets", mob.GageIcon)));
    }

    [TestMethod]
    public void VonBonOrbHazard_RoundTripsWireEncoding()
    {
        var evt = new HazardSpawnEvent(123, CraData.VonBonMap, Net.HazardOrb, "vonbon_ball", 100f, 405f, -900f, 250f, 0, 100, -1, 0);
        byte[] frame = Net.Frame(evt);
        var reader = new NetReader();
        byte[] payload = reader.Feed(frame, frame.Length).Single();
        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var br = new BinaryReader(ms);
        Assert.AreEqual(evt, HazardSpawnEvent.Decode(br));
    }

    [TestMethod]
    public void VonBonAttack2Orb_RealTcpEndToEnd_ReachesClientAndMoves()
    {
        string assetsDir = Path.Combine(RepoRoot(), "assets");
        var serverLogs = new List<string>();
        using var server = new GameServer(msg => { lock (serverLogs) serverLogs.Add(msg); }, assetsDir, 0);
        server.Start();
        using var client = new NetClient(_ => { });
        client.Connect("127.0.0.1", server.Port);

        var deadline = Environment.TickCount64 + 4000;
        while (Environment.TickCount64 < deadline && client.PlayerId == 0) Thread.Sleep(15);
        Assert.IsTrue(client.PlayerId > 0);

        client.SendState(CraData.VonBonMap, -700, CraData.VonBonGroundY, Net.ActStand, 0, false);
        var worldOf = typeof(GameServer).GetMethod("WorldOf", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mobLock = typeof(GameServer).GetField("_mobLock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server)!;
        MobWorld? world = null;
        deadline = Environment.TickCount64 + 4000;
        while (Environment.TickCount64 < deadline)
        {
            world = (MobWorld)worldOf.Invoke(server, new object[] { client.PlayerId })!;
            if (world.HasRoomMap(CraData.VonBonMap)) break;
            Thread.Sleep(15);
        }
        Assert.IsNotNull(world);

        client.SendReactorClick(CraData.VonBonReactor);
        VonBonFight? fight = null;
        deadline = Environment.TickCount64 + 4000;
        while (Environment.TickCount64 < deadline)
        {
            lock (mobLock)
            {
                fight = world!.VonBonFightOf(CraData.VonBonMap);
                if (fight != null) break;
            }
            Thread.Sleep(15);
        }
        Assert.IsNotNull(fight);

        // Force attack2 next tick cleanly so the test finishes fast and deterministically.
        lock (mobLock)
        {
            world!.MarkBossReady(CraData.VonBonMap, client.PlayerId);
            fight!.ActionBusyMs = 0;
            fight.BallCdMs = 0;
            fight.CrackCdMs = 99_000;
            fight.TeleportCdMs = 99_000;
            fight.SwingCdMs = 99_000;
            fight.ShadowCdMs = 99_000;
            fight.StompCdMs = 99_000;
        }

        HazardSpawnEvent orbEv = default;
        bool gotOrb = false;
        deadline = Environment.TickCount64 + 6000;
        while (Environment.TickCount64 < deadline)
        {
            while (client.TryTake<HazardSpawnEvent>(out var ev))
            {
                if (ev.Kind == Net.HazardOrb && ev.ArtKey == "vonbon_ball")
                {
                    orbEv = ev;
                    gotOrb = true;
                    break;
                }
            }
            if (gotOrb) break;
            Thread.Sleep(25);
        }
        string diag;
        lock (mobLock)
            diag = $"phase={fight!.Phase} busy={fight.ActionBusyMs} ballCd={fight.BallCdMs} pending={fight.PendingAttacks.Count} orbs={fight.Orbs.Count} started={world!.JoinRoom(CraData.VonBonMap, client.PlayerId)?.Started}";
        lock (serverLogs)
            diag += " logs=[" + string.Join(" | ", serverLogs) + "]";
        Assert.IsTrue(gotOrb, $"GameServer -> TCP -> NetClient must deliver HazardSpawnEvent(vonbon_ball). {diag}");
        lock (serverLogs)
            Assert.IsTrue(serverLogs.Any(l => l.Contains("hazard orb spawn")), "server GameLog must record orb spawn");

        using var game = TestGame.Loaded("cra-vb-e2e.png", new CharaSlot { Level = 200 });
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(CraData.VonBonMap);
        TestGame.Call(game, "ApplyHazardSpawn", orbEv);
        var hazards = TestGame.Get<System.Collections.IList>(game, "_clientHazards");
        Assert.AreEqual(1, hazards.Count);
        var h = hazards[0]!;
        float x0 = (float)h.GetType().GetField("X")!.GetValue(h)!;
        float targetX = (float)h.GetType().GetField("TargetX")!.GetValue(h)!;
        Assert.AreEqual(orbEv.StartY, targetX, "TargetX must equal encoded endX (StartY)");
        Assert.IsTrue(targetX < x0, "player stands left of boss, orb flies left");

        TestGame.Call(game, "StepHazardsAndDebuffs", 1000f, false);
        float x1 = (float)h.GetType().GetField("X")!.GetValue(h)!;
        Assert.IsTrue(x1 < x0 - 200f, $"orb must advance left by ~250px/s, x0={x0}, x1={x1}");
    }
}
