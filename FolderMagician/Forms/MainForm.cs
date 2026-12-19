namespace YawStar.FolderMagician;

/// <summary>
/// Main window — layout coordinates copied from the AutoIt GUI section
/// (495 x 437, same control positions as the screenshots).
/// Modes: 1 Custom, 2 Color Folders, 3 Design Folders, 4 Personal Folders.
/// </summary>
internal sealed class MainForm : DarkForm
{
    // $aFolderName / $aCLSID from the AutoIt source
    private static readonly (string Name, string Value)[] ClsidPresets =
    {
        ("None", ""),
        ("This PC / My Computer", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}"),
        ("Recycle Bin", "{645FF040-5081-101B-9F08-00AA002F954E}"),
        ("Control Panel", "{21EC2020-3AEA-1069-A2DD-08002B30309D}"),
        ("Network Connections (XP style)", "{7007ACC7-3202-11D1-AAD2-00805FC1270E}"),
        ("Network", "{208D2C60-3AEA-1069-A2D7-08002B30309D}"),
        ("Desktop", "{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"),
        ("User Profile", "{59031a47-3f72-44a7-89c5-5595fe6b30ee}"),
        ("Documents / My Documents", "{450D8FBA-AD25-11D0-98A8-0800361B1103}"),
        ("Administrative Tools", "{D20EA4E1-3957-11D2-A40B-0C5020524153}"),
        ("Printers", "{2227A280-3AEA-1069-A2DE-08002B30309D}"),
        ("Internet Explorer", "{871C5380-42A0-1069-A2EA-08002B30309D}"),
    };

    private enum InfoRow { InfoTip, FolderName, Clsid }

    private readonly TextBox _txtFolder;
    private readonly TextBox _txtCustomIcon;
    private readonly TextBox _txtCustomImage;
    private readonly TextBox _txtInfoTip;
    private readonly TextBox _txtFolderName;
    private readonly TextBox _txtClsid;
    private readonly Label _lblInfoRow;
    private readonly PictureBox _preview;
    private readonly LoadingSpinner _picLoading;
    private readonly CheckBox _chkNoMsg;
    private readonly ToolTip _tips = new();
    private readonly ModeButton[] _modeButtons = new ModeButton[4];
    private readonly Control[] _modePanels = new Control[4];
    private readonly List<PictureBox> _tiles = new();

    private string? _selectedIconPath;   // $Target_IconPath — icon waiting to be applied
    private PictureBox? _selectedTile;
    private InfoRow _infoRow = InfoRow.InfoTip;
    private bool _menuOpRunning; // one register/unregister at a time

    public MainForm(string? selectedFolder)
    {
        // Caption starts empty and types itself in on Shown,
        // like _GUIEnhanceAnimateTitle($frm_Main, $App_Name)
        Text = "";
        ClientSize = new Size(AppInfo.AppWidth, AppInfo.AppHeight);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;

        // Restore window position ($XYPos), else centre
        int x = SettingsStore.GetInt("App_XPos", -1);
        int y = SettingsStore.GetInt("App_YPos", -1);
        if (x >= 0 && y >= 0 && Screen.AllScreens.Any(s => s.WorkingArea.Contains(x + 40, y + 20)))
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(x, y);
        }
        else StartPosition = FormStartPosition.CenterScreen;

        // ---- Title picture ----
        Controls.Add(new TitleLabel { Location = new Point(2, 0), Size = new Size(490, 45) });

        // ---- Folder Location ----
        var grpFolder = new DarkGroupBox
        {
            Text = "  Folder Location  ",
            Location = new Point(5, 48),
            Size = new Size(484, 65),
        };
        _txtFolder = Theme.MakeTextBox(8, 24, 394);
        _txtFolder.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && Directory.Exists(_txtFolder.Text.Trim()))
                LoadFolder(_txtFolder.Text.Trim());
        };
        var btnBrowseFolder = new DarkButton
        {
            Text = "Browse",
            Location = new Point(411, 24),
            Size = new Size(65, 25),
        };
        btnBrowseFolder.Click += (_, _) => BrowseFolder();
        _tips.SetToolTip(btnBrowseFolder, "Browse Target Folder that you want to change icon.");
        grpFolder.Controls.Add(_txtFolder);
        grpFolder.Controls.Add(btnBrowseFolder);
        Controls.Add(grpFolder);

        // ---- Mode buttons (left column) ----
        string[] modeTips = { "Custom", "Color Folder", "Designed Folder", "Personal" };
        int[] modeY = { 128, 179, 229, 280 };
        for (int i = 0; i < 4; i++)
        {
            int mode = i;
            var btn = new ModeButton
            {
                Mode = i,
                Image = AppIcons.Bitmap(AppIcons.ModeIcon(i), 32),
                ImageAlign = ContentAlignment.MiddleCenter,
                Location = new Point(8, modeY[i]),
                Size = new Size(65, 45),
            };
            btn.Click += (_, _) => SwitchMode(mode);
            _tips.SetToolTip(btn, modeTips[i]);
            _modeButtons[i] = btn;
            Controls.Add(btn);
        }

        // ---- Preview ----
        var grpPreview = new DarkGroupBox
        {
            Text = "  Preview  ",
            Location = new Point(80, 128),
            Size = new Size(153, 169),
        };
        _preview = new HiQualityPictureBox
        {
            Location = new Point(8, 24),
            Size = new Size(136, 136),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Image = IconFactory.RenderDefaultFolder(256),
        };
        grpPreview.Controls.Add(_preview);
        Controls.Add(grpPreview);

        // $pic_Loading position (88, 180, 136, 76.5), but drawn in code
        // as a spinner instead of the 1280x720 Loading.gif
        _picLoading = new LoadingSpinner
        {
            Location = new Point(88, 180),
            Size = new Size(136, 77),
            Visible = false,
        };
        Controls.Add(_picLoading);
        _picLoading.BringToFront();

        // ---- Mode 1: Custom Icon + Custom Image ----
        var panelCustom = new Panel { Location = new Point(240, 128), Size = new Size(249, 169), BackColor = Color.Transparent };
        var grpCustomIcon = new DarkGroupBox
        {
            Text = "  Custom Icon  ",
            Location = new Point(0, 0),
            Size = new Size(249, 105),
        };
        _txtCustomIcon = Theme.MakeTextBox(8, 32, 193);
        _txtCustomIcon.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) TrySelectIconFile(_txtCustomIcon.Text.Trim());
        };
        var btnBrowseIcon = new DarkButton { Text = "...", Location = new Point(206, 32), Size = new Size(35, 24) };
        btnBrowseIcon.Click += (_, _) => BrowseCustomIcon();
        _tips.SetToolTip(btnBrowseIcon, "Browse an icon that you want to use.");
        var btnChooseRes = new DarkButton
        {
            Text = "Choose (CPL, DLL, EXE, ICL, OCX)",
            Location = new Point(24, 67),
            Size = new Size(203, 28),
            Font = Theme.UiFont(9f),
        };
        btnChooseRes.Click += (_, _) => ChooseSystemResource();
        _tips.SetToolTip(btnChooseRes, "Extract icon from system files or other files.");
        grpCustomIcon.Controls.Add(_txtCustomIcon);
        grpCustomIcon.Controls.Add(btnBrowseIcon);
        grpCustomIcon.Controls.Add(btnChooseRes);
        panelCustom.Controls.Add(grpCustomIcon);

        var grpCustomImage = new DarkGroupBox
        {
            Text = "  Custom Image  ",
            Location = new Point(0, 113),
            Size = new Size(249, 56),
        };
        _txtCustomImage = Theme.MakeTextBox(8, 21, 193);
        _txtCustomImage.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) _ = TrySelectImageFileAsync(_txtCustomImage.Text.Trim());
        };
        var btnBrowseImage = new DarkButton { Text = "...", Location = new Point(208, 21), Size = new Size(35, 24) };
        btnBrowseImage.Click += (_, _) => BrowseCustomImage();
        _tips.SetToolTip(btnBrowseImage, "Browse an image that you want to use.");
        grpCustomImage.Controls.Add(_txtCustomImage);
        grpCustomImage.Controls.Add(btnBrowseImage);
        panelCustom.Controls.Add(grpCustomImage);
        _modePanels[0] = panelCustom;
        Controls.Add(panelCustom);

        // ---- Mode 2: Color Folders ----
        _modePanels[1] = BuildIconPanel("  Color Folders  ",
            IconFactory.ColorFolders.Select(c => c.Name).ToArray(),
            i => IconFactory.ColorIconPath(i),
            "Custom Color", "Browse custom color as you like.", OpenIconThemeEditor);
        Controls.Add(_modePanels[1]);

        // ---- Mode 3: Design Folders ----
        _modePanels[2] = BuildIconPanel("  Design Folders  ",
            IconFactory.DesignFolders.Select(c => c.Name).ToArray(),
            i => IconFactory.DesignIconPath(i),
            "More", "Browse more designed folders.", OpenMoreDesignIcons);
        Controls.Add(_modePanels[2]);

        // ---- Mode 4: Personal Folders ----
        _modePanels[3] = BuildIconPanel("  Personal Folders  ",
            IconFactory.PersonalFolders.Select(c => c.Name).ToArray(),
            i => IconFactory.PersonalIconPath(i),
            "Templates", "Make folder with custom image..", OpenTemplateChooser);
        Controls.Add(_modePanels[3]);

        // ---- Restore Default + Don't show message ----
        var btnRestore = new DarkButton
        {
            Text = "Restore Default",
            Location = new Point(280, 312),
            Size = new Size(169, 33),
        };
        btnRestore.Click += async (_, _) => await RestoreDefaultAsync();
        _tips.SetToolTip(btnRestore, "Restore to default for current selected folder");
        Controls.Add(btnRestore);

        _chkNoMsg = new CheckBox
        {
            Text = "Don't show message",
            Location = new Point(80, 312),
            Size = new Size(160, 20),
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            Checked = SettingsStore.NoMsg,
        };
        _chkNoMsg.CheckedChanged += (_, _) => SettingsStore.NoMsg = _chkNoMsg.Checked;
        Controls.Add(_chkNoMsg);

        // ---- InfoTip / Folder Name / CLSID row ----
        var grpInfo = new DarkGroupBox { Location = new Point(5, 344), Size = new Size(484, 43) };
        _lblInfoRow = Theme.MakeLabel("InfoTip", 11, 17, 47); // $lbl_main_InfoTip 16,361,47,20
        _txtInfoTip = Theme.MakeTextBox(64, 13, 415);
        _txtFolderName = Theme.MakeTextBox(87, 13, 392);
        _txtClsid = Theme.MakeTextBox(64, 13, 415);
        _txtFolderName.Visible = _txtClsid.Visible = false;
        grpInfo.Controls.Add(_lblInfoRow);
        grpInfo.Controls.Add(_txtInfoTip);
        grpInfo.Controls.Add(_txtFolderName);
        grpInfo.Controls.Add(_txtClsid);
        Controls.Add(grpInfo);

        // ---- Bottom row: About / Menu / Apply / Close ----
        var btnAbout = new InfoButton { Location = new Point(175, 400), Size = new Size(25, 25) };
        btnAbout.Click += (_, _) => new AboutForm().ShowDialog(this);
        _tips.SetToolTip(btnAbout, "About this program, Release Date, Version, Program Homepage. Etc.");
        Controls.Add(btnAbout);

        var btnMenu = new DarkButton { Text = "Menu", Location = new Point(212, 395), Size = new Size(90, 33) };
        btnMenu.Click += (_, _) => BuildMenu().Show(btnMenu, new Point(0, -BuildMenuHeight));
        Controls.Add(btnMenu);

        var btnApply = new DarkButton { Text = "Apply", Location = new Point(305, 395), Size = new Size(90, 33) };
        btnApply.Click += async (_, _) => await ApplyAsync();
        _tips.SetToolTip(btnApply, "Apply current configuration to selected folder.");
        Controls.Add(btnApply);

        var btnClose = new DarkButton { Text = "Close", Location = new Point(399, 395), Size = new Size(90, 33) };
        btnClose.Click += (_, _) => Close();
        _tips.SetToolTip(btnClose, "Close the program. See you later.");
        Controls.Add(btnClose);

        Controls.Add(Theme.MakeLabel("Programmed by YawHackka", 5, 418, 180));

        SwitchMode(0);

        // Initial folder: --select-folder wins, else last chosen (same order as AutoIt)
        string? initial = !string.IsNullOrEmpty(selectedFolder) && Directory.Exists(selectedFolder)
            ? selectedFolder
            : SettingsStore.LastChoosedFolder;
        if (!string.IsNullOrEmpty(initial) && Directory.Exists(initial))
            LoadFolder(initial);

        // Wake-up calls from a second launch (single instance)
        SingleInstance.StartListening(folder =>
        {
            if (IsDisposed) return;
            try { BeginInvoke(() => ActivateFromSecondInstance(folder)); }
            catch { /* form is closing */ }
        });

        Shown += async (_, _) =>
        {
            await AnimateTitleAsync();

            // First run: show About once (AutoIt showed it when First_Time_Running)
            if (!IsDisposed && SettingsStore.Get("FirstRunShown") != "1")
            {
                SettingsStore.Set("FirstRunShown", "1");
                new AboutForm().ShowDialog(this);
            }
        };
        FormClosing += (_, _) =>
        {
            SettingsStore.Set("App_XPos", Location.X.ToString());
            SettingsStore.Set("App_YPos", Location.Y.ToString());
            SettingsStore.Set("App_Width", Width.ToString());
            SettingsStore.Set("App_Height", Height.ToString());
        };
    }

    /// <summary>
    /// _GUIEnhanceAnimateTitle($frm_Main, $App_Name) — SLIDE type (default):
    /// "Y" slides in from the right of the caption (100 spaces shrinking
    /// to 0), then the title builds up character by character, Sleep(5).
    /// See GuiEnhance.cs, ported from GUIEnhance.au3.
    /// </summary>
    private Task AnimateTitleAsync() =>
        GuiEnhance.AnimateTitleAsync(this, AppInfo.AppName);

    /// <summary>Second launch: bring this window to front (WinActivate) and load its folder.</summary>
    private void ActivateFromSecondInstance(string folder)
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Show();
        BringToFront();
        Activate();
        // TopMost toggle: reliably pulls the window forward on Windows
        TopMost = true;
        TopMost = false;

        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            LoadFolder(folder);
    }

    private const int BuildMenuHeight = 270;

    // ------------------------------------------------------------------ modes
    private DarkGroupBox BuildIconPanel(string title, string[] names,
        Func<int, string> iconPath, string buttonText, string buttonTip, Action buttonAction)
    {
        var group = new DarkGroupBox
        {
            Text = title,
            Location = new Point(240, 128),
            Size = new Size(249, 169),
            Visible = false,
        };

        int[] xs = { 10, 60, 109, 159, 209 };   // 250/300/349/399/449 - 240
        int[] ys = { 24, 59, 94 };              // 152/187/222 - 128
        for (int i = 0; i < names.Length; i++)
        {
            int idx = i;
            string path = iconPath(i);
            var tile = new HiQualityPictureBox
            {
                Location = new Point(xs[i % 5], ys[i / 5]),
                Size = new Size(32, 32),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                Image = IconFactory.LoadIconBitmap(path, 0, 64),
                Tag = path,
            };
            tile.Click += (_, _) => SelectTile(tile, path);
            _tips.SetToolTip(tile, names[idx]);
            _tiles.Add(tile);
            group.Controls.Add(tile);
        }

        var btn = new DarkButton
        {
            Text = buttonText,
            Location = new Point(143, 136),
            Size = new Size(100, 25),
        };
        btn.Click += (_, _) => buttonAction();
        _tips.SetToolTip(btn, buttonTip);
        group.Controls.Add(btn);
        return group;
    }

    private void SwitchMode(int mode)
    {
        for (int i = 0; i < 4; i++)
        {
            _modePanels[i].Visible = i == mode;
            _modeButtons[i].Selected = i == mode;
            _modeButtons[i].Invalidate();
        }
        // AutoIt re-read the folder's current icon on every mode switch
        string folder = _txtFolder.Text.Trim();
        if (_selectedIconPath == null && Directory.Exists(folder))
            RefreshFromFolder(folder, keepTextBoxes: true);
    }

    private void SelectTile(PictureBox tile, string iconPath)
    {
        if (_selectedTile != null) _selectedTile.BorderStyle = BorderStyle.None;
        _selectedTile = tile;
        tile.BorderStyle = BorderStyle.FixedSingle;
        _selectedIconPath = iconPath;
        SetPreview(IconFactory.LoadIconBitmap(iconPath));
    }

    // ----------------------------------------------------------------- folder
    private void BrowseFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Choose the folder you want to change icon",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
        };
        string current = _txtFolder.Text.Trim();
        if (Directory.Exists(current)) dlg.SelectedPath = current;
        else if (Directory.Exists(SettingsStore.LastChoosedFolder))
            dlg.SelectedPath = SettingsStore.LastChoosedFolder;

        if (dlg.ShowDialog(this) == DialogResult.OK)
            LoadFolder(dlg.SelectedPath);
    }

    private void LoadFolder(string folder)
    {
        _txtFolder.Text = folder;
        SettingsStore.LastChoosedFolder = folder;
        _selectedIconPath = null;
        ClearTileSelection();
        _txtCustomIcon.Text = "";
        _txtCustomImage.Text = "";
        RefreshFromFolder(folder, keepTextBoxes: false);
    }

    /// <summary>Read desktop.ini and fill preview + InfoTip/FolderName/CLSID.</summary>
    private void RefreshFromFolder(string folder, bool keepTextBoxes)
    {
        var info = DesktopIniService.Read(folder);
        string? iconFile = DesktopIniService.ResolveIconFile(folder, info);
        Bitmap? bmp = iconFile != null
            ? IconFactory.LoadIconBitmap(iconFile, info.IconIndex)
            : null;
        SetPreview(bmp ?? IconFactory.RenderDefaultFolder(256));

        if (!keepTextBoxes)
        {
            _txtInfoTip.Text = info.InfoTip;
            _txtFolderName.Text = info.LocalizedResourceName;
            _txtClsid.Text = info.Clsid;
        }
    }

    private void SetPreview(Bitmap? bmp)
    {
        var old = _preview.Image;
        _preview.Image = bmp ?? IconFactory.RenderDefaultFolder(256);
        old?.Dispose();
    }

    private void ClearTileSelection()
    {
        if (_selectedTile != null) _selectedTile.BorderStyle = BorderStyle.None;
        _selectedTile = null;
    }

    /// <summary>Validate target folder; shows the original warnings. Returns path or null.</summary>
    private string? RequireFolder()
    {
        string folder = _txtFolder.Text.Trim();
        if (folder.Length == 0)
        {
            Warn("You have not selected any folder\nto change folder icon.\nPlease choose one and try again.");
            Flash(_txtFolder);
            return null;
        }
        if (!Directory.Exists(folder))
        {
            Warn("The selected folder does not exist.!\nPlease choose one and try again.");
            Flash(_txtFolder);
            return null;
        }
        return folder;
    }

    private void Warn(string message)
    {
        if (_chkNoMsg.Checked) return;
        MsgBox.Show(16, "Warning!", message, 0, this); // _MsgBox(16, ...)
    }

    private void Done(string message)
    {
        if (_chkNoMsg.Checked) return;
        MsgBox.Show(64, "Done", message, 30, this); // _MsgBox(64, "Done", ..., 30, $frm_Main)
    }

    private void Flash(TextBox box)
    {
        var original = box.BackColor;
        box.BackColor = Color.FromArgb(0x8C, 0x2E, 0x2E);
        var timer = new System.Windows.Forms.Timer { Interval = 450 };
        timer.Tick += (_, _) => { box.BackColor = original; timer.Dispose(); };
        timer.Start();
        box.Focus();
    }

    // ------------------------------------------------------------- custom tab
    private void BrowseCustomIcon()
    {
        string startDir = Path.GetDirectoryName(SettingsStore.LastChoosedIcon) ?? "";
        if (!Directory.Exists(startDir))
            startDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        using var dlg = new OpenFileDialog
        {
            Title = "Choose Icon",
            InitialDirectory = startDir,
            Filter = "Icon (*.ico)|*.ico",
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            TrySelectIconFile(dlg.FileName);
    }

    private void TrySelectIconFile(string path)
    {
        if (!File.Exists(path) || !path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            Warn("Please add Icon File only.");
            return;
        }
        _txtCustomIcon.Text = path;
        _txtCustomImage.Text = "";
        _selectedIconPath = path;
        ClearTileSelection();
        SettingsStore.LastChoosedIcon = path;
        SetPreview(IconFactory.LoadIconBitmap(path));
    }

    private void BrowseCustomImage()
    {
        string startDir = Path.GetDirectoryName(SettingsStore.LastChoosedImage) ?? "";
        if (!Directory.Exists(startDir))
            startDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        using var dlg = new OpenFileDialog
        {
            Title = "Choose Image",
            InitialDirectory = startDir,
            Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff)|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff",
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _ = TrySelectImageFileAsync(dlg.FileName);
    }

    // Original: _GUI_Busy() while the dropped/browsed image is converted
    private async Task TrySelectImageFileAsync(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            GuiBusy();
            await Task.Run(() =>
            {
                if (File.Exists(AppInfo.TempIcon)) File.Delete(AppInfo.TempIcon);
                IconFactory.ImageToIco(path, AppInfo.TempIcon);
            });
            _txtCustomImage.Text = path;
            _txtCustomIcon.Text = "";
            _selectedIconPath = AppInfo.TempIcon;
            ClearTileSelection();
            SettingsStore.LastChoosedImage = path;
            SetPreview(IconFactory.LoadIconBitmap(AppInfo.TempIcon));
        }
        catch (Exception ex)
        {
            Warn("Could not convert that image to an icon.\n\n" + ex.Message);
        }
        finally { GuiReady(); }
    }

    /// <summary>Choose (CPL, DLL, EXE, ICL, OCX) → system icon picker → temp .ico.</summary>
    private void ChooseSystemResource()
    {
        using var chooser = new ChooseResourceForm();
        if (chooser.ShowDialog(this) != DialogResult.OK || chooser.ChosenEntry == null) return;

        var (folder, directFile) = ChooseResourceForm.Resolve(chooser.ChosenEntry, _txtFolder.Text.Trim());
        string? file = directFile != null && File.Exists(directFile) ? directFile : null;

        if (file == null)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Choose a file containing icon",
                InitialDirectory = Directory.Exists(folder) ? folder : null,
                Filter = "Files with Icon (*.cpl;*.dll;*.exe;*.icl;*.ocx)|*.cpl;*.dll;*.exe;*.icl;*.ocx|" +
                         "Control Panel Extension file (*.cpl)|*.cpl|" +
                         "Dynamic Link Library file (*.dll)|*.dll|" +
                         "Executable file (*.exe)|*.exe|" +
                         "Icon Library file (*.icl)|*.icl|" +
                         "OLE Control Extension file (*.ocx)|*.ocx",
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            file = dlg.FileName;
        }

        PickIconFromResource(file);
    }

    private void OpenMoreDesignIcons()
    {
        if (RequireFolder() == null) return;

        string icl = Path.Combine(AppContext.BaseDirectory,
            @"RES ICONS\Design Folders\MoreDesign_Icons.icl");
        if (!File.Exists(icl))
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Choose a file containing icon",
                Filter = "Icon Library (*.icl;*.dll;*.exe;*.cpl;*.ocx)|*.icl;*.dll;*.exe;*.cpl;*.ocx",
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            icl = dlg.FileName;
        }
        PickIconFromResource(icl);
    }

    private void PickIconFromResource(string file)
    {
        if (NativeMethods.CountIcons(file) == 0)
        {
            Warn(file + " has no icon resources!");
            return;
        }

        var picked = NativeMethods.ShowIconPicker(Handle, file);
        if (picked == null) return;
        var (pickedFile, index) = picked.Value;

        SettingsStore.LastChoosedRes = pickedFile;
        try
        {
            Cursor = Cursors.WaitCursor;
            if (!IconFactory.ExtractToIco(pickedFile, index, AppInfo.TempIcon))
            {
                Warn("Could not extract that icon.");
                return;
            }
            _txtCustomIcon.Text = $"{pickedFile},{index}";
            _txtCustomImage.Text = "";
            _selectedIconPath = AppInfo.TempIcon;
            ClearTileSelection();
            SetPreview(IconFactory.LoadIconBitmap(AppInfo.TempIcon));
            SwitchMode(0);
        }
        finally { Cursor = Cursors.Default; }
    }

    // ------------------------------------------------------- colour / template
    private void OpenIconThemeEditor()
    {
        if (RequireFolder() == null) return;
        using var editor = new IconThemeEditorForm();
        if (editor.ShowDialog(this) != DialogResult.OK || editor.ResultIconPath == null) return;

        _selectedIconPath = editor.ResultIconPath;
        _txtCustomIcon.Text = editor.ResultIconPath;
        _txtCustomImage.Text = "";
        ClearTileSelection();
        SetPreview(IconFactory.LoadIconBitmap(editor.ResultIconPath));
    }

    private void OpenTemplateChooser()
    {
        using var chooser = new TemplateChooserForm();
        if (chooser.ShowDialog(this) != DialogResult.OK || chooser.ResultIconPath == null) return;

        _selectedIconPath = chooser.ResultIconPath;
        ClearTileSelection();
        SetPreview(IconFactory.LoadIconBitmap(chooser.ResultIconPath));
    }

    // _GUI_Busy / _GUI_Ready: show/hide the loading GIF
    private void GuiBusy()
    {
        _preview.Visible = false; // hide current icon while loading
        _picLoading.Visible = true;
        _picLoading.BringToFront();
        Cursor = Cursors.WaitCursor;
        Refresh();
    }

    private void GuiReady()
    {
        _picLoading.Visible = false;
        _preview.Visible = true;
        Cursor = Cursors.Default;
    }

    // ------------------------------------------------------------ apply/restore
    private async Task ApplyAsync()
    {
        string? folder = RequireFolder();
        if (folder == null) return;

        string infoTip = _txtInfoTip.Text.Trim();
        string folderName = _txtFolderName.Text.Trim();
        string clsid = _txtClsid.Text.Trim();
        var existing = DesktopIniService.Read(folder);

        bool nothingChanged = _selectedIconPath == null
            && infoTip == existing.InfoTip
            && folderName == existing.LocalizedResourceName
            && clsid == existing.Clsid;
        if (nothingChanged)
        {
            Done("Nothing changed.");
            return;
        }

        try
        {
            GuiBusy();
            string? iconPath = _selectedIconPath;
            string? installedIcon = await Task.Run(() =>
                DesktopIniService.Apply(folder, iconPath, infoTip, folderName, clsid));
            SettingsStore.LastChoosedFolder = folder;
            SettingsStore.LastApplyFolder = folder;
            if (_selectedIconPath != null && _selectedIconPath != AppInfo.TempIcon)
                SettingsStore.LastChoosedIcon = _selectedIconPath;

            _selectedIconPath = null;
            ClearTileSelection();
            // Show the icon just applied (read back from the folder).
            // Re-reading desktop.ini here could fall back to default if
            // the shell rewrote it; the installed file is the truth.
            if (installedIcon != null && File.Exists(installedIcon))
                SetPreview(IconFactory.LoadIconBitmap(installedIcon));
            else
                RefreshFromFolder(folder, keepTextBoxes: false);
            Done("The folder icon has been successfully changed.");
        }
        catch (Exception ex)
        {
            Warn("Failed to change folder icon.\n\n" + ex.Message);
        }
        finally { GuiReady(); }
    }

    private async Task RestoreDefaultAsync()
    {
        string? folder = RequireFolder();
        if (folder == null) return;

        if (!File.Exists(Path.Combine(folder, "desktop.ini")))
        {
            Done("This folder is already using the default icon.");
            return;
        }

        try
        {
            GuiBusy();
            await Task.Run(() => DesktopIniService.RestoreDefault(folder));
            SettingsStore.LastApplyFolder = folder;
            _selectedIconPath = null;
            ClearTileSelection();
            _txtCustomIcon.Text = "";
            _txtCustomImage.Text = "";
            _txtInfoTip.Text = "";
            _txtFolderName.Text = "";
            _txtClsid.Text = "";
            SetPreview(IconFactory.RenderDefaultFolder(256));
            Done("The folder icon was successfully restored.");
        }
        catch (Exception ex)
        {
            Warn("Failed to restore folder icon.\n\n" + ex.Message);
        }
        finally { GuiReady(); }
    }

    // -------------------------------------------------------------------- menu
    /// <summary>Register/unregister runs PowerShell for seconds while
    /// GuiBusy only shows the spinner - the menu can be reopened and a
    /// second operation started on top of the first, interleaving
    /// register/unregister. This guard makes the four items exclusive.</summary>
    private bool TryBeginMenuOp()
    {
        if (_menuOpRunning) return false;
        _menuOpRunning = true;
        return true;
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip
        {
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            ShowImageMargin = false,
            Renderer = DarkMode.MenuRenderer,
        };

        var rebuild = new ToolStripMenuItem("Rebuild shell icon cache");
        rebuild.Click += async (_, _) =>
        {
            GuiBusy(); // loading GIF, like the original
            await Task.Run(NativeMethods.RebuildIconCache);
            GuiReady();
            Done("Shell icon cache rebuilt.");
        };
        menu.Items.Add(rebuild);
        menu.Items.Add(new ToolStripSeparator());

        var explorerMenu = new ToolStripMenuItem("Explorer Context Menu");
        // Only one menu at a time: registering one unregisters the
        // other first, or the classic menu shows two entries.
        var install = new ToolStripMenuItem("Register Classic Menu (Win 7 to 10)");
        // Original: _GUI_Busy() + Sleep(500) around install/uninstall
        install.Click += async (_, _) =>
        {
            if (!TryBeginMenuOp()) return;
            try
            {
                GuiBusy();
                await Task.Run(ShellRegistrationService.Unregister);
                await Task.Run(ContextMenuService.Install);
                await Task.Delay(500);
                Done("Classic menu was successfully registered");
            }
            catch (Exception ex) { Warn("An error occurred while registering the classic menu\n\n" + ex.Message); }
            finally { _menuOpRunning = false; GuiReady(); }
        };
        var uninstall = new ToolStripMenuItem("Unregister Classic Menu (Win 7 to 10)");
        uninstall.Click += async (_, _) =>
        {
            if (!TryBeginMenuOp()) return;
            try
            {
                GuiBusy();
                await Task.Run(ContextMenuService.Uninstall);
                await Task.Delay(500);
                Done("Classic menu was successfully unregistered");
            }
            catch (Exception ex) { Warn("An error occurred while unregistering the classic menu\n\n" + ex.Message); }
            finally { _menuOpRunning = false; GuiReady(); }
        };
        explorerMenu.DropDownItems.Add(install);
        explorerMenu.DropDownItems.Add(uninstall);
        explorerMenu.DropDownItems.Add(new ToolStripSeparator());
        var registerShell = new ToolStripMenuItem("Register Modern Menu (Win 11)");
        registerShell.Click += async (_, _) =>
        {
            if (!TryBeginMenuOp()) return;
            try
            {
                GuiBusy();
                // Check Windows 11 / Developer Mode / files BEFORE
                // removing the classic menu, or a known failure
                // leaves no menu at all.
                await Task.Run(ShellRegistrationService.EnsureCanRegister);
                await Task.Run(ContextMenuService.Uninstall);
                await Task.Run(ShellRegistrationService.Register);
                Done("Modern menu was successfully registered.\n\nRestart Explorer if it does not appear yet.");
            }
            catch (Exception ex) { Warn("An error occurred while registering the modern menu\n\n" + ex.Message); }
            finally { _menuOpRunning = false; GuiReady(); }
        };
        var unregisterShell = new ToolStripMenuItem("Unregister Modern Menu (Win 11)");
        unregisterShell.Click += async (_, _) =>
        {
            if (!TryBeginMenuOp()) return;
            try
            {
                GuiBusy();
                await Task.Run(ShellRegistrationService.Unregister);
                Done("Modern menu was successfully unregistered.");
            }
            catch (Exception ex) { Warn("An error occurred while unregistering the modern menu\n\n" + ex.Message); }
            finally { _menuOpRunning = false; GuiReady(); }
        };
        explorerMenu.DropDownItems.Add(registerShell);
        explorerMenu.DropDownItems.Add(unregisterShell);
        menu.Items.Add(explorerMenu);
        menu.Items.Add(new ToolStripSeparator());

        var infoTipItem = new ToolStripMenuItem("InfoTip");
        infoTipItem.Click += (_, _) => ShowInfoRow(InfoRow.InfoTip);
        menu.Items.Add(infoTipItem);

        // Folder Name is typed directly in the bottom box (any plain
        // text works as LocalizedResourceName), so no chooser dialog;
        // only CLSID still needs its preset list.
        var folderNameItem = new ToolStripMenuItem("Folder Name");
        folderNameItem.Click += (_, _) => ShowInfoRow(InfoRow.FolderName);
        menu.Items.Add(folderNameItem);

        var clsidItem = new ToolStripMenuItem("CLSID Name");
        clsidItem.Click += (_, _) =>
        {
            using var dlg = new PresetChooserForm("CLSID Name", ClsidPresets, _txtClsid.Text.Trim());
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _txtClsid.Text = dlg.ResultValue;
                ShowInfoRow(InfoRow.Clsid);
            }
        };
        menu.Items.Add(clsidItem);
        menu.Items.Add(new ToolStripSeparator());

        // USkin theme switching (_USkin_LoadSkin), like SampleControls.au3
        var loadSkin = new ToolStripMenuItem("Load Skin (.msstyles)...");
        loadSkin.Click += (_, _) =>
        {
            if (!SkinManager.Active)
            {
                Warn("USkin theme engine is not active.\n\n" +
                     "Diagnostics log:\n" + SkinManager.LogPath);
                return;
            }
            using var dlg = new OpenFileDialog
            {
                Title = "Choose Skin file",
                Filter = "Microsoft Style Skin (*.msstyles)|*.msstyles",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                if (!SkinManager.LoadSkin(dlg.FileName))
                    Warn("Failed to load that skin.");
                Invalidate(true);
            }
        };
        menu.Items.Add(loadSkin);

        var defaultSkin = new ToolStripMenuItem("Restore Default Skin");
        defaultSkin.Click += (_, _) =>
        {
            if (SkinManager.Active && SkinManager.RestoreDefaultSkin())
                Invalidate(true);
        };
        menu.Items.Add(defaultSkin);

        var skinLog = new ToolStripMenuItem("Open Skin Log");
        skinLog.Click += (_, _) =>
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = SkinManager.LogPath,
                    UseShellExecute = true,
                });
            }
            catch { Warn("No skin log yet."); }
        };
        menu.Items.Add(skinLog);
        menu.Items.Add(new ToolStripSeparator());

        var magicWand = new ToolStripMenuItem("GDI Magic Wand [ Comming soon! ]");
        magicWand.Click += (_, _) =>
            MsgBox.Show(32, "Info", "This function is under the construction..", 0, this);
        menu.Items.Add(magicWand);

        foreach (ToolStripItem item in menu.Items) StyleMenuItem(item);
        return menu;
    }

    private static void StyleMenuItem(ToolStripItem item)
    {
        item.BackColor = Theme.Panel;
        item.ForeColor = Theme.Text;
        if (item is ToolStripMenuItem mi)
            foreach (ToolStripItem sub in mi.DropDownItems) StyleMenuItem(sub);
    }

    private void ShowInfoRow(InfoRow row)
    {
        _infoRow = row;
        _lblInfoRow.Text = row switch
        {
            InfoRow.FolderName => "Folder Name",
            InfoRow.Clsid => "CLSID",
            _ => "InfoTip",
        };
        // Original label widths: InfoTip/CLSID 47, Folder Name 76 —
        // wider than that overlaps the input box.
        _lblInfoRow.Width = row == InfoRow.FolderName ? 76 : 47;
        _txtInfoTip.Visible = row == InfoRow.InfoTip;
        _txtFolderName.Visible = row == InfoRow.FolderName;
        _txtClsid.Visible = row == InfoRow.Clsid;
        (_txtInfoTip.Visible ? _txtInfoTip : _txtFolderName.Visible ? _txtFolderName : _txtClsid).Focus();
    }

    // --------------------------------------------------------------- drag/drop
    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        string path = files[0];
        var point = PointToClient(new Point(e.X, e.Y));

        bool overCustomIcon = _modePanels[0].Visible &&
            new Rectangle(240, 128, 249, 105).Contains(point);
        bool overCustomImage = _modePanels[0].Visible &&
            new Rectangle(240, 241, 249, 56).Contains(point);

        if (overCustomIcon)
        {
            if (Directory.Exists(path)) Warn("Folders are not allow in here.\nPlease drag only \"File\"");
            else TrySelectIconFile(path);
            return;
        }
        if (overCustomImage)
        {
            if (Directory.Exists(path)) Warn("Folders are not allow in here.\nPlease drag only \"File\"");
            else _ = TrySelectImageFileAsync(path);
            return;
        }

        // Folder Location / Preview area
        if (Directory.Exists(path))
        {
            LoadFolder(path);
        }
        else if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            SwitchMode(0);
            TrySelectIconFile(path);
        }
        else if (IsImageFile(path))
        {
            SwitchMode(0);
            _ = TrySelectImageFileAsync(path);
        }
        else
        {
            Warn("Files are not allow in here.\nPlease drag only \"Folder\".");
        }
    }

    private static bool IsImageFile(string path) =>
        new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff" }
            .Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
}
