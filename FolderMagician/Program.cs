namespace YawStar.FolderMagician;

/// <summary>
/// Entry point + command line, same switches as the AutoIt build:
///   --select-folder   "C:\Folder"                  open with folder loaded
///   --change-icon     "C:\Folder" "C:\icon.ico"    apply silently, exit
///   --restore-default "C:\Folder"                  restore silently, exit
///   --install-context-menu / --uninstall-context-menu
/// A bare folder path argument is also accepted (drag a folder onto the exe).
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // NOTE: ApplicationConfiguration.Initialize() (visual styles) is
        // called later, after USkin init — USkin must hook the process
        // before themed controls exist, like _USkin_Init before GUICreate.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogException(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogException(e.ExceptionObject as Exception ??
                new Exception(e.ExceptionObject?.ToString() ?? "Unknown error"));
        TaskScheduler.UnobservedTaskException += (_, e) =>
        { LogException(e.Exception); e.SetObserved(); };
        AppInfo.EnsureFolders();

        string? selectedFolder = null;

        if (args.Length >= 1)
        {
            switch (args[0].ToLowerInvariant())
            {
                case "--restore-default" when args.Length >= 2:
                    return RunSilent(() => { if (ConfirmSystemFolder(args[1])) DesktopIniService.RestoreDefault(args[1]); });

                case "--change-icon" when args.Length >= 3:
                    return RunSilent(() =>
                    {
                        if (!ConfirmSystemFolder(args[1])) return;
                        var info = DesktopIniService.Read(args[1]);
                        DesktopIniService.Apply(args[1], args[2],
                            info.InfoTip, info.LocalizedResourceName, info.Clsid);
                    });

                case "--install-context-menu":
                    return RunSilent(ContextMenuService.Install);

                case "--uninstall-context-menu":
                    return RunSilent(ContextMenuService.Uninstall);

                case "--select-folder" when args.Length >= 2:
                    selectedFolder = args[1];
                    break;

                default:
                    if (Directory.Exists(args[0])) selectedFolder = args[0];
                    break;
            }
        }

        // Single instance (_Singleton): a second GUI launch wakes the
        // running window instead of opening another one, and passes its
        // --select-folder along. Silent CLI modes above already returned,
        // so context-menu actions work while the GUI is open.
        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.SendToRunningInstance(selectedFolder);
            return 0;
        }

        SettingsStore.StampLaunch();

        // GUIDarkMode: SetPreferredAppMode(ForceDark) + HookOpenNcThemeData
        // scrollbar hook, before any form exists.
        Theme.IsLight = SettingsStore.LightMode;
        Strings.Burmese = SettingsStore.BurmeseUi;
        if (!Theme.IsLight) DarkMode.Initialize();

        // USkin Default theme (_Uskin_LoadDLL + _USkin_Init), before any
        // form and before visual styles. Silent CLI modes returned above,
        // so they stay unskinned like the original.
        if (!Theme.IsLight) SkinManager.Initialize();
        ApplicationConfiguration.Initialize();
        IconFactory.EnsureBuiltInPacks();
        try
        {
            Application.Run(new MainForm(selectedFolder));
        }
        finally
        {
            SkinManager.Exit();
        }
        return 0;
    }



    public static void LogException(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppInfo.DataPath);
            string log = Path.Combine(AppInfo.DataPath, "app.log");
            if (File.Exists(log) && new FileInfo(log).Length > 1_000_000)
                File.Move(log, log + ".old", overwrite: true);
            File.AppendAllText(log,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { }
        try { MsgBox.Show(16, "Warning!", ex.Message, 0, null); } catch { }
    }

    private static bool ConfirmSystemFolder(string folder)
    {
        if (!DesktopIniService.IsSystemFolder(folder)) return true;
        int answer = MsgBox.Show(52, "Warning!",
            "This is a system folder:\n" + folder +
            "\n\nChanging its icon settings can affect Windows. Continue?", 0, null);
        return answer == 6;
    }

    private static int RunSilent(Action action)
    {
        try
        {
            action();
            NativeMethods.RefreshShellIcons();
            return 0;
        }
        catch (Exception ex)
        {
            // Never fail silently from the context menu: log + tell user.
            try
            {
                Directory.CreateDirectory(AppInfo.DataPath);
                File.AppendAllText(Path.Combine(AppInfo.DataPath, "error.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
            }
            catch { }
            try { MsgBox.Show(16, "Warning!", ex.Message, 10, null); } catch { }
            return 1;
        }
    }
}
