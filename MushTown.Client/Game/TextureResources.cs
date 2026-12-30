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
    internal bool Shot => _shot;
    internal int SyncLoads { get; private set; } // actual cache misses loaded on the game thread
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
    internal void DisposeFallback()
    {
        _fallback?.Dispose();
        _fallback = null;
        Textures.Fallback = null;
    }

    internal void Dispose()
    {
        Stop();
        Textures.Dispose();
        DisposeFallback();
    }

    internal void Load(string image)
    {
        if (_shot || Textures.ContainsKey(image)) return;
        Textures[image] = LoadFile(image);
        SyncLoads++;
    }

    internal void Submit(string image)
    {
        if (_shot || Textures.ContainsKey(image)) return;
        Loader!.Submit(image);
    }

    // A frame the next draw needs now: the workers take it before the rest of the queue (Urge), and the wait is
    // driven by finished decodes instead of a time slice and a sleep. No budget: the frame is drawn right after
    // this returns, so the wait must end with every wanted texture up, not with a 2 ms slice.
    internal void LoadFramesNow(List<string> frames)
    {
        if (Loader == null) return;
        var want = frames.Where(f => !Textures.ContainsKey(f)).Distinct().ToList();
        if (want.Count == 0) return;
        foreach (string f in want) Loader.Urge(f);
        while (true)
        {
            Loader.Pump(_device(), double.PositiveInfinity); // everything decoded, so the workers' slots stay free
            bool missing = false;
            foreach (string f in want)
                if (!Textures.ContainsKey(f)) { missing = true; break; }
            if (!missing) return;
            Loader.WaitForDecode();
        }
    }

    private Texture2D LoadFile(string image)
    {
        string path = Path.Combine(_root, image);
        using var stream = File.OpenRead(path);
        return Texture2D.FromStream(_device(), stream);
    }
}
