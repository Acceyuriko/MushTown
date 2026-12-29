using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261230002332: a normal ground mob's shot (mobball/<mobId>/attackN) loads through
// LoadEffectSheet from that mob's AttackBalls, is cached, and loads every frame picture.
[TestClass]
public sealed class MobBallClientTests
{
    [TestMethod]
    public void LoadEffectSheet_NormalMobBalls_LoadsFramesAndTextures()
    {
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        var cache = TestGame.Get<Dictionary<string, (UiFramesData Raw, List<MobFrame> Frames)>>(game, "_effectSheetCache");
        var textures = TestGame.Get<TextureResources>(game, "_resources").Textures;
        foreach (var (mobId, action) in new[] { (8641002, "attack1"), (8642012, "attack2") })
        {
            string key = $"mobball/{mobId}/{action}";
            var (raw, frames) = ((UiFramesData Raw, List<MobFrame> Frames))TestGame.Call(game, "LoadEffectSheet", key)!;
            Assert.IsTrue(frames.Count > 0, $"{key} has no frames");
            Assert.AreEqual(frames.Count, raw.Frames.Count, $"{key} raw frames");
            Assert.IsTrue(cache.ContainsKey(key), $"{key} not cached");
            foreach (var frame in frames)
            {
                Assert.IsFalse(string.IsNullOrEmpty(frame.Image), $"{key} frame has no image");
                Assert.IsTrue(File.Exists(Path.Combine(MushTownGame.AssetsDir, frame.Image)), $"{key} frame missing: {frame.Image}");
                Assert.IsTrue(textures.ContainsKey(frame.Image), $"{key} texture not loaded: {frame.Image}");
            }
        }
    }
}
