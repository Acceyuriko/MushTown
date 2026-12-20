using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// One exported Boss Spine rig and its pages, drawn at its setup pose.
// This is preview-only: no animation is sampled and no other rig is cached.
internal sealed class BossSpineRig : IDisposable
{
    private readonly SpineRigData _data;
    private readonly Texture2D[] _pages;
    private readonly BasicEffect _fx;
    private readonly BonePose[] _bones;
    private VertexPositionColorTexture[] _verts = new VertexPositionColorTexture[64];

    private struct BonePose
    {
        public float M00, M01, M10, M11;
        public float X, Y, Rotation, ScaleX, ScaleY;
        public bool FlipX, FlipY;
    }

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
        _bones = SetupPose(data);
    }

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

    private static BonePose[] SetupPose(SpineRigData data)
    {
        var poses = new BonePose[data.Bones.Count];
        for (int i = 0; i < poses.Length; i++)
        {
            var bone = data.Bones[i];
            var pose = new BonePose();
            if (bone.Parent >= 0)
            {
                var parent = poses[bone.Parent];
                pose.X = bone.X * parent.M00 + bone.Y * parent.M01 + parent.X;
                pose.Y = bone.X * parent.M10 + bone.Y * parent.M11 + parent.Y;
                pose.ScaleX = bone.InheritScale ? parent.ScaleX * bone.ScaleX : bone.ScaleX;
                pose.ScaleY = bone.InheritScale ? parent.ScaleY * bone.ScaleY : bone.ScaleY;
                pose.Rotation = bone.InheritRotation ? parent.Rotation + bone.Rotation : bone.Rotation;
                pose.FlipX = parent.FlipX != bone.FlipX;
                pose.FlipY = parent.FlipY != bone.FlipY;
            }
            else
            {
                pose.X = bone.X;
                pose.Y = bone.Y;
                pose.ScaleX = bone.ScaleX;
                pose.ScaleY = bone.ScaleY;
                pose.Rotation = bone.Rotation;
                pose.FlipX = bone.FlipX;
                pose.FlipY = bone.FlipY;
            }
            float radians = pose.Rotation * MathF.PI / 180f;
            float cos = MathF.Cos(radians), sin = MathF.Sin(radians);
            pose.M00 = (pose.FlipX ? -cos : cos) * pose.ScaleX;
            pose.M01 = (pose.FlipX ? sin : -sin) * pose.ScaleY;
            pose.M10 = (pose.FlipY ? -sin : sin) * pose.ScaleX;
            pose.M11 = (pose.FlipY ? -cos : cos) * pose.ScaleY;
            poses[i] = pose;
        }
        return poses;
    }

    internal void Draw(GraphicsDevice gd, int rootX, int rootY)
    {
        var prevBlend = gd.BlendState;
        var prevRaster = gd.RasterizerState;
        var prevDepth = gd.DepthStencilState;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;

        foreach (var slot in _data.Slots)
        {
            if (slot.Attachment == null) continue;
            if (!_data.Skins["default"].TryGetValue(slot.Name, out var attachments)
                || !attachments.TryGetValue(slot.Attachment, out var attachment)
                || attachment.Type == 1) continue;

            int count = attachment.Uvs.Length / 2;
            if (_verts.Length < count) _verts = new VertexPositionColorTexture[count];
            var color = new Color(
                slot.Color[0] * attachment.Color[0], slot.Color[1] * attachment.Color[1],
                slot.Color[2] * attachment.Color[2], slot.Color[3] * attachment.Color[3]);
            var bone = _bones[slot.Bone];
            if (attachment.Type == 3)
            {
                int p = 0;
                for (int v = 0; v < count; v++)
                {
                    int n = (int)attachment.Vertices[p++];
                    float x = 0, y = 0;
                    for (int k = 0; k < n; k++)
                    {
                        var b = _bones[(int)attachment.Vertices[p++]];
                        float bx = attachment.Vertices[p++], by = attachment.Vertices[p++];
                        float weight = attachment.Vertices[p++];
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
                    float x = attachment.Vertices[v * 2], y = attachment.Vertices[v * 2 + 1];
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
