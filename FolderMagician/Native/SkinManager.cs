using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace YawStar.FolderMagician;

/// <summary>
/// NEEMedia USkin theme engine — the original skinning system.
/// Port of _UskinLibrary.au3 (_Uskin_LoadDLL / _USkin_Init / _USkin_LoadSkin / …).
///
/// The AutoIt build shipped:
///   Default.dll   — actually a .msstyles skin (ConcaveD.msstyles) renamed to .dll
///   USkinDLL.dll  — the 32-bit USkin engine, embedded compressed in _USkinDLL.au3
/// Both are embedded in this exe and extracted to %AppData%\YawStar\...\BINS\
/// on first run. A Default.dll / Default.msstyles placed beside the exe wins,
/// exactly like the original (@ScriptDir\Default.dll).
///
/// USkinDLL.dll is 32-bit only, so this app is built x86 (like the AutoIt build).
/// If anything fails, Active stays false and the owner-drawn dark theme in
/// Theme.cs is used instead — the program still runs.
/// </summary>
internal static class SkinManager
{
    public static bool Active { get; private set; }
    public static string? DefaultSkinPath { get; private set; }

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int USkinInitDelegate(
        [MarshalAs(UnmanagedType.LPStr)] string? userName,
        [MarshalAs(UnmanagedType.LPStr)] string? regCode,
        [MarshalAs(UnmanagedType.LPStr)] string skinName);

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int USkinLoadSkinDelegate(
        [MarshalAs(UnmanagedType.LPStr)] string skinName);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int USkinNoArgDelegate();

    private static USkinLoadSkinDelegate? _loadSkin;
    private static USkinNoArgDelegate? _removeSkin;
    private static USkinNoArgDelegate? _restoreSkin;
    private static USkinNoArgDelegate? _exit;

    /// <summary>Diagnostics log: %AppData%\YawStar\YawStar Folder Magician\skin.log</summary>
    public static string LogPath => Path.Combine(AppInfo.DataPath, "skin.log");

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(AppInfo.DataPath);
            File.AppendAllText(LogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }
        catch { /* logging must never break the app */ }
    }

    /// <summary>_Uskin_LoadDLL() + _USkin_Init($Default_Skin). Call before creating any form.</summary>
    public static bool Initialize()
    {
        if (Active) return true;
        Log($"Initialize: process {(IntPtr.Size == 4 ? "x86" : "x64")}, " +
            $"exe dir = {AppContext.BaseDirectory}");
        if (IntPtr.Size != 4)
        {
            Log("FAIL: USkinDLL.dll is x86 only, this process is not 32-bit.");
            return false;
        }

        try
        {
            string exeDir = AppContext.BaseDirectory;
            string binsDir = Path.Combine(AppInfo.DataPath, "BINS");
            Directory.CreateDirectory(binsDir);

            // Engine: beside the exe first, else extract the embedded copy
            // (beside the exe if writable, else BINS)
            // Always (re)extract the engine the UDF way — base64 decode +
            // RtlDecompressBuffer — so the bytes are exactly what AutoIt
            // would write to @TempDir\USkinDLL.dll. Beside the exe if
            // writable, else BINS. (A USkinDLL.dll already beside the exe
            // from an earlier patch is overwritten with the fresh copy.)
            // Store MSIX installs under WindowsApps (read-only): extract
            // straight to BINS instead of failing beside the exe first.
            string enginePath = AppInfo.IsStorePackaged
                ? Path.Combine(binsDir, "USkinDLL.dll")
                : Path.Combine(exeDir, "USkinDLL.dll");
            try { ExtractEngine(enginePath); }
            catch (Exception ex)
            {
                Log($"Engine extract beside exe failed ({ex.Message}); using BINS.");
                enginePath = Path.Combine(binsDir, "USkinDLL.dll");
                ExtractEngine(enginePath);
            }
            Log($"Engine: {enginePath} ({new FileInfo(enginePath).Length} bytes)");

            // Skin: @ScriptDir\Default.dll (original name) or Default.msstyles,
            // else the embedded Default theme. Also always extract the
            // embedded skin as .msstyles for the fallback attempt below.
            string embeddedSkin = Path.Combine(binsDir, "Default.msstyles");
            ExtractGzipResource("YawStar.FolderMagician.Default.msstyles.gz", embeddedSkin);

            string? skinPath = new[] { "Default.dll", "Default.msstyles" }
                .Select(name => Path.Combine(exeDir, name))
                .FirstOrDefault(File.Exists) ?? embeddedSkin;
            DefaultSkinPath = skinPath;
            Log($"Skin: {skinPath} ({new FileInfo(skinPath).Length} bytes)");

            IntPtr handle = LoadEngine(enginePath, binsDir);
            if (handle == IntPtr.Zero)
            {
                Active = false;
                return false;
            }
            Log("Engine loaded OK.");
            var init = GetDelegate<USkinInitDelegate>(handle, "USkinInit");
            _loadSkin = GetDelegate<USkinLoadSkinDelegate>(handle, "USkinLoadSkin");
            _removeSkin = GetDelegate<USkinNoArgDelegate>(handle, "USkinRemoveSkin");
            _restoreSkin = GetDelegate<USkinNoArgDelegate>(handle, "USkinRestoreSkin");
            _exit = GetDelegate<USkinNoArgDelegate>(handle, "USkinExit");
            USkinNoArgDelegate? getLastError = null;
            try { getLastError = GetDelegate<USkinNoArgDelegate>(handle, "USkinGetLastError"); }
            catch { /* optional */ }
            Log("Exports resolved OK.");

            // Unregistered, same as the AutoIt build: _USkin_Init($Default_Skin).
            // Try the variants the UDF / C examples use, logging each result,
            // because USkinInit's return value is not documented in the UDF
            // (the UDF ignores it and always returns 1).
            (string label, Func<int> attempt)[] attempts =
            {
                ("USkinInit(\"\", \"\", skin)", () => init("", "", ToAnsiPath(skinPath))),
                ("USkinLoadSkin(skin)", () => _loadSkin!(ToAnsiPath(skinPath))),
                ("USkinInit(NULL, NULL, embedded .msstyles)",
                    () => init(null, null, ToAnsiPath(embeddedSkin))),
                ("USkinLoadSkin(embedded .msstyles)",
                    () => _loadSkin!(ToAnsiPath(embeddedSkin))),
            };

            foreach (var (label, attempt) in attempts)
            {
                int result;
                try { result = attempt(); }
                catch (Exception ex)
                {
                    Log($"{label} threw {ex.GetType().Name}: {ex.Message}");
                    continue;
                }
                int lastError = 0;
                try { lastError = getLastError?.Invoke() ?? 0; } catch { /* ignore */ }
                Log($"{label} returned {result}, USkinGetLastError = {lastError}");
                if (result != 0)
                {
                    Active = true;
                    Log("USkin ACTIVE.");
                    return true;
                }
            }

            Log("FAIL: every USkinInit/USkinLoadSkin attempt returned 0. " +
                "Falling back to the owner-drawn dark theme.");
            Active = false;
            return false;
        }
        catch (Exception ex)
        {
            Log($"FAIL: {ex}");
            Active = false;
            return false;
        }
    }

    /// <summary>_USkin_LoadSkin($sSkinName) — switch skin at runtime.</summary>
    public static bool LoadSkin(string skinPath)
    {
        if (_loadSkin == null || !File.Exists(skinPath)) return false;
        try
        {
            int result = _loadSkin(ToAnsiPath(skinPath));
            Log($"USkinLoadSkin({skinPath}) returned {result}");
            if (result != 0) Active = true;
            return result != 0;
        }
        catch (Exception ex)
        {
            Log($"USkinLoadSkin({skinPath}) threw {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    /// <summary>Back to the Default theme.</summary>
    public static bool RestoreDefaultSkin() =>
        DefaultSkinPath != null && LoadSkin(DefaultSkinPath);

    /// <summary>_USkin_RemoveSkin() — temporarily back to Windows look.</summary>
    public static void RemoveSkin()
    {
        try { _removeSkin?.Invoke(); } catch { /* ignore */ }
    }

    /// <summary>_USkin_RestoreSkin() — undo RemoveSkin.</summary>
    public static void RestoreSkin()
    {
        try { _restoreSkin?.Invoke(); } catch { /* ignore */ }
    }

    /// <summary>_USkin_Exit() — call after the main form closes.</summary>
    public static void Exit()
    {
        if (!Active) return;
        try { _exit?.Invoke(); } catch { /* ignore */ }
        Active = false;
    }

    private static T GetDelegate<T>(IntPtr handle, string export) where T : Delegate
    {
        IntPtr proc = GetProcAddress(handle, export);
        if (proc == IntPtr.Zero)
            throw new EntryPointNotFoundException(
                $"{export} (Win32 error {Marshal.GetLastWin32Error()})");
        return Marshal.GetDelegateForFunctionPointer<T>(proc);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryW(string lpLibFileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

    [DllImport("ntdll.dll")]
    private static extern int RtlDecompressBuffer(
        ushort compressionFormat, byte[] uncompressedBuffer, int uncompressedBufferSize,
        byte[] compressedBuffer, int compressedBufferSize, out int finalUncompressedSize);

    /// <summary>
    /// _USkinDLL(True) from _USkinDLL.au3: base64-decode the embedded data,
    /// LZNT-decompress it with RtlDecompressBuffer (format 2), write the DLL.
    /// </summary>
    private static void ExtractEngine(string destPath)
    {
        using Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("YawStar.FolderMagician.USkinDLL.lznt");
        if (stream == null) throw new FileNotFoundException("USkinDLL.lznt");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        byte[] compressed = ms.ToArray();

        var buffer = new byte[16 * compressed.Length]; // oversized, like the UDF
        int status = RtlDecompressBuffer(2, buffer, buffer.Length,
            compressed, compressed.Length, out int finalSize);
        if (status != 0)
            throw new InvalidOperationException(
                $"RtlDecompressBuffer failed, NTSTATUS 0x{status:X8}");
        Log($"Engine decompressed: {compressed.Length} -> {finalSize} bytes.");

        using var file = new FileStream(destPath, FileMode.Create, FileAccess.Write);
        file.Write(buffer, 0, finalSize);
    }

    /// <summary>
    /// _Uskin_LoadDLL(): DllOpen + LoadLibraryW. If the loader rejects the
    /// DLL (BadImageFormat / ERROR_BAD_EXE_FORMAT — seen in Patch-05's
    /// skin.log), retry with the import/export descriptor fields that
    /// contain 0x30303030 ("0000") zeroed, so the loader uses FirstThunk.
    /// </summary>
    private static IntPtr LoadEngine(string enginePath, string binsDir)
    {
        IntPtr handle = LoadLibraryW(enginePath);
        if (handle != IntPtr.Zero) return handle;
        Log($"LoadLibraryW({enginePath}) failed, Win32 error {Marshal.GetLastWin32Error()}.");

        try
        {
            byte[] bytes = File.ReadAllBytes(enginePath);
            int patched = PatchDescriptorPlaceholders(bytes);
            Log($"Descriptor placeholders patched: {patched} field(s).");
            if (patched == 0) return IntPtr.Zero;

            string patchedPath = Path.Combine(binsDir, "USkinDLL.dll");
            if (string.Equals(patchedPath, enginePath, StringComparison.OrdinalIgnoreCase))
                patchedPath = Path.Combine(binsDir, "USkinDLL_patched.dll");
            File.WriteAllBytes(patchedPath, bytes);

            handle = LoadLibraryW(patchedPath);
            if (handle == IntPtr.Zero)
                Log($"LoadLibraryW({patchedPath}) failed, Win32 error {Marshal.GetLastWin32Error()}.");
            else
                Log($"Engine loaded from patched copy: {patchedPath}");
            return handle;
        }
        catch (Exception ex)
        {
            Log($"Patched-load retry failed: {ex.Message}");
            return IntPtr.Zero;
        }
    }

    /// <summary>
    /// Zero import-descriptor OriginalFirstThunk/TimeDateStamp/ForwarderChain
    /// and export-directory Characteristics/TimeDateStamp/Major-MinorVersion
    /// fields that contain 0x30303030 / 0x3030 ("0000"/"00") instead of 0.
    /// Returns how many fields were patched.
    /// </summary>
    private static int PatchDescriptorPlaceholders(byte[] pe)
    {
        int patched = 0;
        if (pe.Length < 0x40 || pe[0] != (byte)'M' || pe[1] != (byte)'Z') return 0;
        int peOff = BitConverter.ToInt32(pe, 0x3C);
        if (peOff <= 0 || peOff + 24 > pe.Length) return 0;
        int optOff = peOff + 24;
        int numSections = BitConverter.ToUInt16(pe, peOff + 6);
        int optSize = BitConverter.ToUInt16(pe, peOff + 20);
        // Data directories start at optional-header offset 96 (PE32)
        int exportRva = BitConverter.ToInt32(pe, optOff + 96);
        int importRva = BitConverter.ToInt32(pe, optOff + 104);

        int RvaToOffset(int rva)
        {
            int secOff = optOff + optSize;
            for (int i = 0; i < numSections; i++)
            {
                int va = BitConverter.ToInt32(pe, secOff + i * 40 + 12);
                int vs = BitConverter.ToInt32(pe, secOff + i * 40 + 8);
                int raw = BitConverter.ToInt32(pe, secOff + i * 40 + 20);
                if (rva >= va && rva < va + vs) return raw + (rva - va);
            }
            return -1;
        }

        void Zero32(int off, int expected)
        {
            if (off >= 0 && off + 4 <= pe.Length &&
                BitConverter.ToInt32(pe, off) == expected)
            {
                Array.Clear(pe, off, 4);
                patched++;
            }
        }

        int importOff = RvaToOffset(importRva);
        if (importOff >= 0)
        {
            for (int d = 0; ; d++)
            {
                int desc = importOff + d * 20;
                if (desc + 20 > pe.Length) break;
                bool allZero = true;
                for (int k = 0; k < 20; k++) if (pe[desc + k] != 0) allZero = false;
                if (allZero) break;
                Zero32(desc, 0x30303030);     // OriginalFirstThunk
                Zero32(desc + 4, 0x30303030); // TimeDateStamp
                Zero32(desc + 8, 0x30303030); // ForwarderChain
            }
        }

        int exportOff = RvaToOffset(exportRva);
        if (exportOff >= 0)
        {
            Zero32(exportOff, 0x30303030);     // Characteristics
            // TimeDateStamp at +4 is a real timestamp; leave it.
            if (exportOff + 8 <= pe.Length &&
                BitConverter.ToUInt16(pe, exportOff + 6) == 0x3030)
            {
                Array.Clear(pe, exportOff + 6, 2); // MajorVersion
                patched++;
            }
            if (exportOff + 10 <= pe.Length &&
                BitConverter.ToUInt16(pe, exportOff + 8) == 0x3030)
            {
                Array.Clear(pe, exportOff + 8, 2); // MinorVersion
                patched++;
            }
        }

        return patched;
    }

    private static void ExtractResource(string logicalName, string destPath)
    {
        using Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(logicalName);
        if (stream == null) throw new FileNotFoundException(logicalName);

        if (File.Exists(destPath) && new FileInfo(destPath).Length == stream.Length)
            return; // already extracted

        using var file = new FileStream(destPath, FileMode.Create, FileAccess.Write);
        stream.CopyTo(file);
    }

    /// <summary>Extract a gzip-compressed embedded resource (the Default skin).</summary>
    private static void ExtractGzipResource(string logicalName, string destPath)
    {
        using Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(logicalName);
        if (stream == null) throw new FileNotFoundException(logicalName);

        using var gzip = new System.IO.Compression.GZipStream(
            stream, System.IO.Compression.CompressionMode.Decompress);
        using var file = new FileStream(destPath, FileMode.Create, FileAccess.Write);
        gzip.CopyTo(file);
    }

    /// <summary>
    /// USkin takes ANSI paths; a user profile with non-ANSI characters
    /// (e.g. Burmese) would break it, so pass the 8.3 short path when needed.
    /// </summary>
    private static string ToAnsiPath(string path)
    {
        if (path.All(c => c < 128)) return path;
        var sb = new StringBuilder(512);
        uint len = GetShortPathName(path, sb, (uint)sb.Capacity);
        return len > 0 && len < sb.Capacity ? sb.ToString() : path;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetShortPathName(string lpszLongPath, StringBuilder lpszShortPath, uint cchBuffer);
}
