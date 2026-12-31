using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

namespace YawStar.FolderMagician;

/// <summary>
/// Port of GUIDarkMode.au3 + WinAPIThemeEx.au3 (NoNameCode), as used by the
/// AutoIt build:
///     _GUISetDarkTheme($frm_Main)
///     _GUICtrlAllSetDarkTheme($frm_Main)
/// That is: uxtheme SetPreferredAppMode(ForceDark) + RefreshImmersiveColor-
/// PolicyState + FlushMenuThemes, DWM immersive dark title bar, and for every
/// control AllowDarkModeForWindow + SetWindowTheme("Explorer" / "CFD" for
/// Edit+ComboBox) + WM_THEMECHANGED, with the UDF's colours
/// (text 0xE0E0E0, control background 0x3F3F3F).
/// HookOpenNcThemeData.dll (dark scrollbars) is embedded gzip-compressed,
/// extracted to BINS and loaded at startup, like DllOpen in GUIDarkMode.au3.
/// </summary>
internal static class DarkMode
{
    // GUIDarkMode.au3 colours
    private static readonly Color CtrlText = Color.FromArgb(0xE0, 0xE0, 0xE0);
    private static readonly Color CtrlBack = Color.FromArgb(0x3F, 0x3F, 0x3F);

    private const int AppModeForceDark = 2;       // $APPMODE_FORCEDARK
    private const int WmThemeChanged = 0x031A;    // $WM_THEMECHANGED

    private static bool _initialized;
    private static IntPtr _hookDll;

    /// <summary>App-level dark mode + scrollbar hook. Call before any form.</summary>
    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        LoadHookDll();

        try
        {
            IntPtr uxtheme = LoadLibraryW("uxtheme.dll");
            if (uxtheme == IntPtr.Zero) return;

            // Ordinals from WinAPIThemeEx.au3 (1903+ SetPreferredAppMode)
            var setPreferredAppMode = GetDelegate<SetPreferredAppModeDelegate>(uxtheme, 135);
            setPreferredAppMode?.Invoke(AppModeForceDark);

            var refresh = GetDelegate<NoArgDelegate>(uxtheme, 104);   // RefreshImmersiveColorPolicyState
            refresh?.Invoke();

            var flushMenus = GetDelegate<NoArgDelegate>(uxtheme, 136); // FlushMenuThemes
            flushMenus?.Invoke();
        }
        catch { /* older Windows: owner-drawn theme still applies */ }
    }

    /// <summary>_GUISetDarkTheme + _GUICtrlAllSetDarkTheme for one form.</summary>
    public static void Apply(Form form)
    {
        Initialize();

        // Dark title bar (DWMWA_USE_IMMERSIVE_DARK_MODE: 20, 19 before build 18985)
        int dark = 1;
        if (DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(form.Handle, 19, ref dark, sizeof(int));

        ApplyToControl(form);
        foreach (Control child in AllChildren(form))
            ApplyToControl(child);
    }

    private static IEnumerable<Control> AllChildren(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control grandChild in AllChildren(child))
                yield return grandChild;
        }
    }

    /// <summary>_GUICtrlSetDarkTheme for one control.</summary>
    private static void ApplyToControl(Control ctrl)
    {
        if (!ctrl.IsHandleCreated) return;
        IntPtr hwnd = ctrl.Handle;

        AllowDarkModeForWindow(hwnd, true);

        string? themeName = "Explorer";
        string? themeList = null;

        switch (ctrl)
        {
            case Button:
                // 'Button' -> Explorer (dark button face from Windows itself)
                ctrl.ForeColor = CtrlText;
                break;

            case TextBox:
            case ComboBox:
                // 'ComboBox','Edit' -> CFD + UDF colours
                themeName = "CFD";
                ctrl.ForeColor = CtrlText;
                ctrl.BackColor = CtrlBack;
                break;

            case ListBox:
                ctrl.ForeColor = CtrlText;
                ctrl.BackColor = CtrlBack;
                break;

            case Label:
            case CheckBox:
            case RadioButton:
                // 'Static' -> text colour only
                if (ctrl.ForeColor == Theme.Text || ctrl is not Label)
                    ctrl.ForeColor = CtrlText;
                break;

            case GroupBox:
                ctrl.ForeColor = Theme.MutedText;
                break;

            case TabControl:
                themeName = null;
                themeList = "ExplorerStatusBar"; // SysTabControl32 in the UDF
                break;

            case PictureBox:
            case TitleLabel:
            case InfoButton:
            case IconTile:
            case FolderListView:
            case FolderPanel:
            case CapsuleBar:
                return; // our own painting / original pictures
        }

        SetWindowTheme(hwnd, themeName, themeList);
        SendMessageW(hwnd, WmThemeChanged, IntPtr.Zero, IntPtr.Zero);
        ctrl.Invalidate();
    }

    /// <summary>Dark renderer for the WinForms context menu (native menus
    /// are darkened by SetPreferredAppMode + FlushMenuThemes).</summary>
    public static ToolStripRenderer MenuRenderer => new ToolStripProfessionalRenderer(new DarkColorTable());

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Color.FromArgb(0x3F, 0x3F, 0x3F);
        public override Color MenuItemBorder => Color.FromArgb(0x55, 0x55, 0x55);
        public override Color MenuBorder => Color.FromArgb(0x55, 0x55, 0x55);
        public override Color ToolStripDropDownBackground => Color.FromArgb(0x2B, 0x2B, 0x2B);
        public override Color ImageMarginGradientBegin => Color.FromArgb(0x2B, 0x2B, 0x2B);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(0x2B, 0x2B, 0x2B);
        public override Color ImageMarginGradientEnd => Color.FromArgb(0x2B, 0x2B, 0x2B);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(0x3F, 0x3F, 0x3F);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(0x3F, 0x3F, 0x3F);
        public override Color MenuItemPressedGradientBegin => Color.FromArgb(0x3F, 0x3F, 0x3F);
        public override Color MenuItemPressedGradientEnd => Color.FromArgb(0x3F, 0x3F, 0x3F);
    }

    // ------------------------------------------------------------ hook DLL
    private static void LoadHookDll()
    {
        try
        {
            string bins = Path.Combine(AppInfo.DataPath, "BINS");
            Directory.CreateDirectory(bins);
            string dllPath = Path.Combine(bins, "HookOpenNcThemeData.dll");

            // Always re-extract from the embedded copy and verify SHA-256
            // before loading: a pre-existing file in BINS is never trusted
            // (same-user malware could have replaced it).
            using Stream? stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("YawStar.FolderMagician.HookOpenNcThemeData.dll.gz");
            if (stream == null) return;
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gzip.CopyTo(ms);
            byte[] bytes = ms.ToArray();
            File.WriteAllBytes(dllPath, bytes);
            string expected = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(bytes));
            string actual = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(dllPath)));
            if (!expected.Equals(actual, StringComparison.OrdinalIgnoreCase)) return;

            _hookDll = LoadLibraryW(dllPath); // DllOpen("HookOpenNcThemeData.dll")
        }
        catch { /* scrollbars stay light; everything else still dark */ }
    }

    // ------------------------------------------------------------ P/Invoke
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int SetPreferredAppModeDelegate(int appMode);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void NoArgDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool AllowDarkModeForWindowDelegate(IntPtr hwnd,
        [MarshalAs(UnmanagedType.Bool)] bool allow);

    private static T? GetDelegate<T>(IntPtr module, int ordinal) where T : Delegate
    {
        IntPtr proc = GetProcAddress(module, (IntPtr)ordinal);
        return proc == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(proc);
    }

    private static void AllowDarkModeForWindow(IntPtr hwnd, bool allow)
    {
        try
        {
            IntPtr uxtheme = LoadLibraryW("uxtheme.dll");
            if (uxtheme == IntPtr.Zero) return;
            GetDelegate<AllowDarkModeForWindowDelegate>(uxtheme, 133)?.Invoke(hwnd, allow);
        }
        catch { /* ignore */ }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryW(string fileName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, IntPtr procName);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? subAppName, string? subIdList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute,
        ref int value, int valueSize);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageW(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
}
