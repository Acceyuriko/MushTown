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
    private readonly Dictionary<(int Page, string Key), Texture2D> _flashPages = new();
    private readonly BasicEffect _fx;
    private VertexPositionColorTexture[] _verts = new VertexPositionColorTexture[64];

    internal SpineRigData Data => _data;
    internal int PageCount { get; private set; }
    internal long PageBytes { get; private set; }
    internal int FlashPageCount => _flashPages.Count;
    internal int FlashBuildCount { get; private set; }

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

    // The setup pose's top over the rig origin: the default skin's attachment
    // vertices (regions and meshes in their bone space, skinned meshes weighted)
    // under the bones' setup world matrices — the same transform the animator's
    // ComputeWorld applies, without timelines or IK. This is the generic fallback
    // anchor height for a Spine mob whose exported skeleton height is 0 (the seven
    // Zakum arms export a 0×0 skeleton): the HP bar, marks and damage numbers read
    // it instead of landing on the feet. Inferred, not a WZ number — WZ's own
    // skeleton height is exactly what's missing on those rigs — and approximate:
    // an idle's bone sway (±5° on the arms) moves the top a little either way.
    internal static float SetupTopY(SpineRigData data)
    {
        int n = data.Bones.Count;
        var wx = new float[n]; var wy = new float[n];
        var m00 = new float[n]; var m01 = new float[n]; var m10 = new float[n]; var m11 = new float[n];
        var rot = new float[n]; var sx = new float[n]; var sy = new float[n];
        var flipX = new bool[n]; var flipY = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var bone = data.Bones[i];
            if (bone.Parent >= 0)
            {
                int p = bone.Parent;
                wx[i] = bone.X * m00[p] + bone.Y * m01[p] + wx[p];
                wy[i] = bone.X * m10[p] + bone.Y * m11[p] + wy[p];
                sx[i] = bone.InheritScale ? sx[p] * bone.ScaleX : bone.ScaleX;
                sy[i] = bone.InheritScale ? sy[p] * bone.ScaleY : bone.ScaleY;
                rot[i] = bone.InheritRotation ? rot[p] + bone.Rotation : bone.Rotation;
                flipX[i] = flipX[p] != bone.FlipX;
                flipY[i] = flipY[p] != bone.FlipY;
            }
            else
            {
                wx[i] = bone.X; wy[i] = bone.Y;
                sx[i] = bone.ScaleX; sy[i] = bone.ScaleY;
                rot[i] = bone.Rotation;
                flipX[i] = bone.FlipX; flipY[i] = bone.FlipY;
            }
            float cos = MathF.Cos(rot[i] * MathF.PI / 180f), sin = MathF.Sin(rot[i] * MathF.PI / 180f);
            m00[i] = (flipX[i] ? -cos : cos) * sx[i];
            m01[i] = (flipX[i] ? sin : -sin) * sy[i];
            m10[i] = (flipY[i] ? -sin : sin) * sx[i];
            m11[i] = (flipY[i] ? -cos : cos) * sy[i];
        }
        float top = 0f;
        if (!data.Skins.TryGetValue(data.DefaultSkin, out var skin)) return top;
        foreach (var slot in data.Slots)
        {
            if (slot.Attachment == null) continue;
            if (!skin.TryGetValue(slot.Name, out var byName) || !byName.TryGetValue(slot.Attachment, out var att)) continue;
            int b = slot.Bone;
            if (att.Type == 3)
            {
                int p = 0;
                while (p < att.Vertices.Length)
                {
                    int count = (int)att.Vertices[p++];
                    float x = 0, y = 0;
                    for (int k = 0; k < count; k++)
                    {
                        int bi = (int)att.Vertices[p++];
                        float bx = att.Vertices[p++], by = att.Vertices[p++], w = att.Vertices[p++];
                        x += (bx * m00[bi] + by * m01[bi] + wx[bi]) * w;
                        y += (bx * m10[bi] + by * m11[bi] + wy[bi]) * w;
                    }
                    if (y > top) top = y;
                }
            }
            else if (att.Type is 0 or 2)
            {
                for (int v = 0; v + 1 < att.Vertices.Length; v += 2)
                {
                    float y = att.Vertices[v] * m10[b] + att.Vertices[v + 1] * m11[b] + wy[b];
                    if (y > top) top = y;
                }
            }
        }
        return top;
    }

    // The selected skin overrides the default skin. An attachment that only
    // exists in the default skin is still visible (Spine's default fallback);
    // FFD shares this source skin with the displayed attachment.
    internal static string? FindAttachmentSkin(SpineRigData data, string slot, string name)
    {
        if (data.Skins[data.DefaultSkin].TryGetValue(slot, out var selected)
            && selected.ContainsKey(name))
            return data.DefaultSkin;
        if (data.DefaultSkin != "default"
            && data.Skins.TryGetValue("default", out var defaultSkin)
            && defaultSkin.TryGetValue(slot, out var fallback)
            && fallback.ContainsKey(name))
            return "default";
        return null;
    }

    internal static SpineRigAttachment? FindAttachment(SpineRigData data, string slot, string name)
    {
        string? skin = FindAttachmentSkin(data, slot, name);
        return skin == null ? null : data.Skins[skin][slot][name];
    }

    // Some animations name attachments that only another phase skin carries
    // (e.g. Julieta girl_idle lives only in phase3). Those are hidden in a
    // phase that does not define them; a name that no skin defines is a bug.
    internal static bool HasAttachmentInAnySkin(SpineRigData data, string slot, string name) =>
        data.Skins.Values.Any(skin => skin.TryGetValue(slot, out var attachments) && attachments.ContainsKey(name));

    internal static IReadOnlyList<(int Page, string Look)> FlashKeys(SpineRigData data, MobHitBlend? hitBlend, IReadOnlyList<string> looks)
    {
        if (hitBlend == null || hitBlend.Alpha <= 0 || hitBlend.Slots.Count == 0)
            return Array.Empty<(int, string)>();
        var slotNames = new HashSet<string>(hitBlend.Slots, StringComparer.Ordinal);
        var pages = new SortedSet<int>();
        foreach (var skin in data.Skins.Values)
            foreach (var (slot, attachments) in skin)
            {
                if (!slotNames.Contains(slot)) continue;
                foreach (var attachment in attachments.Values)
                    if (attachment.Type != 1) pages.Add(attachment.Page);
            }
        var keys = new List<(int Page, string Look)>();
        foreach (int page in pages)
            foreach (string look in looks.Distinct(StringComparer.Ordinal))
                keys.Add((page, look));
        return keys;
    }

    internal bool HasFlashPage(int pageIndex, string look) => _flashPages.ContainsKey((pageIndex, look));

    internal void PreloadFlashPage(GraphicsDevice gd, int pageIndex, string look)
    {
        var source = look.Length > 0 && _phasePages.TryGetValue((pageIndex, look), out var phase)
            ? phase
            : _pages[pageIndex];
        FlashPage(gd, pageIndex, look, source);
    }

    internal static BossSpineRig Load(GraphicsDevice gd, string jsonPath, SpineRigData? preloaded = null)
    {
        long started = Stopwatch.GetTimestamp();
        var data = preloaded ?? MushTownGame.LoadJson<SpineRigData>(jsonPath);
        if (data.Id.Length == 0) data.Id = Path.GetFileName(Path.GetDirectoryName(jsonPath)) ?? "";
        if (!data.Skins.ContainsKey(data.DefaultSkin))
            throw new InvalidDataException($"spine rig '{data.Id}' has no skin '{data.DefaultSkin}'");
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
        int rootX, int rootY, bool flipX, MobHitBlend? hitBlend = null, float hitBlendMs = 0f, float alpha = 1f)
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
            var attachment = FindAttachment(_data, slot.Name, attachmentName);
            if (attachment == null)
            {
                if (!HasAttachmentInAnySkin(_data, slot.Name, attachmentName))
                    throw new InvalidDataException($"spine rig '{_data.Id}' animation '{animator.AnimationName}' slot '{slot.Name}' has no attachment '{attachmentName}' in any skin");
                continue;
            }
            if (attachment.Type == 1) continue;

            int count = attachment.Uvs.Length / 2;
            if (_verts.Length < count) _verts = new VertexPositionColorTexture[count];
            var color = new Color(
                animator.Colors[slotIndex * 4] * attachment.Color[0],
                animator.Colors[slotIndex * 4 + 1] * attachment.Color[1],
                animator.Colors[slotIndex * 4 + 2] * attachment.Color[2],
                animator.Colors[slotIndex * 4 + 3] * attachment.Color[3] * alpha);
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
            if (hitBlend != null && hitBlendMs > 0f && hitBlend.Alpha > 0
                && hitBlend.Slots.Contains(slot.Name))
            {
                float baseAlpha = animator.Colors[slotIndex * 4 + 3] * attachment.Color[3] * alpha;
                float flashAlpha = hitBlend.Alpha / 255f * baseAlpha;
                if (flashAlpha > 0f)
                {
                    var flashColor = new Color(hitBlend.Red, hitBlend.Green, hitBlend.Blue,
                        (int)MathF.Round(flashAlpha * 255f));
                    for (int v = 0; v < count; v++) _verts[v].Color = flashColor;
                    _fx.Texture = FlashPage(gd, attachment.Page, look, page);
                    gd.BlendState = BlendState.NonPremultiplied;
                    foreach (var pass in _fx.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _verts, 0, count,
                            attachment.Triangles, 0, attachment.Triangles.Length / 3);
                    }
                }
            }
        }

        gd.BlendState = prevBlend;
        gd.RasterizerState = prevRaster;
        gd.DepthStencilState = prevDepth;
    }

    // A white copy of the page with the original alpha. It turns the mesh into
    // the HitBlendEffect mask without a shader: the vertex color stays white
    // and the page alpha keeps the sprite shape.
    private Texture2D FlashPage(GraphicsDevice gd, int pageIndex, string look, Texture2D source)
    {
        var key = (pageIndex, look);
        if (_flashPages.TryGetValue(key, out var flash)) return flash;
        long started = Stopwatch.GetTimestamp();
        var pixels = new Color[source.Width * source.Height];
        source.GetData(pixels);
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color(byte.MaxValue, byte.MaxValue, byte.MaxValue, pixels[i].A);
        flash = new Texture2D(gd, source.Width, source.Height);
        flash.SetData(pixels);
        _flashPages[key] = flash;
        FlashBuildCount++;
        PageCount++;
        PageBytes += (long)source.Width * source.Height * 4;
        Console.WriteLine($"{_data.Id}: flash page key ({pageIndex}, '{look}') {source.Width}x{source.Height}, " +
                          $"{Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1} ms");
        return flash;
    }

    private static VertexPositionColorTexture Vertex(SpineRigAttachment attachment, int v,
        float x, float y, Color color, int rootX, int rootY, bool flipX) =>
        new(new Vector3(VertexX(x, rootX, flipX), rootY - y, 0), color,
            new Vector2(attachment.Uvs[v * 2], attachment.Uvs[v * 2 + 1]));

    public void Dispose()
    {
        _fx.Dispose();
        foreach (var page in _textures.Values) page.Dispose();
        foreach (var page in _flashPages.Values) page.Dispose();
        _textures.Clear();
        _flashPages.Clear();
        PageCount = 0;
        PageBytes = 0;
    }
}
