using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace YawStar.FolderMagician;

/// <summary>
/// The dark skin from the screenshots (the AutoIt build used a USkin .msstyles file;
/// here it is plain owner-drawn WinForms, so no Default.dll is needed).
/// </summary>
internal static class Theme
{
    public static bool IsLight { get; set; }
    public static Color Background => IsLight ? Color.FromArgb(0xF3,0xF3,0xF3) : Color.FromArgb(0x20, 0x20, 0x20);
    public static Color Panel => IsLight ? Color.White : Color.FromArgb(0x26, 0x26, 0x26);
    public static Color Border => IsLight ? Color.FromArgb(0xC8,0xC8,0xC8) : Color.FromArgb(0x45, 0x45, 0x45);
    public static Color Text => IsLight ? Color.FromArgb(0x1A,0x1A,0x1A) : Color.White;
    public static Color MutedText => IsLight ? Color.FromArgb(0x55,0x55,0x55) : Color.FromArgb(0xC8, 0xC8, 0xC8);
    public static Color InputBack => IsLight ? Color.White : Color.FromArgb(0x2B, 0x2B, 0x2B);
    public static readonly Color Accent = Color.FromArgb(0x00, 0xE5, 0xEE); // title cyan

    public static Font UiFont(float size = 9.75f, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style);

    /// <summary>Embedded PyidaungSu (Burmese text), else installed Pyidaungsu / Segoe UI.</summary>
    public static Font InputFont(float size = 10.5f)
    {
        if (AppAssets.PyidaungSu is { } family)
        {
            try { return new Font(family, size); }
            catch { /* fall through */ }
        }
        foreach (string name in new[] { "Pyidaungsu", "Myanmar Text", "Segoe UI" })
        {
            try
            {
                var f = new Font(name, size);
                if (f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return f;
                f.Dispose();
            }
            catch { /* try next */ }
        }
        return new Font(FontFamily.GenericSansSerif, size);
    }

    public static TextBox MakeTextBox(int x, int y, int w, int h = 23)
    {
        var box = new TextBox
        {
            AutoSize = false,
            Location = new Point(x, y),
            Size = new Size(w, h),
            Font = InputFont(),
        };
        // GUIDarkMode 'Edit' colours (CFD theme is applied in DarkMode)
        box.BackColor = Theme.InputBack;
        box.ForeColor = Theme.Text;
        box.BorderStyle = BorderStyle.FixedSingle;
        return box;
    }

    public static Label MakeLabel(string text, int x, int y, int w, int h = 20) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(w, h),
        ForeColor = Text,
        Font = UiFont(9f),
        BackColor = Color.Transparent,
    };
}

/// <summary>"YawStar Folder Magician" — black fill, cyan outline, like the title picture.</summary>
internal sealed class TitleLabel : Control
{
    public TitleLabel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    private static FontFamily TitleFontFamily()
    {
        if (AppAssets.TitleFont is { } titan) return titan;
        foreach (string name in new[] { "Arial Black", "Comic Sans MS", "Segoe UI" })
        {
            try { return new FontFamily(name); }
            catch { /* try next */ }
        }
        return FontFamily.GenericSansSerif;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        // Solid backdrop matching the skin, so transparency doesn't
        // leave artifacts over the USkin-painted window
        using (var bg = new SolidBrush(Theme.Background))
            g.FillRectangle(bg, ClientRectangle);

        // Title drawn with GDI+ only (no Img_App_Title.png):
        // black fill, cyan outline, heavy rounded-ish font
        using var path = new GraphicsPath();
        var family = TitleFontFamily();
        float emSize = Height * 0.82f;
        path.AddString(AppInfo.AppName, family,
            (int)FontStyle.Bold, emSize,
            new PointF(3, 1), StringFormat.GenericDefault);

        // Scale to fit the width exactly, like the 490x45 title picture
        var bounds = path.GetBounds();
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            float sx = (Width - 6f) / bounds.Width;
            float sy = (Height - 8f) / bounds.Height;
            using var m = new Matrix(sx, 0, 0, sy,
                3f - bounds.X * sx, 4f - bounds.Y * sy);
            path.Transform(m);
        }

        using var pen = new Pen(Theme.Accent, 3.2f) { LineJoin = LineJoin.Round };
        g.DrawPath(pen, path);
        g.FillPath(Brushes.Black, path);
    }
}

/// <summary>GroupBox with the screenshot's thin dark border and light caption.</summary>
internal sealed class DarkGroupBox : GroupBox
{
    public DarkGroupBox()
    {
        ForeColor = Theme.MutedText;
        Font = Theme.UiFont(9.5f);
        BackColor = Color.Transparent;
    }

    private static FontFamily TitleFontFamily()
    {
        if (AppAssets.TitleFont is { } titan) return titan;
        foreach (string name in new[] { "Arial Black", "Comic Sans MS", "Segoe UI" })
        {
            try { return new FontFamily(name); }
            catch { /* try next */ }
        }
        return FontFamily.GenericSansSerif;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 7, Width - 1, Height - 8);
        using var pen = new Pen(Theme.Border);
        g.DrawRectangle(pen, rect);

        if (Text.Length > 0)
        {
            var size = g.MeasureString(Text, Font);
            using var bg = new SolidBrush(Theme.Background);
            g.FillRectangle(bg, 8, 0, size.Width + 4, size.Height);
            using var brush = new SolidBrush(ForeColor);
            g.DrawString(Text, Font, brush, 10, 0);
        }
    }
}

/// <summary>Dark gradient button with hover/pressed/selected states.</summary>
internal class DarkButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected { get; set; }
    private bool _hover, _down;

    public DarkButton()
    {
        // Owner-drawn dark button. The GUIDarkMode "Explorer" theme darkens
        // native AutoIt buttons, but WinForms standard buttons stay white
        // (Patch-10 screenshot), and USkin does not paint them either, so
        // the button face is drawn here like the ConcaveD skin.
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Theme.Panel;
        ForeColor = Theme.Text;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Font = Theme.UiFont(9.75f);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

        Color top = Theme.IsLight ? (_hover ? Color.White : Color.FromArgb(0xF5,0xF5,0xF5))
                  : _down ? Color.FromArgb(0x1E, 0x1E, 0x1E)
                  : _hover ? Color.FromArgb(0x4A, 0x4A, 0x4A)
                  : Color.FromArgb(0x3A, 0x3A, 0x3A);
        Color bottom = Theme.IsLight ? Color.FromArgb(0xE4,0xE4,0xE4)
                     : _down ? Color.FromArgb(0x2A, 0x2A, 0x2A)
                     : _hover ? Color.FromArgb(0x34, 0x34, 0x34)
                     : Color.FromArgb(0x26, 0x26, 0x26);

        using var path = IconFactory.RoundedRect(rect, 3f);
        using (var brush = new LinearGradientBrush(rect, top, bottom, 90f))
            g.FillPath(brush, path);
        using (var pen = new Pen(Selected ? Theme.Accent : Color.FromArgb(0x66, 0x66, 0x66),
                                 Selected ? 1.6f : 1f))
            g.DrawPath(pen, path);

        PaintContent(g);
    }

    protected virtual void PaintContent(Graphics g)
    {
        if (Text.Length == 0) return;
        var fmt = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };
        using var brush = new SolidBrush(Enabled ? ForeColor : Color.Gray);
        g.DrawString(Text, Font, brush, ClientRectangle, fmt);
    }
}

/// <summary>Left-hand mode buttons (Custom / Color / Design / Personal) with drawn glyphs.</summary>
internal sealed class ModeButton : DarkButton
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Mode { get; set; } // 0 Custom, 1 Color, 2 Design, 3 Personal

    protected override void PaintContent(Graphics g)
    {
        // Original mode icon via Button.Image (32x32, as GUICtrlSetImage
        // with $BS_ICON). When USkin is active the standard button paint
        // draws the Image itself; this path is the fallback theme.
        if (Image != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Image, (Width - 32) / 2f, (Height - 32) / 2f, 32, 32);
            return;
        }

        float cx = Width / 2f, cy = Height / 2f;
        switch (Mode)
        {
            case 0: // sliders
            {
                using var line = new Pen(Color.FromArgb(0x4C, 0xB8, 0xE6), 2.5f);
                using var knob = new SolidBrush(Color.FromArgb(0x2E, 0xA8, 0xE6));
                float[] ys = { cy - 11, cy, cy + 11 };
                float[] xs = { cx + 6, cx - 8, cx + 2 };
                for (int i = 0; i < 3; i++)
                {
                    g.DrawLine(line, cx - 16, ys[i], cx + 16, ys[i]);
                    g.FillEllipse(knob, xs[i] - 4.5f, ys[i] - 4.5f, 9, 9);
                }
                break;
            }
            case 1: // colour folder
                IconFactory.DrawFolder(g,
                    new RectangleF(cx - 17, cy - 13, 34, 27),
                    Color.FromArgb(0xFF, 0xB0, 0x3D), Color.FromArgb(0xF5, 0x7E, 0x1B));
                break;
            case 2: // design document
            {
                var doc = new RectangleF(cx - 13, cy - 15, 26, 30);
                using var path = IconFactory.RoundedRect(doc, 3f);
                using var brush = new LinearGradientBrush(doc,
                    Color.FromArgb(0xC0, 0x39, 0xE8), Color.FromArgb(0x6E, 0x00, 0x9E), 90f);
                g.FillPath(brush, path);
                using var line = new Pen(Color.White, 2f);
                for (int i = 0; i < 3; i++)
                    g.DrawLine(line, cx - 8, cy - 6 + i * 7, cx + 8, cy - 6 + i * 7);
                break;
            }
            default: // personal sparkles
            {
                IconFactory.DrawFolder(g,
                    new RectangleF(cx - 16, cy - 8, 32, 24),
                    Color.FromArgb(0x7F, 0xC4, 0xEC), Color.FromArgb(0x2E, 0xA8, 0xE6));
                using var brush = new SolidBrush(Color.FromArgb(0xC0, 0x39, 0xE8));
                DrawSparkle(g, brush, cx + 11, cy - 11, 9);
                DrawSparkle(g, brush, cx - 13, cy - 13, 6);
                break;
            }
        }
    }

    private static void DrawSparkle(Graphics g, Brush brush, float cx, float cy, float r)
    {
        var pts = new PointF[8];
        for (int i = 0; i < 8; i++)
        {
            double ang = Math.PI / 4 * i - Math.PI / 2;
            float rad = i % 2 == 0 ? r : r * 0.32f;
            pts[i] = new PointF(cx + (float)(rad * Math.Cos(ang)), cy + (float)(rad * Math.Sin(ang)));
        }
        g.FillPolygon(brush, pts);
    }
}

/// <summary>Round blue "i" About button (hover brightens, like _Info_Hover/_Info_Leave).</summary>
internal sealed class InfoButton : Control
{
    private bool _hover;
    public InfoButton()
    {
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    private static FontFamily TitleFontFamily()
    {
        if (AppAssets.TitleFont is { } titan) return titan;
        foreach (string name in new[] { "Arial Black", "Comic Sans MS", "Segoe UI" })
        {
            try { return new FontFamily(name); }
            catch { /* try next */ }
        }
        return FontFamily.GenericSansSerif;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Original Info_Leave / Info_Hover pictures (__B64_Pic_Info_*)
        Bitmap? pic = _hover ? AppAssets.InfoHover : AppAssets.InfoLeave;
        if (pic != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(pic, ClientRectangle);
            return;
        }

        var rect = new RectangleF(1, 1, Width - 2, Height - 2);
        using (var brush = new LinearGradientBrush(rect,
                   _hover ? Color.FromArgb(0x4C, 0xC8, 0xFF) : Color.FromArgb(0x1B, 0x6E, 0xB8),
                   Color.FromArgb(0x0D, 0x3A, 0x66), 90f))
            g.FillEllipse(brush, rect);
        using var pen = new Pen(Color.FromArgb(0x7F, 0xD4, 0xFF));
        g.DrawEllipse(pen, rect);
        using var font = new Font("Segoe UI", Height * 0.62f, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);
        var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("i", font, Brushes.White, ClientRectangle, fmt);
    }
}

/// <summary>PictureBox that scales with HighQualityBicubic (the default
/// Zoom scaling is bilinear and makes icon previews look blurry).</summary>
internal sealed class HiQualityPictureBox : PictureBox
{
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Image == null || SizeMode != PictureBoxSizeMode.Zoom)
        {
            base.OnPaint(e);
            return;
        }
        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        float scale = Math.Min((float)ClientSize.Width / Image.Width,
                               (float)ClientSize.Height / Image.Height);
        float w = Image.Width * scale, h = Image.Height * scale;
        g.DrawImage(Image, (ClientSize.Width - w) / 2f, (ClientSize.Height - h) / 2f, w, h);
    }
}

/// <summary>
/// Loading spinner drawn in code (replaces the 1280x720 Loading.gif):
/// a rotating segmented ring in the GIF's cyan/yellow colours, transparent
/// background, crisp at any size, and zero exe size. _GUI_Busy/_GUI_Ready
/// show and hide it.
/// </summary>
internal sealed class LoadingSpinner : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
    private float _angle;

    public LoadingSpinner()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        _timer.Tick += (_, _) =>
        {
            _angle = (_angle + 12f) % 360f;
            Invalidate();
        };
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) _timer.Start();
        else _timer.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }

    private static FontFamily TitleFontFamily()
    {
        if (AppAssets.TitleFont is { } titan) return titan;
        foreach (string name in new[] { "Arial Black", "Comic Sans MS", "Segoe UI" })
        {
            try { return new FontFamily(name); }
            catch { /* try next */ }
        }
        return FontFamily.GenericSansSerif;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float d = Math.Min(Width, Height) - 10f;
        var rect = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);
        float thickness = Math.Max(5f, d * 0.11f);

        // Faint full ring underneath
        using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), thickness))
            g.DrawEllipse(pen, rect);

        // Rotating arc segments, cyan -> yellow -> orange like the GIF
        Color[] colors =
        {
            Color.FromArgb(0x00, 0xE5, 0xEE), // cyan
            Color.FromArgb(0x7F, 0xE8, 0x8A), // green
            Color.FromArgb(0xFF, 0xD9, 0x3D), // yellow
            Color.FromArgb(0xFF, 0x8A, 0x3D), // orange
        };
        for (int i = 0; i < colors.Length; i++)
        {
            using var pen = new Pen(colors[i], thickness)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };
            g.DrawArc(pen, rect, _angle + i * 90f, 62f);
        }
    }
}

/// <summary>Base form: dark background, Segoe UI, app icon.</summary>
internal class DarkForm : Form
{
    public DarkForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.UiFont();
        try { Icon = AppIcons.Main; } catch { /* default icon */ }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // _GUISetDarkTheme($frm) + _GUICtrlAllSetDarkTheme($frm)
        if (!Theme.IsLight) DarkMode.Apply(this);
    }
}
