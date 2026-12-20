using System.Diagnostics;
using Microsoft.Win32;

namespace YawStar.FolderMagician;

/// <summary>
/// Windows 11 modern context menu registration (sparse package).
/// The installer places FolderMagicianShell.dll, AppxManifest.xml and
/// Assets beside the exe; registering the manifest gives the app the
/// package identity Explorer requires for the modern menu.
/// Unregistering removes the package (classic registry menu is
/// handled separately by ContextMenuService).
///
/// Loose (unsigned) registration only works with Developer Mode ON;
/// a distributed sparse package must be signed with a trusted cert.
/// </summary>
internal static class ShellRegistrationService
{
    private static string ExeDir => AppContext.BaseDirectory;

    /// <summary>Checks everything Register() needs BEFORE the caller
    /// unregisters the classic menu. Registering Modern unregisters
    /// Classic first (only one menu at a time), so a failure that was
    /// knowable up front - not Windows 11, Developer Mode off, files
    /// missing - must not leave the user with no menu at all.</summary>
    public static void EnsureCanRegister()
    {
        if (!AppInfo.IsWindows11)
            throw new InvalidOperationException(
                "The modern menu needs Windows 11.\n" +
                "On Windows 10, use Register Classic Menu instead.");
        string manifest = Path.Combine(ExeDir, "AppxManifest.xml");
        string dll = Path.Combine(ExeDir, "FolderMagicianShell.dll");
        string logo = Path.Combine(ExeDir, "Assets", "StoreLogo.png");
        if (!File.Exists(dll) || !File.Exists(manifest) || !File.Exists(logo))
            throw new FileNotFoundException(
                "FolderMagicianShell.dll / AppxManifest.xml / Assets not found beside the exe.\n" +
                "Please reinstall YawStar Folder Magician.");
        if (!IsDeveloperModeOn())
            throw new InvalidOperationException(
                "Developer Mode is OFF, so Windows will not register the modern menu.\n\n" +
                "Turn it on first:\n" +
                "Settings > Privacy & security > For developers > Developer Mode.");
    }

    private static bool IsDeveloperModeOn()
    {
        try
        {
            // Registry64 view: this exe is x86, and the 32-bit view of
            // HKLM\SOFTWARE is redirected away from where Windows
            // writes the AppModelUnlock values.
            using var hklm = RegistryKey.OpenBaseKey(
                RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock");
            return key?.GetValue("AllowDevelopmentWithoutDevLicense") is int v && v == 1;
        }
        catch { return true; } // unsure: let Register() try and report
    }

    public static void Register()
    {
        EnsureCanRegister();
        string manifest = Path.Combine(ExeDir, "AppxManifest.xml");

        try
        {
            RunPowerShell(
                $"Add-AppxPackage -Register {Quote(manifest)} " +
                $"-ExternalLocation {Quote(ExeDir.TrimEnd('\\'))}");
            // Add-AppxPackage can report an error without PowerShell
            // returning a failing exit code, so verify the package
            // really is registered before claiming success.
            if (!IsRegistered())
                throw new InvalidOperationException(
                    "The package did not register (no YawStar.FolderMagician package found afterwards).");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                ex.Message +
                "\n\nMake sure Developer Mode is ON:\n" +
                "Settings > Privacy & security > For developers.", ex);
        }
    }

    /// <summary>Fast check without PowerShell: a registered package gets
    /// a folder under %LocalAppData%\Packages. Used so unregistering a
    /// menu that was never registered does not wait on PowerShell.</summary>
    public static bool IsRegisteredFast()
    {
        try
        {
            string packages = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Packages");
            if (Directory.Exists(packages) &&
                Directory.EnumerateDirectories(packages, "YawStar.FolderMagician_*").Any())
                return true;
            // The Packages folder is app data; the registration record
            // itself lives in the AppModel repository. Check both, so a
            // registered package whose data folder was never created is
            // not mistaken for "not registered" (which would skip the
            // unregister and leave both menus showing).
            using var hkcu = RegistryKey.OpenBaseKey(
                RegistryHive.CurrentUser, RegistryView.Registry64);
            using var repo = hkcu.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows" +
                @"\CurrentVersion\AppModel\Repository\Packages");
            return repo != null && repo.GetSubKeyNames().Any(n =>
                n.StartsWith("YawStar.FolderMagician_",
                    StringComparison.OrdinalIgnoreCase));
        }
        catch { return true; } // unsure: fall back to the PowerShell path
    }

    public static void Unregister()
    {
        if (!IsRegisteredFast()) return; // nothing to do, no PowerShell wait
        RunPowerShell(
            "$pkg = Get-AppxPackage YawStar.FolderMagician; " +
            "if ($pkg) { $pkg | Remove-AppxPackage }");
        if (IsRegistered())
            throw new InvalidOperationException(
                "The package is still registered after Remove-AppxPackage.");
    }

    private static bool IsRegistered()
    {
        string output = RunPowerShell(
            "if (Get-AppxPackage YawStar.FolderMagician) { 'yes' } else { 'no' }");
        return output.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    // PowerShell single-quoted string: only '' (doubled quote) escapes.
    private static string Quote(string value) =>
        "'" + value.Replace("'", "''") + "'";

    private static string RunPowerShell(string command)
    {
        // x86 process: plain powershell.exe resolves to 32-bit PowerShell
        // where Appx cmdlets may not work; Sysnative reaches 64-bit.
        string ps = Environment.Is64BitOperatingSystem
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Sysnative", "WindowsPowerShell", "v1.0", "powershell.exe")
            : "powershell.exe";
        if (!File.Exists(ps)) ps = "powershell.exe";
        var psi = new ProcessStartInfo(ps,
            "-NoProfile -ExecutionPolicy Bypass -Command " +
            "\"$ErrorActionPreference = 'Stop'; " + command + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException("Could not start PowerShell.");
        // Read both streams concurrently: reading one to the end while
        // the other fills its pipe buffer can deadlock.
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        if (!proc.WaitForExit(60_000))
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException("PowerShell did not finish within 60 seconds.");
        }
        string error = stderr.GetAwaiter().GetResult();
        string output = stdout.GetAwaiter().GetResult();
        if (proc.ExitCode != 0)
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(error)
                    ? "PowerShell command failed."
                    : error.Trim());
        return output;
    }
}
