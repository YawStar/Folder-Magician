using System.IO.Pipes;

namespace YawStar.FolderMagician;

/// <summary>
/// Single instance, like the AutoIt _Singleton($App_Name, 1) check:
/// a second launch does not open another window — it wakes the running
/// instance (WinActivate) and, if it was started with --select-folder,
/// hands that folder over to it. Silent CLI modes (--change-icon etc.)
/// bypass this, so context-menu actions still work while the GUI is open.
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\YawStar Folder Magician";
    // Per-user pipe name (SID): a machine-wide name breaks under fast
    // user switching, where the second user cannot create the pipe.
    private static string PipeName =>
        "YawStar.FolderMagician.SingleInstance." +
        (System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value ?? "default");

    private static Mutex? _mutex;

    /// <summary>True if this process is the first (GUI) instance.</summary>
    public static bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        return createdNew;
    }

    public static void Release()
    {
        try { _mutex?.ReleaseMutex(); } catch { }
        _mutex?.Dispose(); _mutex = null;
    }

    /// <summary>
    /// Second instance: send the folder to load ("" = just activate)
    /// to the running instance. Retries briefly in case it is still starting.
    /// </summary>
    public static bool SendToRunningInstance(string? folder)
    {
        for (int attempt = 0; attempt < 15; attempt++)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
                client.Connect(500);
                using var writer = new StreamWriter(client);
                writer.WriteLine(folder ?? "");
                writer.Flush();
                return true;
            }
            catch
            {
                Thread.Sleep(200);
            }
        }
        return false;
    }

    /// <summary>
    /// First instance: listen for later launches. The callback receives the
    /// folder path ("" for activate-only) on a background thread —
    /// marshal to the UI thread inside the callback.
    /// </summary>
    public static void StartListening(Action<string> onMessage)
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName, PipeDirection.In, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    server.WaitForConnection();
                    using var reader = new StreamReader(server);
                    string message = reader.ReadLine() ?? "";
                    onMessage(message.Trim());
                }
                catch
                {
                    // Pipe busy / client vanished: keep listening.
                    Thread.Sleep(100);
                }
            }
        })
        {
            IsBackground = true,
            Name = "SingleInstanceListener",
        };
        thread.Start();
    }
}
