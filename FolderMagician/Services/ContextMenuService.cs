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

        // Submenus: Color / Design / Personal, like the modern menu
        AddGroup(rootKey, "00_Color", "Color", exe, placeholder,
            IconFactory.ColorFolders.Select(f => f.Name).ToArray(), IconFactory.ColorIconPath);
        AddGroup(rootKey, "01_Design", "Design", exe, placeholder,
            IconFactory.DesignFolders.Select(f => f.Name).ToArray(), IconFactory.DesignIconPath);
        AddGroup(rootKey, "02_Personal", "Personal", exe, placeholder,
            IconFactory.PersonalFolders.Select(f => f.Name).ToArray(), IconFactory.PersonalIconPath);

        AddItem(rootKey, "03_Restore Default", "Restore Default", "Shell32.dll,295",
                $"\"{exe}\" --restore-default \"{placeholder}\"");
        AddItem(rootKey, "04_Open with YS Folder Magician", "Open with YS Folder Magician",
                $"\"{exe}\",0", $"\"{exe}\" --select-folder \"{placeholder}\"");
    }

    private static void AddGroup(string rootKey, string subKey, string title,
        string exe, string placeholder, string[] names, Func<int, string> iconPath)
    {
        string groupKey = $@"{rootKey}\shell\{subKey}";
        using (var group = Registry.CurrentUser.CreateSubKey(groupKey))
        {
            group.SetValue("MUIVerb", title);
            group.SetValue("SubCommands", "");
            group.SetValue("Icon", $"\"{Path.Combine(AppContext.BaseDirectory, "MenuIcons", title + "_Icon.ico")}\"");
        }
        for (int i = 0; i < names.Length; i++)
        {
            string icon = iconPath(i);
            AddItem(groupKey, $"{i:00}_{names[i]}", names[i], $"\"{icon}\"",
                    $"\"{exe}\" --change-icon \"{placeholder}\" \"{icon}\"");
        }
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
