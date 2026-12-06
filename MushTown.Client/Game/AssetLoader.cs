using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;
using StbImageSharp;

namespace MushTown.Client;

// The background half of asset loading: worker threads read and decode pngs to RGBA bytes; the main thread
// turns the finished ones into Texture2D in a small time slice each frame. A texture that is not up yet is a
// transparent 1x1 (TextureCache.Fallback), so drawing skips it instead of throwing; the next frames fill it in.
internal sealed class AssetLoader
{
    public const int WorkerCount = 8;
    public const double UploadBudgetMs = 2.0;

    private const int MaxDecoded = WorkerCount; // backpressure: decoded RGBA bytes waiting for the main thread

    private sealed record Decoded(string Image, int Width, int Height, byte[] Data, Exception? Error);

    private readonly string _root;
    private readonly TextureCache _textures;
    private readonly BlockingCollection<string> _requests = new();
    private readonly ConcurrentQueue<Decoded> _ready = new();
    private readonly SemaphoreSlim _slots = new(MaxDecoded, MaxDecoded);
    private readonly HashSet<string> _queued = new(StringComparer.Ordinal);
    private volatile bool _stopped;

    // The batch the loading screen waits for: its images (already-loaded ones left out) and how many have uploaded.
    private readonly HashSet<string> _batch = new(StringComparer.Ordinal);
    private int _batchTotal;
    private int _batchDone;

    // Read-only counts for the live performance overlay (--perf): updating them while the overlay is off costs nothing
    // worth measuring.
    private int _totalLoaded; // every texture this loader has uploaded
    private int _frameUploadCount; // textures uploaded this frame (every Pump of the frame added up)
    private double _framePumpMs; // ms spent in Pump this frame (every Pump of the frame added up)

    public AssetLoader(string root, TextureCache textures)
    {
        _root = root;
        _textures = textures;
        for (int i = 0; i < WorkerCount; i++)
            new Thread(Work) { IsBackground = true, Name = $"asset-decode-{i}" }.Start();
    }

    // Main thread only: one request per image; later submissions of the same path are no-ops.
    public void Submit(string image)
    {
        if (!_queued.Add(image)) return;
        _requests.Add(image);
    }

    // Main thread only: drop a path from the queued set, so a later Submit of it runs again. Use after freeing its texture
    // (the loading background), otherwise that path stays queued forever and its next Submit is a no-op.
    public void Forget(string image)
    {
        _queued.Remove(image);
    }

    // Main thread only: the loading screen's set. Total and Done are what its progress bar reads; Done counts a file when
    // it lands in the cache, so Done >= Total means the batch is ready to draw. BeginBatch must be called before its Submits.
    public int BatchTotal => _batchTotal;
    public int BatchDone => _batchDone;

    // The live performance overlay's numbers: what waits for a worker, what waits for the upload, and how much this
    // loader has done so far. Count on the collections is thread-safe (the workers touch them).
    public int PendingDecode => _requests.Count; // items a worker has not taken yet
    public int PendingUpload => _ready.Count; // decoded RGBA bytes waiting for the main thread's upload
    public int TotalLoaded => _totalLoaded; // every texture uploaded since the loader started
    public int FrameUploadCount => _frameUploadCount; // textures this frame's Pumps uploaded, added up
    public double PumpMs => _framePumpMs; // ms this frame's Pumps spent, added up

    // Frame top (main thread): start this frame's Pump sums at zero. Every Pump of the frame adds to them.
    public void BeginFrame()
    {
        _frameUploadCount = 0;
        _framePumpMs = 0;
    }

    public void BeginBatch(IEnumerable<string> images)
    {
        _batch.Clear();
        foreach (string image in images)
            if (!_textures.ContainsKey(image)) _batch.Add(image);
        _batchTotal = _batch.Count;
        _batchDone = 0;
    }

    // Main thread only: upload finished decodes for at most budgetMs (one texture can pass it by itself). The game
    // passes the default 2 ms/frame; the loading screen passes a huge budget so it uploads everything it can at once.
    public void Pump(GraphicsDevice device, double budgetMs = UploadBudgetMs)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalMilliseconds < budgetMs && _ready.TryDequeue(out var item))
        {
            if (item.Error != null)
            {
                _slots.Release();
                throw new InvalidDataException($"could not decode exported png: {item.Image}", item.Error);
            }
            var texture = new Texture2D(device, item.Width, item.Height);
            texture.SetData(item.Data);
            _textures[item.Image] = texture;
            _frameUploadCount++;
            _totalLoaded++;
            if (_batch.Remove(item.Image)) _batchDone++;
            _slots.Release(); // wake one decoder only after the upload is over
        }
        _framePumpMs += watch.Elapsed.TotalMilliseconds; // this Pump's whole time, summed into the frame
    }

    public void Stop()
    {
        _stopped = true;
        _requests.CompleteAdding();
    }

    private void Work()
    {
        foreach (string image in _requests.GetConsumingEnumerable())
        {
            if (_stopped) return;
            _slots.Wait();
            if (_stopped) { _slots.Release(); return; }
            try
            {
                using var stream = File.OpenRead(Path.Combine(_root, image));
                var result = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
                _ready.Enqueue(new Decoded(image, result.Width, result.Height, result.Data, null));
            }
            catch (Exception ex)
            {
                _ready.Enqueue(new Decoded(image, 0, 0, Array.Empty<byte>(), ex));
            }
        }
    }
}
