using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261218142249: the real blow-up of the 1366x768 scene into another size, on a real device (the user agreed to
// break the no-device rule here). The pixels come back from a render target of the screen size.
[TestClass]
public class ScenePresenterBlitTests
{
    // The window is never shown: it is 64x64 and parked off the screen. It only gives the device.
    private sealed class DeviceGame : Game
    {
        public DeviceGame()
        {
            _ = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = 64,
                PreferredBackBufferHeight = 64,
            };
            Window.Position = new Point(-32000, -32000);
        }
    }

    private static Color Pixel(RenderTarget2D target, int x, int y)
    {
        var one = new Color[1];
        target.GetData(0, new Rectangle(x, y, 1, 1), one, 0, 1);
        return one[0];
    }

    [TestMethod]
    public void Blit_LeavesBlackBars_AndDrawsTheImageBetweenThem()
    {
        using var game = new DeviceGame();
        game.RunOneFrame();
        var device = game.GraphicsDevice;
        using var scene = new RenderTarget2D(device, MushTownGame.GameWidth, MushTownGame.GameHeight);
        device.SetRenderTarget(scene);
        device.Clear(Color.Red);
        device.SetRenderTarget(null);
        var presenter = new ScenePresenter { Scene = scene };
        using var batch = new SpriteBatch(device);

        // taller than the game shape: bars above and below
        using (var target = new RenderTarget2D(device, 1000, 1000))
        {
            device.SetRenderTarget(target);
            presenter.Blit(device, batch, 1000, 1000);
            device.SetRenderTarget(null);
            var (bx, by, w, h) = SceneMath.BlitRect(1000, 1000, MushTownGame.GameWidth, MushTownGame.GameHeight);
            Assert.AreEqual((0, 219, 1000, 562), (bx, by, w, h));
            Assert.AreEqual(Color.Black, Pixel(target, 0, 0), "top left corner");
            Assert.AreEqual(Color.Black, Pixel(target, 999, 999), "bottom right corner");
            Assert.AreEqual(Color.Red, Pixel(target, 500, 500), "the middle is the image");
            Assert.AreEqual(Color.Black, Pixel(target, 500, by - 2), "above the image");
            Assert.AreEqual(Color.Red, Pixel(target, 500, by + 2), "just below the top edge");
            Assert.AreEqual(Color.Red, Pixel(target, 500, by + h - 3), "just above the bottom edge");
            Assert.AreEqual(Color.Black, Pixel(target, 500, by + h + 2), "below the image");
        }

        // wider than the game shape: bars left and right
        using (var target = new RenderTarget2D(device, 2000, 768))
        {
            device.SetRenderTarget(target);
            presenter.Blit(device, batch, 2000, 768);
            device.SetRenderTarget(null);
            var (bx, by, w, h) = SceneMath.BlitRect(2000, 768, MushTownGame.GameWidth, MushTownGame.GameHeight);
            Assert.AreEqual((317, 0, 1366, 768), (bx, by, w, h));
            Assert.AreEqual(Color.Black, Pixel(target, 0, 0), "top left corner");
            Assert.AreEqual(Color.Black, Pixel(target, 1999, 767), "bottom right corner");
            Assert.AreEqual(Color.Black, Pixel(target, bx - 2, 384), "left of the image");
            Assert.AreEqual(Color.Red, Pixel(target, bx + 2, 384), "just right of the left edge");
            Assert.AreEqual(Color.Red, Pixel(target, bx + w - 3, 384), "just left of the right edge");
            Assert.AreEqual(Color.Black, Pixel(target, bx + w + 2, 384), "right of the image");
        }
    }
}
