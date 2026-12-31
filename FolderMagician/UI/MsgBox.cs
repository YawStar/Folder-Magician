using System.Runtime.InteropServices;

namespace YawStar.FolderMagician;

/// <summary>
/// Port of Msgbox.au3 _MsgBox (opdo.vn flat/metro message box), as used by
/// the original: _MsgBox(64, "Done", "The folder icon has been
/// successfully changed.", 30, $frm_Main).
/// Flag type: 64 = green check, 16 = red X, 32 = orange !, 48 = blue ?.
/// Button set: low 3 bits like MsgBox (0 OK, 1 OK/Cancel, 2 Abort/Retry/
/// Ignore, 3 Yes/No/Cancel, 4 Yes/No, 5 Retry/Cancel, 6 Cancel/Try/
/// Continue). Timeout in seconds (0 = wait), fade-out on close.
/// </summary>
internal static class MsgBox
{
    public static int Show(int flag, string title, string text,
                           int timeoutSeconds = 0, IWin32Window? parent = null)
    {
        using var form = new MsgBoxForm(flag, title, text, timeoutSeconds);
        if (parent is Form owner)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(
                owner.Left + (owner.Width - form.Width) / 2,
                owner.Top + (owner.Height - form.Height) / 2 + 12);
            form.TopMost = owner.TopMost;
            form.ShowDialog(owner);
        }
        else
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            form.ShowDialog();
        }
        return form.Result;
    }

    private sealed class MsgBoxForm : Form
    {
        public int Result { get; private set; } = -1;

        public MsgBoxForm(int flag, string title, string text, int timeoutSeconds)
        {
            int type = (flag & 64) == 64 ? 64
                     : (flag & 48) == 48 ? 48
                     : (flag & 32) == 32 ? 32
                     : (flag & 16) == 16 ? 16 : 0;
            int buttons = flag & 7;

            (Color main, Color dark, string glyph, uint beep) = type switch
            {
                64 => (Color.FromArgb(0x00, 0xA9, 0x5C), Color.FromArgb(0x01, 0x88, 0x4A), "\uF00C", 0x40u), // check
                16 => (Color.FromArgb(0xC9, 0x38, 0x38), Color.FromArgb(0xB0, 0x31, 0x31), "\uF00D", 0x10u), // times
                32 => (Color.FromArgb(0xFF, 0xB2, 0x00), Color.FromArgb(0xFA, 0x9B, 0x00), "\uF12A", 0x30u), // exclamation
                48 => (Color.FromArgb(0x01, 0xA4, 0xCF), Color.FromArgb(0x01, 0x92, 0xB6), "\uF128", 0x20u), // question
                _  => (Color.FromArgb(0x00, 0xA9, 0x5C), Color.FromArgb(0x01, 0x88, 0x4A), "\uF00D", 0x40u),
            };

            // _StringSize($text, 11, 350, 0, "Segoe UI Semilight", 360)
            using var measureFont = new Font("Segoe UI Semilight", 11f);
            Size textSize = TextRenderer.MeasureText(text, measureFont,
                new Size(360, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int iW = Math.Max(150, Math.Min(360, textSize.Width));
            int iH = Math.Max(30, textSize.Height);

            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = main;
            ClientSize = new Size(115 + iW, 90 + iH);
            TopMost = (flag & 262144) == 262144;

            // Icon strip (85 wide, darker colour, FontAwesome glyph 30pt)
            var iconLabel = new Label
            {
                Text = glyph,
                Location = new Point(0, 0),
                Size = new Size(85, ClientSize.Height),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                BackColor = dark,
                Font = AppAssets.FontAwesome is { } fa
                    ? new Font(fa, 30f)
                    : new Font("Segoe UI", 30f, FontStyle.Bold),
            };
            Controls.Add(iconLabel);

            Controls.Add(new Label
            {
                Text = title,
                Location = new Point(100, 10),
                Size = new Size(360, 33),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.Black,
                BackColor = Color.Transparent,
            });

            Controls.Add(new Label
            {
                Text = text,
                Location = new Point(100, 50),
                Size = new Size(iW, iH),
                Font = new Font("Segoe UI", 10f),
                ForeColor = Color.Black,
                BackColor = Color.Transparent,
            });

            // Buttons, right-aligned like the UDF (75x23 labels)
            (string Text, int Code)[] defs = buttons switch
            {
                1 => new[] { ("CANCEL", 2), ("OK", 1) },
                2 => new[] { ("IGNORE", 5), ("RETRY", 4), ("ABORT", 3) },
                3 => new[] { ("CANCEL", 2), ("NO", 7), ("YES", 6) },
                4 => new[] { ("NO", 7), ("YES", 6) },
                5 => new[] { ("CANCEL", 2), ("RETRY", 4) },
                6 => new[] { ("CANCEL", 2), ("AGAIN", 10), ("CONTINUE", 11) },
                _ => new[] { ("OK", 1) },
            };
            for (int i = 0; i < defs.Length; i++)
            {
                var (label, code) = defs[i];
                var btn = new Label
                {
                    Text = label,
                    Size = new Size(75, 23),
                    Location = new Point(
                        ClientSize.Width - 80 - (defs.Length - 1 - i) * 75,
                        iH + 60),
                    TextAlign = ContentAlignment.MiddleCenter,
                    // rightmost = default action (Enter), shown bold
                    Font = new Font("Segoe UI", 10f, i == defs.Length - 1 ? FontStyle.Bold : FontStyle.Regular),
                    ForeColor = Color.Black,
                    BackColor = Color.Transparent,
                    Cursor = Cursors.Hand,
                    Tag = "button",
                };
                btn.MouseEnter += (_, _) => btn.BackColor = dark;
                btn.MouseLeave += (_, _) => btn.BackColor = Color.Transparent;
                btn.Click += (_, _) => CloseWith(code);
                Controls.Add(btn);
            }

            // Keyboard: Enter = default (rightmost) button, Esc = Cancel / No
            // (or the only button). The old labels could only be clicked.
            KeyPreview = true;
            int defaultCode = defs[defs.Length - 1].Code;
            int escCode = defs.Any(d => d.Code == 2) ? 2
                        : defs.Any(d => d.Code == 7) ? 7
                        : defs.Length == 1 ? defs[0].Code : -1;
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CloseWith(defaultCode); }
                else if (e.KeyCode == Keys.Escape && escCode != -1) { e.SuppressKeyPress = true; CloseWith(escCode); }
            };

            // Drag by the icon strip / title, like $GUI_WS_EX_PARENTDRAG
            foreach (Control c in Controls)
            {
                if (c.Tag as string == "button") continue; // drag would eat the click
                c.MouseDown += (_, e) =>
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        ReleaseCapture();
                        SendMessage(Handle, 0xA1, 2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
                    }
                };
            }

            Shown += (_, _) => NativeMethods.MessageBeep(beep);

            if (timeoutSeconds > 0)
            {
                var timer = new System.Windows.Forms.Timer
                {
                    Interval = timeoutSeconds * 1000,
                };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    CloseWith(-1);
                };
                timer.Start();
            }
        }

        private bool _closing;

        private async void CloseWith(int code)
        {
            if (_closing) return;
            _closing = true;
            Result = code;
            // Fade out: WinSetTrans 255 -> 100 step -5, Sleep(5)
            for (int i = 255; i >= 100; i -= 5)
            {
                Opacity = i / 255.0;
                await Task.Delay(5);
            }
            Close();
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
    }
}
