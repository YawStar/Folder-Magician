using System.Drawing.Text;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

namespace YawStar.FolderMagician;

/// <summary>
/// Original pictures/fonts from Base64_Data_0_xdm9.au3 (__B64_* functions),
/// embedded as resources. Large pictures are resized to the size actually
/// displayed (templates 512→256, info 512→128, main icon 1024→256) and the
/// PyidaungSu font is gzip-compressed, to keep the exe small.
/// </summary>
internal static class AppAssets
{
    private static readonly Dictionary<string, Bitmap?> Cache = new();


    /// <summary>Info_Leave.png / Info_Hover.png — About button pictures.</summary>
    public static Bitmap? InfoLeave => LoadPng("Info_Leave.png");
    public static Bitmap? InfoHover => LoadPng("Info_Hover.png");

    /// <summary>Main_Icon.png — About logo.</summary>
    public static Bitmap? MainIconPng => LoadPng("Main_Icon.png");

    private static readonly string[] TemplateFiles =
    {
        "Template_ImageFolder.png", "Template_DiscArt.png",
        "Template_DVDBox.png", "Template_BluRayBox.png",
        "Template_DualTabVer.png", "Template_FolderHorizontal.png",
        "Template_FolderVertical.png", "Template_FolderWin11.png",
    };

    /// <summary>Original template preview picture (__B64_Template_*), by template index.</summary>
    public static Bitmap? TemplatePreview(int index) =>
        index >= 0 && index < TemplateFiles.Length ? LoadPng(TemplateFiles[index]) : null;

    private static readonly Dictionary<string, Bitmap?> LayerCache = new();

    /// <summary>Original RES IMAGES template layer (mask / FX overlay).</summary>
    public static Bitmap? TemplateLayer(string name)
    {
        if (LayerCache.TryGetValue(name, out var cached)) return cached;
        Bitmap? bmp = null;
        try
        {
            using Stream? stream = OpenResource("Templates." + name);
            if (stream != null) bmp = new Bitmap(stream);
        }
        catch { bmp = null; }
        LayerCache[name] = bmp;
        return bmp;
    }

    private static Icon? _aboutIcon;
    /// <summary>About_Icon.ico — About window icon.</summary>
    public static Icon? AboutIcon
    {
        get
        {
            if (_aboutIcon != null) return _aboutIcon;
            try
            {
                using Stream? stream = OpenResource("About_Icon.ico");
                if (stream != null) _aboutIcon = new Icon(stream);
            }
            catch { /* fall back to main icon */ }
            return _aboutIcon;
        }
    }

    private static readonly List<PrivateFontCollection> FontCollections = new();
    private static readonly List<GCHandle> FontHandles = new();
    private static FontFamily? _pyidaungSu;
    private static bool _fontTried;
    private static FontFamily? _fontAwesome;
    private static bool _faTried;
    private static FontFamily? _titleFont;
    private static bool _titleTried;

    /// <summary>Accent — the original title font.</summary>
    public static FontFamily? TitleFont
    {
        get
        {
            if (!_titleTried)
            {
                _titleTried = true;
                _titleFont = LoadPrivateFont("Accent.ttf.gz");
            }
            return _titleFont;
        }
    }

    private static FontFamily? LoadPrivateFont(string resourceName)
    {
        try
        {
            using Stream? stream = OpenResource(resourceName);
            if (stream == null) return null;
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gzip.CopyTo(ms);
            byte[] fontData = ms.ToArray();

            var handle = GCHandle.Alloc(fontData, GCHandleType.Pinned);
            FontHandles.Add(handle);
            var fonts = new PrivateFontCollection();
            FontCollections.Add(fonts);
            fonts.AddMemoryFont(handle.AddrOfPinnedObject(), fontData.Length);
            return fonts.Families.Length > 0 ? fonts.Families[0] : null;
        }
        catch { return null; }
    }

    /// <summary>FontAwesome font for the _MsgBox glyphs (check / ! / ? / X).</summary>
    public static FontFamily? FontAwesome
    {
        get
        {
            if (!_faTried)
            {
                _faTried = true;
                _fontAwesome = LoadPrivateFont("FontAwesome.ttf.gz");
            }
            return _fontAwesome;
        }
    }

    /// <summary>
    /// PyidaungSu font (__B64_Font_PyidaungSu), loaded privately from the
    /// embedded .ttf.gz — same as _WinAPI_AddFontResourceEx($PyidaungsuFont,
    /// $FR_PRIVATE) in the AutoIt build. Null if loading fails.
    /// </summary>
    public static FontFamily? PyidaungSu
    {
        get
        {
            if (!_fontTried)
            {
                _fontTried = true;
                _pyidaungSu = LoadPrivateFont("PyidaungSu.ttf.gz");
            }
            return _pyidaungSu;
        }
    }

    private static Bitmap? LoadPng(string fileName)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(fileName, out var cached)) return cached;
            Bitmap? bmp = null;
            try
            {
                using Stream? stream = OpenResource(fileName);
                if (stream != null)
                {
                    using var img = Image.FromStream(stream);
                    bmp = new Bitmap(img); // detach from stream
                }
            }
            catch { bmp = null; }
            Cache[fileName] = bmp;
            return bmp;
        }
    }

    private static Stream? OpenResource(string fileName) =>
        Assembly.GetExecutingAssembly()
            .GetManifestResourceStream($"YawStar.FolderMagician.{fileName}");
}
