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
    public static Color Background => IsLight ? Color.FromArgb(0xEE,0xF1,0xF5) : Color.FromArgb(0x20, 0x20, 0x20);
    public static Color Panel => IsLight ? Color.White : Color.FromArgb(0x26, 0x26, 0x26);
    public static Color Border => IsLight ? Color.FromArgb(0xD5,0xDA,0xE1) : Color.FromArgb(0x3A, 0x3A, 0x3A);
    public static Color Text => IsLight ? Color.FromArgb(0x1A,0x1A,0x1A) : Color.White;
    public static Color MutedText => IsLight ? Color.FromArgb(0x52,0x5B,0x69) : Color.FromArgb(0xC8, 0xC8, 0xC8);
    public static Color InputBack => IsLight ? Color.White : Color.FromArgb(0x2B, 0x2B, 0x2B);
    public static readonly Color Accent = Color.FromArgb(0x00, 0xE5, 0xEE); // title cyan
    /// <summary>Accent for borders/focus: bright cyan on dark, a deeper teal on light (cyan on white is unreadable).</summary>
    public static Color AccentStrong => IsLight ? Color.FromArgb(0x00, 0x8C, 0x96) : Accent;
    public static readonly Color Danger = Color.FromArgb(0xE5, 0x48, 0x48);

    /// <summary>Linear blend: t = 0 gives a, t = 1 gives b.</summary>
    public static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t),
        (int)(a.B + (b.B - a.B) * t));

    /// <summary>True if the text has Myanmar-script characters (needs the PyidaungSu font).</summary>
    public static bool HasMyanmar(string? s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s)
            if (c >= '\u1000' && c <= '\u109F') return true;
        return false;
    }

    /// <summary>Colour behind a control: first opaque ancestor background (GroupBox / transparent panels are skipped).</summary>
    public static Color SurroundOf(Control c)
    {
        for (Control? p = c.Parent; p != null; p = p.Parent)
        {
            if (p is DarkGroupBox { Card: true }) return Theme.Panel;
            if (p.BackColor.A == 255) return p.BackColor;
        }
        return Background;
    }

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

    public static HintTextBox MakeTextBox(int x, int y, int w, int h = 23)
    {
        var box = new HintTextBox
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

/// <summary>
/// TextBox that shows a readable grey hint while empty and unfocused (the
/// system PlaceholderText colour is almost invisible on the dark theme).
/// </summary>
internal sealed class HintTextBox : TextBox
{
    private string _hint = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Hint
    {
        get => _hint;
        set { _hint = value ?? ""; Invalidate(); }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F && _hint.Length > 0 && Text.Length == 0 && !Focused) // WM_PAINT
        {
            using var g = CreateGraphics();
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using var brush = new SolidBrush(Theme.Blend(Theme.InputBack, Theme.MutedText, 0.62f));
            using var fmt = new StringFormat(StringFormatFlags.NoWrap)
            { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString(_hint, Font, brush, new RectangleF(2, 0, ClientSize.Width - 3, ClientSize.Height), fmt);
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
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

    /// <summary>Filled card with the caption inside (used by the light theme).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Card { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        if (Card)
        {
            using var shape = IconFactory.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 6f);
            using (var fill = new SolidBrush(Theme.Panel))
                g.FillPath(fill, shape);
            using (var edge = new Pen(Theme.Border))
                g.DrawPath(edge, shape);
            if (Text.Length > 0)
            {
                using var ink = new SolidBrush(ForeColor);
                g.DrawString(Text.Trim(), Font, ink, 8, 4);
            }
            return;
        }
        var rect = new RectangleF(0.5f, 7.5f, Width - 1f, Height - 8f);
        using (var path = IconFactory.RoundedRect(rect, 4f))
        using (var pen = new Pen(Theme.Border))
            g.DrawPath(pen, path);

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

/// <summary>
/// Dark gradient button with hover / pressed / selected / disabled states,
/// a keyboard focus ring and an optional Primary (accent) style.
/// </summary>
internal class DarkButton : Button
{
    private bool _hover, _down, _selected, _primary;
    private Font? _myanmarFont;
    private float _myanmarSize;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set { if (_selected == value) return; _selected = value; Invalidate(); }
    }

    /// <summary>Main action of a window (Apply, OK): drawn with the accent colour.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary
    {
        get => _primary;
        set { if (_primary == value) return; _primary = value; Invalidate(); }
    }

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
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) { _hover = false; _down = false; }
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // Wipe the whole face first. Without this the anti-aliased corner
        // pixels of earlier states (cyan hover / selected borders) pile up
        // outside the rounded shape and show as cyan specks in the corners.
        g.Clear(Theme.SurroundOf(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        bool on = Enabled;
        bool hot = on && _hover;
        bool pressed = on && _down;
        bool light = Theme.IsLight;

        Color top, bottom, border;
        float borderWidth = 1f;
        if (!on)
        {
            // Clearly "off": flat, low contrast, no accent
            top = light ? Color.FromArgb(0xF4, 0xF5, 0xF7) : Color.FromArgb(0x2D, 0x2D, 0x2D);
            bottom = light ? Color.FromArgb(0xF4, 0xF5, 0xF7) : Color.FromArgb(0x27, 0x27, 0x27);
            border = light ? Color.FromArgb(0xE1, 0xE4, 0xE9) : Color.FromArgb(0x3A, 0x3A, 0x3A);
        }
        else if (_primary)
        {
            top = pressed ? Color.FromArgb(0x0F, 0x6F, 0x78)
                : hot ? Color.FromArgb(0x1F, 0xB6, 0xC1)
                : Color.FromArgb(0x17, 0xA0, 0xAA);
            bottom = pressed ? Color.FromArgb(0x0A, 0x4E, 0x55)
                   : hot ? Color.FromArgb(0x0F, 0x8F, 0x99)
                   : Color.FromArgb(0x0C, 0x7F, 0x89);
            border = Theme.AccentStrong;
            borderWidth = 1.2f;
        }
        else
        {
            top = light ? (pressed ? Color.FromArgb(0xE3, 0xF1, 0xF3) : hot ? Color.FromArgb(0xF0, 0xFA, 0xFB) : Color.White)
                : pressed ? Color.FromArgb(0x1E, 0x1E, 0x1E)
                : hot ? Color.FromArgb(0x4A, 0x4A, 0x4A)
                : Color.FromArgb(0x3A, 0x3A, 0x3A);
            bottom = light ? (pressed ? Color.FromArgb(0xE3, 0xF1, 0xF3) : hot ? Color.FromArgb(0xF0, 0xFA, 0xFB) : Color.White)
                   : pressed ? Color.FromArgb(0x2A, 0x2A, 0x2A)
                   : hot ? Color.FromArgb(0x34, 0x34, 0x34)
                   : Color.FromArgb(0x26, 0x26, 0x26);
            border = light ? Color.FromArgb(0xC9, 0xCF, 0xD8) : Color.FromArgb(0x52, 0x52, 0x52);
            if (hot) border = Theme.Blend(border, Theme.AccentStrong, 0.45f);
        }

        if (on && _selected)
        {
            // Selected mode button: faint accent wash + accent outline
            top = Theme.Blend(top, Theme.AccentStrong, 0.16f);
            bottom = Theme.Blend(bottom, Theme.AccentStrong, 0.16f);
            border = Theme.AccentStrong;
            borderWidth = 1.6f;
        }

        // 1px line centred on the pixel grid; thicker borders are inset so they are not clipped
        float inset = Math.Max(0f, borderWidth / 2f - 0.5f);
        var rect = new RectangleF(0.5f + inset, 0.5f + inset, Width - 1f - 2f * inset, Height - 1f - 2f * inset);
        using var path = IconFactory.RoundedRect(rect, 3f);
        using (var brush = new LinearGradientBrush(rect, top, bottom, 90f))
            g.FillPath(brush, path);
        using (var pen = new Pen(border, borderWidth))
            g.DrawPath(pen, path);

        // Keyboard focus ring (only after Tab / arrow keys, not after a mouse click)
        if (on && Focused && ShowFocusCues)
        {
            var inner = RectangleF.Inflate(rect, -2.5f, -2.5f);
            using var ring = IconFactory.RoundedRect(inner, 2f);
            using var ringPen = new Pen(Color.FromArgb(190, _primary ? Color.White : Theme.AccentStrong), 1f)
            { DashStyle = DashStyle.Dot };
            g.DrawPath(ringPen, ring);
        }

        if (pressed) g.TranslateTransform(0f, 1f); // tiny "pushed" feel
        PaintContent(g);
        if (pressed) g.ResetTransform();
    }

    /// <summary>Burmese text needs PyidaungSu; everything else uses the button font.</summary>
    private Font TextFont()
    {
        if (!Theme.HasMyanmar(Text)) return Font;
        if (_myanmarFont == null || Math.Abs(_myanmarSize - Font.SizeInPoints) > 0.01f)
        {
            _myanmarFont?.Dispose();
            _myanmarFont = Theme.InputFont(Font.SizeInPoints);
            _myanmarSize = Font.SizeInPoints;
        }
        return _myanmarFont;
    }

    /// <summary>Where the caption is drawn (subclasses can reserve space).</summary>
    protected virtual RectangleF TextArea => new(2, 0, Width - 4, Height);

    protected virtual void PaintContent(Graphics g)
    {
        if (Text.Length == 0) return;
        using var fmt = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter, // never clip mid-letter
            HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None,
        };
        Color color = !Enabled
            ? (Theme.IsLight ? Color.FromArgb(0xA6, 0xA6, 0xA6) : Color.FromArgb(0x6E, 0x6E, 0x6E))
            : _primary ? Color.White : ForeColor;
        using var brush = new SolidBrush(color);
        g.DrawString(Text, TextFont(), brush, TextArea, fmt);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _myanmarFont?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Pill-shaped (capsule) button group: several actions share one fully
/// rounded body, separated by thin dividers ("+ Add | Clear all").
/// Per-segment hover / pressed / disabled states, tooltips, Tab focus,
/// Left / Right to move, Space / Enter to click. Right-click or the Down
/// key raises SegmentContext (used for the extra "Add" options menu).
/// </summary>
internal sealed class CapsuleBar : Control
{
    private readonly string[] _texts;
    private readonly string[] _tips;
    private readonly float[] _weights;
    private readonly bool[] _enabled;
    /// <summary>Corner radius of the capsule (lower = squarer; Height / 2 = full pill).</summary>
    private const float CornerRadius = 6f;

    private readonly ToolTip _tip = new();
    private int _hot = -1, _down = -1, _focus;
    private Font? _myanmar;

    public event Action<int>? SegmentClick;
    public event Action<int>? SegmentContext;

    /// <summary>Segment that gets a "+" icon before its caption (-1 = none).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int PlusIconSegment { get; set; } = -1;

    /// <summary>Segment that gets a cleaning-brush icon (-1 = none).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int BrushIconSegment { get; set; } = -1;

    /// <summary>Draws a 24x24 lucide icon (stroke 2, round) at (x, y), scaled to size.</summary>
    private static void DrawIcon(Graphics g, bool brush, Color color, float x, float y, float size)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 24f, size / 24f);
        using var pen = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (!brush) // lucide "plus"
        {
            g.DrawLine(pen, 5f, 12f, 19f, 12f);
            g.DrawLine(pen, 12f, 5f, 12f, 19f);
        }
        else // lucide "brush-cleaning"
        {
            g.DrawLine(pen, 16f, 22f, 15f, 18f);
            g.DrawLine(pen, 8f, 22f, 9f, 18f);

            using var handle = new GraphicsPath();
            handle.AddArc(18f, 12f, 2f, 2f, 90f, -90f);
            handle.AddArc(16f, 10f, 4f, 4f, 0f, -90f);
            handle.AddArc(14f, 8f, 2f, 2f, 90f, 90f);
            handle.AddArc(10f, 2f, 4f, 4f, 0f, -180f);
            handle.AddArc(8f, 8f, 2f, 2f, 0f, 90f);
            handle.AddArc(4f, 10f, 4f, 4f, 270f, -90f);
            handle.AddArc(4f, 12f, 2f, 2f, 180f, -90f);
            g.DrawPath(pen, handle);

            using var head = new GraphicsPath();
            head.AddLine(19f, 14f, 5f, 14f);
            head.AddArc(3f, 20f, 2f, 2f, 193.5f, -103.5f);
            head.AddArc(19f, 20f, 2f, 2f, 90f, -103.5f);
            head.CloseFigure();
            g.DrawPath(pen, head);
        }
        g.Restore(state);
    }

    public CapsuleBar(string[] texts, float[] weights, string[] tips)
    {
        _texts = texts;
        _weights = weights;
        _tips = tips;
        _enabled = new bool[texts.Length];
        Array.Fill(_enabled, true);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Font = Theme.UiFont(9f);
        Size = new Size(144, 22);
    }

    public void SetEnabled(int index, bool on)
    {
        if (_enabled[index] == on) return;
        _enabled[index] = on;
        if (!on && _hot == index) _hot = -1;
        Invalidate();
    }

    private float Total
    {
        get { float t = 0; foreach (float w in _weights) t += w; return t; }
    }

    private RectangleF Segment(int i)
    {
        float before = 0;
        for (int k = 0; k < i; k++) before += _weights[k];
        float x0 = Width * before / Total;
        float x1 = Width * (before + _weights[i]) / Total;
        return new RectangleF(x0, 0, x1 - x0, Height);
    }

    private int SegmentAt(int x)
    {
        for (int i = 0; i < _texts.Length; i++)
        {
            var r = Segment(i);
            if (x >= r.Left && x < r.Right) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------- input
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int seg = SegmentAt(e.X);
        if (seg >= 0 && !_enabled[seg]) seg = -1;
        if (seg == _hot) return;
        _hot = seg;
        Cursor = seg >= 0 ? Cursors.Hand : Cursors.Default;
        _tip.SetToolTip(this, seg >= 0 ? _tips[seg] : "");
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hot = -1;
        _down = -1;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        int seg = SegmentAt(e.X);
        if (seg < 0 || !_enabled[seg]) return;
        _focus = seg;
        if (e.Button == MouseButtons.Left) { _down = seg; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int pressed = _down;
        _down = -1;
        Invalidate();
        int seg = SegmentAt(e.X);
        if (seg < 0 || !_enabled[seg]) return;
        if (e.Button == MouseButtons.Left && pressed == seg) SegmentClick?.Invoke(seg);
        else if (e.Button == MouseButtons.Right) SegmentContext?.Invoke(seg);
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Left: MoveFocus(-1); e.Handled = true; break;
            case Keys.Right: MoveFocus(1); e.Handled = true; break;
            case Keys.Down:
                if (_enabled[_focus]) SegmentContext?.Invoke(_focus);
                e.Handled = true;
                break;
            case Keys.Space:
            case Keys.Enter:
                if (_enabled[_focus]) SegmentClick?.Invoke(_focus);
                e.Handled = true;
                e.SuppressKeyPress = true;
                break;
        }
    }

    private void MoveFocus(int step)
    {
        for (int i = _focus + step; i >= 0 && i < _texts.Length; i += step)
            if (_enabled[i]) { _focus = i; Invalidate(); return; }
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    // ------------------------------------------------------------- paint
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Panel); // sits on the Folders card
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        bool light = Theme.IsLight;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var pill = IconFactory.RoundedRect(rect, CornerRadius);

        Color top = light ? Color.FromArgb(0xF5, 0xF5, 0xF5) : Color.FromArgb(0x3A, 0x3A, 0x3A);
        Color bottom = light ? Color.FromArgb(0xE4, 0xE4, 0xE4) : Color.FromArgb(0x26, 0x26, 0x26);
        Color border = light ? Color.FromArgb(0xB9, 0xC1, 0xCC) : Color.FromArgb(0x66, 0x66, 0x66);

        using (var brush = new LinearGradientBrush(rect, top, bottom, 90f))
            g.FillPath(brush, pill);

        // per-segment hover / pressed wash, clipped to the capsule
        var state = g.Save();
        g.SetClip(pill, CombineMode.Intersect);
        for (int i = 0; i < _texts.Length; i++)
        {
            if (!_enabled[i]) continue;
            int alpha = _down == i ? 80 : _hot == i ? 48 : 0;
            if (alpha == 0) continue;
            using var wash = new SolidBrush(Color.FromArgb(alpha, Theme.AccentStrong));
            g.FillRectangle(wash, Segment(i));
        }
        g.Restore(state);

        using (var pen = new Pen(border, 1f))
            g.DrawPath(pen, pill);

        // dividers: full height, same colour as the outline (split-button look)
        using (var divider = new Pen(border, 1f))
            for (int i = 1; i < _texts.Length; i++)
            {
                float x = (float)Math.Floor(Segment(i).Left) + 0.5f; // crisp 1px
                g.DrawLine(divider, x, 0.5f, x, Height - 0.5f);
            }

        // accent outline around the hovered segment only
        if (_hot >= 0 && _enabled[_hot])
        {
            var hotState = g.Save();
            var seg = Segment(_hot);
            g.SetClip(new RectangleF(seg.Left, 0, seg.Width + 1f, Height), CombineMode.Intersect);
            using var hotPen = new Pen(Theme.AccentStrong, 1f);
            g.DrawPath(hotPen, pill);
            foreach (float x in new[] { seg.Left, seg.Right })
                if (x > 1f && x < Width - 1f)
                    g.DrawLine(hotPen, (float)Math.Floor(x) + 0.5f, 0.5f, (float)Math.Floor(x) + 0.5f, Height - 0.5f);
            g.Restore(hotState);
        }

        // captions
        using var fmt = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
        };
        for (int i = 0; i < _texts.Length; i++)
        {
            Color c = _enabled[i]
                ? Theme.Text
                : (light ? Color.FromArgb(0xA6, 0xA6, 0xA6) : Color.FromArgb(0x6E, 0x6E, 0x6E));
            using var tb = new SolidBrush(c);
            var area = Segment(i);
            area.Inflate(-4f, 0f);
            if (_down == i) area.Offset(0f, 1f);
            Font font = FontFor(_texts[i]);
            if (i == PlusIconSegment || i == BrushIconSegment)
            {
                float size = Height * 0.64f, gap = Height * 0.12f;
                float textW = Math.Min(g.MeasureString(_texts[i], font, int.MaxValue, fmt).Width,
                    Math.Max(0f, area.Width - size - gap));
                float x = area.Left + (area.Width - size - gap - textW) / 2f;
                float y = area.Top + (area.Height - size) / 2f;
                DrawIcon(g, i == BrushIconSegment, c, x, y, size);
                area = new RectangleF(x + size + gap, area.Top, textW + 1f, area.Height);
            }
            g.DrawString(_texts[i], font, tb, area, fmt);
        }

        // keyboard focus ring around the active segment
        if (Focused && ShowFocusCues && _enabled[_focus])
        {
            var seg = Segment(_focus);
            seg.Inflate(-3f, -3f);
            using var ring = IconFactory.RoundedRect(seg, CornerRadius - 2f);
            using var ringPen = new Pen(Color.FromArgb(190, Theme.AccentStrong), 1f) { DashStyle = DashStyle.Dot };
            g.DrawPath(ringPen, ring);
        }
    }

    private Font FontFor(string text)
    {
        if (!Theme.HasMyanmar(text)) return Font;
        return _myanmar ??= Theme.InputFont(Font.SizeInPoints);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _tip.Dispose(); _myanmar?.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>Left-hand mode buttons (Custom / Color / Design / Personal) with drawn glyphs.</summary>
internal sealed class ModeButton : DarkButton
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Mode { get; set; } // 0 Custom, 1 Color, 2 Design, 3 Personal

    /// <summary>Short name drawn under the icon.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Caption { get; set; } = "";

    private Font? _captionFont;

    protected override void Dispose(bool disposing)
    {
        if (disposing) _captionFont?.Dispose();
        base.Dispose(disposing);
    }

    protected override void PaintContent(Graphics g)
    {
        // Original mode icon via Button.Image (32x32, as GUICtrlSetImage
        // with $BS_ICON). When USkin is active the standard button paint
        // draws the Image itself; this path is the fallback theme.
        if (Image != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // Icon on top, caption below (sizes follow the DPI-scaled button)
            float s = Height * 0.54f;
            g.DrawImage(Image, (Width - s) / 2f, Height * 0.07f, s, s);
            _captionFont ??= Theme.UiFont(8f);
            using var fmt = new StringFormat(StringFormatFlags.NoWrap)
            { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var brush = new SolidBrush(Selected ? Theme.Text : Theme.MutedText);
            g.DrawString(Caption, _captionFont, brush, new RectangleF(0, Height * 0.62f, Width, Height * 0.36f), fmt);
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

/// <summary>
/// Selectable icon tile (Color / Design / Personal grids): hover wash,
/// accent ring + tint when selected, keyboard focusable (Tab, arrows,
/// Space / Enter). Replaces the old PictureBox + system black border,
/// which was almost invisible on the dark background.
/// </summary>
internal sealed class IconTile : Control
{
    private bool _hover, _selected;
    private Bitmap? _image;

    public IconTile()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Size = new Size(34, 34);
        AccessibleRole = AccessibleRole.PushButton;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Bitmap? Image
    {
        get => _image;
        set { _image = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set { if (_selected == value) return; _selected = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            OnClick(EventArgs.Empty);
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.SurroundOf(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var r = new RectangleF(1f, 1f, Width - 3f, Height - 3f);
        if (_selected || _hover)
        {
            using var path = IconFactory.RoundedRect(r, 5f);
            using var fill = new SolidBrush(_selected
                ? Color.FromArgb(46, Theme.AccentStrong)
                : Color.FromArgb(34, Theme.IsLight ? Color.Black : Color.White));
            g.FillPath(fill, path);
            if (_selected)
            {
                using var pen = new Pen(Theme.AccentStrong, 1.6f);
                g.DrawPath(pen, path);
            }
        }

        if (Focused && ShowFocusCues)
        {
            using var ring = IconFactory.RoundedRect(RectangleF.Inflate(r, -2f, -2f), 3f);
            using var ringPen = new Pen(Color.FromArgb(200, Theme.AccentStrong), 1f) { DashStyle = DashStyle.Dot };
            g.DrawPath(ringPen, ring);
        }

        if (_image != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = Math.Min((Width - 4f) / _image.Width, (Height - 4f) / _image.Height);
            float w = _image.Width * scale, h = _image.Height * scale;
            g.DrawImage(_image, (Width - w) / 2f, (Height - h) / 2f, w, h);
        }
    }
}

/// <summary>
/// The "Folders" card at the top of the main window: rounded border, plus
/// two feedback states the old plain Panel could not show — a dashed accent
/// outline while a folder is dragged over the window (DropHint) and a short
/// red flash when Apply / Restore is pressed with no folder (Flash).
/// </summary>
internal sealed class FolderPanel : Panel
{
    private bool _drop, _error;
    private readonly System.Windows.Forms.Timer _flashTimer = new() { Interval = 700 };

    public FolderPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Panel;
        _flashTimer.Tick += (_, _) => { _flashTimer.Stop(); _error = false; Invalidate(); };
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DropHint
    {
        get => _drop;
        set { if (_drop == value) return; _drop = value; if (List != null) List.DropHint = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public FolderListView? List { get; set; }

    public void Flash()
    {
        _error = true;
        Invalidate();
        _flashTimer.Stop();
        _flashTimer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Background); // corners
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = IconFactory.RoundedRect(r, 6f);
        using (var fill = new SolidBrush(Theme.Panel))
            g.FillPath(fill, path);

        Color c = _error ? Theme.Danger : _drop ? Theme.AccentStrong : Theme.Border;
        using var pen = new Pen(c, _error || _drop ? 1.8f : 1f);
        if (_drop && !_error) pen.DashStyle = DashStyle.Dash;
        g.DrawPath(pen, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _flashTimer.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// The list of target folders (five visible rows). Replaces the owner-drawn
/// ListBox: each row is a card with a drawn folder glyph, bold name, muted
/// path and a ✕ that highlights on hover; there is a hint when the list is
/// empty, a thin scroll indicator, wheel / Up / Down / Delete support and
/// a tooltip with the full path.
/// </summary>
internal sealed class FolderListView : Control
{
    private const int Rows = 5;
    private readonly List<string> _items = new();
    private readonly ToolTip _tip = new();
    private int _top, _hoverRow = -1, _sel = -1;
    private bool _hoverClose;
    private bool _over, _dropping;

    /// <summary>The empty drop zone was clicked (or Enter / Space pressed).</summary>
    public event Action? BrowseRequested;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DropHint
    {
        get => _dropping;
        set { if (_dropping == value) return; _dropping = value; Invalidate(); }
    }
    private Font? _nameFont, _hintFont;

    // Each folder's own icon (from its desktop.ini), loaded in the background
    private readonly Dictionary<string, Bitmap?> _icons = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _loadingIcons = new(StringComparer.OrdinalIgnoreCase);
    private int _iconGeneration;

    /// <summary>Forget cached folder icons (call after Apply / Restore) and reload them.</summary>
    public void ReloadIcons()
    {
        _iconGeneration++;
        foreach (var bmp in _icons.Values) bmp?.Dispose();
        _icons.Clear();
        _loadingIcons.Clear();
        Invalidate();
    }

    /// <summary>The folder's current custom icon, or null (still loading / default folder).</summary>
    private Bitmap? IconFor(string folder)
    {
        if (_icons.TryGetValue(folder, out var cached)) return cached;
        if (!_loadingIcons.Add(folder)) return null;
        int generation = _iconGeneration;
        Task.Run(() =>
        {
            Bitmap? bmp = null;
            try
            {
                var info = DesktopIniService.Read(folder);
                string? file = DesktopIniService.ResolveIconFile(folder, info);
                if (file != null) bmp = IconFactory.LoadIconBitmap(file, info.IconIndex, 48);
            }
            catch { /* default glyph is fine */ }

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (generation != _iconGeneration || IsDisposed) { bmp?.Dispose(); return; }
                    _loadingIcons.Remove(folder);
                    _icons[folder] = bmp;
                    Invalidate();
                }));
            }
            catch { bmp?.Dispose(); } // control already gone
        });
        return null;
    }

    /// <summary>Raised with the row index when the user removes a row (✕ or Delete key).</summary>
    public event Action<int>? RemoveRequested;

    public FolderListView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = Theme.Panel;
        Font = Theme.UiFont(8.5f);
        AccessibleRole = AccessibleRole.List;
    }

    private int RowH => Math.Max(14, Height / Rows);
    private bool NeedScroll => _items.Count > Rows;
    private int ContentWidth => Width - (NeedScroll ? 7 : 0);
    private int CloseLeft => ContentWidth - 24;

    public void SetItems(IEnumerable<string> items)
    {
        int before = _items.Count;
        _items.Clear();
        _items.AddRange(items);
        if (_items.Count > before) _top = Math.Max(0, _items.Count - Rows); // show the newest
        ClampTop();
        if (_sel >= _items.Count) _sel = _items.Count - 1;
        _hoverRow = -1;
        _hoverClose = false;
        Cursor = _items.Count == 0 && _over ? Cursors.Hand : Cursors.Default;
        if (_items.Count == 0) _tip.SetToolTip(this, "");
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _over = true;
        if (_items.Count == 0) { Cursor = Cursors.Hand; Invalidate(); }
    }

    private void ClampTop() => _top = Math.Max(0, Math.Min(_top, _items.Count - Rows));

    private int RowAt(int y)
    {
        if (y < 0) return -1;
        int visibleRow = y / RowH;
        if (visibleRow >= Rows) return -1;
        int index = _top + visibleRow;
        return index < _items.Count ? index : -1;
    }

    private void EnsureVisible(int index)
    {
        if (index < _top) _top = index;
        else if (index >= _top + Rows) _top = index - Rows + 1;
        ClampTop();
    }

    // ------------------------------------------------------------- input
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int row = RowAt(e.Y);
        bool close = row >= 0 && e.X >= CloseLeft && e.X < ContentWidth;
        if (row == _hoverRow && close == _hoverClose) return;
        _hoverRow = row;
        _hoverClose = close;
        Cursor = close ? Cursors.Hand : Cursors.Default;
        _tip.SetToolTip(this, row < 0 ? "" : close
            ? Strings.T("Remove from list", "စာရင်းမှ ဖယ်ရှားမည်")
            : _items[row]);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _over = false;
        _hoverRow = -1;
        _hoverClose = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_items.Count == 0)
        {
            if (e.Button == MouseButtons.Left) BrowseRequested?.Invoke();
            return;
        }
        int row = RowAt(e.Y);
        if (row < 0) return;
        if (e.Button == MouseButtons.Left && e.X >= CloseLeft && e.X < ContentWidth)
        {
            RemoveRequested?.Invoke(row);
            return;
        }
        _sel = row;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!NeedScroll) return;
        _top -= Math.Sign(e.Delta);
        ClampTop();
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Delete or Keys.Enter || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_items.Count == 0)
        {
            if (!e.Control && e.KeyCode is Keys.Enter or Keys.Space) { e.Handled = true; BrowseRequested?.Invoke(); }
            return;
        }
        switch (e.KeyCode)
        {
            case Keys.Up:
                _sel = Math.Max(0, _sel < 0 ? 0 : _sel - 1);
                EnsureVisible(_sel);
                Invalidate();
                e.Handled = true;
                break;
            case Keys.Down:
                _sel = Math.Min(_items.Count - 1, _sel + 1);
                EnsureVisible(_sel);
                Invalidate();
                e.Handled = true;
                break;
            case Keys.Delete:
                if (_sel >= 0 && _sel < _items.Count) RemoveRequested?.Invoke(_sel);
                e.Handled = true;
                break;
        }
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    // ------------------------------------------------------------- paint
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Panel);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (_items.Count == 0 || _dropping)
        {
            PaintEmpty(g);
            return;
        }

        _nameFont ??= new Font(Font, FontStyle.Bold);
        int rowH = RowH;
        bool light = Theme.IsLight;
        Color normal = light ? Color.FromArgb(0xF0, 0xF2, 0xF4) : Color.FromArgb(0x30, 0x34, 0x39);
        Color hover = light ? Color.FromArgb(0xE3, 0xE8, 0xEC) : Color.FromArgb(0x3A, 0x40, 0x47);

        using var nameFmt = new StringFormat(StringFormatFlags.NoWrap)
        { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var pathFmt = new StringFormat(StringFormatFlags.NoWrap)
        { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisPath };

        int last = Math.Min(_items.Count, _top + Rows);
        for (int i = _top; i < last; i++)
        {
            string full = _items[i];
            float y = (i - _top) * rowH;
            var card = new RectangleF(0.5f, y + 0.5f, ContentWidth - 1.5f, rowH - 2f);

            Color back = i == _sel ? Theme.Blend(normal, Theme.AccentStrong, 0.22f)
                       : i == _hoverRow ? hover : normal;
            using (var cardPath = IconFactory.RoundedRect(card, 4f))
            {
                using var fill = new SolidBrush(back);
                g.FillPath(fill, cardPath);
                if (i == _sel && Focused)
                {
                    using var focusPen = new Pen(Theme.AccentStrong, 1f);
                    g.DrawPath(focusPen, cardPath);
                }
            }

            // the folder's own icon if it has one, else a drawn yellow folder
            var own = IconFor(full);
            if (own != null)
            {
                float s = Math.Min(16f, rowH - 3f);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(own, 6f, y + (rowH - 2f - s) / 2f + 1f, s, s);
            }
            else
            {
                float gh = Math.Min(12f, rowH - 6f);
                IconFactory.DrawFolder(g, new RectangleF(7f, y + (rowH - 2f - gh) / 2f + 1f, gh * 1.3f, gh),
                    Color.FromArgb(0xFF, 0xD5, 0x6B), Color.FromArgb(0xF5, 0xB0, 0x2E));
            }

            // name (bold) + path (muted)
            string trimmed = full.TrimEnd('\\', '/');
            string name = Path.GetFileName(trimmed);
            if (name.Length == 0) name = full;

            float textLeft = 28f;
            float textRight = CloseLeft;
            float avail = Math.Max(0f, textRight - textLeft);
            float nameW = Math.Min(avail * 0.45f,
                g.MeasureString(name, _nameFont, int.MaxValue, nameFmt).Width + 3f);

            var nameRect = new RectangleF(textLeft, y, nameW, rowH - 1f);
            using (var nameBrush = new SolidBrush(Theme.Text))
                g.DrawString(name, _nameFont, nameBrush, nameRect, nameFmt);

            float pathLeft = textLeft + nameW + 8f;
            if (textRight - pathLeft > 24f)
            {
                var pathRect = new RectangleF(pathLeft, y, textRight - pathLeft, rowH - 1f);
                using var pathBrush = new SolidBrush(Color.FromArgb(light ? 0x77 : 0x9A, Theme.MutedText));
                g.DrawString(full, Font, pathBrush, pathRect, pathFmt);
            }

            // ✕ remove button (only on the hovered or selected row)
            if (i != _hoverRow && i != _sel) continue;
            float cx = CloseLeft + 12f, cy = y + (rowH - 1f) / 2f;
            bool closeHot = i == _hoverRow && _hoverClose;
            if (closeHot)
            {
                using var circle = new SolidBrush(Theme.Danger);
                g.FillEllipse(circle, cx - 8f, cy - 8f, 16f, 16f);
            }
            using var xPen = new Pen(closeHot ? Color.White : Color.FromArgb(0xB0, Theme.MutedText), 1.5f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(xPen, cx - 3.2f, cy - 3.2f, cx + 3.2f, cy + 3.2f);
            g.DrawLine(xPen, cx - 3.2f, cy + 3.2f, cx + 3.2f, cy - 3.2f);
        }

        // thin scroll indicator
        if (NeedScroll)
        {
            float trackH = Height - 2f;
            float thumbH = Math.Max(8f, trackH * Rows / _items.Count);
            float range = trackH - thumbH;
            float thumbY = 1f + (_items.Count - Rows <= 0 ? 0f : range * _top / (_items.Count - Rows));
            using var thumbPath = IconFactory.RoundedRect(new RectangleF(Width - 4f, thumbY, 3f, thumbH), 1.5f);
            using var thumb = new SolidBrush(Color.FromArgb(0xA0, Theme.MutedText));
            g.FillPath(thumb, thumbPath);
        }
    }

    private void PaintEmpty(Graphics g)
    {
        bool hot = _dropping || _over || Focused;
        var r = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
        using (var path = IconFactory.RoundedRect(r, 5f))
        {
            if (_dropping)
            {
                using var wash = new SolidBrush(Theme.Blend(Theme.Panel, Theme.AccentStrong, 0.14f));
                g.FillPath(wash, path);
            }
            using var pen = new Pen(hot ? Theme.AccentStrong : Theme.Border, _dropping ? 1.8f : 1f)
            { DashStyle = DashStyle.Dash };
            g.DrawPath(pen, path);
        }

        // "arrow into tray" glyph, scaled with the control (DPI)
        float k = Height / 90f, cx = Width / 2f, top = 11f * k;
        using (var glyph = new Pen(hot ? Theme.AccentStrong : Theme.MutedText, 1.8f * k)
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            g.DrawLine(glyph, cx, top, cx, top + 14f * k);
            g.DrawLines(glyph, new[] { new PointF(cx - 5f * k, top + 9f * k), new PointF(cx, top + 14f * k), new PointF(cx + 5f * k, top + 9f * k) });
            g.DrawLines(glyph, new[] { new PointF(cx - 9f * k, top + 13f * k), new PointF(cx - 9f * k, top + 19f * k),
                                        new PointF(cx + 9f * k, top + 19f * k), new PointF(cx + 9f * k, top + 13f * k) });
        }

        string title = _dropping
            ? Strings.T("Release to add", "လွှတ်လိုက်ပါ၊ ထည့်ပါမည်")
            : Strings.T("Drop folders here", "Folder များ ဤနေရာသို့ ဆွဲထည့်ပါ");
        string sub = _dropping ? "" : Strings.T("or click to browse  (Ctrl+O)", "သို့မဟုတ် နှိပ်၍ ရွေးပါ (Ctrl+O)");

        Font small = Font;
        if (Strings.Burmese) small = _hintFont ??= Theme.InputFont(8.5f);
        using var big = new Font(small.FontFamily, small.SizeInPoints + 1.5f);
        using var fmt = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
        };
        using var ink = new SolidBrush(Theme.Text);
        using var muted = new SolidBrush(Theme.MutedText);
        g.DrawString(title, big, ink, new RectangleF(6, Height * 0.40f, Width - 12, Height * 0.27f), fmt);
        g.DrawString(sub, small, muted, new RectangleF(6, Height * 0.66f, Width - 12, Height * 0.24f), fmt);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tip.Dispose();
            _iconGeneration++;
            foreach (var bmp in _icons.Values) bmp?.Dispose();
            _nameFont?.Dispose();
            _hintFont?.Dispose();
        }
        base.Dispose(disposing);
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
        // Child dialogs (About, choosers, editor) must not end up behind
        // an Always-on-Top main window.
        if (Owner != null) TopMost = Owner.TopMost;
        // _GUISetDarkTheme($frm) + _GUICtrlAllSetDarkTheme($frm)
        if (!Theme.IsLight) DarkMode.Apply(this);
    }
}
