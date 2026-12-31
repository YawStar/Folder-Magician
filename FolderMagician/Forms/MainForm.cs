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
    };

    private enum InfoRow { InfoTip, FolderName, Clsid }

    /// <summary>Extra window height so the Folders list can show four rows.</summary>
    private const int ExtraH = 60;

    /// <summary>
    /// The big "YawStar Folder Magician" banner. Off: the window title bar
    /// already says the name, and the window becomes 45px shorter.
    /// Set to true to bring the banner back.
    /// </summary>
    private const bool ShowBanner = false;
    private const int BannerH = 45;

    private readonly HintTextBox _txtFolder;
    private readonly HintTextBox _txtCustomIcon;
    private readonly HintTextBox _txtCustomImage;
    private readonly HintTextBox _txtInfoTip;
    private readonly HintTextBox _txtFolderName;
    private readonly HintTextBox _txtClsid;
    private readonly Label _lblInfoRow;
    private readonly PictureBox _preview;
    private readonly LoadingSpinner _picLoading;
    private readonly CheckBox _chkNoMsg;
    private readonly ToolTip _tips = new();
    private readonly ModeButton[] _modeButtons = new ModeButton[4];
    private readonly Control[] _modePanels = new Control[4];
    private readonly List<IconTile> _tiles = new();

    private string? _selectedIconPath;
    private FolderListView? _lstBatch;
    private FolderPanel? _folderPanel;
    private Label? _lblFolders;
    private CapsuleBar? _capsule;
    private bool _applyToSubfolders = SettingsStore.ApplyToSubfolders;   // menu: Apply to All Subfolders (checked = Apply also covers subfolders)
    private DarkButton? _btnApply; private DarkButton? _btnRestore;
    private readonly List<string> _batchFolders = new();   // $Target_IconPath — icon waiting to be applied
    private IconTile? _selectedTile;
    private InfoRow _infoRow = InfoRow.InfoTip;
    private bool _menuOpRunning; // one register/unregister at a time

    public MainForm(string? selectedFolder)
    {
        // Caption starts empty and types itself in on Shown,
        // like _GUIEnhanceAnimateTitle($frm_Main, $App_Name)
        Text = "";
        ClientSize = Theme.IsLight ? new Size(AppInfo.AppWidth + 12, AppInfo.AppHeight + 18) : new Size(AppInfo.AppWidth, AppInfo.AppHeight);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        TopMost = SettingsStore.AlwaysOnTop;
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        DragLeave += (_, _) => { if (_folderPanel != null) _folderPanel.DropHint = false; };

        // Restore window position ($XYPos), else centre
        int x = SettingsStore.GetInt("App_XPos", -1);
        int y = SettingsStore.GetInt("App_YPos", -1);
        if (x >= 0 && y >= 0 && Screen.AllScreens.Any(s => s.WorkingArea.Contains(x + 40, y + 20)))
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(x, y);
        }
        else StartPosition = FormStartPosition.CenterScreen;

        // ---- Title picture (big cyan banner; see ShowBanner) ----
        if (ShowBanner) Controls.Add(new TitleLabel { Location = new Point(2, 0), Size = new Size(490, 45) });

        // ---- Folder Location ----
        // Rounded card; also shows the drag-over outline and the red
        // "no folder selected" flash (see FolderPanel).
        var grpFolder = new FolderPanel
        {
            Location = new Point(5, 48),
            Size = new Size(484, 65 + ExtraH),
        };
        _folderPanel = grpFolder;
        var lblFolders = Theme.MakeLabel("Folders", 10, 4, 120);
        lblFolders.ForeColor = Theme.MutedText;
        _lblFolders = lblFolders;
        grpFolder.Controls.Add(lblFolders);
        _txtFolder = Theme.MakeTextBox(8, 24, 394);
        _txtFolder.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && Directory.Exists(_txtFolder.Text.Trim()))
                LoadFolder(_txtFolder.Text.Trim());
        };
        _txtFolder.Visible = false;
        grpFolder.Controls.Add(_txtFolder);

        // Target folder list
        _lstBatch = new FolderListView { Location = new Point(8, 29), Size = new Size(468, 90) };
        _lstBatch.RemoveRequested += index =>
        {
            if (index >= 0 && index < _batchFolders.Count)
            {
                _batchFolders.RemoveAt(index);
                UpdateBatchUi();
            }
        };
        _lstBatch.BrowseRequested += BrowseFolder;
        grpFolder.List = _lstBatch; // drag-over state is shown by the list too
        grpFolder.Controls.Add(_lstBatch);

        // "+ Add | Clear all" capsule (right-click / Down on "+ Add" = more options)
        _capsule = new CapsuleBar(
            new[] { Strings.T("Add", "ထည့်မည်"), Strings.T("Clear all", "ရှင်းမည်") },
            new[] { 0.46f, 0.54f },
            new[] { "Add a target folder (Ctrl+O). Right-click for more options.", "Remove every folder from the list." })
        {
            Location = new Point(329, 4),
            Size = new Size(147, 22),
        };
        _capsule.PlusIconSegment = 0; // "Add" has a drawn + icon
        _capsule.BrushIconSegment = 1; // "Clear all" has a drawn brush icon
        _capsule.SetEnabled(1, false);
        _capsule.SegmentClick += i =>
        {
            if (i == 0) BrowseFolder();
            else { _batchFolders.Clear(); UpdateBatchUi(); }
        };
        _capsule.SegmentContext += i => { if (i == 0) ShowAddMenu(_capsule); };
        grpFolder.Controls.Add(_capsule);
        Controls.Add(grpFolder);

        // ---- Mode buttons (left column) ----
        string[] modeTips = { "Custom", "Color Folder", "Designed Folder", "Personal" };
        string[] modeLabels = { "Custom", "Color", "Design", "Personal" };
        int[] modeY = { 128, 179, 230, 281 };
        for (int i = 0; i < 4; i++)
        {
            int mode = i;
            var btn = new ModeButton
            {
                Mode = i,
                Caption = modeLabels[i],
                AccessibleName = modeTips[i],
                Image = AppIcons.Bitmap(AppIcons.ModeIcon(i), 32),
                ImageAlign = ContentAlignment.MiddleCenter,
                Location = new Point(8, modeY[i]),
                Size = new Size(65, 48),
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
            Card = Theme.IsLight,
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
            Text = "  Custom Icon / Image  ",
            Card = Theme.IsLight,
            Location = new Point(0, 0),
            Size = new Size(249, 169),
        };
        _txtCustomIcon = Theme.MakeTextBox(10, 46, 192);
        _txtCustomIcon.Hint = Strings.T("Pick or drop an .ico / image", ".ico / ပုံ ရွေးပါ သို့မဟုတ် ဆွဲထည့်ပါ");
        _txtCustomIcon.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { string t = _txtCustomIcon.Text.Trim(); if (t.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) TrySelectIconFile(t); else _ = TrySelectImageFileAsync(t); }
        };
        var btnBrowseIcon = new DarkButton { Text = "...", Location = new Point(206, 45), Size = new Size(33, 25) };
        btnBrowseIcon.Click += (_, _) => BrowseCustomIcon();
        _tips.SetToolTip(btnBrowseIcon, "Browse an icon that you want to use.");
        var btnChooseRes = new DarkButton
        {
            Text = Strings.T("Choose (CPL, DLL, EXE, ICL, OCX)", "ရွေးရန် (CPL, DLL, EXE, ICL, OCX)"),
            Location = new Point(10, 90),
            Size = new Size(229, 34),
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
        _txtCustomImage.Hint = Strings.T("Pick or drop an image", "ပုံ ရွေးပါ သို့မဟုတ် ဆွဲထည့်ပါ");
        _txtCustomImage.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) _ = TrySelectImageFileAsync(_txtCustomImage.Text.Trim());
        };
        var btnBrowseImage = new DarkButton { Text = "...", Location = new Point(208, 21), Size = new Size(35, 24) };
        btnBrowseImage.Click += (_, _) => BrowseCustomImage();
        _tips.SetToolTip(btnBrowseImage, "Browse an image that you want to use.");
        grpCustomImage.Controls.Add(_txtCustomImage);
        grpCustomImage.Controls.Add(btnBrowseImage);
        grpCustomImage.Visible = false;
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
            Text = Strings.T("Restore Default", "မူလအတိုင်း ပြန်ထားမည်"),
            Location = new Point(240, 307),
            Size = new Size(249, 31),
        };
        btnRestore.Click += async (_, _) => await RestoreDefaultAsync();
        _tips.SetToolTip(btnRestore, "Restore to default for current selected folder");
        _btnRestore = btnRestore; btnRestore.Enabled = false;
        Controls.Add(btnRestore);

        _chkNoMsg = new CheckBox
        {
            Text = Strings.T("Hide Message", "Message မပြပါနဲ့"),
            Location = new Point(80, 312),
            AutoSize = true,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            Checked = SettingsStore.NoMsg,
        };
        _chkNoMsg.CheckedChanged += (_, _) => SettingsStore.NoMsg = _chkNoMsg.Checked;
        _tips.SetToolTip(_chkNoMsg, "Hide the \"Done\" message. Warnings and errors still show.");
        Controls.Add(_chkNoMsg);

        // ---- InfoTip / Folder Name / CLSID row ----
        var grpInfo = new DarkGroupBox { Card = Theme.IsLight, Location = new Point(5, 344), Size = new Size(484, 43) };
        _lblInfoRow = Theme.MakeLabel("InfoTip", 11, 17, 47); // $lbl_main_InfoTip 16,361,47,20
        _txtInfoTip = Theme.MakeTextBox(64, 13, 415);
        _txtInfoTip.Hint = Strings.T("Tooltip shown when you hover the folder (optional)", "Folder ပေါ်ရောက်ချိန် ပြမည့် စာသား (ရွေးချယ်ခွင့်)");
        _txtFolderName = Theme.MakeTextBox(87, 13, 392);
        _txtFolderName.Hint = Strings.T("Name Explorer shows (the folder is not renamed)", "Explorer တွင် ပြမည့်အမည် (Folder အမည် မပြောင်းပါ)");
        _txtClsid = Theme.MakeTextBox(64, 13, 415);
        _txtClsid.Hint = Strings.T("Use Menu > CLSID Name to pick a preset", "Menu > CLSID Name မှ ရွေးပါ");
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

        var btnMenu = new DarkButton { Text = "Menu", Location = new Point(207, 395), Size = new Size(90, 33) };
        btnMenu.Click += (_, _) =>
        {
            var menu = BuildMenu();
            menu.Show(btnMenu, new Point(0, -menu.PreferredSize.Height));
        };
        Controls.Add(btnMenu);

        var btnApply = new DarkButton { Enabled = false, Primary = true, Text = Strings.T("Apply", "အသုံးပြုမည်"), Location = new Point(303, 395), Size = new Size(90, 33) };
        btnApply.Click += async (_, _) => await ApplyAsync();
        _tips.SetToolTip(btnApply, "Apply current configuration to selected folder. (Ctrl+Enter)");
        btnApply.AccessibleName = "Apply";
        btnApply.TabIndex = 10;
        _btnApply = btnApply;
        Controls.Add(btnApply);
        KeyPreview = true;
        KeyDown += async (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter) await ApplyAsync();
            else if (e.Control && e.KeyCode == Keys.O) { e.SuppressKeyPress = true; BrowseFolder(); }
            else if (e.Control && e.KeyCode == Keys.Z)
            {
                string f = _batchFolders.Count > 1 ? _batchFolders[0] : _txtFolder.Text.Trim();
                if (f.Length > 0) DesktopIniService.UndoLast(f);
            }
        };

        var btnClose = new DarkButton { Text = Strings.T("Close", "ပိတ်မည်"), Location = new Point(399, 395), Size = new Size(90, 33) };
        btnClose.Click += (_, _) => Close();
        _tips.SetToolTip(btnClose, "Close the program. See you later.");
        Controls.Add(btnClose);

        // var lblCredit = Theme.MakeLabel("Programmed by YawHackka", 8, 418, 165);
        // lblCredit.ForeColor = Theme.MutedText;
        // lblCredit.Font = Theme.UiFont(8.5f);
        // Controls.Add(lblCredit);

        // Everything under the Folders card moves down by ExtraH
        foreach (Control c in Controls)
            if (c != grpFolder && c is not TitleLabel && c.Top >= 100)
                c.Top += ExtraH;
        ClientSize = new Size(ClientSize.Width, ClientSize.Height + ExtraH);

        // No banner: pull everything up into the freed space
        if (!ShowBanner)
        {
            foreach (Control c in Controls) c.Top -= BannerH;
            ClientSize = new Size(ClientSize.Width, ClientSize.Height - BannerH);
        }

        SwitchMode(0);

        // Initial folder: --select-folder wins; otherwise restore the whole
        // remembered list (Patch 194). A saved-but-empty list means the user
        // cleared it, so the old single LastChoosedFolder must not come back;
        // it is only used for installs from before the list existed.
        if (!string.IsNullOrEmpty(selectedFolder) && Directory.Exists(selectedFolder))
        {
            LoadFolder(selectedFolder);
        }
        else
        {
            // '|' cannot appear in a Windows path, and unlike '\n' it also
            // survives portable mode's line-based settings.ini.
            string saved = SettingsStore.Get("LastChoosedFolders", "\0missing");
            foreach (string f in saved.Split(new[] { '|', '\n' }))
                if (Directory.Exists(f) && !_batchFolders.Contains(f)) _batchFolders.Add(f);
            if (_batchFolders.Count > 0)
            {
                string last = SettingsStore.LastChoosedFolder;
                LoadFolder(_batchFolders.Contains(last) ? last : _batchFolders[0], keepBatch: true);
            }
            else if (saved == "\0missing" && Directory.Exists(SettingsStore.LastChoosedFolder))
                LoadFolder(SettingsStore.LastChoosedFolder);
            else
                UpdateBatchUi(); // cleared / all missing: show the empty list
        }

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
            if (!IsDisposed && SettingsStore.AutoUpdateCheck && !AppInfo.IsStorePackaged)
            {
                try
                {
                    var info = await UpdateService.CheckAsync();
                    if (!IsDisposed && info != null && UpdateService.IsNewer(info))
                        MsgBox.Show(64, "Update Available", $"Version {info.Tag} is available.\n\nOpen Menu > About > Check for Update to install it.", 0, this);
                }
                catch { }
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
        TopMost = SettingsStore.AlwaysOnTop;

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
            Card = Theme.IsLight,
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
            // 34x34 tile around the 32px icon: leaves room for the hover /
            // selected ring without moving the icon from its original spot.
            var tile = new IconTile
            {
                Location = new Point(xs[i % 5] - 1, ys[i / 5] - 1),
                Size = new Size(34, 34),
                Image = IconFactory.LoadIconBitmap(path, 0, 64),
                Tag = path,
                AccessibleName = names[idx],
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

    private void SelectTile(IconTile tile, string iconPath)
    {
        if (_selectedTile != null) _selectedTile.Selected = false;
        _selectedTile = tile;
        tile.Selected = true;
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

        if (dlg.ShowDialog(this) == DialogResult.OK) { if (!_batchFolders.Contains(dlg.SelectedPath)) _batchFolders.Add(dlg.SelectedPath); LoadFolder(dlg.SelectedPath, keepBatch: true); }
    }

    /// <summary>Add several folders at once; the last one becomes the previewed folder.</summary>
    private void AddFolders(IEnumerable<string> folders)
    {
        string? last = null;
        foreach (string f in folders)
        {
            if (!Directory.Exists(f)) continue;
            if (!_batchFolders.Contains(f)) _batchFolders.Add(f);
            last = f;
        }
        if (last != null) LoadFolder(last, keepBatch: true);
    }

    private void ShowAddMenu(Control anchor)
    {
        var menu = new ContextMenuStrip
        {
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            ShowImageMargin = false,
            Renderer = DarkMode.MenuRenderer,
        };
        menu.Closed += (_, _) => menu.BeginInvoke(new Action(menu.Dispose));

        var addOne = new ToolStripMenuItem(Strings.T("Add Folder…", "Folder ထည့်မည်…")) { ShortcutKeyDisplayString = "Ctrl+O" };
        addOne.Click += (_, _) => BrowseFolder();

        var addSubs = new ToolStripMenuItem(Strings.T("Add All Subfolders of a Folder…", "Folder တစ်ခုရဲ့ Subfolder အားလုံး ထည့်မည်…"));
        addSubs.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Choose a folder: every folder directly inside it will be added",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false,
            };
            if (Directory.Exists(SettingsStore.LastChoosedFolder)) dlg.SelectedPath = SettingsStore.LastChoosedFolder;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            string[] subs;
            try { subs = Directory.GetDirectories(dlg.SelectedPath); }
            catch { MsgBox.Show(48, "Warning", "Cannot read that folder.", 0, this); return; }
            if (subs.Length == 0) { MsgBox.Show(64, "Info", "That folder has no subfolders.", 0, this); return; }
            AddFolders(subs);
        };

        var paste = new ToolStripMenuItem(Strings.T("Paste Folder Path", "Folder လမ်းကြောင်း Paste လုပ်မည်"));
        string clip = "";
        try { if (Clipboard.ContainsText()) clip = Clipboard.GetText().Trim().Trim('"'); } catch { /* clipboard busy */ }
        paste.Enabled = clip.Length > 0 && Directory.Exists(clip);
        paste.Click += (_, _) => AddFolders(new[] { clip });

        menu.Items.AddRange(new ToolStripItem[] { addOne, addSubs, new ToolStripSeparator(), paste });
        menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    private void UpdateBatchUi()
    {
        _lstBatch?.SetItems(_batchFolders);
        bool has = _batchFolders.Count > 0;
        if (_lblFolders != null)
            _lblFolders.Text = _batchFolders.Count > 0 ? $"Folders ({_batchFolders.Count})" : "Folders";
        _capsule?.SetEnabled(1, has);
        if (_btnApply != null)
        {
            _btnApply.Enabled = has;
            string apply = Strings.T("Apply", "အသုံးပြုမည်");
            _btnApply.Text = _batchFolders.Count > 1 ? $"{apply} ({_batchFolders.Count})" : apply;
        }
        if (_btnRestore != null) _btnRestore.Enabled = has;
        if (!has) _txtFolder.Text = "";
        else if (_batchFolders.Count == 1) _txtFolder.Text = _batchFolders[0];
        SettingsStore.Set("LastChoosedFolders", string.Join("|", _batchFolders));
    }

    private void LoadFolder(string folder, bool keepBatch = false)
    {
        if (!keepBatch) { _batchFolders.Clear(); _batchFolders.Add(folder); }
        _txtFolder.Text = folder;
        UpdateBatchUi();
        if (_btnApply != null) _btnApply.Enabled = true;
        if (_btnRestore != null) _btnRestore.Enabled = true;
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
        if (_selectedTile != null) _selectedTile.Selected = false;
        _selectedTile = null;
    }

    /// <summary>Validate target folder; shows the original warnings. Returns path or null.</summary>
    private string? RequireFolder()
    {
        string folder = _batchFolders.Count >= 1 ? _batchFolders[0] : _txtFolder.Text.Trim();
        if (folder.Length == 0)
        {
            Warn("You have not selected any folder\nto change folder icon.\nPlease choose one and try again.");
            _folderPanel?.Flash();
            return null;
        }
        if (!Directory.Exists(folder))
        {
            Warn("The selected folder does not exist.\nPlease choose one and try again.");
            _folderPanel?.Flash();
            return null;
        }
        if (DesktopIniService.IsSystemFolder(folder))
        {
            int answer = MsgBox.Show(52, "Warning!",
                "This is a system folder:\n" + folder +
                "\n\nChanging its icon settings can affect Windows. Continue?",
                0, this);
            if (answer != 6) return null; // not Yes
        }
        return folder;
    }



    private void Warn(string message)
    {
        // Errors always show; "Don't show message" only hides Done.
        MsgBox.Show(16, "Warning!", message, 0, this); // _MsgBox(16, ...)
    }

    private void Done(string message)
    {
        if (_chkNoMsg.Checked) return;
        MsgBox.Show(64, "Done", message, 30, this); // _MsgBox(64, "Done", ..., 30, $frm_Main)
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
            Filter = "Icon / Image|*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.heic;*.heif",
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        { if (dlg.FileName.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) TrySelectIconFile(dlg.FileName); else _ = TrySelectImageFileAsync(dlg.FileName); }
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
            Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff;*.webp;*.heic;*.heif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff;*.webp;*.heic;*.heif",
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
            string tempIcon = AppInfo.NewTempIcon();
            await Task.Run(() => IconFactory.ImageToIco(path, tempIcon));
            _txtCustomImage.Text = path;
            _txtCustomIcon.Text = "";
            _selectedIconPath = tempIcon;
            ClearTileSelection();
            SettingsStore.LastChoosedImage = path;
            SetPreview(IconFactory.LoadIconBitmap(tempIcon));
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
            string tempIcon = AppInfo.NewTempIcon();
            if (!IconFactory.ExtractToIco(pickedFile, index, tempIcon))
            {
                Warn("Could not extract that icon.");
                return;
            }
            _txtCustomIcon.Text = $"{pickedFile},{index}";
            _txtCustomImage.Text = "";
            _selectedIconPath = tempIcon;
            ClearTileSelection();
            SetPreview(IconFactory.LoadIconBitmap(tempIcon));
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
        _lstBatch?.ReloadIcons(); // rows show each folder's new icon
        _picLoading.Visible = false;
        _preview.Visible = true;
        Cursor = Cursors.Default;
    }

    // ------------------------------------------------------------ apply/restore
    /// <summary>The given folders plus the folders directly inside each (hidden+system ones such as $RECYCLE.BIN are skipped).</summary>
    private static List<string> WithSubfolders(IEnumerable<string> parents)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string parent in parents)
        {
            if (seen.Add(parent)) result.Add(parent);
            string[] subs;
            try { subs = Directory.GetDirectories(parent); }
            catch { continue; } // no access: just the folder itself
            foreach (string sub in subs)
            {
                try
                {
                    var attr = File.GetAttributes(sub);
                    if ((attr & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System)
                        && !File.Exists(Path.Combine(sub, "desktop.ini")))
                        continue;
                }
                catch { continue; }
                if (seen.Add(sub)) result.Add(sub);
            }
        }
        return result;
    }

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
            var targets = _batchFolders.Count >= 1 ? _batchFolders.ToList() : new List<string> { folder };
            if (_applyToSubfolders) targets = WithSubfolders(targets);
            int failed = 0;
            string? firstError = null;
            string? installedIcon = await Task.Run(() =>
            {
                string? last = null;
                NativeMethods.BeginShellBatch(); // notify Explorer once, after the last folder
                try
                {
                    foreach (string t in targets)
                        try { last = DesktopIniService.Apply(t, iconPath, infoTip, folderName, clsid); }
                        catch (Exception ex) { failed++; firstError ??= ex.Message; }
                }
                finally { NativeMethods.EndShellBatch(); }
                return last;
            });
            SettingsStore.LastChoosedFolder = folder;
            SettingsStore.LastApplyFolder = folder;
            if (_selectedIconPath != null && !_selectedIconPath.Contains("~Temp_Icon"))
                SettingsStore.LastChoosedIcon = _selectedIconPath;

            _selectedIconPath = null;
            ClearTileSelection();
            // Show the icon just applied (read back from the folder).
            // Re-reading desktop.ini here could fall back to default if
            // the shell rewrote it; the installed file is the truth.
            // Only a real .ico can be loaded without an icon index. For
            // anything else (a CLSID's imageres.dll,-54 ...) read the folder
            // back, which keeps the index; loading the dll at index 0 gave a
            // blank preview after applying a CLSID.
            if (installedIcon != null && installedIcon.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)
                && File.Exists(installedIcon))
                SetPreview(IconFactory.LoadIconBitmap(installedIcon));
            else
                RefreshFromFolder(folder, keepTextBoxes: false);
            if (failed > 0)
                Warn($"{failed} of {targets.Count} folder(s) could not be changed.\n\n{firstError}");
            else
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

        var targets = _batchFolders.Count >= 1 ? _batchFolders.ToList() : new List<string> { folder };
        if (_applyToSubfolders) targets = WithSubfolders(targets);
        if (targets.All(t => !File.Exists(Path.Combine(t, "desktop.ini"))))
        {
            Done("This folder is already using the default icon.");
            return;
        }

        try
        {
            GuiBusy();
            await Task.Run(() =>
            {
                NativeMethods.BeginShellBatch();
                try { foreach (string t in targets) try { DesktopIniService.RestoreDefault(t); } catch { } }
                finally { NativeMethods.EndShellBatch(); }
            });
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
            ShowCheckMargin = true, // without it the ✓ of Burmese UI / Updates / Light Mode is invisible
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
        var install = new ToolStripMenuItem("Register Classic Menu (Win 10)");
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
        var uninstall = new ToolStripMenuItem("Unregister Classic Menu (Win 10)");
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
                bool classicWasInstalled = ContextMenuService.IsInstalled;
                await Task.Run(ContextMenuService.Uninstall);
                try { await Task.Run(ShellRegistrationService.Register); }
                catch
                {
                    // Rollback: never leave the user with no menu.
                    if (classicWasInstalled)
                        try { await Task.Run(ContextMenuService.Install); } catch { }
                    throw;
                }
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
                string? clsidIcon = DesktopIniService.GetClsidIcon(dlg.ResultValue);
                if (!string.IsNullOrEmpty(clsidIcon))
                {
                    int comma = clsidIcon.LastIndexOf(',');
                    string path = comma > 0 ? clsidIcon[..comma].Trim().Trim('"') : clsidIcon.Trim().Trim('"');
                    int idx = comma > 0 && int.TryParse(clsidIcon[(comma + 1)..].Trim(), out int i) ? i : 0;
                    SetPreview(IconFactory.LoadIconBitmap(Environment.ExpandEnvironmentVariables(path), idx));
                }
            }
        };
        menu.Items.Add(clsidItem);
        menu.Items.Add(new ToolStripSeparator());

        // A switch, not an action: Apply reads it. (Not saved - starts unchecked each launch.)
        var subItem = new ToolStripMenuItem("Apply to All Subfolders")
        {
            CheckOnClick = true,
            Checked = _applyToSubfolders,
            ToolTipText = "When checked, Apply also changes every folder directly inside the selected folder(s).",
        };
        subItem.Click += (_, _) => { _applyToSubfolders = subItem.Checked; SettingsStore.ApplyToSubfolders = subItem.Checked; };
        menu.Items.Add(subItem);

        var cleanupItem = new ToolStripMenuItem("Repair / Cleanup Folder");
        cleanupItem.Click += (_, _) =>
        {
            string? f = RequireFolder(); if (f == null) return;
            int removed = 0;
            var targets = _batchFolders.Count >= 1 ? _batchFolders.ToList() : new List<string> { f };
            // Same scope as Apply: with "Apply to All Subfolders" checked the
            // folders directly inside the selection are cleaned too.
            if (_applyToSubfolders) targets = WithSubfolders(targets);
            int folders = 0;
            foreach (string dir in targets)
            {
                try
                {
                    folders++;
                    var info = DesktopIniService.Read(dir);
                    foreach (string icon in Directory.GetFiles(dir, "YSFolderIcon_*.ico"))
                        if (!info.IconPath.Contains(Path.GetFileName(icon), StringComparison.OrdinalIgnoreCase))
                        { try { File.SetAttributes(icon, FileAttributes.Normal); File.Delete(icon); removed++; } catch { } }
                    foreach (string bak in Directory.GetFiles(dir, "*.yawstar.bak"))
                    { try { File.SetAttributes(bak, FileAttributes.Normal); File.Delete(bak); removed++; } catch { } }
                    string ini = Path.Combine(dir, "desktop.ini");
                    if (File.Exists(ini))
                    {
                        File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
                        var di = new DirectoryInfo(dir);
                        di.Attributes |= FileAttributes.ReadOnly;
                    }
                }
                catch { /* no access to this folder: carry on with the next */ }
            }
            Done($"Cleanup finished. Removed {removed} leftover file(s) in {folders} folder(s).");
        };
        menu.Items.Add(cleanupItem);

        var undoItem = new ToolStripMenuItem("Undo Last Apply") { ShortcutKeyDisplayString = "Ctrl+Z" };
        undoItem.Click += (_, _) =>
        {
            string folder = _batchFolders.Count >= 1 ? _batchFolders[0] : _txtFolder.Text.Trim();
            bool undone = _batchFolders.Count > 1
                ? _batchFolders.Count(f => DesktopIniService.UndoLast(f)) > 0
                : folder.Length > 0 && DesktopIniService.UndoLast(folder);
            if (!undone)
                Warn("Nothing to undo for this folder.");
            else { LoadFolder(folder); Done("The last change has been undone."); }
        };
        menu.Items.Add(undoItem);

        var burmeseItem = new ToolStripMenuItem("မြန်မာ UI") { Checked = Strings.Burmese, CheckOnClick = true };
        burmeseItem.Click += (_, _) => { SettingsStore.BurmeseUi = burmeseItem.Checked; RestartApp(); };
        menu.Items.Add(burmeseItem);

        var autoUpdate = new ToolStripMenuItem("Check for Updates on Startup") { Checked = SettingsStore.AutoUpdateCheck, CheckOnClick = true };
        autoUpdate.Click += (_, _) => SettingsStore.AutoUpdateCheck = autoUpdate.Checked;
        menu.Items.Add(autoUpdate);

        var lightMode = new ToolStripMenuItem("Light Mode") { Checked = Theme.IsLight, CheckOnClick = true };
        lightMode.Click += (_, _) =>
        {
            SettingsStore.LightMode = lightMode.Checked;
            RestartApp();
        };
        menu.Items.Add(lightMode);

        var alwaysOnTop = new ToolStripMenuItem("Always on Top") { Checked = TopMost, CheckOnClick = true };
        alwaysOnTop.Click += (_, _) => { TopMost = alwaysOnTop.Checked; SettingsStore.AlwaysOnTop = alwaysOnTop.Checked; };
        menu.Items.Add(alwaysOnTop);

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

    private void RestartApp()
    {
        SingleInstance.Release();
        try { System.Diagnostics.Process.Start(Application.ExecutablePath); }
        catch
        {
            // Relaunch failed: stay open instead of just vanishing.
            SingleInstance.TryAcquire();
            MsgBox.Show(48, "Warning", "Could not restart automatically. Please close and reopen the program to apply the change.", 0, this);
            return;
        }
        Application.Exit();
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

        // Outline the Folders card while real folders are dragged over the window
        if (_folderPanel != null)
            _folderPanel.DropHint = e.Data?.GetData(DataFormats.FileDrop) is string[] dragged
                                    && dragged.Any(Directory.Exists);
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (_folderPanel != null) _folderPanel.DropHint = false;
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        string path = files[0];
        var point = PointToClient(new Point(e.X, e.Y));

        bool overCustomIcon = _modePanels[0].Visible &&
            new Rectangle(240, 128 + ExtraH, 249, 105).Contains(point);
        bool overCustomImage = _modePanels[0].Visible &&
            new Rectangle(240, 241 + ExtraH, 249, 56).Contains(point);

        if (overCustomIcon)
        {
            if (Directory.Exists(path)) Warn("Folders are not allowed here.\nPlease drag only \"File\"");
            else TrySelectIconFile(path);
            return;
        }
        if (overCustomImage)
        {
            if (Directory.Exists(path)) Warn("Folders are not allowed here.\nPlease drag only \"File\"");
            else _ = TrySelectImageFileAsync(path);
            return;
        }

        // Folder Location / Preview area
        if (Directory.Exists(path))
        {
            foreach (string d in files.Where(Directory.Exists)) if (!_batchFolders.Contains(d)) _batchFolders.Add(d);
            LoadFolder(path, keepBatch: true);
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
            Warn("Files are not allowed here.\nPlease drag only \"Folder\".");
        }
    }

    private static bool IsImageFile(string path) =>
        new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".webp", ".heic", ".heif" }
            .Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
}
