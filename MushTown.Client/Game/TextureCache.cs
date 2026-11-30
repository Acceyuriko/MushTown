using Microsoft.Xna.Framework.Graphics;

namespace MushTown.Client;

// The loaded textures by exported png path. A game loads its textures up front (LoadTexture) and a read of one that is not loaded throws, like a Dictionary.
// A --shot passes a loader instead: it loads nothing up front, and the first read of a texture loads it, so the shot reads only the textures it draws.
internal sealed class TextureCache
{
    private readonly Dictionary<string, Texture2D> _loaded = new();
    private readonly Func<string, Texture2D>? _loadOnRead;

    public TextureCache(Func<string, Texture2D>? loadOnRead) => _loadOnRead = loadOnRead;

    public Texture2D this[string image]
    {
        get
        {
            if (_loaded.TryGetValue(image, out var tex)) return tex;
            if (_loadOnRead == null) throw new KeyNotFoundException(image);
            return _loaded[image] = _loadOnRead(image);
        }
        set => _loaded[image] = value;
    }

    public bool ContainsKey(string image) => _loaded.ContainsKey(image);

    public bool Remove(string image, out Texture2D tex) => _loaded.Remove(image, out tex!);
}
