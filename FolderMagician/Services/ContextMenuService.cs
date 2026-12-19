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
    private const string ShellKey = @"Software\Classes\Directory\shell";
    private const string MenuKey = ShellKey + @"\YawStar.ZFolderMagician";
    private static readonly string[] AllMenuKeys =
    {
        ShellKey + @"\YawStar.AColorFolders",
        ShellKey + @"\YawStar.BDesignFolders",
        ShellKey + @"\YawStar.CPersonalFolders",
        MenuKey,
        // Pre-Patch-90 nested layout
        ShellKey + @"\YawStar.FolderMagician",
    };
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

        // Start from a clean tree: leftover keys from older menu layouts
        // mixed into the new one and Explorer rendered a truncated menu.
        foreach (string key in AllMenuKeys)
            Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
        // Right-click ON a folder  ->  %1 is that folder
        BuildMenu(exe, "%1");
        // Folder right-click only (no Directory\Background menu);
        // remove any background menu left by older versions.
        Registry.CurrentUser.DeleteSubKeyTree(BackgroundMenuKey, throwOnMissingSubKey: false);

        // Verify the whole tree landed; a half-written menu renders
        // truncated in Explorer with no error anywhere.
        int groups = AllMenuKeys.Take(4).Count(k =>
        {
            using var key = Registry.CurrentUser.OpenSubKey(k);
            return key != null;
        });
        if (groups != 4)
            throw new InvalidOperationException(
                $"Classic menu registration incomplete: {groups} of 4 entries written.");
        SettingsStore.Set("ContextMenuRegistration", "1");
    }

    public static void Uninstall()
    {
        foreach (string key in AllMenuKeys)
            Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(BackgroundMenuKey, throwOnMissingSubKey: false);
        SettingsStore.Set("ContextMenuRegistration", "0");
    }

    private static void BuildMenu(string exe, string placeholder)
    {
        // Flat top-level entries, like the modern menu. The nested
        // two-level cascading layout was written correctly to the
        // registry (verified by export) but Explorer rendered it
        // truncated: only Color/Design groups, Design with one item.
        AddGroup(AllMenuKeys[0], "Color Folders", exe, placeholder,
            IconFactory.ColorFolders.Select(f => f.Name).ToArray(), IconFactory.ColorIconPath);
        AddGroup(AllMenuKeys[1], "Design Folders", exe, placeholder,
            IconFactory.DesignFolders.Select(f => f.Name).ToArray(), IconFactory.DesignIconPath);
        AddGroup(AllMenuKeys[2], "Personal Folders", exe, placeholder,
            IconFactory.PersonalFolders.Select(f => f.Name).ToArray(), IconFactory.PersonalIconPath);

        using (var root = Registry.CurrentUser.CreateSubKey(MenuKey))
        {
            root.SetValue("MUIVerb", "YS Folder Magician");
            root.SetValue("SubCommands", "");
            root.SetValue("Icon", $"\"{exe}\",0");
        }
        AddItem(MenuKey, "00_Restore Default", "Restore Default", "Shell32.dll,295",
                $"\"{exe}\" --restore-default \"{placeholder}\"");
        AddItem(MenuKey, "01_Open with YS Folder Magician", "Open with YS Folder Magician",
                $"\"{exe}\",0", $"\"{exe}\" --select-folder \"{placeholder}\"");
    }

    private static void AddGroup(string groupKey, string title,
        string exe, string placeholder, string[] names, Func<int, string> iconPath)
    {
        using (var group = Registry.CurrentUser.CreateSubKey(groupKey))
        {
            group.SetValue("MUIVerb", title);
            group.SetValue("SubCommands", "");
            string groupIcon = Path.Combine(AppContext.BaseDirectory, "MenuIcons",
                title.Split(' ')[0] + "_Icon.ico");
            if (!File.Exists(groupIcon)) groupIcon = iconPath(0);
            group.SetValue("Icon", $"\"{groupIcon}\",0");
        }
        for (int i = 0; i < names.Length; i++)
        {
            string icon = iconPath(i);
            AddItem(groupKey, $"{i:00}_{names[i]}", names[i], $"\"{icon}\",0",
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
