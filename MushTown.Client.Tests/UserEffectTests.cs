using System.Collections;
using System.Text.Json;
using MushTown.Server;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class UserEffectTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MushTown.sln"))) return d.FullName;
        Assert.Inconclusive("MushTown.sln not found above test output");
        return "";
    }

    [TestMethod]
    public void UserEffectAssets_AreCompleteWithZeroMissingFiles()
    {
        string root = RepoRoot();
        foreach (var (key, count, sfx) in new[]
        {
            ("levelup", 21, "levelup.wav"),
            ("enchant_success", 21, "enchant_success.wav"),
            ("enchant_failure", 16, "enchant_failure.wav"),
        })
        {
            string json = Path.Combine(root, "assets", "effect", $"{key}.json");
            Assert.IsTrue(File.Exists(json), $"missing {json} (run: dotnet run --project MushTown.Exporter -- usereffect)");
            var data = JsonSerializer.Deserialize<UiFramesData>(File.ReadAllText(json))!;
            Assert.AreEqual(count, data.Frames.Count, $"{key}.json frame count mismatch");
            foreach (var f in data.Frames)
                if (f.Image != "")
                    Assert.IsTrue(File.Exists(Path.Combine(root, "assets", f.Image)), $"missing {f.Image}");
            Assert.IsTrue(File.Exists(Path.Combine(root, "assets", "sound", sfx)), $"missing assets/sound/{sfx} (run: dotnet run --project MushTown.Exporter -- sound)");
        }
    }

    [TestMethod]
    public void UserEffectEvent_RoundTrips_AndBroadcastsOverRealTcp()
    {
        var sample = new UserEffectEvent(7, 100000000, Net.EffectEnchantSuccess);
        Assert.AreEqual(IWorldEvent.Everyone, ((IWorldEvent)sample).Audience, "UserEffectEvent.Audience must be IWorldEvent.Everyone (-1)");
        byte[] wire = Net.Frame(sample);
        byte[] payload = new NetReader().Feed(wire, wire.Length).Single();
        using var ms = new MemoryStream(payload, 1, payload.Length - 1);
        using var br = new BinaryReader(ms);
        Assert.AreEqual(sample, UserEffectEvent.Decode(br));

        string assetsDir = Path.Combine(RepoRoot(), "assets");
        using var server = new GameServer(_ => { }, assetsDir, 0);
        server.Start();
        using var a = new NetClient(_ => { });
        using var b = new NetClient(_ => { });
        a.Connect("127.0.0.1", server.Port);
        b.Connect("127.0.0.1", server.Port);
        var deadline = Environment.TickCount64 + 4000;
        while (Environment.TickCount64 < deadline && (a.PlayerId == 0 || b.PlayerId == 0)) Thread.Sleep(15);
        Assert.IsTrue(a.PlayerId > 0 && b.PlayerId > 0);

        a.SendState(SaveStore.StartMap, 0, 0, Net.ActStand, 0, false);
        b.SendState(SaveStore.StartMap, 50, 0, Net.ActStand, 0, false);
        Thread.Sleep(150);
        a.SendUserEffect(Net.EffectEnchantFailure);

        UserEffectEvent got = default;
        bool received = false;
        deadline = Environment.TickCount64 + 4000;
        while (Environment.TickCount64 < deadline)
        {
            if (b.TryTake<UserEffectEvent>(out got)) { received = true; break; }
            Thread.Sleep(20);
        }
        Assert.IsTrue(received, "peer B must receive UserEffectEvent broadcast from A");
        Assert.AreEqual(a.PlayerId, got.PlayerId);
        Assert.AreEqual(SaveStore.StartMap, got.Map);
        Assert.AreEqual(Net.EffectEnchantFailure, got.Kind);
    }

    [TestMethod]
    public void Client_LevelUp_EnhanceMappings_RemoteFiltering_AndCleanup_Work()
    {
        Assert.AreEqual("levelup", MushTownGame.UserEffectArtKey(Net.EffectLevelUp));
        Assert.AreEqual("enchant_success", MushTownGame.UserEffectArtKey(Net.EffectEnchantSuccess));
        Assert.AreEqual("enchant_failure", MushTownGame.UserEffectArtKey(Net.EffectEnchantFailure));
        Assert.AreEqual("enchant_success", MushTownGame.UserEffectSfxKey(Net.EffectEnchantSuccess));
        Assert.AreEqual("enchant_failure", MushTownGame.UserEffectSfxKey(Net.EffectEnchantFailure));
        // Every non-empty SFX key returned by UserEffectSfxKey must be preloaded in SoundKey.Sfx
        // so live remote playback never hits KeyNotFoundException in Audio.cs.
        foreach (byte kind in new[] { Net.EffectLevelUp, Net.EffectEnchantSuccess, Net.EffectEnchantFailure })
        {
            string sfx = MushTownGame.UserEffectSfxKey(kind);
            Assert.IsFalse(string.IsNullOrEmpty(sfx));
            CollectionAssert.Contains(SoundKey.Sfx, sfx, $"SoundKey.Sfx must include '{sfx}'");
        }

        using var game = TestGame.Loaded("userfx-check.png", new CharaSlot { Level = 10, Exp = 0 });
        var mapSession = TestGame.Get<MapSession>(game, "_mapSession");
        mapSession.StandUp(SaveStore.StartMap);
        var list = TestGame.Get<IList>(game, "_userEffects");

        // Triggering GainExp enough to level up spawns EffectLevelUp locally.
        TestGame.Call(game, "GainExp", 1_000_000L);
        Assert.IsTrue(list.Count >= 1, "level up must trigger EffectLevelUp");

        // Advancing past duration clears finished effect.
        TestGame.Call(game, "StepUserEffects", 5_000f);
        Assert.AreEqual(0, list.Count, "expired user effect must be removed");

        // Trigger EnchantSuccess then ClearUserEffects clears on map change.
        game.TriggerUserEffect(Net.EffectEnchantSuccess);
        Assert.AreEqual(1, list.Count);
        TestGame.Call(game, "ClearUserEffects");
        Assert.AreEqual(0, list.Count);

        // ApplyUserEffect ignores self (MyId) and wrong map; spawns for live remote peer on same map.
        int myId = (int)typeof(MushTownGame).GetProperty("MyId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(game)!;
        TestGame.Call(game, "ApplyUserEffect", new UserEffectEvent(myId, SaveStore.StartMap, Net.EffectEnchantSuccess));
        Assert.AreEqual(0, list.Count, "must not double-spawn own effect from echo");

        TestGame.Call(game, "ApplyUserEffect", new UserEffectEvent(99, SaveStore.StartMap + 1, Net.EffectEnchantSuccess));
        Assert.AreEqual(0, list.Count, "must ignore other map");

        var remotes = TestGame.Get<Dictionary<int, PeerArt>>(game, "_remotes");
        remotes[99] = new GameObject().Add(new PeerArt(99, new Dictionary<int, AppearanceEvent>()) { X = 100, Y = 200 });
        TestGame.Call(game, "ApplyUserEffect", new UserEffectEvent(99, SaveStore.StartMap, Net.EffectEnchantFailure));
        Assert.AreEqual(1, list.Count, "must spawn effect for remote teammate on same map");
    }
}
