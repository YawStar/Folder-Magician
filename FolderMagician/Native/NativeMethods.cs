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
    private const int SHCNE_ATTRIBUTES = 0x00000800;
    private const int SHCNE_RENAMEFOLDER = 0x00020000;

    private const uint SHCNF_FLUSHNOWAIT = 0x2000;

    private static readonly object RefreshLock = new();
    private static readonly HashSet<string> PendingFolders = new(StringComparer.OrdinalIgnoreCase);
    private static int _batchDepth;

    /// <summary>
    /// Call before changing many folders and EndShellBatch() afterwards:
    /// the per-folder RefreshShellIcons calls are only collected, and the
    /// shell is notified ONCE for the whole batch. (SHCNE_ASSOCCHANGED makes
    /// Explorer drop and reload every cached icon system-wide; doing it
    /// twice per folder made a 9-folder Apply take ~18 global refreshes.)
    /// </summary>
    public static void BeginShellBatch() => System.Threading.Interlocked.Increment(ref _batchDepth);

    public static void EndShellBatch()
    {
        if (System.Threading.Interlocked.Decrement(ref _batchDepth) > 0) return;
        System.Threading.Interlocked.Exchange(ref _batchDepth, 0);
        string[] folders;
        lock (RefreshLock)
        {
            folders = PendingFolders.ToArray();
            PendingFolders.Clear();
        }
        RunShellRefresh(folders);
    }

    /// <summary>
    /// _Refresh_Shell_Icons: tell Explorer the folder(s) changed. Inside a
    /// BeginShellBatch / EndShellBatch pair the folder is only queued.
    /// </summary>
    public static void RefreshShellIcons(string? folder = null)
    {
        if (System.Threading.Volatile.Read(ref _batchDepth) > 0)
        {
            if (!string.IsNullOrEmpty(folder)) lock (RefreshLock) PendingFolders.Add(folder);
            return;
        }
        RunShellRefresh(string.IsNullOrEmpty(folder) ? Array.Empty<string>() : new[] { folder });
    }

    private static void RunShellRefresh(string[] folders)
    {
        try
        {
            // No SHCNE_ASSOCCHANGED here: it drops every cached icon system
            // wide and raced with the per-folder update. It stays in
            // RebuildIconCache (the menu item) only.
            NotifyFolders(folders);
            FlushShellFolderCache(); // _WinAPI_ShellFlushSFCache(), once per batch

            // Original: Sleep(500); SHChangeNotify again (background thread
            // so the UI does not freeze). Still once per batch, not per folder.
            System.Threading.Tasks.Task.Run(() =>
            {
                System.Threading.Thread.Sleep(500);
                try { NotifyFolders(folders); } catch { }
                // InfoTip / folder name: Explorer keeps the old display name
                // in the open view, so refresh the windows (same as F5).
                try { RefreshExplorerWindows(folders); RefreshDesktopView(); } catch { }
                System.Threading.Thread.Sleep(1000);
                try { NotifyFolders(folders); }
                catch { /* best-effort */ }
                try { RefreshExplorerWindows(folders); RefreshDesktopView(); } catch { }
            });
        }
        catch { /* shell refresh is best-effort */ }
    }

    /// <summary>
    /// Per-folder item notifications. SHCNF_FLUSHNOWAIT: do not block until
    /// Explorer has processed each one (SHCNF_FLUSH did, one by one).
    /// Each parent directory is notified once however many children changed.
    /// </summary>
    private static void NotifyFolders(IEnumerable<string> folders)
    {
        var parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in folders)
        {
            // Blocking FLUSH: we are on a worker thread, and the notification
            // must be processed AFTER the final ini/attribute write.
            SHChangeNotify(SHCNE_ATTRIBUTES, SHCNF_PATHW | SHCNF_FLUSH, folder, null);
            SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSH, folder, null);
            // InfoTip / Folder Name / CLSID-only changes: Explorer caches
            // desktop.ini and UPDATEITEM alone does not make it re-read the
            // display name. A rename notify with the same old/new path
            // forces a full re-read.
            SHChangeNotify(SHCNE_RENAMEFOLDER, SHCNF_PATHW | SHCNF_FLUSH, folder, folder);
            // The display name / InfoTip come from desktop.ini: tell the shell
            // that file changed, and that the folder's own listing changed.
            string ini = Path.Combine(folder, "desktop.ini");
            if (File.Exists(ini))
                SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSH, ini, null);
            SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSH, folder, null);
            string? parent = Path.GetDirectoryName(
                folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!string.IsNullOrEmpty(parent)) parents.Add(parent);
        }
        foreach (string parent in parents)
            SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSH, parent, null);
    }

    /// <summary>
    /// Programmatic F5: refreshes every open Explorer window (or tab) that
    /// shows a changed folder or its parent, so a new InfoTip / folder name
    /// is re-read at once. Late-bound COM, STA thread, best-effort.
    /// </summary>
    private static void RefreshExplorerWindows(string[] folders)
    {
        if (folders.Length == 0) return;
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string f in folders)
        {
            string t = f.TrimEnd('\\', '/');
            targets.Add(t);
            string? p = Path.GetDirectoryName(t);
            if (!string.IsNullOrEmpty(p)) targets.Add(p.TrimEnd('\\', '/'));
        }
        var th = new System.Threading.Thread(() =>
        {
            try
            {
                Type? type = Type.GetTypeFromProgID("Shell.Application");
                if (type == null) return;
                dynamic shell = Activator.CreateInstance(type)!;
                dynamic windows = shell.Windows();
                int n = windows.Count;
                for (int i = 0; i < n; i++)
                {
                    try
                    {
                        dynamic w = windows.Item(i);
                        string url = w.LocationURL;
                        if (string.IsNullOrEmpty(url)) continue;
                        string path = new Uri(url).LocalPath.TrimEnd('\\', '/');
                        if (targets.Contains(path)) w.Refresh();
                    }
                    catch { }
                }
            }
            catch { }
        });
        th.SetApartmentState(System.Threading.ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
        th.Join(3000);
    }

    // ---- Desktop refresh ----
    // The desktop is not in Shell.Application.Windows(), so a folder that sits
    // on the desktop never got the F5. SHELLDLL_DefView understands
    // WM_COMMAND 0x7103 (FCIDM_SHVIEW_REFRESH): the same command as F5.
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc cb, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam,
        IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);

    private static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(64);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    private static void RefreshDesktopView()
    {
        const uint WM_COMMAND = 0x0111;
        const uint SMTO_ABORTIFHUNG = 0x0002;
        var views = new List<IntPtr>();
        EnumWindows((top, _) =>
        {
            string c = ClassOf(top);
            if (c == "Progman" || c == "WorkerW")
                EnumChildWindows(top, (child, __) =>
                {
                    if (ClassOf(child) == "SHELLDLL_DefView") views.Add(child);
                    return true;
                }, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
        foreach (IntPtr v in views)
            SendMessageTimeout(v, WM_COMMAND, (IntPtr)0x7103, IntPtr.Zero,
                SMTO_ABORTIFHUNG, 1500, out _);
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

    /// <summary>Set the folder CLSID through the shell (FCSM_CLSID).</summary>
    public static void SetFolderCustomClsid(string folder, string clsid)
    {
        if (!Guid.TryParse(clsid, out Guid guid)) return;
        IntPtr guidPtr = Marshal.AllocHGlobal(16);
        try
        {
            Marshal.Copy(guid.ToByteArray(), 0, guidPtr, 16);
            var fcs = new ShFolderCustomSettings
            {
                dwSize = (uint)Marshal.SizeOf<ShFolderCustomSettings>(),
                dwMask = FCSM_CLSID,
                pclsid = guidPtr,
            };
            SHGetSetFolderCustomSettings(ref fcs, folder, FCS_FORCEWRITE);
        }
        catch { /* ini is written afterwards; refresh still runs */ }
        finally { Marshal.FreeHGlobal(guidPtr); }
    }

    /// <summary>
    /// Tell the shell the folder's InfoTip changed (FCS_FORCEWRITE + FCSM_INFOTIP).
    /// This is what makes the shell itself send its own item-changed
    /// notification, the same path that made CLSID changes appear at once.
    /// An empty tip is fine: the caller rewrites desktop.ini afterwards.
    /// </summary>
    public static void SetFolderCustomInfoTip(string folder, string infoTip)
    {
        IntPtr tip = Marshal.StringToHGlobalUni(infoTip ?? "");
        try
        {
            var fcs = new ShFolderCustomSettings
            {
                dwSize = (uint)Marshal.SizeOf<ShFolderCustomSettings>(),
                dwMask = FCSM_INFOTIP,
                pszInfoTip = tip,
            };
            SHGetSetFolderCustomSettings(ref fcs, folder, FCS_FORCEWRITE);
        }
        catch { /* ini is written afterwards; refresh still runs */ }
        finally { Marshal.FreeHGlobal(tip); }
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
