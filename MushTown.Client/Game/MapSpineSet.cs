using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The current map's baked Spine clips and the page textures they share.
// Pages are cached by their content-hashed file path; the whole set is
// disposed when the map changes, so only one map's pages are in memory.
// The 35 exported map rigs use PMA atlases, like the class rigs.
internal sealed class MapSpineSet : IDisposable
{
    private readonly BasicEffect _fx;
    private readonly Dictionary<string, Texture2D> _pages = new();
    private readonly Dictionary<string, Rig> _rigs = new();
    private readonly Dictionary<string, SpineData> _data;
    private readonly Dictionary<string, double> _startMs = new();
    private VertexPositionColorTexture[] _verts = new VertexPositionColorTexture[256];
    private static readonly BlendState _multiply = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };
    private static readonly BlendState _screen = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.InverseSourceColor,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.One,
    };

    private sealed record Rig(SpineData Data, Texture2D[] Pages, Rectangle Bounds);

    internal int RigCount => _data.Count;
    internal int PageCount => _pages.Count;
    internal long PageBytes { get; private set; }
    internal double LoadMs { get; private set; }
    internal Rectangle Bounds(string rel) => GetRig(rel).Bounds;
    internal double StartMs(string rel) => _startMs.GetValueOrDefault(rel);
    internal IReadOnlyDictionary<string, double> RandomStarts => _startMs;

    internal MapSpineSet(GraphicsDevice gd, string assetsDir, Dictionary<string, SpineData> data,
        IEnumerable<string> randomStart, Random? rng = null)
    {
        _data = data;
        rng ??= Random.Shared;
        foreach (string rel in randomStart.Distinct())
            _startMs[rel] = RandomStartMs(data[rel], rng);
        long start = Stopwatch.GetTimestamp();
        foreach (var (rel, clip) in data)
        {
            string dir = Path.GetDirectoryName(rel)!.Replace('\\', '/');
            foreach (string page in clip.Pages)
            {
                string pageRel = $"{dir}/{page}";
                if (_pages.ContainsKey(pageRel)) continue;
                using var stream = File.OpenRead(Path.Combine(assetsDir, pageRel));
                var texture = Texture2D.FromStream(gd, stream);
                _pages[pageRel] = texture;
                PageBytes += (long)texture.Width * texture.Height * 4;
            }
        }
        _fx = new BasicEffect(gd) { TextureEnabled = true, VertexColorEnabled = true };
        LoadMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private Rig GetRig(string rel)
    {
        if (_rigs.TryGetValue(rel, out var rig)) return rig;
        var data = _data[rel];
        string dir = Path.GetDirectoryName(rel)!.Replace('\\', '/');
        var pages = new Texture2D[data.Pages.Count];
        for (int i = 0; i < pages.Length; i++) pages[i] = _pages[$"{dir}/{data.Pages[i]}"];
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        foreach (var slot in data.Slots)
        {
            var verts = slot.Frames[0].V;
            for (int i = 0; i < verts.Length; i += 2)
            {
                minX = Math.Min(minX, verts[i]);
                maxX = Math.Max(maxX, verts[i]);
                minY = Math.Min(minY, verts[i + 1]);
                maxY = Math.Max(maxY, verts[i + 1]);
            }
        }
        int left = (int)Math.Floor(minX), right = (int)Math.Ceiling(maxX);
        int top = (int)Math.Floor(-maxY), bottom = (int)Math.Ceiling(-minY);
        rig = new Rig(data, pages, new Rectangle(left, top, right - left, bottom - top));
        _rigs[rel] = rig;
        return rig;
    }

    private static int FrameAt(SpineData data, double timeMs)
    {
        int frames = data.Slots[0].Frames.Count;
        return frames == 1 ? 0 : (int)Math.Floor(timeMs * data.Fps / 1000.0) % frames;
    }

    // A random point inside one loop of the clip, in milliseconds.
    internal static double RandomStartMs(SpineData data, Random rng) =>
        rng.NextDouble() * data.Slots[0].Frames.Count * 1000.0 / data.Fps;

    internal void Draw(SpriteBatch sb, string rel, int x, int y, bool flip, double timeMs, int cameraX, int cameraY) =>
        DrawTiled(sb, rel, x, y, flip, timeMs, cameraX, cameraY, 0, 1, 0, 0, 1, 0);

    internal void DrawTiled(SpriteBatch sb, string rel, int x, int y, bool flip, double timeMs,
        int cameraX, int cameraY, int left, int right, int cx, int top, int bottom, int cy)
    {
        if (left >= right || top >= bottom) return;
        var rig = GetRig(rel);
        int frame = FrameAt(rig.Data, timeMs + StartMs(rel));
        var gd = sb.GraphicsDevice;
        sb.End();
        var rs = gd.RasterizerState;
        gd.RasterizerState = RasterizerState.CullNone;
        _fx.Projection = Matrix.CreateOrthographicOffCenter(cameraX, cameraX + MushTownGame.GameWidth,
            cameraY + MushTownGame.GameHeight, cameraY, 0, 1);
        foreach (int ty in Enumerable.Range(top, bottom - top))
        {
            foreach (int tx in Enumerable.Range(left, right - left))
            {
                int ox = x + tx * cx, oy = y + ty * cy;
                foreach (var s in rig.Data.Slots)
                {
                    var f = s.Frames[frame];
                    if (f.V.Length == 0) continue;
                    _fx.Texture = rig.Pages[f.P];
                    gd.BlendState = s.Blend switch
                    {
                        1 => BlendState.Additive,
                        2 => _multiply,
                        3 => _screen,
                        _ => rig.Data.Pma ? BlendState.AlphaBlend : BlendState.NonPremultiplied,
                    };
                    float[] uvs = f.Uv ?? s.Uvs;
                    var color = new Color(f.C[0], f.C[1], f.C[2], f.C[3]);
                    int n = f.V.Length / 2;
                    if (_verts.Length < n) _verts = new VertexPositionColorTexture[n];
                    for (int i = 0; i < n; i++)
                        _verts[i] = new VertexPositionColorTexture(
                            new Vector3(ox + (flip ? -f.V[i * 2] : f.V[i * 2]), oy - f.V[i * 2 + 1], 0),
                            color, new Vector2(uvs[i * 2], uvs[i * 2 + 1]));
                    foreach (var pass in _fx.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _verts, 0, n, s.Tris, 0,
                            s.Tris.Length / 3);
                    }
                }
            }
        }
        gd.BlendState = BlendState.NonPremultiplied;
        gd.RasterizerState = rs;
        sb.Begin(blendState: BlendState.NonPremultiplied);
    }

    public void Dispose()
    {
        int pages = _pages.Count;
        _fx.Dispose();
        foreach (var page in _pages.Values) page.Dispose();
        _pages.Clear();
        _rigs.Clear();
        if (pages > 0)
            Console.WriteLine($"mapspine disposed: {pages} pages, {PageBytes / 1048576.0:F1} MB");
    }
}
