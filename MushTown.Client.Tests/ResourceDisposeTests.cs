using System.Runtime.CompilerServices;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public sealed class ResourceDisposeTests
{
    [TestMethod]
    public void LayoutReloader_WatchAndDispose_StopsWatcherAndIsIdempotent()
    {
        var dir = Directory.CreateTempSubdirectory("mt-layout-dispose-");
        try
        {
            var reloader = new LayoutReloader(dir.FullName, _ => { }, () => { });
            Assert.IsFalse(reloader.IsWatching);
            reloader.Watch();
#if DEBUG
            Assert.IsTrue(reloader.IsWatching, "Debug build should start FileSystemWatcher");
#endif
            reloader.Dispose();
            Assert.IsFalse(reloader.IsWatching, "Dispose should stop and clear FileSystemWatcher");
            reloader.Dispose();
            Assert.IsFalse(reloader.IsWatching);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void HeadlessGames_SkipWatcher_AndDisposeStopsManualWatcherAndRemovesOnlyOwnWindows()
    {
        UiWindow.List.Clear();
        using (var quietGame = new MushTownGame(new ShotOptions(), false, null, quiet: true))
        {
            var layouts = TestGame.Get<LayoutReloader>(quietGame, "_layouts");
            Assert.IsFalse(layouts.IsWatching, "quiet tests must not keep a FileSystemWatcher open");

            // Even if a watcher is started manually, Dispose without Run() must stop it.
            layouts.Watch();
#if DEBUG
            Assert.IsTrue(layouts.IsWatching);
#endif
            int countAfterFirst = UiWindow.List.Count;
            Assert.IsTrue(countAfterFirst > 0);

            using var secondGame = new MushTownGame(new ShotOptions { Path = "dispose-second.png" }, false, null);
            var secondLayouts = TestGame.Get<LayoutReloader>(secondGame, "_layouts");
            Assert.IsFalse(secondLayouts.IsWatching, "--shot games must not keep a FileSystemWatcher open");
            int countWithBoth = UiWindow.List.Count;
            Assert.IsTrue(countWithBoth > countAfterFirst);

            quietGame.Dispose();
            quietGame.Dispose(); // idempotent
            Assert.IsFalse(layouts.IsWatching, "Dispose without Run() must stop _layouts watcher");
            Assert.AreEqual(countWithBoth - countAfterFirst, UiWindow.List.Count,
                "Disposing one game must remove only its own windows from UiWindow.List");
        }
        Assert.AreEqual(0, UiWindow.List.Count, "Disposing the second game must clear its windows");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndDisposeRaw(string shotName)
    {
        using var game = new MushTownGame(new ShotOptions { Path = shotName }, false, null);
        return new WeakReference(game);
    }

    [TestMethod]
    public void DisposedGame_IsCollectibleWithoutClearingUiWindowList()
    {
        UiWindow.List.Clear();
        // MonoGame's Game retains a single static reference to the most recent Game instance
        // (verified with an empty Game subclass), so verify the previous disposed MushTownGame
        // is collected once a second one replaces that slot — without calling UiWindow.List.Clear().
        var first = CreateAndDisposeRaw("dispose-gc-1.png");
        _ = CreateAndDisposeRaw("dispose-gc-2.png");
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(first.IsAlive, "Disposed MushTownGame must not remain pinned by static lists or watcher handles");
    }

    [TestMethod]
    public void AssetLoader_Stop_WhenSlotsFullAndCalledTwice_DrainsReadyWithoutThrowing()
    {
        var dir = Directory.CreateTempSubdirectory("mt-loader-stop-");
        try
        {
            var loader = new AssetLoader(dir.FullName, new TextureCache(null));
            for (int i = 0; i < AssetLoader.WorkerCount * 3; i++)
                loader.Submit($"missing-{i}.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.FreeSlots == 0, 5000), "workers should fill decode slots");
            loader.Stop();
            loader.Stop(); // idempotent
            Thread.Sleep(50); // allow woken workers to exit without throwing SemaphoreFullException
            Assert.AreEqual(0, loader.PendingUpload, "Stop should drain queued decoded buffers");
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
