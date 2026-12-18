using System.Diagnostics;

namespace YawStar.FolderMagician;

/// <summary>
/// "Choose (CPL, DLL, EXE, ICL, OCX)" — the same 42 entries, in the same order,
/// as _clicked_btn_ChooseSysExeDllCpl.
/// </summary>
internal sealed class ChooseResourceForm : DarkForm
{
    public string? ChosenEntry { get; private set; }

    private static readonly string[] Entries =
    {
        "Last", "Selected Dir", "Desktop Dir", "Start Menu (User)", "Start Menu (All)",
        "System32", "shell32.dll", "wmploc.dll", "netshell.dll", "setupapi.dll",
        "mshtml.dll", "rasdlg.dll", "fontext.dll", "zipfldr.dll", "mstask.dll",
        "url.dll", "webcheck.dll", "wiashext.dll", "stobject.dll", "mydocs.dll",
        "moricons.dll", "imageres.dll", "explorer.exe", "iexplore.exe", "sndvol32.exe",
        "mstsc.exe", "taskmgr.exe", "wmplayer.exe", "wscript.exe", "spider.exe",
        "regedit.exe", "notepad.exe", "calc.exe", "mspaint.exe", "irprops.cpl",
        "main.cpl", "mmsys.cpl", "sysdm.cpl", "joy.cpl", "telephon.cpl",
        "timedate.cpl", "desk.cpl",
    };

    public ChooseResourceForm()
    {
        Text = "Choose CPL or DLL or EXE or ICL or OCX";
        ClientSize = new Size(440, 368);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        // Original layout: radio buttons in 3 columns x 14 rows, all
        // 42 entries visible at once (no scrolling list).
        var radios = new List<RadioButton>();
        for (int i = 0; i < Entries.Length; i++)
        {
            int col = i / 14, row = i % 14;
            var radio = new RadioButton
            {
                Text = Entries[i],
                Location = new Point(15 + col * 145, 12 + row * 22),
                Size = new Size(140, 21),
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Font = Theme.UiFont(9.5f),
                Checked = i == 0,
            };
            radio.DoubleClick += (_, _) => Accept(radios);
            radios.Add(radio);
            Controls.Add(radio);
        }

        var ok = new DarkButton { Text = "OK", Location = new Point(238, 328), Size = new Size(91, 28) };
        ok.Click += (_, _) => Accept(radios);
        var cancel = new DarkButton { Text = "Cancel", Location = new Point(335, 328), Size = new Size(85, 28) };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void Accept(List<RadioButton> radios)
    {
        ChosenEntry = radios.FirstOrDefault(r => r.Checked)?.Text;
        DialogResult = ChosenEntry != null ? DialogResult.OK : DialogResult.Cancel;
        Close();
    }

    /// <summary>Resolve a chosen entry to a starting folder / file, like the AutoIt Switch.</summary>
    public static (string Folder, string? DirectFile) Resolve(string entry, string selectedFolder)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        string DirOf(string path, string fallback) =>
            !string.IsNullOrEmpty(path) && Directory.Exists(path) ? path : fallback;

        switch (entry)
        {
            case "Last":
                return (DirOf(Path.GetDirectoryName(SettingsStore.LastChoosedRes) ?? "", desktop), null);
            case "Selected Dir":
                return (DirOf(selectedFolder, desktop), null);
            case "Desktop Dir":
                return (desktop, null);
            case "Start Menu (User)":
                return (DirOf(Path.Combine(appData, @"Microsoft\Windows\Start Menu"), desktop), null);
            case "Start Menu (All)":
                return (DirOf(Path.Combine(Path.GetPathRoot(windows) ?? @"C:\",
                    @"ProgramData\Microsoft\Windows\Start Menu"), desktop), null);
            case "System32":
                return (system32, null);
            case "explorer.exe":
            case "regedit.exe":
                return (windows, Path.Combine(windows, entry));
            case "iexplore.exe":
                return (Path.Combine(programFiles, "Internet Explorer"),
                        Path.Combine(programFiles, @"Internet Explorer\iexplore.exe"));
            case "wmplayer.exe":
                return (Path.Combine(programFiles, "Windows Media Player"),
                        Path.Combine(programFiles, @"Windows Media Player\wmplayer.exe"));
            default:
            {
                string candidate = Path.Combine(system32, entry);
                return (system32, File.Exists(candidate) ? candidate : null);
            }
        }
    }
}

/// <summary>
/// "Custom Color" — Icon Theme Editor (_Gui_Icon_Theme_Editor).
/// Brightness 0–200, Saturation 0–200, Hue 0–360 (180 = unchanged).
/// </summary>
internal sealed class IconThemeEditorForm : DarkForm
{
    public string? ResultIconPath { get; private set; }

    private readonly TrackBar _bright, _sat, _hue;
    private readonly Label _brightVal, _satVal, _hueVal;
    private readonly PictureBox _preview;
    private readonly Bitmap _baseFolder;
    private readonly System.Windows.Forms.Timer _debounce;

    public IconThemeEditorForm()
    {
        Text = "Icon Theme Editor";
        ClientSize = new Size(420, 430);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        _baseFolder = IconFactory.RenderDefaultFolder(256);

        (_bright, _brightVal) = AddSlider("Brightness", 20, 0, 200, 100);
        (_sat, _satVal) = AddSlider("Saturation", 80, 0, 200, 100);
        (_hue, _hueVal) = AddSlider("Hue", 140, 0, 360, 180);

        var group = new DarkGroupBox { Location = new Point(130, 200), Size = new Size(160, 160) };
        _preview = new HiQualityPictureBox
        {
            Location = new Point(16, 16),
            Size = new Size(128, 128),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
        };
        group.Controls.Add(_preview);
        Controls.Add(group);

        var reset = new DarkButton { Text = "Reset", Location = new Point(20, 380), Size = new Size(60, 30) };
        reset.Click += (_, _) =>
        {
            _bright.Value = 100; _sat.Value = 100; _hue.Value = 180;
            UpdatePreview();
        };
        var ok = new DarkButton { Text = "OK", Location = new Point(245, 380), Size = new Size(75, 30) };
        ok.Click += (_, _) => Accept();
        var cancel = new DarkButton { Text = "Cancel", Location = new Point(325, 380), Size = new Size(75, 30) };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(reset);
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        _debounce = new System.Windows.Forms.Timer { Interval = 90 };
        _debounce.Tick += (_, _) => { _debounce.Stop(); UpdatePreview(); };
        foreach (var bar in new[] { _bright, _sat, _hue })
            bar.ValueChanged += (_, _) =>
            {
                _brightVal.Text = _bright.Value.ToString();
                _satVal.Text = _sat.Value.ToString();
                _hueVal.Text = _hue.Value.ToString();
                _debounce.Stop();
                _debounce.Start();
            };

        UpdatePreview();
    }

    private (TrackBar, Label) AddSlider(string caption, int y, int min, int max, int value)
    {
        Controls.Add(Theme.MakeLabel(caption, 20, y, 90));
        var bar = new TrackBar
        {
            Location = new Point(20, y + 20),
            Size = new Size(325, 30),
            Minimum = min,
            Maximum = max,
            Value = value,
            TickFrequency = (max - min) / 10,
            BackColor = Theme.Background,
        };
        Controls.Add(bar);
        var val = Theme.MakeLabel(value.ToString(), 355, y + 27, 45, 23);
        val.TextAlign = ContentAlignment.MiddleCenter;
        val.BackColor = Theme.InputBack;
        Controls.Add(val);
        return (bar, val);
    }

    private void UpdatePreview()
    {
        var old = _preview.Image;
        _preview.Image = IconFactory.Recolor(_baseFolder, _bright.Value, _sat.Value, _hue.Value);
        old?.Dispose();
    }

    private void Accept()
    {
        string path = Path.Combine(AppInfo.TempPath, "~CustomColor.ico");
        int b = _bright.Value, s = _sat.Value, h = _hue.Value;
        IconFactory.SaveAsIco(size =>
        {
            using var baseBmp = IconFactory.RenderDefaultFolder(size);
            return IconFactory.Recolor(baseBmp, b, s, h);
        }, path);
        ResultIconPath = path;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _baseFolder.Dispose(); _debounce.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>"Templates" — the 8 image templates (_Gui_Template_Chooser).</summary>
internal sealed class TemplateChooserForm : DarkForm
{
    public string? ResultIconPath { get; private set; }

    private int _template;
    private Bitmap? _image;
    private readonly PictureBox _preview;
    private readonly LoadingSpinner _picLoading;
    private readonly Label _nameLabel;
    private readonly List<DarkButton> _buttons = new();

    public TemplateChooserForm()
    {
        Text = "Choose Templates";
        ClientSize = new Size(460, 358);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        for (int i = 0; i < IconFactory.TemplateNames.Length; i++)
        {
            int idx = i;
            var btn = new DarkButton
            {
                Text = IconFactory.TemplateNames[i].Replace(" Folder", ""),
                Location = new Point(8, 8 + i * 43),
                Size = new Size(171, 35),
            };
            btn.Click += (_, _) => SelectTemplate(idx);
            _buttons.Add(btn);
            Controls.Add(btn);
        }

        _nameLabel = Theme.MakeLabel(IconFactory.TemplateNames[0], 200, 3, 233, 29);
        _nameLabel.Font = Theme.UiFont(12f, FontStyle.Bold);
        Controls.Add(_nameLabel);

        var group = new DarkGroupBox { Location = new Point(200, 35), Size = new Size(233, 233) };
        _preview = new HiQualityPictureBox
        {
            Location = new Point(5, 5),
            Size = new Size(222, 222),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
        };
        group.Controls.Add(_preview);
        Controls.Add(group);

        // $pic_TC_Loading (216.5, 90, 200x112.5), drawn spinner like Patch-18
        _picLoading = new LoadingSpinner
        {
            Location = new Point(217, 90),
            Size = new Size(200, 113),
            Visible = false,
        };
        Controls.Add(_picLoading);
        _picLoading.BringToFront();

        var browse = new DarkButton { Text = "Browse", Location = new Point(279, 272), Size = new Size(75, 25) };
        browse.Click += async (_, _) => await BrowseImageAsync();
        var ok = new DarkButton { Text = "OK", Location = new Point(200, 313), Size = new Size(100, 28) };
        ok.Click += async (_, _) => await AcceptAsync();
        var cancel = new DarkButton { Text = "Cancel", Location = new Point(333, 313), Size = new Size(100, 28) };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(browse);
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        SelectTemplate(0);
    }

    private void SelectTemplate(int index)
    {
        _template = index;
        _nameLabel.Text = IconFactory.TemplateNames[index];
        for (int i = 0; i < _buttons.Count; i++)
        {
            _buttons[i].Selected = i == index;
            _buttons[i].Invalidate();
        }
        UpdatePreview();
    }

    // Original Browse: controls disabled, preview hidden, $pic_TC_Loading
    // shown while the template icon is generated, then preview shown again
    private async Task BrowseImageAsync()
    {
        string startDir = Path.GetDirectoryName(SettingsStore.LastChoosedImage) ?? "";
        if (!Directory.Exists(startDir))
            startDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        using var dlg = new OpenFileDialog
        {
            Title = "Choose Image",
            InitialDirectory = startDir,
            Filter = "Images (*.jpeg;*.jpg;*.png;*.bmp;*.gif;*.tiff)|*.jpeg;*.jpg;*.png;*.bmp;*.gif;*.tiff",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        string fileName = dlg.FileName;
        int template = _template;
        try
        {
            TcBusy();
            var (loaded, rendered) = await Task.Run(() =>
            {
                var img = IconFactory.LoadImageUnlocked(fileName);
                return (img, IconFactory.RenderTemplate(template, img, 256));
            });
            _image?.Dispose();
            _image = loaded;
            SettingsStore.LastChoosedImage = fileName;
            var old = _preview.Image;
            _preview.Image = rendered;
            old?.Dispose();
        }
        catch (Exception ex)
        {
            MsgBox.Show(32, "Warning!", "Could not load that image.\n\n" + ex.Message, 0, this);
        }
        finally { TcReady(); }
    }

    private void TcBusy()
    {
        foreach (Control c in Controls)
            if (c is DarkButton) c.Enabled = false;
        _preview.Visible = false;
        _picLoading.Visible = true;
        _picLoading.BringToFront();
        Cursor = Cursors.WaitCursor;
        Refresh();
    }

    private void TcReady()
    {
        _picLoading.Visible = false;
        _preview.Visible = true;
        foreach (Control c in Controls)
            if (c is DarkButton) c.Enabled = true;
        Cursor = Cursors.Default;
    }

    private void UpdatePreview()
    {
        var old = _preview.Image;
        if (_image != null)
        {
            _preview.Image = IconFactory.RenderTemplate(_template, _image, 256);
        }
        else if (AppAssets.TemplatePreview(_template) is { } original)
        {
            // Original template preview picture (__B64_Template_*)
            _preview.Image = new Bitmap(original);
        }
        else
        {
            // Placeholder: template shape with the default folder colours
            using var placeholder = IconFactory.RenderDefaultFolder(256);
            _preview.Image = IconFactory.RenderTemplate(_template, placeholder, 256);
        }
        old?.Dispose();
    }

    private async Task AcceptAsync()
    {
        if (_image == null)
        {
            MsgBox.Show(32, "Warning!", "Please browse an image first.", 0, this);
            return;
        }
        var image = _image;
        int template = _template;
        try
        {
            TcBusy();
            await Task.Run(() =>
                IconFactory.SaveAsIco(size => IconFactory.RenderTemplate(template, image, size),
                                      AppInfo.TempTemplate));
        }
        finally { TcReady(); }
        ResultIconPath = AppInfo.TempTemplate;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _image?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Folder Name / CLSID preset chooser (_Gui_Choose_FolderName / _Gui_Choose_CLSID).</summary>
internal sealed class PresetChooserForm : DarkForm
{
    public string ResultValue { get; private set; } = "";

    public PresetChooserForm(string title, (string Name, string Value)[] presets, string currentValue)
    {
        Text = title;
        ClientSize = new Size(402, 92);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        Controls.Add(Theme.MakeLabel(title, 12, 4, 380));

        var combo = new ComboBox
        {
            Location = new Point(12, 24),
            Size = new Size(377, 25),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = SkinManager.Active ? SystemColors.Window : Theme.InputBack,
            ForeColor = SkinManager.Active ? SystemColors.WindowText : Theme.Text,
            FlatStyle = SkinManager.Active ? FlatStyle.Standard : FlatStyle.Flat,
            Font = Theme.UiFont(10f),
        };
        foreach (var (name, _) in presets) combo.Items.Add(name);
        int selected = Array.FindIndex(presets, p => p.Value == currentValue);
        combo.SelectedIndex = selected >= 0 ? selected : 0;
        Controls.Add(combo);

        var ok = new DarkButton { Text = "OK", Location = new Point(176, 56), Size = new Size(100, 25) };
        ok.Click += (_, _) =>
        {
            ResultValue = presets[Math.Max(0, combo.SelectedIndex)].Value;
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancel = new DarkButton { Text = "Cancel", Location = new Point(289, 56), Size = new Size(100, 25) };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

/// <summary>About dialog (_Gui_About).</summary>
internal sealed class AboutForm : DarkForm
{
    public AboutForm()
    {
        Text = "About " + AppInfo.AppName;
        if (AppAssets.AboutIcon is { } aboutIcon) Icon = aboutIcon;
        ClientSize = new Size(486, 435);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var logo = new HiQualityPictureBox
        {
            Location = new Point(2, 2),
            Size = new Size(80, 80),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = AppAssets.MainIconPng is { } logoBmp ? new Bitmap(logoBmp) : AppIcons.Bitmap(AppIcons.Main, 128),
            BackColor = Color.Transparent,
        };
        Controls.Add(logo);

        var title = new TitleLabel { Location = new Point(90, 5), Size = new Size(390, 40) };
        Controls.Add(title);

        var version = Theme.MakeLabel("Version " + AppInfo.Version, 108, 47, 160, 17);
        version.ForeColor = Color.Yellow;
        version.Font = Theme.UiFont(9f, FontStyle.Bold);
        Controls.Add(version);
        var edition = Theme.MakeLabel("C# Edition", 396, 47, 80, 17);
        edition.TextAlign = ContentAlignment.MiddleRight;
        Controls.Add(edition);

        var line = new Label { Location = new Point(100, 65), Size = new Size(372, 1), BackColor = Theme.Border };
        Controls.Add(line);

        Controls.Add(Theme.MakeLabel("Programmer : " + AppInfo.Copyright, 90, 70, 380, 18));
        Controls.Add(Theme.MakeLabel("Release Date : " + AppInfo.ReleaseDate, 90, 89, 380, 18));

        Controls.Add(Theme.MakeLabel("GitHub Profile : ", 90, 108, 95, 18));
        Controls.Add(MakeLink(AppInfo.HomePage, AppInfo.HomePage, 185, 108));
        Controls.Add(Theme.MakeLabel("GitHub Repo : ", 90, 127, 95, 18));
        Controls.Add(MakeLink(AppInfo.AppHomePage, AppInfo.AppHomePage, 185, 127));

        var agreement = new TextBox
        {
            Location = new Point(15, 155),
            Size = new Size(456, 220),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = SkinManager.Active ? SystemColors.Window : Theme.InputBack,
            ForeColor = SkinManager.Active ? SystemColors.WindowText : Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Font = Theme.InputFont(9.5f),
            Text =
                "=========================================\r\n" +
                "YawStar Folder Magician\r\n" +
                "=========================================\r\n" +
                "Open Source / MIT License\r\n" +
                "ယခု Program သည် Open Source ဖြစ်ပြီး MIT License အောက်တွင် " +
                "ဖြန့်ဝေထားပါသည်။ မည်သူမဆို အခမဲ့ အသုံးပြုခြင်း၊ ကူးယူခြင်း၊ " +
                "ပြုပြင်ခြင်း၊ ပေါင်းစပ်ခြင်း၊ ထုတ်ဝေခြင်း၊ ဖြန့်ဝေခြင်းနှင့် " +
                "ရောင်းချခြင်းတို့ကို လွတ်လပ်စွာ ပြုလုပ်နိုင်ပါသည်။ " +
                "တစ်ခုတည်းသော စည်းကမ်းချက်မှာ မူရင်း Copyright အသိပေးချက်နှင့် " +
                "ဤ License စာသားကို မိတ္တူအားလုံးတွင် ထည့်သွင်းထားရမည် ဖြစ်ပါသည်။\r\n" +
                "Program ကို \"AS IS\" အတိုင်း အာမခံချက်မရှိဘဲ ပေးထားပြီး " +
                "အသုံးပြုမှုကြောင့် ဖြစ်ပေါ်လာသော ပျက်စီးဆုံးရှုံးမှုများအတွက် " +
                "ရေးသားသူတွင် တာဝန်မရှိပါ။\r\n" +
                "Source Code : https://github.com/YawStar/Folder-Magician\r\n\r\n" +
                "မင်္ဂလာပါ။ YawStar Folder Magician မှ ကြိုဆိုပါတယ်။ ဒီ Program သည် YawStar မှရေးသားထားသော Program များမှ တစ်ခုဖြစ်ပါတယ်။ " +
                "ယခု Program သည် Folder Icon များကို မိမိစိတ်ကြိုက် ပြောင်းလဲနိုင်အောင် ပြုလုပ်ပေးသော Program ဖြစ်ပါတယ်။ " +
                "ယခု Program နဲ့ပါတ်သက်၍ အကြံပြုချက်များ၊ Bugs Error များကို အကြောင်းကြားလိုပါက " +
                "YawStar ရဲ့ E-Mail ဖြစ်တဲ့ " + AppInfo.Email + " ထံသို့ E-Mail ပို့ပြီး ဆက်သွယ် နိုင်ပါတယ်။\r\n\r\n" +
                "အထူးကျေးဇူးတင်ရှိသူများ\r\n" +
                "------------------------------------\r\n" +
                "- ကျွန်တော်ရဲ့ မိဘနှစ်ပါး\r\n" +
                "- ချစ်သူငယ်ချင်း ကျော်ဌေးနိုင် (ချစ်ကို)\r\n" +
                "- မြန်မာစာအတွက် PyidaungSu font ရေးသားသူ\r\n" +
                "- Coding ဆိုင်ရာ အချက်အလက်နဲ့ Knowledge တွေကိုရယူခဲ့တဲ့ Xanashi\r\n" +
                "- www.google.com / www.wikipedia.com / www.microsoft.com",
        };
        Controls.Add(agreement);

        var register = new DarkButton { Text = "Donate", Location = new Point(15, 390), Size = new Size(120, 35) };
        register.Click += (_, _) => OpenUrl(AppInfo.DonatePage);
        var close = new DarkButton { Text = "Close", Location = new Point(174, 390), Size = new Size(120, 35) };
        close.Click += (_, _) => Close();
        var purchase = new DarkButton { Text = "Check for Update", Location = new Point(332, 390), Size = new Size(140, 35) };
        purchase.Click += async (_, _) => await CheckForUpdateAsync(purchase);
        Controls.Add(register);
        Controls.Add(close);
        Controls.Add(purchase);
        AcceptButton = close;
        CancelButton = close;
    }

    private async Task CheckForUpdateAsync(DarkButton button)
    {
        // Store MSIX: Microsoft Store updates the app itself. Downloading
        // the Inno Setup here would install a second copy beside it.
        if (AppInfo.IsStorePackaged)
        {
            MsgBox.Show(64, "Check for Update",
                "This is the Microsoft Store version.\n" +
                "Updates are installed automatically by Microsoft Store.",
                0, this);
            return;
        }
        button.Enabled = false;
        try
        {
            var info = await UpdateService.CheckAsync();
            if (info == null || !UpdateService.IsNewer(info))
            {
                MsgBox.Show(64, "Check for Update",
                    "You are using the latest version (" + AppInfo.Version + ").", 0, this);
                return;
            }
            if (info.SetupUrl == null)
            {
                OpenUrl(AppInfo.UpdatePage);
                return;
            }
            int answer = MsgBox.Show(52, "Update Available",
                $"Version {info.Tag} is available. Download and install now?",
                0, this);
            if (answer == 6) // IDYES
                await UpdateService.DownloadAndInstallAsync(info);
        }
        catch (Exception ex)
        {
            MsgBox.Show(32, "Check for Update",
                "Could not check for updates.\n\n" + ex.Message, 0, this);
        }
        finally { button.Enabled = true; }
    }

    private static LinkLabel MakeLink(string text, string url, int x, int y)
    {
        var link = new LinkLabel
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(300, 18),
            LinkColor = Color.Yellow,
            ActiveLinkColor = Color.Cyan,
            Font = Theme.UiFont(9f),
            BackColor = Color.Transparent,
        };
        link.MouseEnter += (_, _) => link.LinkColor = Color.Cyan;
        link.MouseLeave += (_, _) => link.LinkColor = Color.Yellow;
        link.LinkClicked += (_, _) => OpenUrl(url);
        return link;
    }

    internal static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* no browser available */ }
    }
}
