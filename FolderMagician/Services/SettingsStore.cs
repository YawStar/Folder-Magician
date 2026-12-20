using Microsoft.Win32;

namespace YawStar.FolderMagician;

/// <summary>
/// Registry settings, same key and value names as the AutoIt version:
/// HKEY_CURRENT_USER\SOFTWARE\YawStar\YawStar Folder Magician
/// </summary>
internal static class SettingsStore
{
    private const string RegPath = @"SOFTWARE\YawStar\" + AppInfo.AppName;

    public static string Get(string name, string fallback = "")
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegPath);
            return key?.GetValue(name)?.ToString() ?? fallback;
        }
        catch { return fallback; }
    }

    public static void Set(string name, string value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegPath);
            key?.SetValue(name, value, RegistryValueKind.String);
        }
        catch { /* settings are best-effort */ }
    }

    public static int GetInt(string name, int fallback = 0) =>
        int.TryParse(Get(name), out int v) ? v : fallback;

    // Named accessors (value names match the .au3 exactly)
    public static string LastChoosedFolder { get => Get("LastChoosedFolder"); set => Set("LastChoosedFolder", value); }
    public static string LastChoosedIcon   { get => Get("LastChoosedIcon");   set => Set("LastChoosedIcon", value); }
    public static string LastChoosedRes    { get => Get("LastChoosedRes");    set => Set("LastChoosedRes", value); }
    public static string LastChoosedImage  { get => Get("lastChoosedImage");  set => Set("lastChoosedImage", value); }
    public static string LastApplyFolder   { get => Get("LastApplyFolder");   set => Set("LastApplyFolder", value); }
    public static bool LightMode           { get => Get("LightMode") == "1"; set => Set("LightMode", value ? "1" : "0"); }
    public static bool NoMsg               { get => Get("NoMsg") == "1";      set => Set("NoMsg", value ? "1" : "0"); }

    /// <summary>Stamped on every launch, like the AutoIt "Write Registry Values" region.</summary>
    public static void StampLaunch()
    {
        Set("ExePath", Application.ExecutablePath);
        Set("LastExecute", DateTime.Now.ToString("HH:mm:ss_dd-MM-yyyy", System.Globalization.CultureInfo.InvariantCulture));
        Set("Version", AppInfo.Version);
        Set("Home Page", AppInfo.AppHomePage);
        Set("ReleaseDate", AppInfo.ReleaseDate);
    }
}
