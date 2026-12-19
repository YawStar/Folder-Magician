using System.Text;

namespace YawStar.FolderMagician;

/// <summary>What _Read_DesktopIni_Infos returned: [IconPath, IconIndex, InfoTip, FolderName, CLSID]</summary>
internal sealed class DesktopIniInfo
{
    public string IconPath = "";     // as written in desktop.ini (may be relative / contain %vars%)
    public int IconIndex;
    public string InfoTip = "";
    public string LocalizedResourceName = "";
    public string Clsid = "";
    public bool HasIni;
    /// <summary>Every icon path the ini mentions, best first (IconFile, IconResource, CLSID).</summary>
    public List<(string Path, int Index)> IconCandidates = new();
}

/// <summary>
/// Reads / writes desktop.ini — the heart of the program.
/// Port of _Read_DesktopIni_Infos, _ChangeFolderIcon, _RestoreFolder.
/// </summary>
internal static class DesktopIniService
{
    private static string IniPath(string folder) => Path.Combine(folder, "desktop.ini");

    // ------------------------------------------------------------------ read
    public static DesktopIniInfo Read(string folder)
    {
        var info = new DesktopIniInfo();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return info;

        string ini = IniPath(folder);
        if (!File.Exists(ini)) return info;
        info.HasIni = true;

        string iconResource = "", iconFile = "";
        int iconIndex = 0;

        foreach (var (section, key, value) in ParseIni(ini))
        {
            if (!section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) &&
                !section.Equals("ShellClassInfo", StringComparison.OrdinalIgnoreCase)) continue;
            switch (key.ToLowerInvariant())
            {
                case "iconresource": iconResource = value; break;
                case "iconfile": iconFile = value; break;
                case "iconindex": int.TryParse(value, out iconIndex); break;
                case "infotip": info.InfoTip = value; break;
                case "localizedresourcename": info.LocalizedResourceName = value; break;
                case "clsid": info.Clsid = value; break;
            }
        }

        // Original _Read_DesktopIni_Infos: IconFile wins over IconResource.
        // SHGetSetFolderCustomSettings writes IconFile/IconIndex and can
        // leave a stale IconResource pointing at a deleted icon, which
        // made some folders preview as default.
        if (!string.IsNullOrEmpty(iconFile))
        {
            info.IconPath = iconFile.Trim().Trim('"');
            info.IconIndex = iconIndex;
        }
        else if (!string.IsNullOrEmpty(iconResource))
        {
            // "path,index" — split on the LAST comma so paths with commas survive
            int comma = iconResource.LastIndexOf(',');
            if (comma > 0 && int.TryParse(iconResource[(comma + 1)..].Trim(), out int idx))
            {
                info.IconPath = iconResource[..comma].Trim().Trim('"');
                info.IconIndex = idx;
            }
            else info.IconPath = iconResource.Trim().Trim('"');
        }

        // Keep every candidate: IconFile and IconResource can disagree
        // (one stale, one correct), and the icon may live outside the
        // folder at its original location. Resolve tries them in order.
        if (!string.IsNullOrEmpty(iconFile))
            info.IconCandidates.Add((iconFile.Trim().Trim('"'), iconIndex));
        if (!string.IsNullOrEmpty(iconResource))
        {
            int comma = iconResource.LastIndexOf(',');
            if (comma > 0 && int.TryParse(iconResource[(comma + 1)..].Trim(), out int rIdx))
                info.IconCandidates.Add((iconResource[..comma].Trim().Trim('"'), rIdx));
            else
                info.IconCandidates.Add((iconResource.Trim().Trim('"'), 0));
        }

        // CLSID folders take their icon from the registry ( _GetCLSIDIcon )
        if (string.IsNullOrEmpty(info.IconPath) && !string.IsNullOrEmpty(info.Clsid))
        {
            string? clsidIcon = GetClsidIcon(info.Clsid);
            if (!string.IsNullOrEmpty(clsidIcon))
            {
                int comma = clsidIcon.LastIndexOf(',');
                if (comma > 0 && int.TryParse(clsidIcon[(comma + 1)..].Trim(), out int idx))
                {
                    info.IconPath = clsidIcon[..comma].Trim();
                    info.IconIndex = idx;
                }
                else info.IconPath = clsidIcon;
            }
        }

        return info;
    }

    private static string? GetClsidIcon(string clsid)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey($@"CLSID\{clsid}\DefaultIcon");
            return key?.GetValue("")?.ToString();
        }
        catch { return null; }
    }

    /// <summary>Resolve the icon path from desktop.ini to a real file, if it exists.</summary>
    public static string? ResolveIconFile(string folder, DesktopIniInfo info)
    {
        // Try IconFile, then IconResource: either can be the stale one.
        // Paths may be relative to the folder, absolute elsewhere (icon
        // kept at its original location), or contain %variables%.
        var candidates = info.IconCandidates.Count > 0
            ? info.IconCandidates
            : new List<(string, int)> { (info.IconPath, info.IconIndex) };
        foreach (var (path, _) in candidates)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            if (File.Exists(expanded)) return expanded;
            string inFolder = Path.Combine(folder, expanded);
            if (File.Exists(inFolder)) return inFolder;
            // Name-only mismatch: same file name inside the folder?
            string byName = Path.Combine(folder, Path.GetFileName(expanded));
            if (File.Exists(byName)) return byName;
        }

        // Ini points at a missing file: fall back to the YSFolderIcon
        // actually present in the folder (newest), like Explorer shows.
        try
        {
            return Directory.GetFiles(folder, "YSFolderIcon_*.ico")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }
        catch { return null; }
    }

    // ----------------------------------------------------------------- apply
    /// <summary>
    /// _ChangeFolderIcon: copy the icon into the folder as YSFolderIcon_xxxxx.ico
    /// (hidden + system), write desktop.ini (Unicode, so Burmese InfoTips survive),
    /// mark the folder ReadOnly so Explorer honours desktop.ini, refresh the shell.
    /// Pass iconSourcePath = null to keep the folder's current icon and only
    /// update InfoTip / Folder Name / CLSID.
    /// </summary>
    /// <returns>Full path of the icon now installed in the folder, if any.</returns>
    public static string? Apply(string folder, string? iconSourcePath,
                             string infoTip, string folderName, string clsid)
    {
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException("The selected folder does not exist.");

        var existing = Read(folder);
        string? iconResource = null;
        string? shellIconFile = null;
        int shellIconIndex = 0;

        string? installedIconName = null;
        if (!string.IsNullOrEmpty(iconSourcePath) && File.Exists(iconSourcePath))
        {
            string iconName = $"YSFolderIcon_{Random.Shared.Next(10000, 90001)}.ico";
            string dest = Path.Combine(folder, iconName);
            File.Copy(iconSourcePath, dest, overwrite: true);
            File.SetAttributes(dest, FileAttributes.Hidden | FileAttributes.System); // "+SH"
            installedIconName = iconName;
            iconResource = iconName + ",0";
            shellIconFile = iconName; // relative, like $aIcon[0] in the original
            shellIconIndex = 0;
        }
        else if (!string.IsNullOrEmpty(existing.IconPath))
        {
            // Keep whatever icon the folder already has
            iconResource = existing.IconPath + "," + existing.IconIndex;
            shellIconFile = existing.IconPath;
            shellIconIndex = existing.IconIndex;
        }

        // Preserve unrelated sections/keys already in desktop.ini
        var kept = new List<string>();
        string ini = IniPath(folder);
        if (File.Exists(ini))
        {
            string section = "";
            foreach (string raw in ReadIniLines(ini))
            {
                string line = raw.Trim();
                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    section = line[1..^1].Trim();
                    if (section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) ||
                        section.Equals("Generator", StringComparison.OrdinalIgnoreCase))
                        continue;
                    kept.Add(raw);
                }
                else if (section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) ||
                         section.Equals("Generator", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // rewritten below
                }
                else if (line.Length > 0) kept.Add(raw);
            }
        }

        var sb = new StringBuilder();
        foreach (string line in kept) sb.AppendLine(line);
        sb.AppendLine("[.ShellClassInfo]");
        if (iconResource != null) sb.AppendLine($"IconResource={iconResource}");
        if (!string.IsNullOrEmpty(infoTip)) sb.AppendLine($"InfoTip={infoTip}");
        if (!string.IsNullOrEmpty(folderName)) sb.AppendLine($"LocalizedResourceName={folderName}");
        if (!string.IsNullOrEmpty(clsid)) sb.AppendLine($"CLSID={clsid}");
        sb.AppendLine("[Generator]");
        sb.AppendLine($"Name=Generated by {AppInfo.AppName}_v{AppInfo.Version}");
        sb.AppendLine($"Time={DateTime.Now:d/M/yyyy_HH:mm:ss}");
        sb.AppendLine($"Home Page={AppInfo.AppHomePage}");

        // WinAPI first: SHGetSetFolderCustomSettings(FCS_FORCEWRITE) makes
        // Explorer repaint the icon immediately, but it rewrites
        // desktop.ini with only the icon - calling it after our write
        // dropped LocalizedResourceName/CLSID, so name/CLSID changes
        // only appeared on the NEXT Apply. Our ini write goes last.
        if (!string.IsNullOrEmpty(shellIconFile))
            NativeMethods.SetFolderCustomIcon(folder, shellIconFile, shellIconIndex);

        if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
        File.WriteAllText(ini, sb.ToString(), Encoding.Unicode); // UTF-16LE + BOM
        File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);

        var dir = new DirectoryInfo(folder);
        dir.Attributes |= FileAttributes.ReadOnly;
        // Bump the folder timestamp so Explorer notices desktop.ini
        // changed even when only InfoTip/Folder Name/CLSID changed.
        try { Directory.SetLastWriteTime(folder, DateTime.Now); } catch { }

        // Remove every older YSFolderIcon_*.ico we installed, keeping only
        // the new one. (Reading the old name from desktop.ini alone missed
        // the first icon: SHGetSetFolderCustomSettings rewrites the ini,
        // so the first Apply's icon was never cleaned up and survived
        // Restore Default.)
        if (installedIconName != null)
            DeleteAllInstalledIcons(folder, installedIconName);

        NativeMethods.RefreshShellIcons(folder);
        NativeMethods.FlushShellFolderCache(); // _WinAPI_ShellFlushSFCache()

        return installedIconName != null
            ? Path.Combine(folder, installedIconName)
            : ResolveIconFile(folder, Read(folder));
    }

    // --------------------------------------------------------------- restore
    /// <summary>_RestoreFolder: delete our icon + desktop.ini, clear ReadOnly, refresh.</summary>
    public static void RestoreDefault(string folder)
    {
        if (!Directory.Exists(folder)) return;
        var info = Read(folder);

        // WinAPI clear first, like _RestoreFolder, then delete the files
        NativeMethods.ClearFolderCustomSettings(folder);
        DeleteAllInstalledIcons(folder, keepName: null);

        string ini = IniPath(folder);
        if (File.Exists(ini))
        {
            File.SetAttributes(ini, FileAttributes.Normal);
            File.Delete(ini);
        }

        var dir = new DirectoryInfo(folder);
        dir.Attributes &= ~FileAttributes.ReadOnly;

        NativeMethods.RefreshShellIcons(folder);
    }

    /// <summary>
    /// Delete every YSFolderIcon_*.ico we installed in this folder,
    /// except keepName (the one just installed). Only our own naming
    /// pattern is touched, never system files or the user's icons.
    /// </summary>
    private static void DeleteAllInstalledIcons(string folder, string? keepName)
    {
        foreach (string file in Directory.GetFiles(folder, "YSFolderIcon_*.ico"))
        {
            if (keepName != null &&
                Path.GetFileName(file).Equals(keepName, StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                File.SetAttributes(file, FileAttributes.Normal); // "-RS"
                File.Delete(file);
            }
            catch { /* in use by Explorer; next Apply/Restore retries */ }
        }
    }

    // ------------------------------------------------------------------ ini
    private static string[] ReadIniLines(string path)
    {
        // desktop.ini may be Unicode or ANSI depending on who wrote it
        byte[] bytes = File.ReadAllBytes(path);
        // The shell rewrites desktop.ini as UTF-16LE, sometimes without
        // a BOM; AutoIt's IniRead (profile API) handles all of these.
        string text;
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            text = Encoding.Unicode.GetString(bytes);
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            text = Encoding.BigEndianUnicode.GetString(bytes);
        else if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            text = Encoding.UTF8.GetString(bytes);
        else if (bytes.Length >= 4 && bytes[1] == 0 && bytes[3] == 0 && bytes[0] != 0)
            text = Encoding.Unicode.GetString(bytes); // UTF-16LE, no BOM
        else
            text = Encoding.Default.GetString(bytes);
        return text.TrimStart('\uFEFF').Replace("\r\n", "\n").Split('\n');
    }

    private static IEnumerable<(string Section, string Key, string Value)> ParseIni(string path)
    {
        string section = "";
        foreach (string raw in ReadIniLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq > 0) yield return (section, line[..eq].Trim(), line[(eq + 1)..].Trim());
        }
    }
}
