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
/// { "version": "1.5.3.0",
///   "setupUrl": "https://github.com/YawStar/Folder-Magician/releases/download/v1.5.3.0/YawStarFolderMagician_Setup.exe",
///   "sha256": "&lt;SHA-256 of the Setup exe, hex&gt;",
///   "notes": "What's new..." }
/// The downloaded Setup is only run if its SHA-256 matches "sha256", so a
/// corrupted or substituted download is never executed silently.
/// </summary>
internal static class UpdateService
{
    private const string ReleaseInfoUrl =
        "https://github.com/YawStar/Folder-Magician/releases/latest/download/ReleaseInfo.json";

    private const bool RequireValidSignature = false; // TODO: true after code-signing

    private const string SetupUrlPrefix =
        "https://github.com/YawStar/Folder-Magician/releases/download/";

    public sealed record UpdateInfo(Version Latest, string Tag, string? SetupUrl, string? Sha256, string? Notes = null);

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
        if (setupUrl != null && !IsTrustedSetupUrl(setupUrl))
            setupUrl = null;

        string? sha256 = root.TryGetProperty("sha256", out var hash)
            ? hash.GetString()?.Trim().ToLowerInvariant() : null;
        string? notes = root.TryGetProperty("notes", out var n) ? n.GetString() : null;
        return new UpdateInfo(latest, "v" + version.TrimStart('v', 'V'), setupUrl, sha256, notes);
    }

    public static bool IsNewer(UpdateInfo info) =>
        info.Latest > Version.Parse(AppInfo.Version);

    /// <summary>Download the Setup exe to Temp, verify its SHA-256, run it
    /// silently (it relaunches the app via /RELAUNCH=1), then exit.</summary>
    /// <returns>Path of the verified Setup exe, ready to run.</returns>
    public static async Task<string> DownloadAndInstallAsync(UpdateInfo info,
        IProgress<(long Done, long? Total)>? progress = null,
        CancellationToken cancel = default)
    {
        if (info.SetupUrl == null) throw new InvalidOperationException("No Setup URL.");
        if (string.IsNullOrEmpty(info.Sha256))
            throw new InvalidOperationException(
                "ReleaseInfo.json has no sha256, so the download cannot be verified. " +
                "Please download the update from the GitHub releases page instead.");

        string path = Path.Combine(Path.GetTempPath(),
            $"YawStarFolderMagician_Setup_{info.Tag}.exe");
        try
        {
            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("YawStarFolderMagician");
            using var resp = await http.GetAsync(info.SetupUrl,
                HttpCompletionOption.ResponseHeadersRead, cancel);
            resp.EnsureSuccessStatusCode();
            long? total = resp.Content.Headers.ContentLength;
            await using var src = await resp.Content.ReadAsStreamAsync(cancel);
            await using var dst = File.Create(path);
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, cancel)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), cancel);
                done += n;
                progress?.Report((done, total));
            }
        }
        catch (OperationCanceledException)
        {
            try { File.Delete(path); } catch { /* best effort */ }
            throw;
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

        // Authenticode: once releases are code-signed (SignPath/Azure
        // Trusted Signing), flip RequireValidSignature to true so an
        // unsigned or tampered Setup is never run.
        if (RequireValidSignature && !HasValidSignature(path))
        {
            try { File.Delete(path); } catch { }
            throw new InvalidOperationException(
                "The downloaded Setup does not have a valid code signature, " +
                "so it was deleted and not run.");
        }

        // The caller runs the Setup and exits: exiting from here would be
        // blocked by the About window's close-lock while downloading.
        return path;
    }

    /// <summary>Normalize the Uri first (so ".." segments cannot escape
    /// the prefix), then require https + github.com + our releases path
    /// and an .exe filename.</summary>
    private static bool IsTrustedSetupUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        string normalized = uri.AbsoluteUri; // dot segments resolved
        return uri.Scheme == Uri.UriSchemeHttps &&
               uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) &&
               normalized.StartsWith(SetupUrlPrefix, StringComparison.OrdinalIgnoreCase) &&
               uri.AbsolutePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
               !uri.AbsolutePath.Contains("..");
    }

    /// <summary>Authenticode check via WinVerifyTrust. Returns true when
    /// the file has a valid signature, false when unsigned/invalid.
    /// SHA-256 from the same release only detects corruption; a code
    /// signature (SignPath for OSS / Azure Trusted Signing) is what
    /// protects against a compromised release and SmartScreen warnings.</summary>
    public static bool HasValidSignature(string path)
    {
        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = (uint)System.Runtime.InteropServices.Marshal.SizeOf<WINTRUST_FILE_INFO>(),
            pcwszFilePath = path,
        };
        IntPtr filePtr = System.Runtime.InteropServices.Marshal.AllocHGlobal(
            System.Runtime.InteropServices.Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            System.Runtime.InteropServices.Marshal.StructureToPtr(fileInfo, filePtr, false);
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)System.Runtime.InteropServices.Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = 2, // WTD_UI_NONE
                fdwRevocationChecks = 0, // WTD_REVOKE_NONE
                dwUnionChoice = 1, // WTD_CHOICE_FILE
                pFile = filePtr,
                dwStateAction = 1, // WTD_STATEACTION_VERIFY
                dwProvFlags = 0x1000, // WTD_CACHE_ONLY_URL_RETRIEVAL
            };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            int result = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            data.dwStateAction = 2; // WTD_STATEACTION_CLOSE
            WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            return result == 0;
        }
        catch { return false; }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(filePtr); }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]
        public string? pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [System.Runtime.InteropServices.DllImport("wintrust.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid actionId, ref WINTRUST_DATA data);
}
