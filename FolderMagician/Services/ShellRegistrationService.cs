using System.Diagnostics;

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

    public static void Register()
    {
        string manifest = Path.Combine(ExeDir, "AppxManifest.xml");
        string dll = Path.Combine(ExeDir, "FolderMagicianShell.dll");
        string logo = Path.Combine(ExeDir, "Assets", "StoreLogo.png");
        if (!File.Exists(dll) || !File.Exists(manifest) || !File.Exists(logo))
            throw new FileNotFoundException(
                "FolderMagicianShell.dll / AppxManifest.xml / Assets not found beside the exe.\n" +
                "Please reinstall YawStar Folder Magician.");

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

    public static void Unregister()
    {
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
        var psi = new ProcessStartInfo("powershell.exe",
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
        proc.WaitForExit();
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
