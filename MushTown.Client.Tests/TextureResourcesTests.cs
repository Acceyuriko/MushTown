using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client.Tests;

[TestClass]
public class TextureResourcesTests
{
    private sealed class GraphicsHost : Game
    {
        public GraphicsHost() => _ = new GraphicsDeviceManager(this);
        protected override void Update(GameTime gameTime) { }
        protected override void Draw(GameTime gameTime) { }
    }

    [TestMethod]
    public void RealLoaderUploadsBatchRequeuesAndReleasesSlotOnDecodeError()
    {
        using var host = new GraphicsHost();
        host.RunOneFrame();
        string root = Path.Combine(Path.GetTempPath(), "mushtown-textures-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        var resources = new TextureResources(root, false, () => host.GraphicsDevice);
        resources.Start();
        try
        {
            using (var pixel = new Texture2D(host.GraphicsDevice, 1, 1))
            {
                pixel.SetData(new[] { Color.Red });
                using var file = File.Create(Path.Combine(root, "ok.png"));
                pixel.SaveAsPng(file, 1, 1);
            }
            var fallback = resources.Textures["missing.png"];
            var color = new Color[1];
            fallback.GetData(color);
            Assert.AreEqual(Color.Transparent, color[0]);
            Assert.IsFalse(resources.Textures.TryGet("missing.png", out _));
            var loader = resources.Loader!;
            loader.BeginBatch(new[] { "ok.png", "ok.png" });
            resources.Submit("ok.png");
            resources.Submit("ok.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == 1, 10000));
            Assert.AreEqual(1, loader.BatchTotal);
            Assert.AreEqual(0, loader.BatchDone);
            loader.Pump(host.GraphicsDevice, 0);
            Assert.AreEqual(0, loader.BatchDone);
            loader.BeginFrame();
            loader.Pump(host.GraphicsDevice, double.PositiveInfinity);
            Assert.AreEqual(1, loader.BatchDone);
            Assert.AreEqual(1, loader.TotalLoaded);
            Assert.AreEqual(1, loader.FrameUploadCount);
            Assert.IsTrue(resources.Textures.Remove("ok.png", out var original));
            original.Dispose();
            loader.Forget("ok.png");
            resources.LoadFramesNow(["ok.png", "ok.png"]);
            Assert.IsTrue(resources.Textures.ContainsKey("ok.png"));
            Assert.AreEqual(2, loader.TotalLoaded);

            File.WriteAllText(Path.Combine(root, "bad.png"), "not a PNG");
            loader.Submit("bad.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == 1, 10000));
            var error = Assert.ThrowsException<InvalidDataException>(() => loader.Pump(host.GraphicsDevice, double.PositiveInfinity));
            StringAssert.Contains(error.Message, "bad.png");
            // Eight more decoded images can wait at once only if the failed decode gave its slot back.
            for (int i = 0; i < AssetLoader.WorkerCount; i++)
            {
                File.Copy(Path.Combine(root, "ok.png"), Path.Combine(root, $"{i}.png"));
                loader.Submit($"{i}.png");
            }
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == AssetLoader.WorkerCount, 10000));
            loader.Pump(host.GraphicsDevice, double.PositiveInfinity);
            Assert.AreEqual(10, loader.TotalLoaded);
            foreach (string name in Enumerable.Range(0, AssetLoader.WorkerCount).Select(i => $"{i}.png").Append("ok.png"))
            {
                Assert.IsTrue(resources.Textures.Remove(name, out var texture));
                texture.Dispose();
            }
        }
        finally
        {
            resources.Stop();
            resources.DisposeFallback();
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void ShotLoadsOnlyOnFirstRead()
    {
        using var host = new GraphicsHost();
        host.RunOneFrame();
        string root = Path.Combine(Path.GetTempPath(), "mushtown-textures-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using (var pixel = new Texture2D(host.GraphicsDevice, 1, 1))
            {
                pixel.SetData(new[] { Color.Red });
                using var file = File.Create(Path.Combine(root, "shot.png"));
                pixel.SaveAsPng(file, 1, 1);
            }
            var resources = new TextureResources(root, true, () => host.GraphicsDevice);
            resources.Load("shot.png");
            resources.Submit("shot.png");
            resources.LoadFramesNow(["shot.png"]);
            Assert.IsNull(resources.Loader);
            Assert.IsFalse(resources.Textures.ContainsKey("shot.png"));
            Assert.IsTrue(resources.Textures.TryGet("shot.png", out var first));
            Assert.AreSame(first, resources.Textures["shot.png"]);
            first.Dispose();
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void UploadBudgetUsesPreviousBusyTimeAndMinimum()
    {
        using var game = TestGame.Loaded("budget.png", new CharaSlot());
        TestGame.Set(game, "_perfBusyMs", 1.0);
        Assert.AreEqual(10.0, (double)TestGame.Call(game, "NextUploadBudgetMs")!);
        TestGame.Set(game, "_perfBusyMs", 30.0);
        Assert.AreEqual(2.0, (double)TestGame.Call(game, "NextUploadBudgetMs")!);
    }
}
