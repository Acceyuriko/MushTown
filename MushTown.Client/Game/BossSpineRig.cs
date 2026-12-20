using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// One exported Boss Spine rig and all its pages (the atlas pages and the
// phaseAtlas body pages). A map's mobs share it; each MobArt owns its own
// BossSpineAnimator and look. The game keeps only the current map's rigs.
internal sealed class BossSpineRig : IDisposable
{
    private readonly SpineRigData _data;
    private readonly Dictionary<string, Texture2D> _textures;
    private readonly Texture2D[] _pages;
    private readonly Dictionary<(int Page, string Key), Texture2D> _phasePages;
    private readonly BasicEffect _fx;
    private VertexPositionColorTexture[] _verts = new VertexPositionColorTexture[64];

    internal SpineRigData Data => _data;
    internal int PageCount { get; private set; }
    internal long PageBytes { get; private set; }

    private BossSpineRig(GraphicsDevice gd, SpineRigData data, Texture2D[] pages,
        Dictionary<(int Page, string Key), Texture2D> phasePages, Dictionary<string, Texture2D> textures)
    {
        _data = data;
        _pages = pages;
        _phasePages = phasePages;
        _textures = textures;
        PageCount = textures.Count;
        PageBytes = textures.Values.Sum(t => (long)t.Width * t.Height * 4);
        _fx = new BasicEffect(gd)
        {
            Projection = Matrix.CreateOrthographicOffCenter(0, MushTownGame.GameWidth, MushTownGame.GameHeight, 0, 0, 1),
            TextureEnabled = true,
            VertexColorEnabled = true,
        };
    }

    // The main atlas page is "", otherwise the phaseAtlas key.
    internal bool HasLook(string look) => look.Length == 0 || _phasePages.Keys.Any(k => k.Key == look);

    internal static bool ShouldFlip(bool facingRight, bool noFlip) => facingRight && !noFlip;

    internal static float VertexX(float x, int rootX, bool flipX) => flipX ? rootX - x : rootX + x;

    internal static BossSpineRig Load(GraphicsDevice gd, string jsonPath)
    {
        long started = Stopwatch.GetTimestamp();
        var data = MushTownGame.LoadJson<SpineRigData>(jsonPath);
        string dir = Path.GetDirectoryName(jsonPath)!;
        var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        Texture2D Page(string name, bool pma)
        {
            if (textures.TryGetValue(name, out var loaded)) return loaded;
            using var stream = File.OpenRead(Path.Combine(dir, name));
            var tex = Texture2D.FromStream(gd, stream);
            if (!pma) SpineClip.BleedTransparent(tex);
            textures[name] = tex;
            return tex;
        }

        var pages = new Texture2D[data.Pages.Count];
        for (int i = 0; i < pages.Length; i++) pages[i] = Page(data.Pages[i].Name, data.Pages[i].Pma);
        var phasePages = new Dictionary<(int Page, string Key), Texture2D>();
        foreach (var phase in data.PhasePages)
            phasePages[(phase.Page, phase.Key)] = Page(phase.Name, data.Pages[phase.Page].Pma);
        var rig = new BossSpineRig(gd, data, pages, phasePages, textures);
        Console.WriteLine($"spineboss {Path.GetFileName(Path.GetDirectoryName(jsonPath))}: " +
                          $"{data.Bones.Count} bones, {data.Slots.Count} slots, {rig.PageCount} pages " +
                          $"({data.Pages.Count} atlas + {rig.PageCount - data.Pages.Count} phase), " +
                          $"{rig.PageBytes / 1048576.0:F1} MB, {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
        return rig;
    }

    internal void Draw(GraphicsDevice gd, BossSpineAnimator animator, string look,
        int rootX, int rootY, bool flipX)
    {
        if (!HasLook(look))
            throw new InvalidDataException($"spine rig has no look '{look}'");
        var prevBlend = gd.BlendState;
        var prevRaster = gd.RasterizerState;
        var prevDepth = gd.DepthStencilState;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        for (int s = 0; s < animator.DrawOrder.Length; s++)
        {
            int slotIndex = animator.DrawOrder[s];
            if (animator.IsSlotHidden(slotIndex)) continue;
            var slot = _data.Slots[slotIndex];
            string? attachmentName = animator.Attachments[slotIndex];
            if (attachmentName == null) continue;
            if (!_data.Skins["default"].TryGetValue(slot.Name, out var attachments)
                || !attachments.TryGetValue(attachmentName, out var attachment)
                || attachment.Type == 1) continue;

            int count = attachment.Uvs.Length / 2;
            if (_verts.Length < count) _verts = new VertexPositionColorTexture[count];
            var color = new Color(
                animator.Colors[slotIndex * 4] * attachment.Color[0],
                animator.Colors[slotIndex * 4 + 1] * attachment.Color[1],
                animator.Colors[slotIndex * 4 + 2] * attachment.Color[2],
                animator.Colors[slotIndex * 4 + 3] * attachment.Color[3]);
            var ffd = animator.Ffds[slotIndex];
            var bone = animator.Bones[slot.Bone];
            if (attachment.Type == 3)
            {
                int p = 0, f = 0;
                for (int v = 0; v < count; v++)
                {
                    int n = (int)attachment.Vertices[p++];
                    float x = 0, y = 0;
                    for (int k = 0; k < n; k++)
                    {
                        var b = animator.Bones[(int)attachment.Vertices[p++]];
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
                    _verts[v] = Vertex(attachment, v, x, y, color, rootX, rootY, flipX);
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
                        x * bone.M10 + y * bone.M11 + bone.Y, color, rootX, rootY, flipX);
                }
            }

            var page = _pages[attachment.Page];
            if (look.Length > 0 && _phasePages.TryGetValue((attachment.Page, look), out var phasePage)) page = phasePage;
            _fx.Texture = page;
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
        float x, float y, Color color, int rootX, int rootY, bool flipX) =>
        new(new Vector3(VertexX(x, rootX, flipX), rootY - y, 0), color,
            new Vector2(attachment.Uvs[v * 2], attachment.Uvs[v * 2 + 1]));

    public void Dispose()
    {
        _fx.Dispose();
        foreach (var page in _textures.Values) page.Dispose();
        _textures.Clear();
        PageCount = 0;
    }
}
