namespace MushTown.Client.Tests;

// The texture cache of a game (shot or not): a game loads up front, so a read of a texture that is not loaded throws; the loader of a --shot is called on the read.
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
