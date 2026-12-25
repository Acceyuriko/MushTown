using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The frame's targets and how the image leaves them: the 1366x768 scene, the blur copy of it, the see-through avatar target, the blow-up to the window,
// the game-pixel position of a window point, and the shot file. The game draws into Scene; it calls these at the same points of Draw as before.
internal sealed class ScenePresenter : Component, IDisposable
{
    internal RenderTarget2D Scene = null!;
    internal RenderTarget2D Blur = null!; // the screen at 1/4 size: the frosted glass source
    internal RenderTarget2D Fade = null!; // the avatar alone, drawn see-through onto the scene (DrawAvatarFaded)
    internal bool ShotDone; // the shot is saved: RunHidden stops

    internal void CreateTargets(GraphicsDevice device, int fadeW, int fadeH)
    {
        // PreserveContents: the blur copy leaves the scene for a moment, and a plain render target is wiped every time it is bound again
        Scene = new RenderTarget2D(device, MushTownGame.GameWidth, MushTownGame.GameHeight, false,
            SurfaceFormat.Color, DepthFormat.Depth16, 0, RenderTargetUsage.PreserveContents);
        Blur = new RenderTarget2D(device, MushTownGame.GameWidth / BlurBackdrop.Scale, MushTownGame.GameHeight / BlurBackdrop.Scale);
        Fade = new RenderTarget2D(device, fadeW, fadeH);
    }

    // The game pixel under a window point: the image is scaled to fit the back buffer and centred.
    internal static (int gx, int gy) ToGame(int mouseX, int mouseY, int backW, int backH)
    {
        var (bx, by, w, h) = SceneMath.BlitRect(backW, backH, MushTownGame.GameWidth, MushTownGame.GameHeight);
        return ((int)Math.Floor((mouseX - bx) * (float)MushTownGame.GameWidth / w), (int)Math.Floor((mouseY - by) * (float)MushTownGame.GameHeight / h));
    }

    // A copy of the screen at 1/4 size: the MENU window draws it back up over its own rect, and the upscale is the blur.
    internal void CaptureBlur(GraphicsDevice device, SpriteBatch batch)
    {
        device.SetRenderTarget(Blur);
        batch.Begin(samplerState: SamplerState.LinearClamp);
        batch.Draw(Scene, new Rectangle(0, 0, Blur.Width, Blur.Height), Color.White);
        batch.End();
        device.SetRenderTarget(Scene);
    }

    // Scales the 1366x768 game image up to fill a target of screenW x screenH (the window; a shot passes 1366x768, which is the image as it is), keeping the aspect ratio.
    internal void Blit(GraphicsDevice device, SpriteBatch batch, int screenW, int screenH)
    {
        var (bx, by, w, h) = SceneMath.BlitRect(screenW, screenH, MushTownGame.GameWidth, MushTownGame.GameHeight);

        // the bars left over when the screen is not 1366x768-shaped
        device.Clear(Color.Black);

        // Linear on purpose: the art is hand-drawn and the window scale is not whole (2.8x on a 4K screen), so nearest leaves stair-step edges.
        // Linear smooths the art and costs nothing. Baked UI text gets softer.
        batch.Begin(samplerState: SamplerState.LinearClamp);
        batch.Draw(Scene, new Rectangle(bx, by, w, h), Color.White);
        batch.End();
    }

    // Screenshot mode: the picture is the game image itself, GameWidth x GameHeight whatever the screen is (one file pixel is one game pixel,
    // the window and the blow-up play no part; a back buffer read-back is broken in fullscreen anyway).
    internal void Shoot(GraphicsDevice device, SpriteBatch batch, string path)
    {
        using var target = new RenderTarget2D(device, MushTownGame.GameWidth, MushTownGame.GameHeight);
        device.SetRenderTarget(target);
        Blit(device, batch, MushTownGame.GameWidth, MushTownGame.GameHeight);
        device.SetRenderTarget(null);
        Save(target, path);
        ShotDone = true;
    }

    internal static void Save(Texture2D image, string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var fs = File.Create(path);
        if (Path.GetExtension(path).ToLowerInvariant() == ".png") image.SaveAsPng(fs, image.Width, image.Height);
        else image.SaveAsJpeg(fs, image.Width, image.Height); // .jpg and .jpeg (Program.cs refuses any other extension); MonoGame's jpeg quality is fixed (90)
    }

    public void Dispose()
    {
        Scene?.Dispose();
        Scene = null!;
        Blur?.Dispose();
        Blur = null!;
        Fade?.Dispose();
        Fade = null!;
    }
}
