using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// One exported Boss Spine rig and its pages, drawn at the setup pose or at
// one sampled animation frame. This is still preview-only: no other rig is
// cached and the map does not use it yet.
internal sealed class BossSpineRig : IDisposable
{
    private readonly SpineRigData _data;
    private readonly Texture2D[] _pages;
    private readonly BasicEffect _fx;
    private readonly BossSpineAnimator _animator;
    private VertexPositionColorTexture[] _verts = new VertexPositionColorTexture[64];

    private BossSpineRig(GraphicsDevice gd, SpineRigData data, Texture2D[] pages)
    {
        _data = data;
        _pages = pages;
        _fx = new BasicEffect(gd)
        {
            Projection = Matrix.CreateOrthographicOffCenter(0, MushTownGame.GameWidth, MushTownGame.GameHeight, 0, 0, 1),
            TextureEnabled = true,
            VertexColorEnabled = true,
        };
        _animator = new BossSpineAnimator(data);
    }

    internal string? AnimationName => _animator.AnimationName;
    internal float Duration => _animator.Duration;
    internal bool IgnoreFlipTimelines
    {
        get => _animator.IgnoreFlipTimelines;
        set => _animator.IgnoreFlipTimelines = value;
    }

    internal void Play(string action, bool loop) => _animator.Play(action, loop);
    internal void Seek(float seconds) => _animator.Seek(seconds);

    internal static BossSpineRig Load(GraphicsDevice gd, string jsonPath, string? pageKey)
    {
        var data = MushTownGame.LoadJson<SpineRigData>(jsonPath);
        SpineRigPhasePage? phase = null;
        if (pageKey != null)
            phase = data.PhasePages.FirstOrDefault(page => page.Key == pageKey)
                ?? throw new InvalidDataException($"{jsonPath} has no phase page '{pageKey}'");
        string dir = Path.GetDirectoryName(jsonPath)!;
        var pages = new Texture2D[data.Pages.Count];
        for (int i = 0; i < pages.Length; i++)
        {
            var page = data.Pages[i];
            string file = phase != null && phase.Page == i ? phase.Name : page.Name;
            using var stream = File.OpenRead(Path.Combine(dir, file));
            var tex = Texture2D.FromStream(gd, stream);
            if (!page.Pma) SpineClip.BleedTransparent(tex);
            pages[i] = tex;
        }
        Console.WriteLine($"spineboss {Path.GetFileName(Path.GetDirectoryName(jsonPath))}: " +
                          $"{data.Bones.Count} bones, {data.Slots.Count} slots, {data.Pages.Count} pages loaded " +
                          $"({(pageKey == null ? "main page" : $"phase page {pageKey}")})");
        return new BossSpineRig(gd, data, pages);
    }

    internal void Draw(GraphicsDevice gd, int rootX, int rootY)
    {
        var prevBlend = gd.BlendState;
        var prevRaster = gd.RasterizerState;
        var prevDepth = gd.DepthStencilState;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        for (int s = 0; s < _animator.DrawOrder.Length; s++)
        {
            int slotIndex = _animator.DrawOrder[s];
            var slot = _data.Slots[slotIndex];
            string? attachmentName = _animator.Attachments[slotIndex];
            if (attachmentName == null) continue;
            if (!_data.Skins["default"].TryGetValue(slot.Name, out var attachments)
                || !attachments.TryGetValue(attachmentName, out var attachment)
                || attachment.Type == 1) continue;

            int count = attachment.Uvs.Length / 2;
            if (_verts.Length < count) _verts = new VertexPositionColorTexture[count];
            var color = new Color(
                _animator.Colors[slotIndex * 4] * attachment.Color[0],
                _animator.Colors[slotIndex * 4 + 1] * attachment.Color[1],
                _animator.Colors[slotIndex * 4 + 2] * attachment.Color[2],
                _animator.Colors[slotIndex * 4 + 3] * attachment.Color[3]);
            var ffd = _animator.Ffds[slotIndex];
            var bone = _animator.Bones[slot.Bone];
            if (attachment.Type == 3)
            {
                int p = 0, f = 0;
                for (int v = 0; v < count; v++)
                {
                    int n = (int)attachment.Vertices[p++];
                    float x = 0, y = 0;
                    for (int k = 0; k < n; k++)
                    {
                        var b = _animator.Bones[(int)attachment.Vertices[p++]];
                        float bx = attachment.Vertices[p++], by = attachment.Vertices[p++];
                        float weight = attachment.Vertices[p++];
                        if (ffd != null)
                        {
                            bx += ffd[f];
                            by += ffd[f + 1];
                            f += 2;
                        }
                        x += (bx * b.M00 + by * b.M01 + b.X) * weight;
                        y += (bx * b.M10 + by * b.M11 + b.Y) * weight;
                    }
                    _verts[v] = Vertex(attachment, v, x, y, color, rootX, rootY);
                }
            }
            else
            {
                for (int v = 0; v < count; v++)
                {
                    float x = ffd != null ? ffd[v * 2] : attachment.Vertices[v * 2];
                    float y = ffd != null ? ffd[v * 2 + 1] : attachment.Vertices[v * 2 + 1];
                    _verts[v] = Vertex(attachment, v,
                        x * bone.M00 + y * bone.M01 + bone.X,
                        x * bone.M10 + y * bone.M11 + bone.Y, color, rootX, rootY);
                }
            }

            _fx.Texture = _pages[attachment.Page];
            gd.BlendState = slot.Blend == 1
                ? BlendState.Additive
                : _data.Pages[attachment.Page].Pma ? BlendState.AlphaBlend : BlendState.NonPremultiplied;
            foreach (var pass in _fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _verts, 0, count,
                    attachment.Triangles, 0, attachment.Triangles.Length / 3);
            }
        }

        gd.BlendState = prevBlend;
        gd.RasterizerState = prevRaster;
        gd.DepthStencilState = prevDepth;
    }

    private static VertexPositionColorTexture Vertex(SpineRigAttachment attachment, int v,
        float x, float y, Color color, int rootX, int rootY) =>
        new(new Vector3(rootX + x, rootY - y, 0), color,
            new Vector2(attachment.Uvs[v * 2], attachment.Uvs[v * 2 + 1]));

    public void Dispose()
    {
        _fx.Dispose();
        foreach (var page in _pages) page.Dispose();
    }
}
