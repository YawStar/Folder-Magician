using Microsoft.Win32;

namespace YawStar.FolderMagician;

/// <summary>
/// Explorer right-click menu: "YS Folder Magician" with the 13 colour folders,
/// Restore Default and Open. Port of _ContextMenu, with two fixes:
///  1. Written under HKCU\Software\Classes — no admin, no separate
///     ContextMenuRegistration.exe needed.
///  2. Commands point at the CURRENT exe path. The AutoIt code hard-coded
///     "YawStar Folder Magician_v1.5.2.28.exe", so the menu broke on rename/update.
/// Note: on Windows 11 this appears under "Show more options" (classic menu).
/// </summary>
internal static class ContextMenuService
{
    private const string MenuKey = @"Software\Classes\Directory\shell\YawStar.FolderMagician";
    private const string BackgroundMenuKey = @"Software\Classes\Directory\Background\shell\YawStar.FolderMagician";

    public static bool IsInstalled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(MenuKey);
            return key != null;
        }
    }

    public static void Install()
    {
        IconFactory.EnsureBuiltInPacks(); // menu icons must exist on disk
        string exe = Application.ExecutablePath;

        // Right-click ON a folder  ->  %1 is that folder
        BuildMenu(MenuKey, exe, "%1");
        // Folder right-click only (no Directory\Background menu);
        // remove any background menu left by older versions.
        Registry.CurrentUser.DeleteSubKeyTree(BackgroundMenuKey, throwOnMissingSubKey: false);

        SettingsStore.Set("ContextMenuRegistration", "1");
    }

    public static void Uninstall()
    {
        Registry.CurrentUser.DeleteSubKeyTree(MenuKey, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(BackgroundMenuKey, throwOnMissingSubKey: false);
        SettingsStore.Set("ContextMenuRegistration", "0");
    }

    private static void BuildMenu(string rootKey, string exe, string placeholder)
    {
        using (var root = Registry.CurrentUser.CreateSubKey(rootKey))
        {
            root.SetValue("MUIVerb", "YS Folder Magician");
            root.SetValue("SubCommands", "");
            root.SetValue("Icon", $"\"{exe}\",0");
        }

        for (int i = 0; i < IconFactory.ColorFolders.Length; i++)
        {
            string name = IconFactory.ColorFolders[i].Name;
            string icon = IconFactory.ColorIconPath(i);
            AddItem(rootKey, $"{i:00}_{name}", name, $"\"{icon}\"",
                    $"\"{exe}\" --change-icon \"{placeholder}\" \"{icon}\"");
        }

        AddItem(rootKey, "14_Restore Default", "Restore Default", "Shell32.dll,295",
                $"\"{exe}\" --restore-default \"{placeholder}\"");
        AddItem(rootKey, "15_Open with YS Folder Magician", "Open with YS Folder Magician",
                $"\"{exe}\",0", $"\"{exe}\" --select-folder \"{placeholder}\"");
    }

    private static void AddItem(string rootKey, string subKey, string verb, string icon, string command)
    {
        using var item = Registry.CurrentUser.CreateSubKey($@"{rootKey}\shell\{subKey}");
        item.SetValue("MUIVerb", verb);
        item.SetValue("Icon", icon);
        using var cmd = item.CreateSubKey("command");
        cmd.SetValue("", command);
    }
}
