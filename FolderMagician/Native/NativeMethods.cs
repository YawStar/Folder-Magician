using System.Runtime.InteropServices;
using System.Text;

namespace YawStar.FolderMagician;

/// <summary>Win32 interop: shell refresh, icon extraction, the system icon picker.</summary>
internal static class NativeMethods
{
    // ---- SHChangeNotify ( _Refresh_Shell_Icons / _Rebuild_Icon_Cache ) ----
    private const int SHCNE_ASSOCCHANGED = 0x08000000;
    private const int SHCNE_UPDATEDIR = 0x00001000;
    private const uint SHCNF_PATHW = 0x0005;
    private const uint SHCNF_FLUSH = 0x1000;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, string? dwItem1, string? dwItem2);

    private const int SHCNE_UPDATEITEM = 0x00002000;
    private const int SHCNE_RENAMEFOLDER = 0x00020000;

    /// <summary>
    /// _Refresh_Shell_Icons: SHChangeNotify(SHCNE_ASSOCCHANGED) twice with
    /// the original Sleep(500)/Sleep(800) spacing (on a background thread so
    /// the UI does not freeze), plus UPDATEDIR/UPDATEITEM for the folder
    /// and its parent so Explorer repaints it immediately.
    /// </summary>
    public static void RefreshShellIcons(string? folder = null)
    {
        try
        {
            if (!string.IsNullOrEmpty(folder))
            {
                SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSH, folder, null);
                // InfoTip / Folder Name / CLSID-only changes: Explorer
                // caches desktop.ini and UPDATEITEM alone does not make
                // it re-read the display name. A rename notify with the
                // same old/new path forces a full re-read.
                SHChangeNotify(SHCNE_RENAMEFOLDER, SHCNF_PATHW | SHCNF_FLUSH, folder, folder);
                string? parent = Path.GetDirectoryName(
                    folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (!string.IsNullOrEmpty(parent))
                    SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSH, parent, null);
            }
            SHChangeNotify(SHCNE_ASSOCCHANGED, 0, null, null);

            // Original: Sleep(500); SHChangeNotify again; Sleep(800)
            System.Threading.Tasks.Task.Run(() =>
            {
                System.Threading.Thread.Sleep(500);
                try
                {
                    // Repeat the item/dir notify too: display-name and
                    // CLSID changes can lag behind the icon repaint.
                    if (!string.IsNullOrEmpty(folder))
                    {
                        SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSH, folder, null);
                        string? parent = Path.GetDirectoryName(
                            folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                        if (!string.IsNullOrEmpty(parent))
                            SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSH, parent, null);
                    }
                    SHChangeNotify(SHCNE_ASSOCCHANGED, 0, null, null);
                }
                catch { /* best-effort */ }
            });
        }
        catch { /* shell refresh is best-effort */ }
    }

    // ---- SHGetSetFolderCustomSettings (the WinAPI the original calls) ----
    // _WinAPI_ShellGetSetFolderCustomSettings($Folder_Path, $FCS_FORCEWRITE, $tSHFCS)
    private const uint FCS_FORCEWRITE = 0x00000002;
    private const uint FCSM_INFOTIP = 0x00000004;
    private const uint FCSM_CLSID = 0x00000008;
    private const uint FCSM_ICONFILE = 0x00000010;
    private const uint FCSM_LOGO = 0x00000020;

    [StructLayout(LayoutKind.Sequential)]
    private struct ShFolderCustomSettings
    {
        public uint dwSize;
        public uint dwMask;
        public IntPtr pvid;
        public IntPtr pszWebViewTemplate;
        public uint cchWebViewTemplate;
        public IntPtr pszWebViewTemplateVersion;
        public IntPtr pszInfoTip;
        public uint cchInfoTip;
        public IntPtr pclsid;
        public uint dwFlags;
        public IntPtr pszIconFile;
        public uint cchIconFile;
        public int iIconIndex;
        public IntPtr pszLogo;
        public uint cchLogo;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetSetFolderCustomSettings(
        ref ShFolderCustomSettings pfcs, string pszPath, uint dwReadWrite);

    /// <summary>
    /// Set the folder icon through the shell (FCS_FORCEWRITE + FCSM_ICONFILE),
    /// exactly like _ChangeFolderIcon. This is what makes Explorer repaint
    /// the folder immediately instead of waiting for a manual refresh.
    /// </summary>
    public static void SetFolderCustomIcon(string folder, string iconFile, int iconIndex)
    {
        IntPtr iconPtr = Marshal.StringToHGlobalUni(iconFile);
        try
        {
            var fcs = new ShFolderCustomSettings
            {
                dwSize = (uint)Marshal.SizeOf<ShFolderCustomSettings>(),
                dwMask = FCSM_ICONFILE,
                pszIconFile = iconPtr,
                cchIconFile = 260,
                iIconIndex = iconIndex,
            };
            SHGetSetFolderCustomSettings(ref fcs, folder, FCS_FORCEWRITE);
        }
        catch { /* desktop.ini already written; refresh below still runs */ }
        finally { Marshal.FreeHGlobal(iconPtr); }
    }

    /// <summary>
    /// Clear icon/InfoTip/CLSID through the shell, like _RestoreFolder
    /// (Mask = FCSM_ICONFILE | FCSM_INFOTIP | FCSM_LOCALIZEDRESOURCE | FCSM_CLSID).
    /// </summary>
    public static void ClearFolderCustomSettings(string folder)
    {
        IntPtr empty = Marshal.StringToHGlobalUni("");
        try
        {
            var fcs = new ShFolderCustomSettings
            {
                dwSize = (uint)Marshal.SizeOf<ShFolderCustomSettings>(),
                dwMask = FCSM_ICONFILE | FCSM_INFOTIP | FCSM_LOGO | FCSM_CLSID,
                pszInfoTip = empty,
                cchInfoTip = 260,
                pszIconFile = empty,
                cchIconFile = 260,
                iIconIndex = 0,
                pszLogo = empty,
                cchLogo = 260,
            };
            SHGetSetFolderCustomSettings(ref fcs, folder, FCS_FORCEWRITE);
        }
        catch { /* best-effort */ }
        finally { Marshal.FreeHGlobal(empty); }
    }

    /// <summary>
    /// Menu "Rebuild shell icon cache": _Rebuild_Icon_Cache() followed by
    /// _Refresh_Shell_Icons(), exactly as the original menu handler —
    /// SHChangeNotify(SHCNE_ASSOCCHANGED) with Sleep(500)/Sleep(500)/
    /// Sleep(800) spacing. Note: like the original, this does not delete
    /// the iconcache_*.db files; it tells Explorer to re-read associations
    /// and repaint all icons.
    /// </summary>
    public static void RebuildIconCache()
    {
        try
        {
            // Real rebuild: ie4uinit.exe -show (Windows 10/11) forces the
            // shell to rebuild the icon cache database, without killing
            // Explorer or deleting iconcache_*.db by hand.
            try
            {
                string ie4uinit = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "ie4uinit.exe");
                if (File.Exists(ie4uinit))
                {
                    using var proc = System.Diagnostics.Process.Start(
                        new System.Diagnostics.ProcessStartInfo(ie4uinit, "-show")
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true,
                        });
                    proc?.WaitForExit(5000);
                }
            }
            catch { /* fall through to the notify sequence */ }

            SHChangeNotify(SHCNE_ASSOCCHANGED, 0, null, null); // _Rebuild_Icon_Cache
            System.Threading.Thread.Sleep(500);
            SHChangeNotify(SHCNE_ASSOCCHANGED, 0, null, null); // _Refresh_Shell_Icons
            System.Threading.Thread.Sleep(500);
            SHChangeNotify(SHCNE_ASSOCCHANGED, 0, null, null);
            System.Threading.Thread.Sleep(800);
            FlushShellFolderCache();
        }
        catch { /* best-effort */ }
    }

    /// <summary>_WinAPI_ShellFlushSFCache (shell32 ordinal 526), called by
    /// the original after Apply to flush the shell folder cache.</summary>
    public static void FlushShellFolderCache()
    {
        try
        {
            IntPtr shell32 = LoadLibrary("shell32.dll");
            if (shell32 == IntPtr.Zero) return;
            IntPtr proc = GetProcAddress(shell32, new IntPtr(526));
            if (proc != IntPtr.Zero)
                Marshal.GetDelegateForFunctionPointer<NoArgDelegate>(proc)();
        }
        catch { /* best-effort */ }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void NoArgDelegate();

    // ---- Icon extraction from CPL / DLL / EXE / ICL / OCX ----
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(
        string lpszFile, int nIconIndex, int cxIcon, int cyIcon,
        IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex,
        IntPtr[]? phiconLarge, IntPtr[]? phiconSmall, uint nIcons);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>Number of icons inside a resource file (0 = none). _WinAPI_ExtractIconEx($file,0,0,0,0)</summary>
    public static int CountIcons(string file)
    {
        try { return (int)ExtractIconEx(file, -1, null, null, 0); }
        catch { return 0; }
    }

    /// <summary>Extract one icon at the requested size as a Bitmap. Caller owns it.</summary>
    public static Bitmap? ExtractIconBitmap(string file, int index, int size)
    {
        try
        {
            var handles = new IntPtr[1];
            var ids = new uint[1];
            uint got = PrivateExtractIcons(file, index, size, size, handles, ids, 1, 0);
            if (got == 0 || handles[0] == IntPtr.Zero)
            {
                // Fallback: classic ExtractIconEx (large icon)
                var large = new IntPtr[1];
                got = ExtractIconEx(file, index, large, null, 1);
                if (got == 0 || large[0] == IntPtr.Zero) return null;
                handles[0] = large[0];
            }

            try
            {
                using var icon = Icon.FromHandle(handles[0]);
                return icon.ToBitmap();
            }
            finally { DestroyIcon(handles[0]); }
        }
        catch { return null; }
    }

    // ---- The Windows "Change Icon" picker: shell32.dll ordinal 62 ----
    // AutoIt called it as DllCall("shell32.dll", "int", 0x3e, ...)
    // Resolved by ordinal at runtime (it has no exported name).
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate bool PickIconDlgDelegate(IntPtr hwnd, StringBuilder pszIconPath,
                                              int cchIconPath, ref int piIconIndex);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibrary(string lpFileName);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetProcAddress(IntPtr hModule, IntPtr procName);

    /// <summary>Show the system icon picker. Returns (file, index) or null if cancelled.</summary>
    public static (string File, int Index)? ShowIconPicker(IntPtr owner, string startFile, int startIndex = 0)
    {
        IntPtr shell32 = LoadLibrary("shell32.dll");
        if (shell32 == IntPtr.Zero) return null;
        IntPtr proc = GetProcAddress(shell32, new IntPtr(62));
        if (proc == IntPtr.Zero) return null;

        var pickIconDlg = Marshal.GetDelegateForFunctionPointer<PickIconDlgDelegate>(proc);
        var sb = new StringBuilder(startFile.Length > 259 ? startFile[..259] : startFile, 260);
        int index = startIndex;
        bool ok = pickIconDlg(owner, sb, sb.Capacity, ref index);
        return ok ? (sb.ToString(), index) : null;
    }

    [DllImport("user32.dll")]
    public static extern bool MessageBeep(uint uType);

    public const uint MB_OK_BEEP = 0x00000000;
    public const uint MB_ICONHAND_BEEP = 0x00000010;
}
