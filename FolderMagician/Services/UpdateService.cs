using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace YawStar.FolderMagician;

/// <summary>
/// Check for Update without the GitHub API (api.github.com is sometimes
/// blocked by ISPs): every release ships a ReleaseInfo.json asset, and
/// GitHub's /releases/latest/download/ URL always redirects to the newest
/// release's file with that name.
/// ReleaseInfo.json format (generate it with make-release.ps1, do not
/// write the hash by hand):
/// { "version": "1.5.2.32",
///   "setupUrl": "https://github.com/YawStar/Folder-Magician/releases/download/v1.5.2.32/YawStarFolderMagician_Setup.exe",
///   "sha256": "&lt;SHA-256 of the Setup exe, hex&gt;",
///   "notes": "What's new..." }
/// The downloaded Setup is only run if its SHA-256 matches "sha256", so a
/// corrupted or substituted download is never executed silently.
/// </summary>
internal static class UpdateService
{
    private const string ReleaseInfoUrl =
        "https://github.com/YawStar/Folder-Magician/releases/latest/download/ReleaseInfo.json";

    private const string SetupUrlPrefix =
        "https://github.com/YawStar/Folder-Magician/releases/download/";

    public sealed record UpdateInfo(Version Latest, string Tag, string? SetupUrl, string? Sha256);

    public static async Task<UpdateInfo?> CheckAsync()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("YawStarFolderMagician");
        using var doc = JsonDocument.Parse(await http.GetStringAsync(ReleaseInfoUrl));
        var root = doc.RootElement;

        string version = root.GetProperty("version").GetString() ?? "";
        if (!Version.TryParse(version.TrimStart('v', 'V'), out var latest)) return null;

        string? setupUrl = root.TryGetProperty("setupUrl", out var url)
            ? url.GetString() : null;
        // Only ever download a Setup from this project's own releases,
        // whatever a (possibly tampered) ReleaseInfo.json says.
        if (setupUrl != null &&
            !setupUrl.StartsWith(SetupUrlPrefix, StringComparison.OrdinalIgnoreCase))
            setupUrl = null;

        string? sha256 = root.TryGetProperty("sha256", out var hash)
            ? hash.GetString()?.Trim().ToLowerInvariant() : null;
        return new UpdateInfo(latest, "v" + version.TrimStart('v', 'V'), setupUrl, sha256);
    }

    public static bool IsNewer(UpdateInfo info) =>
        info.Latest > Version.Parse(AppInfo.Version);

    /// <summary>Download the Setup exe to Temp, verify its SHA-256, run it
    /// silently (it relaunches the app via /RELAUNCH=1), then exit.</summary>
    public static async Task DownloadAndInstallAsync(UpdateInfo info)
    {
        if (info.SetupUrl == null) throw new InvalidOperationException("No Setup URL.");
        if (string.IsNullOrEmpty(info.Sha256))
            throw new InvalidOperationException(
                "ReleaseInfo.json has no sha256, so the download cannot be verified. " +
                "Please download the update from the GitHub releases page instead.");

        string path = Path.Combine(Path.GetTempPath(),
            $"YawStarFolderMagician_Setup_{info.Tag}.exe");
        using (var http = new HttpClient())
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("YawStarFolderMagician");
            await using var src = await http.GetStreamAsync(info.SetupUrl);
            await using var dst = File.Create(path);
            await src.CopyToAsync(dst);
        }

        string actual;
        await using (var fs = File.OpenRead(path))
            actual = Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
        if (!string.Equals(actual, info.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(path); } catch { /* best effort */ }
            throw new InvalidOperationException(
                "The downloaded Setup file does not match its SHA-256 checksum, " +
                "so it was deleted and not run. Please try again, or download " +
                "the update from the GitHub releases page.");
        }

        Process.Start(new ProcessStartInfo(path,
            "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RELAUNCH=1")
        { UseShellExecute = true });
        Application.Exit();
    }
}
