using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YawStar.FolderMagician;

/// <summary>
/// Draws every built-in folder icon with GDI+ and writes real multi-size .ico files.
///
/// The AutoIt build shipped external files (RES ICONS\Color Folders\Folder_00.ico …,
/// Magic Wand\Magic_Wand.exe for image conversion). This port needs none of them:
/// the packs are generated once into %AppData%\YawStar\...\RES ICONS\ using the
/// same folder/file naming, and image→icon conversion is done in-process.
/// </summary>
internal static class IconFactory
{
    public static readonly int[] IcoSizes = { 16, 24, 32, 48, 64, 128, 256 };

    // ------------------------------------------------------------- catalogs
    // Order + names from _ContextMenu (00_Azure … 12_Yellow)
    public static readonly (string Name, Color Color)[] ColorFolders =
    {
        ("Azure",  Color.FromArgb(0x2E, 0xA8, 0xE6)),
        ("Black",  Color.FromArgb(0x3A, 0x3A, 0x3A)),
        ("Blue",   Color.FromArgb(0x7F, 0xC4, 0xEC)),
        ("Brown",  Color.FromArgb(0xA8, 0x6A, 0x3B)),
        ("Gray",   Color.FromArgb(0x9A, 0x9A, 0x9A)),
        ("Green",  Color.FromArgb(0x4C, 0xB0, 0x4C)),
        ("Lemon",  Color.FromArgb(0xF2, 0xE8, 0x7A)),
        ("Orange", Color.FromArgb(0xF5, 0x9E, 0x1B)),
        ("Pink",   Color.FromArgb(0xEC, 0x2E, 0x8C)),
        ("Red",    Color.FromArgb(0xE6, 0x2E, 0x2E)),
        ("Violet", Color.FromArgb(0xB0, 0x7F, 0xD6)),
        ("White",  Color.FromArgb(0xF2, 0xF2, 0xF2)),
        ("Yellow", Color.FromArgb(0xFF, 0xD6, 0x1A)),
    };

    public static readonly (string Name, Color A, Color B)[] DesignFolders =
    {
        ("Sunset",   Color.FromArgb(0xFF, 0x7A, 0x18), Color.FromArgb(0xAF, 0x00, 0x2D)),
        ("Ember",    Color.FromArgb(0xFF, 0x9E, 0x00), Color.FromArgb(0x5C, 0x1A, 0x00)),
        ("Camo",     Color.FromArgb(0x8A, 0x7A, 0x4A), Color.FromArgb(0x3F, 0x4A, 0x2A)),
        ("Ocean",    Color.FromArgb(0x00, 0xC2, 0xFF), Color.FromArgb(0x00, 0x2E, 0x6E)),
        ("Mint",     Color.FromArgb(0xC8, 0xE6, 0xD5), Color.FromArgb(0x5F, 0x8A, 0x72)),
        ("Silver",   Color.FromArgb(0xE8, 0xEC, 0xEF), Color.FromArgb(0x8A, 0x94, 0x9E)),
        ("Charcoal", Color.FromArgb(0x4A, 0x4A, 0x4A), Color.FromArgb(0x12, 0x12, 0x12)),
        ("Lime",     Color.FromArgb(0xB6, 0xE3, 0x3D), Color.FromArgb(0x4E, 0x7A, 0x00)),
        ("Midnight", Color.FromArgb(0x2A, 0x2A, 0x3A), Color.FromArgb(0x00, 0x00, 0x00)),
        ("Pearl",    Color.FromArgb(0xFF, 0xFF, 0xFF), Color.FromArgb(0xC9, 0xCD, 0xD4)),
        ("Grape",    Color.FromArgb(0xC0, 0x39, 0xE8), Color.FromArgb(0x4A, 0x00, 0x6E)),
        ("Gold",     Color.FromArgb(0xFF, 0xD6, 0x1A), Color.FromArgb(0xB8, 0x86, 0x00)),
        ("Carbon",   Color.FromArgb(0x33, 0x33, 0x33), Color.FromArgb(0x00, 0x00, 0x00)),
    };

    // Gray personal folders with a glyph, as in the screenshot
    public static readonly (string Name, string Glyph)[] PersonalFolders =
    {
        ("Fonts", "A"), ("Recycle", "♻"), ("Downloads", "↓"), ("Folder", ""),
        ("Documents", "▤"), ("Database", "▦"), ("Music", "♪"), ("Pictures", "▣"),
        ("People", "⚥"), ("WiFi", "≋"), ("Globe", "◎"), ("Settings", "⚙"),
        ("Tools", "⚒"), ("History", "◷"), ("Close", "✕"),
    };

    public static readonly string[] TemplateNames =
    {
        "Image Folder", "Disc Art", "DVD Box", "BluRay Box",
        "Dual Tab Vertical", "Folder Horizontal", "Folder Vertical", "Windows 11 Folder",
    };

    // ------------------------------------------------------------ pack files
    public static string ColorIconPath(int i) =>
        Path.Combine(AppInfo.ResIconsPath, "Color Folders", $"Folder_{i:00}.ico");
    public static string DesignIconPath(int i) =>
        Path.Combine(AppInfo.ResIconsPath, "Design Folders", $"Folder_{i:00}.ico");
    public static string PersonalIconPath(int i) =>
        Path.Combine(AppInfo.ResIconsPath, "Personal Folders", $"Folder_{i:00}.ico");

    /// <summary>Generate the three built-in packs if missing (first run).</summary>
    public static void EnsureBuiltInPacks()
    {
        for (int i = 0; i < ColorFolders.Length; i++)
        {
            int idx = i;
            EnsureIco(ColorIconPath(i), size => RenderColorFolder(idx, size));
        }
        for (int i = 0; i < DesignFolders.Length; i++)
        {
            int idx = i;
            EnsureIco(DesignIconPath(i), size => RenderDesignFolder(idx, size));
        }
        for (int i = 0; i < PersonalFolders.Length; i++)
        {
            int idx = i;
            EnsureIco(PersonalIconPath(i), size => RenderPersonalFolder(idx, size));
        }
    }

    private static void EnsureIco(string path, Func<int, Bitmap> render)
    {
        if (File.Exists(path)) return; // original RES ICONS file: use as-is
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SaveAsIco(render, path);
        }
        catch { /* read-only exe folder: preview falls back to drawn icon */ }
    }

    // -------------------------------------------------------------- rendering
    public static Bitmap RenderColorFolder(int index, int size) =>
        RenderFolder(size, ColorFolders[index].Color);

    public static Bitmap RenderDesignFolder(int index, int size)
    {
        var (_, a, b) = DesignFolders[index];
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Slight shear = the slanted "design" look in the screenshot
        g.Transform = new Matrix(1f, 0f, -0.14f, 1f, size * 0.10f, 0f);
        DrawFolder(g, new RectangleF(size * 0.04f, size * 0.10f, size * 0.92f, size * 0.80f), a, b);
        return bmp;
    }

    public static Bitmap RenderPersonalFolder(int index, int size)
    {
        var bmp = RenderFolder(size, Color.FromArgb(0xC9, 0xCD, 0xD4));
        string glyph = PersonalFolders[index].Glyph;
        if (glyph.Length > 0 && size >= 24)
        {
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using var font = new Font("Segoe UI Symbol", size * 0.34f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.FromArgb(0x2E, 0x2E, 0x2E));
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(glyph, font, brush,
                new RectangleF(0, size * 0.30f, size, size * 0.62f), fmt);
        }
        return bmp;
    }

    /// <summary>
    /// The classic yellow folder (preview default / HSL editor base):
    /// the real Windows folder icon from imageres.dll, like the original
    /// preview; drawn folder only as fallback.
    /// </summary>
    public static Bitmap RenderDefaultFolder(int size)
    {
        try
        {
            string imageres = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System), "imageres.dll");
            if (NativeMethods.ExtractIconBitmap(imageres, 3, size) is { } bmp)
                return bmp;
        }
        catch { /* fall through to drawn folder */ }
        return RenderFolder(size, Color.FromArgb(0xFF, 0xCF, 0x5C));
    }

    public static Bitmap RenderFolder(int size, Color baseColor)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        DrawFolder(g, new RectangleF(size * 0.03f, size * 0.12f, size * 0.94f, size * 0.76f),
                   Lighten(baseColor, 0.25f), baseColor);
        return bmp;
    }

    /// <summary>Back panel + tab, then a lighter front panel with a soft gradient.</summary>
    public static void DrawFolder(Graphics g, RectangleF r, Color top, Color bottom)
    {
        float radius = Math.Max(2f, r.Width * 0.045f);
        float tabW = r.Width * 0.42f;
        float tabH = r.Height * 0.16f;

        // Back panel (darker) with tab
        using (var backPath = new GraphicsPath())
        {
            backPath.AddLine(r.Left, r.Top + tabH, r.Left, r.Bottom - radius);
            backPath.AddArc(r.Left, r.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
            backPath.AddLine(r.Left + radius, r.Bottom, r.Right - radius, r.Bottom);
            backPath.AddArc(r.Right - radius * 2, r.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
            backPath.AddLine(r.Right, r.Bottom - radius, r.Right, r.Top + tabH);
            backPath.AddLine(r.Right, r.Top + tabH, r.Left + tabW, r.Top + tabH);
            backPath.AddLine(r.Left + tabW, r.Top + tabH, r.Left + tabW * 0.82f, r.Top);
            backPath.AddLine(r.Left + tabW * 0.82f, r.Top, r.Left + radius, r.Top);
            backPath.AddArc(r.Left, r.Top, radius * 2, radius * 2, 180, 90);
            backPath.CloseFigure();
            using var backBrush = new LinearGradientBrush(r, Darken(top, 0.18f), Darken(bottom, 0.22f), 90f);
            g.FillPath(backBrush, backPath);
        }

        // Front panel
        var front = new RectangleF(r.Left, r.Top + r.Height * 0.20f, r.Width, r.Height * 0.80f);
        using (var frontPath = RoundedRect(front, radius))
        using (var frontBrush = new LinearGradientBrush(front, Lighten(top, 0.12f), bottom, 90f))
        {
            g.FillPath(frontBrush, frontPath);
            using var pen = new Pen(Color.FromArgb(70, 0, 0, 0), Math.Max(1f, r.Width / 128f));
            g.DrawPath(pen, frontPath);
        }

        // Gloss line along the top of the front panel
        using var gloss = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(1f, r.Width / 96f));
        g.DrawLine(gloss, front.Left + radius, front.Top + 1.5f, front.Right - radius, front.Top + 1.5f);
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Lighten(Color c, float f) => Color.FromArgb(c.A,
        (int)(c.R + (255 - c.R) * f), (int)(c.G + (255 - c.G) * f), (int)(c.B + (255 - c.B) * f));

    public static Color Darken(Color c, float f) => Color.FromArgb(c.A,
        (int)(c.R * (1 - f)), (int)(c.G * (1 - f)), (int)(c.B * (1 - f)));

    // --------------------------------------------------------------- .ico I/O
    /// <summary>Write a multi-size .ico with PNG-compressed entries (Vista+ style).</summary>
    public static void SaveAsIco(Func<int, Bitmap> render, string path)
    {
        var pngs = new List<byte[]>();
        foreach (int size in IcoSizes)
        {
            using var bmp = render(size);
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            pngs.Add(ms.ToArray());
        }

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0);                 // reserved
        w.Write((ushort)1);                 // type: icon
        w.Write((ushort)pngs.Count);
        int offset = 6 + 16 * pngs.Count;
        for (int i = 0; i < pngs.Count; i++)
        {
            int size = IcoSizes[i];
            w.Write((byte)(size >= 256 ? 0 : size)); // width  (0 = 256)
            w.Write((byte)(size >= 256 ? 0 : size)); // height
            w.Write((byte)0);                        // palette
            w.Write((byte)0);                        // reserved
            w.Write((ushort)1);                      // planes
            w.Write((ushort)32);                     // bits per pixel
            w.Write(pngs[i].Length);
            w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (byte[] png in pngs) w.Write(png);
    }

    /// <summary>Custom Image → icon (replaces the Magic Wand / ImageMagick call).</summary>
    public static void ImageToIco(string imagePath, string icoPath)
    {
        using var src = LoadImageUnlocked(imagePath);
        SaveAsIco(size =>
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Min((float)size / src.Width, (float)size / src.Height);
            float w = src.Width * scale, h = src.Height * scale;
            g.DrawImage(src, (size - w) / 2f, (size - h) / 2f, w, h);
            return bmp;
        }, icoPath);
    }

    public static Bitmap LoadImageUnlocked(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        using var ms = new MemoryStream(bytes);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);
    }

    /// <summary>Preview bitmap for an .ico file or an icon inside exe/dll/cpl/icl/ocx.</summary>
    public static Bitmap? LoadIconBitmap(string file, int index = 0, int size = 256)
    {
        try
        {
            if (file.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                // Decode the largest PNG entry inside the .ico directly.
                // System.Drawing.Icon.ToBitmap() picks a small entry and
                // upscales it, which made the preview blurry (Patch-12).
                if (LoadIcoPngEntry(file, size) is { } bmp) return bmp;
                using var icon = new Icon(file, size, size);
                return icon.ToBitmap();
            }
            return NativeMethods.ExtractIconBitmap(file, index, size);
        }
        catch { return null; }
    }

    /// <summary>Best PNG-compressed entry of an .ico, at full resolution.</summary>
    private static Bitmap? LoadIcoPngEntry(string file, int wantSize)
    {
        byte[] data = File.ReadAllBytes(file);
        if (data.Length < 6) return null;
        int count = BitConverter.ToUInt16(data, 4);
        int bestOffset = -1, bestLength = 0, bestWidth = -1;

        for (int i = 0; i < count; i++)
        {
            int entry = 6 + i * 16;
            if (entry + 16 > data.Length) break;
            int width = data[entry] == 0 ? 256 : data[entry];
            int length = BitConverter.ToInt32(data, entry + 8);
            int offset = BitConverter.ToInt32(data, entry + 12);
            if (offset < 0 || length <= 8 || offset + length > data.Length) continue;
            // PNG signature?
            if (data[offset] != 0x89 || data[offset + 1] != 0x50) continue;
            // Prefer the smallest entry that is still >= wantSize,
            // otherwise the largest available.
            bool better = bestOffset < 0
                || (width >= wantSize && (bestWidth < wantSize || width < bestWidth))
                || (width < wantSize && bestWidth < wantSize && width > bestWidth);
            if (better)
            {
                bestOffset = offset;
                bestLength = length;
                bestWidth = width;
            }
        }

        if (bestOffset < 0) return null;
        using var ms = new MemoryStream(data, bestOffset, bestLength);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);
    }

    /// <summary>Save an extracted resource icon as a temp .ico so Apply can copy it.</summary>
    public static bool ExtractToIco(string file, int index, string icoPath)
    {
        using var bmp = NativeMethods.ExtractIconBitmap(file, index, 256);
        if (bmp == null) return false;
        var copy = new Bitmap(bmp);
        SaveAsIco(size =>
        {
            var b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(b);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(copy, 0, 0, size, size);
            return b;
        }, icoPath);
        copy.Dispose();
        return true;
    }

    // -------------------------------------------------------- HSL recolouring
    /// <summary>
    /// Icon Theme Editor preview: brightness/saturation are % (100 = unchanged),
    /// hue is 0–360 with 180 = unchanged (same convention as the AutoIt sliders).
    /// </summary>
    public static Bitmap Recolor(Bitmap src, int brightness, int saturation, int hue)
    {
        var result = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        float bF = brightness / 100f, sF = saturation / 100f;
        float hueShift = hue - 180f;
        var rect = new Rectangle(0, 0, src.Width, src.Height);
        var srcData = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var dstData = result.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = srcData.Stride;
            byte[] buffer = new byte[stride * src.Height];
            System.Runtime.InteropServices.Marshal.Copy(srcData.Scan0, buffer, 0, buffer.Length);
            for (int i = 0; i < buffer.Length; i += 4)
            {
                byte a = buffer[i + 3];
                if (a == 0) continue;
                var c = Color.FromArgb(a, buffer[i + 2], buffer[i + 1], buffer[i]);
                RgbToHsl(c, out float h, out float sat, out float l);
                h = (h + hueShift + 360f) % 360f;
                sat = Math.Clamp(sat * sF, 0f, 1f);
                l = Math.Clamp(l * bF, 0f, 1f);
                Color n = HslToRgb(h, sat, l);
                buffer[i] = n.B; buffer[i + 1] = n.G; buffer[i + 2] = n.R;
            }
            System.Runtime.InteropServices.Marshal.Copy(buffer, 0, dstData.Scan0, buffer.Length);
        }
        finally
        {
            src.UnlockBits(srcData);
            result.UnlockBits(dstData);
        }
        return result;
    }

    private static void RgbToHsl(Color c, out float h, out float s, out float l)
    {
        float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
        float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        l = (max + min) / 2f;
        if (max == min) { h = 0; s = 0; return; }
        float d = max - min;
        s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
        h = max == r ? (g - b) / d + (g < b ? 6 : 0)
          : max == g ? (b - r) / d + 2
          : (r - g) / d + 4;
        h *= 60f;
    }

    private static Color HslToRgb(float h, float s, float l)
    {
        float c = (1 - Math.Abs(2 * l - 1)) * s;
        float x = c * (1 - Math.Abs(h / 60f % 2 - 1));
        float m = l - c / 2f;
        (float r, float g, float b) = h switch
        {
            < 60 => (c, x, 0f), < 120 => (x, c, 0f), < 180 => (0f, c, x),
            < 240 => (0f, x, c), < 300 => (x, 0f, c), _ => (c, 0f, x),
        };
        return Color.FromArgb(
            (int)Math.Round((r + m) * 255),
            (int)Math.Round((g + m) * 255),
            (int)Math.Round((b + m) * 255));
    }

    // -------------------------------------------------------------- templates
    /// <summary>The 8 Templates, composited with GDI+ instead of ImageMagick scripts.</summary>
    /// <summary>
    /// The 8 Templates using the original RES IMAGES layers, composited
    /// in-process (no ImageMagick). Port of _Template_1.._Template_8:
    /// image masked by a shape layer, FX overlays on top, at 512x512.
    /// </summary>
    public static Bitmap RenderTemplate(int template, Bitmap image, int size)
    {
        using var canvas = new Bitmap(512, 512, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(canvas))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            void Overlay(string name)
            {
                if (AppAssets.TemplateLayer(name) is { } layer)
                    g.DrawImage(layer, 0, 0, 512, 512);
            }
            void Masked(Bitmap src, RectangleF rect, string maskName)
            {
                using var layer = MaskedLayer(src, rect, maskName);
                if (layer != null) g.DrawImage(layer, 0, 0);
            }
            void Plain(Bitmap src, RectangleF rect) =>
                g.DrawImage(src, rect);
            // ImageMagick "( image -modulate/-brightness-contrast mask.png )
            // -compose over -composite": the adjusted image itself is
            // composited through the mask layer's alpha (the mask's own
            // white/black colour is never drawn).
            void MaskedAdjusted(RectangleF rect, string maskName,
                                float brightness, float contrast, float saturation)
            {
                using var adjusted = AdjustColors(image, brightness, contrast, saturation);
                Masked(adjusted, rect, maskName);
            }

            switch (template)
            {
                case 0: // _Template_1 Image Folder (BeOriginal)
                    Masked(Blurred(image, 2), new RectangleF(0, 0, 512, 512), "BeOriginal-back.png");
                    Overlay("BeOriginal-BackFx.png");
                    Masked(image, new RectangleF(18, 124, 480, 318), "BeOriginal-front.png");
                    Overlay("BeOriginal-FrontFx.png");
                    break;
                case 1: // _Template_2 Disc Art
                    Masked(image, new RectangleF(13, 13, 485, 485), "DiscArt-Main.png");
                    Overlay("DiscArt-Transparent.png");
                    Overlay("DiscArt-Label.png");
                    Overlay("DiscArt-Logo.png");
                    Masked(Blurred(image, 32), new RectangleF(-194, -194, 900, 900), "DiscArt-Border.png");
                    break;
                case 2: // _Template_3 DVD Box (disc art behind the box)
                {
                    using var disc = RenderTemplate(1, image, 340);
                    Plain(disc, new RectangleF(164, 84, 340, 340));
                    Plain(image, new RectangleF(7, 11, 340, 483));
                    Overlay("dvdbox-dark.png");
                    break;
                }
                case 3: // _Template_4 BluRay Box
                    Plain(image, new RectangleF(78, 48, 340, 438));
                    Overlay("dvdcase-bluray.png");
                    break;
                case 4: // _Template_5 Dual Tab Vertical
                    Masked(Blurred(image, 3), new RectangleF(0, 0, 512, 512), "DualTabV-Tab1.png");
                    Overlay("DualTabV-Tab1FX.png");
                    Masked(image, new RectangleF(51, 4, 372, 482), "DualTabV-Front.png");
                    Overlay("DualTabV-FrontFX.png");
                    break;
                case 5: // _Template_7 Folder Horizontal
                    Masked(Blurred(image, 48), new RectangleF(0, 0, 512, 512), "folderhorizontal-top.png");
                    Overlay("folderhorizontal-topfx.png");
                    Overlay("folderhorizontal-topshadow.png");
                    Masked(image, new RectangleF(8, 141, 495, 307), "folderhorizontal-main.png");
                    Overlay("folderhorizontal-mainfx.png");
                    break;
                case 6: // _Template_6 Folder Vertical
                    Masked(Blurred(image, 48), new RectangleF(0, 0, 512, 512), "foldervertical-side.png");
                    Overlay("foldervertical-sidefx.png");
                    Overlay("foldervertical-sideshadow.png");
                    Masked(image, new RectangleF(70, 14, 346, 490), "foldervertical-main.png");
                    Overlay("foldervertical-mainfx.png");
                    break;
                case 7: // _Template_8 Windows 11
                    Masked(Blurred(image, 2), new RectangleF(0, 0, 512, 512), "Win11A-Back.png");
                    // Back gradient: darker blurred image through the
                    // gradient mask (-brightness-contrast -50x10 net),
                    // not a black overlay
                    using (var darkBlur = AdjustColors(Blurred(image, 2), 0.80f, 1.10f, 1.0f))
                        Masked(darkBlur, new RectangleF(0, 0, 512, 512), "Win11A-Back-Gradient.png");
                    Masked(image, new RectangleF(5, 117, 498, 320), "Win11A-Front.png");
                    // Bevel/gradient shape: brighter/darker copies of the
                    // image through each FX mask, in the original order
                    // (BevelShadow -9x10, Bevel modulate 110,110 + 25x10,
                    // Gradient 20x10 + modulate 110,110,
                    // GradientShadow modulate 94,100)
                    var frontRect = new RectangleF(5, 117, 498, 320);
                    MaskedAdjusted(frontRect, "Win11A-Front-BevelShadow.png", 0.96f, 1.10f, 1.0f);
                    MaskedAdjusted(frontRect, "Win11A-Front-Bevel.png", 1.12f, 1.10f, 1.10f);
                    MaskedAdjusted(frontRect, "Win11A-Front-Gradient.png", 1.10f, 1.10f, 1.10f);
                    MaskedAdjusted(frontRect, "Win11A-Front-GradientShadow.png", 0.97f, 1.10f, 1.0f);
                    break;
                default:
                    return RenderTemplateFallback(template, image, size);
            }
        }

        if (size == 512) return new Bitmap(canvas);
        var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(result))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(canvas, 0, 0, size, size);
        }
        return result;
    }

    /// <summary>Brightness/contrast/saturation via ColorMatrix (IM -modulate approximation).</summary>
    private static Bitmap AdjustColors(Bitmap src, float brightness, float contrast, float saturation)
    {
        float sr = (1 - saturation) * 0.3086f;
        float sg = (1 - saturation) * 0.6094f;
        float sb = (1 - saturation) * 0.0820f;
        float t = (1 - contrast) / 2f + (brightness - 1f);
        var matrix = new ColorMatrix(new[]
        {
            new[] { (sr + saturation) * contrast, sg * contrast, sb * contrast, 0, 0 },
            new[] { sr * contrast, (sg + saturation) * contrast, sb * contrast, 0, 0 },
            new[] { sr * contrast, sg * contrast, (sb + saturation) * contrast, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 },
            new[] { t, t, t, 0, 1 },
        });
        var result = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(result);
        using var attrs = new ImageAttributes();
        attrs.SetColorMatrix(matrix);
        g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height),
            0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attrs);
        return result;
    }

    /// <summary>Image stretched into rect, alpha multiplied by the mask layer's alpha.</summary>
    private static Bitmap? MaskedLayer(Bitmap src, RectangleF rect, string maskName)
    {
        if (AppAssets.TemplateLayer(maskName) is not { } mask) return null;
        var layer = new Bitmap(512, 512, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(layer))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, rect);
        }
        var layerData = layer.LockBits(new Rectangle(0, 0, 512, 512),
            ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var maskData = mask.LockBits(new Rectangle(0, 0, 512, 512),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = layerData.Stride;
            var layerBytes = new byte[stride * 512];
            var maskBytes = new byte[maskData.Stride * 512];
            System.Runtime.InteropServices.Marshal.Copy(layerData.Scan0, layerBytes, 0, layerBytes.Length);
            System.Runtime.InteropServices.Marshal.Copy(maskData.Scan0, maskBytes, 0, maskBytes.Length);
            for (int y = 0; y < 512; y++)
            {
                for (int x = 0; x < 512; x++)
                {
                    int li = y * stride + x * 4 + 3;
                    int mi = y * maskData.Stride + x * 4 + 3;
                    layerBytes[li] = (byte)(layerBytes[li] * maskBytes[mi] / 255);
                }
            }
            System.Runtime.InteropServices.Marshal.Copy(layerBytes, 0, layerData.Scan0, layerBytes.Length);
        }
        finally
        {
            layer.UnlockBits(layerData);
            mask.UnlockBits(maskData);
        }
        return layer;
    }

    /// <summary>Heavy blur approximation: shrink to tiny, stretch back (IM -blur / 2x2 trick).</summary>
    private static Bitmap Blurred(Bitmap src, int tiny)
    {
        // IM back layers use -modulate 100,150 -brightness-contrast etc:
        // saturated, brighter version of the image's average colours.
        using var adjusted = AdjustColors(src, brightness: 0.99f, contrast: 1.12f, saturation: 1.38f);
        src = adjusted;
        using var small = new Bitmap(tiny, tiny, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(small))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, 0, 0, tiny, tiny);
        }
        var big = new Bitmap(512, 512, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(big))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(small, 0, 0, 512, 512);
        }
        return big;
    }
    public static Bitmap RenderTemplateFallback(int template, Bitmap image, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        float s = size;

        switch (template)
        {
            case 0: // Image Folder — image clipped into the front panel
            {
                DrawFolder(g, new RectangleF(s * .03f, s * .12f, s * .94f, s * .76f),
                           Color.FromArgb(0xFF, 0xDE, 0x8A), Color.FromArgb(0xFF, 0xCF, 0x5C));
                var front = new RectangleF(s * .05f, s * .30f, s * .90f, s * .56f);
                using var clip = RoundedRect(front, s * .04f);
                g.SetClip(clip);
                DrawImageCover(g, image, front);
                g.ResetClip();
                break;
            }
            case 1: // Disc Art
            {
                var disc = new RectangleF(s * .04f, s * .04f, s * .92f, s * .92f);
                using var clip = new GraphicsPath();
                clip.AddEllipse(disc);
                g.SetClip(clip);
                DrawImageCover(g, image, disc);
                g.ResetClip();
                using var ring = new Pen(Color.FromArgb(160, 255, 255, 255), s * .012f);
                g.DrawEllipse(ring, disc);
                float hole = s * .20f;
                using var holeBrush = new SolidBrush(Color.FromArgb(0x2E, 0x2E, 0x2E));
                g.FillEllipse(holeBrush, (s - hole) / 2, (s - hole) / 2, hole, hole);
                using var hub = new Pen(Color.Silver, s * .02f);
                g.DrawEllipse(hub, (s - hole) / 2, (s - hole) / 2, hole, hole);
                break;
            }
            case 2: // DVD Box
            case 3: // BluRay Box
            {
                var box = new RectangleF(s * .16f, s * .03f, s * .68f, s * .94f);
                using var clip = RoundedRect(box, s * .03f);
                g.SetClip(clip);
                DrawImageCover(g, image, box);
                if (template == 3)
                {
                    using var bar = new SolidBrush(Color.FromArgb(0x00, 0x6E, 0xC8));
                    g.FillRectangle(bar, box.Left, box.Top, box.Width, s * .11f);
                    using var font = new Font("Segoe UI", s * .055f, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);
                    g.DrawString("Blu-ray", font, Brushes.White, box.Left + s * .04f, box.Top + s * .025f);
                }
                else
                {
                    using var spine = new SolidBrush(Color.FromArgb(70, 0, 0, 0));
                    g.FillRectangle(spine, box.Left, box.Top, s * .045f, box.Height);
                }
                g.ResetClip();
                using var border = new Pen(Color.FromArgb(120, 0, 0, 0), Math.Max(1f, s / 128f));
                g.DrawPath(border, clip);
                break;
            }
            case 4: // Dual Tab Vertical
            {
                var body = new RectangleF(s * .20f, s * .06f, s * .60f, s * .88f);
                using var back = new SolidBrush(Color.FromArgb(0xF5, 0xC2, 0x42));
                g.FillRectangle(back, body.Left - s * .05f, body.Top + s * .04f, s * .10f, s * .30f);
                g.FillRectangle(back, body.Right - s * .05f, body.Top + s * .04f, s * .10f, s * .30f);
                using var clip = RoundedRect(body, s * .03f);
                g.SetClip(clip);
                DrawImageCover(g, image, body);
                g.ResetClip();
                break;
            }
            case 5: // Folder Horizontal
            case 6: // Folder Vertical
            {
                var r = template == 5
                    ? new RectangleF(s * .02f, s * .22f, s * .96f, s * .56f)
                    : new RectangleF(s * .22f, s * .02f, s * .56f, s * .96f);
                DrawFolder(g, r, Color.FromArgb(0xFF, 0xDE, 0x8A), Color.FromArgb(0xFF, 0xCF, 0x5C));
                var front = new RectangleF(r.Left + s * .02f, r.Top + r.Height * .24f,
                                           r.Width - s * .04f, r.Height * .72f);
                using var clip = RoundedRect(front, s * .03f);
                g.SetClip(clip);
                DrawImageCover(g, image, front);
                g.ResetClip();
                break;
            }
            default: // 7 Windows 11 Folder — image strip across the front
            {
                DrawFolder(g, new RectangleF(s * .03f, s * .14f, s * .94f, s * .72f),
                           Color.FromArgb(0xFF, 0xE3, 0x8A), Color.FromArgb(0xFF, 0xC9, 0x3D));
                var strip = new RectangleF(s * .05f, s * .42f, s * .90f, s * .40f);
                using var clip = RoundedRect(strip, s * .035f);
                g.SetClip(clip);
                DrawImageCover(g, image, strip);
                using var shade = new LinearGradientBrush(strip,
                    Color.FromArgb(0, 255, 255, 255), Color.FromArgb(60, 0, 0, 0), 90f);
                g.FillRectangle(shade, strip);
                g.ResetClip();
                break;
            }
        }
        return bmp;
    }

    private static void DrawImageCover(Graphics g, Bitmap image, RectangleF dest)
    {
        float scale = Math.Max(dest.Width / image.Width, dest.Height / image.Height);
        float w = image.Width * scale, h = image.Height * scale;
        g.DrawImage(image, dest.Left + (dest.Width - w) / 2f, dest.Top + (dest.Height - h) / 2f, w, h);
    }

    /// <summary>App icon: yellow folder + cyan star (magic wand sparkle).</summary>
    public static Icon CreateAppIcon()
    {
        using var bmp = RenderDefaultFolder(64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var star = new PointF[8];
            float cx = 48, cy = 16, r1 = 13, r2 = 4.5f;
            for (int i = 0; i < 8; i++)
            {
                double ang = Math.PI / 4 * i - Math.PI / 2;
                float r = i % 2 == 0 ? r1 : r2;
                star[i] = new PointF(cx + (float)(r * Math.Cos(ang)), cy + (float)(r * Math.Sin(ang)));
            }
            using var brush = new SolidBrush(Color.FromArgb(0x00, 0xE5, 0xEE));
            g.FillPolygon(brush, star);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}
