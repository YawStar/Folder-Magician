using System.Diagnostics;

namespace YawStar.FolderMagician;

/// <summary>
/// Windows 11 modern context menu registration (sparse package).
/// The installer places FolderMagicianShell.dll, AppxManifest.xml and
/// Assets beside the exe; registering the manifest gives the app the
/// package identity Explorer requires for the modern menu.
/// Unregistering removes the package (classic registry menu is
/// handled separately by ContextMenuService).
/// </summary>
internal static class ShellRegistrationService
{
    private static string ExeDir => AppContext.BaseDirectory;

    public static void Register()
    {
        string manifest = Path.Combine(ExeDir, "AppxManifest.xml");
        string dll = Path.Combine(ExeDir, "FolderMagicianShell.dll");
        if (!File.Exists(dll) || !File.Exists(manifest))
            throw new FileNotFoundException(
                "FolderMagicianShell.dll / AppxManifest.xml not found beside the exe.\n" +
                "Please reinstall YawStar Folder Magician.");
        RunPowerShell(
            $"Add-AppxPackage -Register '{manifest}' -ExternalLocation '{ExeDir.TrimEnd('\\')}'");
    }

    public static void Unregister() =>
        RunPowerShell("Get-AppxPackage YawStar.FolderMagician | Remove-AppxPackage");

    private static void RunPowerShell(string command)
    {
        var psi = new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -Command \"{command}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException("Could not start PowerShell.");
        string error = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        if (proc.ExitCode != 0)
            throw new InvalidOperationException(
                (string.IsNullOrWhiteSpace(error) ? "Registration failed." : error.Trim()) +
                "\n\nMake sure Developer Mode is ON:\n" +
                "Settings > Privacy & security > For developers.");
    }
}
