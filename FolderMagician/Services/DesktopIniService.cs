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
    /// <summary>True when IconPath came from the CLSID's registry icon, not from the ini.</summary>
    public bool IconFromClsid;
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

        // CLSID folders take their icon from the registry ( _GetCLSIDIcon ),
        // but only when the ini has no icon of its own. Without this check
        // a CLSID's registry icon replaced the folder's real icon, and
        // clearing the CLSID later wrote that registry icon into the ini.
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
                info.IconFromClsid = true;
                info.IconCandidates.Insert(0, (info.IconPath, info.IconIndex));
            }
        }

        return info;
    }

    public static string? GetClsidIcon(string clsid)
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
        // Atomic-ish: on any failure mid-Apply, restore the backup ini
        // and remove icons installed by this attempt.
        string ini = IniPath(folder);
        bool hadIni = File.Exists(ini);
        var beforeIcons = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "YSFolderIcon_*.ico").ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();
        try
        {
            return ApplyCore(folder, iconSourcePath, infoTip, folderName, clsid);
        }
        catch
        {
            try
            {
                string bak = ini + ".yawstar.bak";
                if (hadIni && File.Exists(bak))
                {
                    if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
                    File.Copy(bak, ini, overwrite: true);
                    File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
                }
                else if (!hadIni && File.Exists(ini))
                {
                    File.SetAttributes(ini, FileAttributes.Normal);
                    File.Delete(ini);
                }
                foreach (string f in Directory.GetFiles(folder, "YSFolderIcon_*.ico"))
                    if (!beforeIcons.Contains(f))
                    {
                        File.SetAttributes(f, FileAttributes.Normal);
                        File.Delete(f);
                    }
                NativeMethods.RefreshShellIcons(folder);
            }
            catch { /* rollback best-effort; original error wins */ }
            throw;
        }
    }

    private static string? ApplyCore(string folder, string? iconSourcePath,
                             string infoTip, string folderName, string clsid)
    {
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException("The selected folder does not exist.");
        if (!string.IsNullOrEmpty(iconSourcePath) && !File.Exists(iconSourcePath))
            throw new FileNotFoundException("The icon file does not exist:\n" + iconSourcePath, iconSourcePath);

        var existing = Read(folder);
        string? iconResource = null;
        string? shellIconFile = null;
        int shellIconIndex = 0;

        string? installedIconName = null;
        if (!string.IsNullOrEmpty(iconSourcePath) && File.Exists(iconSourcePath))
        {
            string iconName;
            do { iconName = $"YSFolderIcon_{Random.Shared.Next(10000, 90001)}.ico"; }
            while (File.Exists(Path.Combine(folder, iconName)));
            string dest = Path.Combine(folder, iconName);
            File.Copy(iconSourcePath, dest, overwrite: true);
            File.SetAttributes(dest, FileAttributes.Hidden | FileAttributes.System); // "+SH"
            installedIconName = iconName;
            iconResource = iconName + ",0";
            shellIconFile = iconName; // relative, like $aIcon[0] in the original
            shellIconIndex = 0;
        }
        else if (string.IsNullOrEmpty(clsid) && !string.IsNullOrEmpty(existing.IconPath) && !existing.IconFromClsid)
        {
            // Keep whatever icon the folder already has
            iconResource = existing.IconPath + "," + existing.IconIndex;
            shellIconFile = existing.IconPath;
            shellIconIndex = existing.IconIndex;
        }

        // Preserve unrelated sections/keys already in desktop.ini
        var kept = new List<string>();
        var keptShell = new List<string>();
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
                    if (section.Equals("Generator", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) ||
                        section.Equals("ShellClassInfo", StringComparison.OrdinalIgnoreCase))
                        continue; // header rewritten below; foreign keys kept
                    kept.Add(raw);
                }
                else if (section.Equals("Generator", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // rewritten below
                }
                else if (section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) ||
                         section.Equals("ShellClassInfo", StringComparison.OrdinalIgnoreCase))
                {
                    // Keep keys we do not own (e.g. ConfirmFileOp written
                    // by Windows/other tools); drop only our own keys.
                    string key = line.Split('=')[0].Trim();
                    if (!IsOurKey(key)) keptShell.Add(raw);
                }
                else if (line.Length > 0) kept.Add(raw);
            }
        }

        var sb = new StringBuilder();
        foreach (string line in kept) sb.AppendLine(line);
        sb.AppendLine("[.ShellClassInfo]");
        foreach (string line in keptShell) sb.AppendLine(line);
        if (iconResource != null) sb.AppendLine($"IconResource={iconResource}");
        // Same icon as IconFile/IconIndex: the shell wrote these a moment
        // ago (SetFolderCustomIcon) and Explorer may have cached them, so
        // the final ini must not contradict it.
        if (!string.IsNullOrEmpty(shellIconFile))
        {
            sb.AppendLine($"IconFile={shellIconFile}");
            sb.AppendLine($"IconIndex={shellIconIndex}");
        }
        if (!string.IsNullOrEmpty(infoTip)) sb.AppendLine($"InfoTip={infoTip}");
        if (!string.IsNullOrEmpty(folderName)) sb.AppendLine($"LocalizedResourceName={folderName}");
        if (!string.IsNullOrEmpty(clsid)) sb.AppendLine($"CLSID={clsid}");
        sb.AppendLine("[Generator]");
        sb.AppendLine($"Name=Generated by {AppInfo.AppName}_v{AppInfo.Version}");
        sb.AppendLine("Time=" + DateTime.Now.ToString("d/M/yyyy_HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
        sb.AppendLine($"Home Page={AppInfo.AppHomePage}");

        // WinAPI first: SHGetSetFolderCustomSettings(FCS_FORCEWRITE) makes
        // Explorer repaint the icon immediately, but it rewrites
        // desktop.ini with only the icon - calling it after our write
        // dropped LocalizedResourceName/CLSID, so name/CLSID changes
        // only appeared on the NEXT Apply. Our ini write goes last.
        BackupIni(folder); // before the shell rewrites desktop.ini

        // Folder attributes first, so Explorer already sees a customised
        // folder when it reacts to the desktop.ini writes below. ReadOnly
        // makes Explorer read desktop.ini; a CLSID folder also needs System.
        var dir = new DirectoryInfo(folder);
        var attrs = dir.Attributes | FileAttributes.ReadOnly;
        bool hadName = IniHasKey(ini, "LocalizedResourceName");
        if (!string.IsNullOrEmpty(clsid) || !string.IsNullOrEmpty(folderName))
            attrs |= FileAttributes.System;
        else if (!string.IsNullOrEmpty(existing.Clsid) || hadName)
            attrs &= ~FileAttributes.System;
        dir.Attributes = attrs;

        void WriteFinalIni()
        {
            if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
            WriteIniAtomic(ini, sb.ToString());
            File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
        }

        // 1) our ini with everything (Folder Name included) is on disk BEFORE
        //    the shell is told anything, so whatever it re-reads is current.
        WriteFinalIni();

        // 2) The shell calls: the shell sends its own change notification for
        //    each. CLSID appeared at once because of this; a name/InfoTip-only
        //    change never made such a call. InfoTip is always sent now.
        if (!string.IsNullOrEmpty(shellIconFile))
            NativeMethods.SetFolderCustomIcon(folder, shellIconFile, shellIconIndex);
        if (!string.IsNullOrEmpty(clsid))
            NativeMethods.SetFolderCustomClsid(folder, clsid);
        NativeMethods.SetFolderCustomInfoTip(folder, infoTip);

        // 3) The shell rewrites desktop.ini and drops keys it does not own
        //    (LocalizedResourceName), so ours is written again, last.
        WriteFinalIni();

        // Bump the folder timestamp so Explorer notices desktop.ini
        // changed even when only InfoTip/Folder Name/CLSID changed.
        try { Directory.SetLastWriteTime(folder, DateTime.Now); } catch { }

        // Remove every older YSFolderIcon_*.ico we installed, keeping only
        // the new one. (Reading the old name from desktop.ini alone missed
        // the first icon: SHGetSetFolderCustomSettings rewrites the ini,
        // so the first Apply's icon was never cleaned up and survived
        // Restore Default.)
        // The PREVIOUS icon is kept (deleted on the next Apply): Explorer
        // may still resolve the old desktop.ini for a moment, and a missing
        // file made it fall back to the default yellow folder.
        if (installedIconName != null)
            DeleteAllInstalledIcons(folder, installedIconName, keepNewestOther: 1);

        NativeMethods.RefreshShellIcons(folder); // also flushes the shell folder cache (once per batch)

        return installedIconName != null
            ? Path.Combine(folder, installedIconName)
            : ResolveIconFile(folder, Read(folder));
    }

    // --------------------------------------------------------------- restore
    /// <summary>_RestoreFolder: delete our icon + desktop.ini, clear ReadOnly, refresh.</summary>
    public static void RestoreDefault(string folder)
    {
        string iniPath = IniPath(folder);
        byte[]? originalIni = File.Exists(iniPath) ? File.ReadAllBytes(iniPath) : null;
        try { RestoreCore(folder); }
        catch
        {
            try
            {
                if (originalIni != null)
                {
                    if (File.Exists(iniPath)) File.SetAttributes(iniPath, FileAttributes.Normal);
                    File.WriteAllBytes(iniPath, originalIni);
                    File.SetAttributes(iniPath, FileAttributes.Hidden | FileAttributes.System);
                }
                NativeMethods.RefreshShellIcons(folder);
            }
            catch { }
            throw;
        }
    }

    private static bool IniHasKey(string ini, string key)
    {
        try
        {
            if (!File.Exists(ini)) return false;
            foreach (string raw in ReadIniLines(ini))
                if (raw.TrimStart().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
                    return true;
        }
        catch { }
        return false;
    }

    private static void RestoreCore(string folder)
    {
        if (!Directory.Exists(folder)) return;
        bool hadClsid = !string.IsNullOrEmpty(Read(folder).Clsid) ||
                        IniHasKey(IniPath(folder), "LocalizedResourceName");
        BackupIni(folder);
        DeleteAllInstalledIcons(folder, keepName: null);

        string ini = IniPath(folder);
        bool iniRemains = false;
        if (File.Exists(ini))
        {
            // Remove only our keys + our Generator section. Anything else
            // (ConfirmFileOp, other tools' sections, system localized
            // names we did not write) stays. Delete the file only when
            // nothing is left in it.
            var kept = new List<string>();
            string section = "";
            bool shellHeaderKept = false;
            foreach (string raw in ReadIniLines(ini))
            {
                string line = raw.Trim();
                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    section = line[1..^1].Trim();
                    if (section.Equals("Generator", StringComparison.OrdinalIgnoreCase)) continue;
                    if (section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) ||
                        section.Equals("ShellClassInfo", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!shellHeaderKept) { kept.Add("[.ShellClassInfo]"); shellHeaderKept = true; }
                        continue;
                    }
                    kept.Add(raw);
                }
                else if (section.Equals("Generator", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                else if (section.Equals(".ShellClassInfo", StringComparison.OrdinalIgnoreCase) ||
                         section.Equals("ShellClassInfo", StringComparison.OrdinalIgnoreCase))
                {
                    string key = line.Split('=')[0].Trim();
                    if (line.Length > 0 && !IsOurKey(key)) kept.Add(raw);
                }
                else if (line.Length > 0) kept.Add(raw);
            }
            // A lone [.ShellClassInfo] header means nothing is left.
            bool hasContent = kept.Any(l => l.Contains('=') || (l.Trim().StartsWith('[') && !l.Trim().Equals("[.ShellClassInfo]", StringComparison.OrdinalIgnoreCase)));
            File.SetAttributes(ini, FileAttributes.Normal);
            if (hasContent)
            {
                WriteIniAtomic(ini, string.Join(Environment.NewLine, kept) + Environment.NewLine);
                File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
                iniRemains = true;
            }
            else File.Delete(ini);
        }

        // Only clear ReadOnly when desktop.ini is really gone; if other
        // settings remain, Explorer still needs the flag to honour them.
        if (!iniRemains)
        {
            var dir = new DirectoryInfo(folder);
            dir.Attributes &= ~FileAttributes.ReadOnly;
            if (hadClsid) dir.Attributes &= ~FileAttributes.System;
        }
        // Shell clear AFTER our ini rewrite, so foreign keys we kept
        // are not wiped by FCS_FORCEWRITE first. If ini remains with
        // foreign keys, re-assert hidden/system after the clear.
        NativeMethods.ClearFolderCustomSettings(folder);
        string iniAfter = IniPath(folder);
        if (!iniRemains && File.Exists(iniAfter))
        { try { File.SetAttributes(iniAfter, FileAttributes.Normal); File.Delete(iniAfter); } catch { } }
        if (iniRemains && File.Exists(iniAfter))
            try { File.SetAttributes(iniAfter, FileAttributes.Hidden | FileAttributes.System); } catch { }
        NativeMethods.RefreshShellIcons(folder);
    }


    /// <summary>Drive root, Windows, Program Files (x86), System32,
    /// ProgramData, and their subfolders.</summary>
    public static bool IsSystemFolder(string folder)
    {
        try
        {
            string full = Path.GetFullPath(folder).TrimEnd('\\');
            string? root = Path.GetPathRoot(full)?.TrimEnd('\\');
            if (root != null && full.Equals(root, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (var special in new[]
            {
                Environment.SpecialFolder.Windows,
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.System,
                Environment.SpecialFolder.CommonApplicationData,
            })
            {
                string path = Environment.GetFolderPath(special).TrimEnd('\\');
                if (path.Length > 0 && (full.Equals(path, StringComparison.OrdinalIgnoreCase) ||
                    full.StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase)))
                    return true;
            }
        }
        catch { }
        return false;
    }


    private static void WriteIniAtomic(string ini, string content)
    {
        string tmp = ini + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tmp, content, Encoding.Unicode);
        if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
        File.Move(tmp, ini, overwrite: true);
    }

    private static bool IsOurKey(string key) =>
        key.Equals("IconResource", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("IconFile", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("IconIndex", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("InfoTip", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("LocalizedResourceName", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("CLSID", StringComparison.OrdinalIgnoreCase);

    /// <summary>Keep a hidden backup of the previous desktop.ini next to
    public static bool UndoLast(string folder)
    {
        string ini = Path.Combine(folder, "desktop.ini");
        string bak = ini + ".yawstar.bak";
        if (!File.Exists(bak)) return false;
        try { File.SetAttributes(ini, FileAttributes.Normal); } catch { }
        File.Copy(bak, ini, true);
        File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
        foreach (string cur in Directory.GetFiles(folder, "YSFolderIcon_*.ico"))
            if (!File.Exists(cur + ".yawstar.bak"))
            { try { File.SetAttributes(cur, FileAttributes.Normal); File.Delete(cur); } catch { } }
        foreach (string ibak in Directory.GetFiles(folder, "YSFolderIcon_*.ico.yawstar.bak"))
        {
            string icon = ibak[..^".yawstar.bak".Length];
            if (File.Exists(icon)) File.SetAttributes(icon, FileAttributes.Normal);
            File.Copy(ibak, icon, true);
            File.SetAttributes(icon, FileAttributes.Hidden | FileAttributes.System);
        }
        // Tell the shell via FCS API, like Apply, so Explorer repaints now
        var info = Read(folder);
        if (info.IconPath.Length > 0) NativeMethods.SetFolderCustomIcon(folder, info.IconPath, info.IconIndex);
        try { Directory.SetLastWriteTime(folder, DateTime.Now); } catch { }
        NativeMethods.RefreshShellIcons(folder);
        return true;
    }

    /// it (desktop.ini.yawstar.bak) before Apply/Restore changes it.</summary>
    private static void BackupIni(string folder)
    {
        try
        {
            string ini = IniPath(folder);
            if (!File.Exists(ini)) return;
            string bak = ini + ".yawstar.bak";
            if (File.Exists(bak)) File.SetAttributes(bak, FileAttributes.Normal);
            File.Copy(ini, bak, overwrite: true);
            File.SetAttributes(bak, FileAttributes.Hidden | FileAttributes.System);
            foreach (string old in Directory.GetFiles(folder, "*.yawstar.bak"))
                if (!old.EndsWith("desktop.ini.yawstar.bak", StringComparison.OrdinalIgnoreCase))
                { try { File.SetAttributes(old, FileAttributes.Normal); File.Delete(old); } catch { } }
            foreach (string icon in Directory.GetFiles(folder, "YSFolderIcon_*.ico"))
            {
                string ibak = icon + ".yawstar.bak";
                if (File.Exists(ibak)) File.SetAttributes(ibak, FileAttributes.Normal);
                File.Copy(icon, ibak, true);
                File.SetAttributes(ibak, FileAttributes.Hidden | FileAttributes.System);
            }
        }
        catch { /* backup is best-effort, never block the operation */ }
    }

    /// <summary>
    /// Delete every YSFolderIcon_*.ico we installed in this folder,
    /// except keepName (the one just installed). Only our own naming
    /// pattern is touched, never system files or the user's icons.
    /// </summary>
    private static void DeleteAllInstalledIcons(string folder, string? keepName, int keepNewestOther = 0)
    {
        var others = Directory.GetFiles(folder, "YSFolderIcon_*.ico")
            .Where(f => keepName == null ||
                !Path.GetFileName(f).Equals(keepName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Skip(keepNewestOther)
            .ToList();
        foreach (string file in others)
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal); // "-RS"
                File.Delete(file);
            }
            catch { /* in use by Explorer; next Apply/Restore retries */ }
        }
    }

    // ------------------------------------------------------------------ ini

    // Encoding.Default is UTF-8 on .NET Core, not the ANSI code page,
    // so ANSI desktop.ini text was corrupted then rewritten as UTF-16.
    private static readonly Encoding AnsiEncoding = CreateAnsiEncoding();
    private static Encoding CreateAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(0); // system ANSI code page (CP_ACP)
    }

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
            text = AnsiEncoding.GetString(bytes); // ANSI code page, not UTF-8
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
