using System.Runtime.InteropServices;

namespace YawStar.FolderMagician;

/// <summary>Constants carried over 1:1 from the AutoIt source (App Global Constants).</summary>
internal static class AppInfo
{
    public const string AppName = "YawStar Folder Magician";
    public const string Version = "1.5.3.0";
    public const string ReleaseDate = "1/January/2027";
    public const string Programmer = "YawHackka";
    public const string Copyright = "YawHackka (YawStar)";
    public const string HomePage = "https://github.com/YawStar";
    public const string AppHomePage = "https://github.com/YawStar/Folder-Magician";
    public const string DonatePage = "https://yawstardancebox.github.io/donate";
    public const string UpdatePage = "https://github.com/YawStar/Folder-Magician/releases";
    public const string Email = "yawstar.2009@gmail.com";

    public const int AppWidth = 485;   // $App_Width
    public const int AppHeight = 430;  // $App_Height

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(
        ref int packageFullNameLength, IntPtr packageFullName);

    /// <summary>
    /// True when this process has package identity — either the full
    /// Microsoft Store MSIX or a sparse (external-location) package.
    /// ERROR_INSUFFICIENT_BUFFER (122) = identity present;
    /// APPMODEL_ERROR_NO_PACKAGE (15700) = unpackaged (Inno build).
    /// </summary>
    public static bool IsPackaged
    {
        get
        {
            int length = 0;
            return GetCurrentPackageFullName(ref length, IntPtr.Zero) == 122;
        }
    }

    /// <summary>
    /// True only for the full MSIX installed under WindowsApps (read-only
    /// install folder, Store handles updates). A sparse package keeps the
    /// exe in the normal Inno install folder, so it is NOT this.
    /// </summary>
    /// <summary>Windows 11 is build 22000+ (both report version 10.0).</summary>
    public static bool IsWindows11 =>
        Environment.OSVersion.Version.Build >= 22000;

    public static bool IsStorePackaged =>
        AppContext.BaseDirectory.Contains(@"\WindowsApps\",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>%AppData%\YawStar\YawStar Folder Magician  ($App_Data_Path)</summary>
    public static string DataPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YawStar", AppName);

    /// <summary>%AppData%\YawStar\YawStar Folder Magician\TEMP  ($App_Temp_Path)</summary>
    public static string TempPath => Path.Combine(DataPath, "TEMP");

    public static string TempIcon => Path.Combine(TempPath, "~Temp_Icon.ico");          // $TEMP_ICON
    public static string NewTempIcon() =>
        Path.Combine(TempPath, "~Temp_Icon_" + Guid.NewGuid().ToString("N") + ".ico");
    public static string TempTemplate => Path.Combine(TempPath, "~Temp_Template.ico");  // $TEMP_Template

    /// <summary>
    /// Icon packs: "RES ICONS" beside the exe first, exactly like the
    /// original (@ScriptDir\RES ICONS\...\Folder_00.ico). If that folder
    /// is missing, the AppData copy is used (drawn fallback packs).
    /// </summary>
    public static string ResIconsPath
    {
        get
        {
            string exeDir = AppContext.BaseDirectory;
            string besideExe = Path.Combine(exeDir, "RES ICONS");
            return Directory.Exists(besideExe)
                ? besideExe
                : Path.Combine(DataPath, "RES ICONS");
        }
    }

    public static void EnsureFolders()
    {
        Directory.CreateDirectory(DataPath);
        Directory.CreateDirectory(TempPath);
        Directory.CreateDirectory(Path.Combine(DataPath, "BINS"));
        Directory.CreateDirectory(Path.Combine(DataPath, "AUDIOS"));
        Directory.CreateDirectory(Path.Combine(DataPath, "FONTS"));
        Directory.CreateDirectory(Path.Combine(DataPath, "ICONS"));
        try
        {
            var di = new DirectoryInfo(TempPath);
            di.Attributes |= FileAttributes.Hidden | FileAttributes.System; // FileSetAttrib "+HS"
        }
        catch { /* non-fatal */ }
    }
}
