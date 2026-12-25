using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// The band the eye centres a line of text on: from the top of a capital to the
// baseline. A baked line keeps a row above the caps and the descenders below
// the baseline, so a box that centres the whole picture reads a little high.
// The band is measured once per font and every text component centres on it.
public readonly record struct InkBand(int Top, int Height);

// Bakes UI strings into textures with the MapleStory font. MonoGame has no
// text without the content pipeline, so GDI+ renders white-on-transparent
// once per string and the sprite batch tints it. Every string renders at
// most once (input text is length-capped). The TTFs live in assets/fonts
// (Nexon IP, never committed); without them it falls back to system fonts.
public sealed class UiText : IDisposable
{
    private readonly GraphicsDevice _gd;
    // The two weights share a family name, so they live in two collections:
    // adding both to one collection keeps only the first face for both styles.
    private readonly PrivateFontCollection? _fontsLight;
    private readonly PrivateFontCollection? _fontsBold;
    private readonly FontFamily? _maple; // the light face: every font below
    private readonly FontFamily? _mapleBold; // the bold face: the meso numbers
    private readonly FontStyle _mapleStyle; // Regular, or Bold when only Bold is installed
    private readonly Font _font;
    private readonly Font _small;
    private readonly Font _mid;
    private readonly Font _large;
    private readonly Font _meso;
    private readonly Font _itemName; // MapleStory Bold 14: the equip name under the item picture
    private Font _list;
    private Font _cancel;
    private Font _setupName;
    private Font _setupError;
    private readonly Dictionary<string, Texture2D> _cache = new();
    private readonly Dictionary<string, Texture2D> _cacheSmall = new();
    private readonly Dictionary<string, Texture2D> _cacheTight = new(); // GetSmallTight
    private readonly Dictionary<string, Texture2D> _cacheMid = new();
    private readonly Dictionary<string, Texture2D> _cacheLarge = new();
    private readonly Dictionary<string, Texture2D> _cacheMeso = new();
    private readonly Dictionary<string, Texture2D> _cacheItemName = new();
    private readonly Dictionary<(int px, bool bold), Font> _sized = new();
    private readonly Dictionary<(string text, int px, bool bold), Texture2D> _cacheSized = new();
    private readonly Dictionary<string, Texture2D> _cacheList = new();
    private readonly Dictionary<string, Texture2D> _cacheCancel = new();
    private readonly Dictionary<string, Texture2D> _cacheSetupName = new();
    private readonly Dictionary<string, Texture2D> _cacheSetupError = new();
    private readonly Dictionary<(string, float, int), List<string>> _wrapCache = new();
    private readonly List<Texture2D> _trash = new(); // the textures that left the cache
    private const int CacheCap = 512; // the cache size that makes room for new strings

    // The cap band of the small font: the rows a row of text is centred on.
    public InkBand SmallInk { get; }
    public InkBand MidInk { get; } // the same band for the middle font
    public InkBand LargeInk { get; } // the same band for the large font
    public InkBand MesoInk { get; } // the same band for the bold meso font
    public InkBand ItemNameInk { get; } // the same band for the bold equip-name font

    public UiText(GraphicsDevice gd, string fontsDir)
    {
        _gd = gd;
        // The Light file is the game font; the Bold file only feeds the meso
        // numbers. Without the Light file the bold face stands in for both.
        string bold = Path.Combine(fontsDir, "Maplestory-Bold.ttf");
        string light = Path.Combine(fontsDir, "Maplestory-Light.ttf");
        if (File.Exists(light))
        {
            _fontsLight = new PrivateFontCollection();
            _fontsLight.AddFontFile(light);
            _maple = _fontsLight.Families[0];
        }
        if (File.Exists(bold))
        {
            _fontsBold = new PrivateFontCollection();
            _fontsBold.AddFontFile(bold);
            _mapleBold = _fontsBold.Families[0];
        }
        _maple ??= _mapleBold;
        // A bold-only install must ask GDI+ for Bold: the family has no Regular face.
        _mapleStyle = _maple == _mapleBold && _mapleBold != null ? FontStyle.Bold : FontStyle.Regular;
        _font = Maple(22);
        _small = Maple(12);
        SmallInk = MeasureBand(_small);
        _mid = Maple(16);
        MidInk = MeasureBand(_mid);
        _large = Maple(20);
        LargeInk = MeasureBand(_large);
        // Meso keeps Arial as its missing-TTF fallback (Maple() falls back to YaHei).
        _meso = _mapleBold != null
            ? new Font(_mapleBold, 12, FontStyle.Bold, GraphicsUnit.Pixel)
            : new Font("Arial", 12, FontStyle.Bold, GraphicsUnit.Pixel);
        MesoInk = MeasureBand(_meso);
        _itemName = _mapleBold != null
            ? new Font(_mapleBold, 14, FontStyle.Bold, GraphicsUnit.Pixel)
            : new Font("Arial", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        ItemNameInk = MeasureBand(_itemName);
        _list = Maple(MenuLayout.ListSize);
        _cancel = Maple(MenuLayout.CancelSize);
        _setupName = Maple(SetupLayout.NameFont);
        _setupError = Maple(SetupLayout.ErrorFont);
    }

    // MapleStory Light, or YaHei when the TTFs are missing.
    private Font Maple(int px) => _maple != null
        ? new Font(_maple, px, _mapleStyle, GraphicsUnit.Pixel)
        : new Font("Microsoft YaHei", px, GraphicsUnit.Pixel);

    // Live layout reload rebuilds the menu fonts (sizes come from the file).
    public void RefreshFonts()
    {
        _list.Dispose();
        _cancel.Dispose();
        _setupName.Dispose();
        _setupError.Dispose();
        foreach (var tex in _cacheList.Values) tex.Dispose();
        foreach (var tex in _cacheCancel.Values) tex.Dispose();
        foreach (var tex in _cacheSetupName.Values) tex.Dispose();
        foreach (var tex in _cacheSetupError.Values) tex.Dispose();
        foreach (var tex in _cacheSized.Values) tex.Dispose(); // the balloons ask by pixel size: a reload may change it
        foreach (var font in _sized.Values) font.Dispose();
        _cacheList.Clear();
        _cacheCancel.Clear();
        _cacheSetupName.Clear();
        _cacheSetupError.Clear();
        _cacheSized.Clear();
        _sized.Clear();
        _list = Maple(MenuLayout.ListSize);
        _cancel = Maple(MenuLayout.CancelSize);
        _setupName = Maple(SetupLayout.NameFont);
        _setupError = Maple(SetupLayout.ErrorFont);
    }

    public Texture2D Get(string text) => GetFrom(_cache, _font, text);

    // Middle size for the class-select stat rows: 12px reads too small in the big panel.
    public Texture2D GetMid(string text) => GetFrom(_cacheMid, _mid, text);

    // Large size for the CHECK OUT item name.
    public Texture2D GetLarge(string text) => GetFrom(_cacheLarge, _large, text);

    // Small sibling for HUD labels (names, tabs, rows, slots).
    public Texture2D GetSmall(string text) => GetFrom(_cacheSmall, _small, text);

    // The small text without GDI+'s own space at its sides: for a box as wide as its words (FloatNotice).
    public Texture2D GetSmallTight(string text) => GetFrom(_cacheTight, _small, text, StringFormat.GenericTypographic);

    private Font SizedFont(int px, bool bold)
    {
        if (!_sized.TryGetValue((px, bold), out var font))
            _sized[(px, bold)] = font = bold && _mapleBold != null
                ? new Font(_mapleBold, px, FontStyle.Bold, GraphicsUnit.Pixel)
                : Maple(px);
        return font;
    }

    public Texture2D GetSized(string text, int px, bool bold = false)
    {
        if (_cacheSized.TryGetValue((text, px, bold), out var tex)) return tex;
        tex = Bake(text, SizedFont(px, bold));
        if (_cacheSized.Count >= CacheCap)
        {
            foreach (var old in _cacheSized.Values) _trash.Add(old);
            _cacheSized.Clear();
        }
        _cacheSized[(text, px, bold)] = tex;
        return tex;
    }

    // Meso/point numbers in MapleStory Bold 12. Draw tinted #606871.
    public Texture2D GetMeso(string text) => GetFrom(_cacheMeso, _meso, text);

    // A bold 12px value (the odds and the meso of the enhancement window): same face as the meso numbers.
    public Texture2D GetSmallBold(string text) => GetFrom(_cacheMeso, _meso, text);

    // The equip name under the enhancement window's item picture: MapleStory Bold 14.
    public Texture2D GetItemName(string text) => GetFrom(_cacheItemName, _itemName, text);

    // Server-list rows (baked at display size, stays crisp).
    public Texture2D GetList(string text) => GetFrom(_cacheList, _list, text);

    // The Cancel row gets its own size (menu-layout.json cancelSize).
    public Texture2D GetListCancel(string text) => GetFrom(_cacheCancel, _cancel, text);

    // Setup page text: the name field and the error line (setup-layout.json
    // nameFont / errorFont).
    public Texture2D GetSetupName(string text) => GetFrom(_cacheSetupName, _setupName, text);
    public Texture2D GetSetupError(string text) => GetFrom(_cacheSetupError, _setupError, text);

    private Texture2D GetFrom(Dictionary<string, Texture2D> cache, Font font, string text, StringFormat? format = null)
    {
        if (cache.TryGetValue(text, out var tex)) return tex;
        tex = Bake(text, font, format);
        // The cache must not grow forever: the chat input makes a new string
        // on every keystroke. The old textures go to the trash and are
        // disposed on the next trim (not in the middle of a draw).
        if (cache.Count >= CacheCap)
        {
            foreach (var old in cache.Values) _trash.Add(old);
            cache.Clear();
        }
        cache[text] = tex;
        return tex;
    }

    // Dispose the textures that left the cache. The game calls this before
    // the draw, so no texture is freed while the sprite batch holds it.
    public void Trim()
    {
        foreach (var tex in _trash) tex.Dispose();
        _trash.Clear();
    }

    // Word-wrap for dialog/quest bodies (small font; explicit \n splits
    // first, then greedy words; a word wider than the box splits by char).
    // The result is cached: the world map wraps every row on each rebuild and
    // GDI+ measuring is slow.
    public List<string> Wrap(string text, float maxWidth) => Wrap(text, maxWidth, 12);

    // Word-wrap at the size the caller draws (the balloons wrap at their own font size).
    public List<string> Wrap(string text, float maxWidth, int px)
    {
        var key = (text, maxWidth, px);
        if (!_wrapCache.TryGetValue(key, out var lines))
        {
            if (_wrapCache.Count >= CacheCap) _wrapCache.Clear(); // the chat adds lines all night: keep it bounded
            lines = WrapWith(text, maxWidth, SizedFont(px, false));
            _wrapCache[key] = lines;
        }
        return lines;
    }

    private List<string> WrapWith(string text, float maxWidth, Font font)
    {
        var lines = new List<string>();
        using var bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        using var meas = Graphics.FromImage(bmp);
        foreach (string para in text.Replace("\r\n", "\n").Split('\n'))
        {
            string line = "";
            foreach (string word in para.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string test = line == "" ? word : line + " " + word;
                if (meas.MeasureString(test, font).Width <= maxWidth) { line = test; continue; }
                if (line != "") lines.Add(line);
                line = word;
                while (meas.MeasureString(line, font).Width > maxWidth && line.Length > 1)
                {
                    int n = line.Length - 1;
                    while (n > 1 && meas.MeasureString(line[..n], font).Width > maxWidth) n--;
                    lines.Add(line[..n]);
                    line = line[n..];
                }
            }
            lines.Add(line);
        }
        return lines;
    }

    // The cap band of one font: a capital is baked bare and its ink rows are
    // read. Runs once per font, so the picture is not kept in a cache.
    private static InkBand MeasureBand(Font font)
    {
        using var img = new Bitmap(16, font.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(img);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var brush = new SolidBrush(System.Drawing.Color.White);
        g.DrawString("M", font, brush, 0, 0);
        int top = -1, bottom = -1;
        for (int y = 0; y < img.Height; y++)
            for (int x = 0; x < img.Width; x++)
                if (img.GetPixel(x, y).A > 0)
                {
                    if (top < 0) top = y;
                    bottom = y;
                    break;
                }
        return new InkBand(top, bottom - top + 1);
    }

    private Texture2D Bake(string text, Font font, StringFormat? format = null)
    {
        using var bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        using var meas = Graphics.FromImage(bmp);
        var size = meas.MeasureString(text, font, PointF.Empty, format);
        using var img = new Bitmap(Math.Max(1, (int)Math.Ceiling(size.Width)), font.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(img);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var brush = new SolidBrush(System.Drawing.Color.White);
        g.DrawString(text, font, brush, 0, 0, format);
        return ToTexture(img);
    }

    // GDI+ hands us BGRA bytes and MonoGame reads them as RGBA: the red and
    // blue channels come out swapped, which is invisible only because every
    // baked string is white. Bake a color here and the text comes out wrong.
    private Texture2D ToTexture(Bitmap bmp)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            byte[] bytes = new byte[data.Stride * bmp.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            var tex = new Texture2D(_gd, bmp.Width, bmp.Height);
            tex.SetData(bytes);
            return tex;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    public void Dispose()
    {
        _fontsLight?.Dispose();
        _fontsBold?.Dispose();
        _font.Dispose();
        _small.Dispose();
        _mid.Dispose();
        _large.Dispose();
        _meso.Dispose();
        _itemName.Dispose();
        _list.Dispose();
        _cancel.Dispose();
        _setupName.Dispose();
        _setupError.Dispose();
        foreach (var tex in _cacheSized.Values) tex.Dispose();
        foreach (var font in _sized.Values) font.Dispose();
        Trim();
        foreach (var tex in _cache.Values) tex.Dispose();
        foreach (var tex in _cacheSmall.Values) tex.Dispose();
        foreach (var tex in _cacheTight.Values) tex.Dispose();
        foreach (var tex in _cacheMid.Values) tex.Dispose();
        foreach (var tex in _cacheLarge.Values) tex.Dispose();
        foreach (var tex in _cacheMeso.Values) tex.Dispose();
        foreach (var tex in _cacheItemName.Values) tex.Dispose();
        foreach (var tex in _cacheList.Values) tex.Dispose();
        foreach (var tex in _cacheCancel.Values) tex.Dispose();
        foreach (var tex in _cacheSetupName.Values) tex.Dispose();
        foreach (var tex in _cacheSetupError.Values) tex.Dispose();
    }
}

// The text of a line, wrapped to the width of a box. The party popup and the
// world map list need it: both are windows of their own.
public partial class MushTownGame
{
    internal List<string> WrapText(string text, int width) => _ui.Wrap(text, width);
}
