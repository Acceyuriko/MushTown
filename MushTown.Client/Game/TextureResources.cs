using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The resource component owns the cache, background loader and its transparent placeholder.
// Game advances it at the existing upload points; the flow tree is not automatically stepped.
internal sealed class TextureResources : Component
{
    private readonly string _root;
    private readonly bool _shot;
    private readonly Func<GraphicsDevice> _device;
    private Texture2D? _fallback;

    internal TextureCache Textures { get; }
    internal AssetLoader? Loader { get; private set; }

    internal TextureResources(string root, bool shot, Func<GraphicsDevice> device)
    {
        _root = root;
        _shot = shot;
        _device = device;
        Textures = new TextureCache(shot ? LoadFile : null);
    }

    internal void Start()
    {
        _fallback = new Texture2D(_device(), 1, 1);
        _fallback.SetData(new[] { Color.Transparent });
        Textures.Fallback = _fallback;
        Loader = new AssetLoader(_root, Textures);
    }

    internal void Stop() => Loader?.Stop();
    internal void DisposeFallback() => _fallback?.Dispose();

    internal void Load(string image)
    {
        if (_shot || Textures.ContainsKey(image)) return;
        Textures[image] = LoadFile(image);
    }

    internal void Submit(string image)
    {
        if (_shot || Textures.ContainsKey(image)) return;
        Loader!.Submit(image);
    }

    internal void LoadFramesNow(List<string> frames)
    {
        if (Loader == null) return;
        var want = frames.Where(f => !Textures.ContainsKey(f)).Distinct().ToList();
        if (want.Count == 0) return;
        foreach (string f in want) Loader.Submit(f);
        while (true)
        {
            bool missing = false;
            foreach (string f in want)
                if (!Textures.ContainsKey(f)) { missing = true; break; }
            if (!missing) return;
            Loader.Pump(_device());
            Thread.Sleep(1);
        }
    }

    private Texture2D LoadFile(string image)
    {
        string path = Path.Combine(_root, image);
        using var stream = File.OpenRead(path);
        return Texture2D.FromStream(_device(), stream);
    }
}
