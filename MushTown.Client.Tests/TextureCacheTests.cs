using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework.Graphics;

namespace MushTown.Client.Tests;

// The texture cache of a game (shot or not): a game loads up front, so a read of a texture that is not loaded throws; the loader of a --shot is called on the read. The exception: with a Fallback set, a miss does not throw and returns the fallback.
[TestClass]
public class TextureCacheTests
{
    [TestMethod]
    public void NoLoader_ReadOfAnUnloadedTextureThrows_LikeADictionary()
    {
        var cache = new TextureCache(null);
        Assert.IsFalse(cache.ContainsKey("ui/a.png"));
        Assert.ThrowsException<KeyNotFoundException>(() => cache["ui/a.png"]);
    }

    [TestMethod]
    public void WithLoader_TheSecondReadOfTheSameImageDoesNotLoadAgain()
    {
        int loads = 0;
        var cache = new TextureCache(_ => { loads++; return null!; }); // no Texture2D: it needs a graphics device
        _ = cache["ui/a.png"];
        _ = cache["ui/a.png"];
        Assert.AreEqual(1, loads);
        Assert.IsTrue(cache.ContainsKey("ui/a.png"));
    }

    // The live-mode silent path (T-20261221233534 A4, the mobgage bug's semantics): with a
    // Fallback set and no loader, a miss returns the 1x1 placeholder instead of throwing —
    // and ContainsKey stays false, which is exactly what makes an unloaded piece invisible
    // in live play while a shot (loader on read) draws it fine.
    [TestMethod]
    public void WithFallback_AMissReturnsThePlaceholder_AndContainsKeyStaysFalse()
    {
        var fallback = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        var cache = new TextureCache(null) { Fallback = fallback };
        Assert.AreSame(fallback, cache["ui/mobgage/frame.png"], "a miss returns the placeholder, not a throw");
        Assert.IsFalse(cache.ContainsKey("ui/mobgage/frame.png"), "the placeholder does not count as loaded");
        Assert.IsFalse(cache.TryGet("ui/mobgage/frame.png", out _), "TryGet reports the miss too");
    }

    [TestMethod]
    public void WithLoader_TheFirstReadLoads_AndAsksForTheSameImage()
    {
        string? asked = null;
        var cache = new TextureCache(image => { asked = image; throw new InvalidDataException("stop: a texture needs a graphics device"); });
        Assert.ThrowsException<InvalidDataException>(() => cache["ui/a.png"]);
        Assert.AreEqual("ui/a.png", asked);
        Assert.IsFalse(cache.ContainsKey("ui/a.png"));
    }
}
