using Microsoft.Xna.Framework.Graphics;

namespace MushTown.Client;

// The loaded textures by exported png path. A game loads its textures up front (LoadTexture); in game mode a read of one that is not up
// yet returns the transparent Fallback placeholder instead of throwing, so drawing skips it.
// A --shot passes a loader instead: it loads nothing up front, and the first read of a texture loads it, so the shot reads only the textures it draws.
internal sealed class TextureCache
{
    private readonly Dictionary<string, Texture2D> _loaded = new();
    private readonly Func<string, Texture2D>? _loadOnRead;

    public TextureCache(Func<string, Texture2D>? loadOnRead) => _loadOnRead = loadOnRead;

    public Texture2D? Fallback { get; set; }

    public Texture2D this[string image]
    {
        get
        {
            if (_loaded.TryGetValue(image, out var tex)) return tex;
            if (_loadOnRead == null) return Fallback ?? throw new KeyNotFoundException(image);
            return _loaded[image] = _loadOnRead(image);
        }
        set => _loaded[image] = value;
    }

    // A read that does not throw: false while a background load has not uploaded it yet (a --shot still loads on read).
    public bool TryGet(string image, out Texture2D tex)
    {
        if (_loaded.TryGetValue(image, out tex!)) return true;
        if (_loadOnRead == null) return false;
        tex = _loaded[image] = _loadOnRead(image);
        return true;
    }

    public bool ContainsKey(string image) => _loaded.ContainsKey(image);

    public bool Remove(string image, out Texture2D tex) => _loaded.Remove(image, out tex!);

    // Dispose every cached texture (except Fallback, owned by TextureResources) and clear the cache.
    public void Dispose()
    {
        var seen = new HashSet<Texture2D>(ReferenceEqualityComparer.Instance);
        foreach (var tex in _loaded.Values)
        {
            if (ReferenceEquals(tex, Fallback) || tex.IsDisposed || tex.GraphicsDevice == null) continue;
            if (seen.Add(tex)) tex.Dispose();
        }
        _loaded.Clear();
    }
}
