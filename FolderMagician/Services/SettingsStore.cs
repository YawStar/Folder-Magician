using Microsoft.Win32;

namespace YawStar.FolderMagician;

/// <summary>
/// Registry settings, same key and value names as the AutoIt version:
/// HKEY_CURRENT_USER\SOFTWARE\YawStar\YawStar Folder Magician
/// </summary>
internal static class SettingsStore
{
    private const string RegPath = @"SOFTWARE\YawStar\" + AppInfo.AppName;

    // Portable mode: portable.txt beside the exe -> settings.ini beside exe
    private static string? PortableIni =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.txt"))
            ? Path.Combine(AppContext.BaseDirectory, "settings.ini") : null;

    public static string Get(string name, string fallback = "")
    {
        try
        {
            if (PortableIni is { } ini)
            {
                if (!File.Exists(ini)) return fallback;
                foreach (string line in File.ReadAllLines(ini))
                    if (line.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                        return line[(name.Length + 1)..];
                return fallback;
            }
            using var key = Registry.CurrentUser.OpenSubKey(RegPath);
            return key?.GetValue(name)?.ToString() ?? fallback;
        }
        catch { return fallback; }
    }

    public static void Set(string name, string value)
    {
        try
        {
            if (PortableIni is { } ini)
            {
                var lines = File.Exists(ini) ? File.ReadAllLines(ini).ToList() : new List<string>();
                lines.RemoveAll(l => l.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase));
                lines.Add(name + "=" + value);
                File.WriteAllLines(ini, lines);
                return;
            }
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
    public static bool BurmeseUi           { get => Get("BurmeseUi") == "1"; set => Set("BurmeseUi", value ? "1" : "0"); }
    public static bool AutoUpdateCheck     { get => Get("AutoUpdateCheck") == "1"; set => Set("AutoUpdateCheck", value ? "1" : "0"); }
    public static bool LightMode           { get => Get("LightMode") == "1"; set => Set("LightMode", value ? "1" : "0"); }
    public static bool ApplyToSubfolders { get => Get("ApplyToSubfolders") == "1"; set => Set("ApplyToSubfolders", value ? "1" : "0"); }
    public static bool AlwaysOnTop { get => Get("AlwaysOnTop") == "1"; set => Set("AlwaysOnTop", value ? "1" : "0"); }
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
