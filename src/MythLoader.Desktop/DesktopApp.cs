using System.Runtime.InteropServices;
using System.Windows;
using MythLoader.Core;

namespace MythLoader.Desktop;

public static class DesktopApp
{
    [DllImport("kernel32.dll")]
    private static extern uint GetConsoleProcessList([Out] uint[] processes, uint count);

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    public static int Run(IGameLauncher launcher, Guid? profileId)
    {
        // Detach a console created by Explorer, never the user's existing terminal.
        if (GetConsoleProcessList(new uint[2], 2) == 1)
            FreeConsole();

        var app = new Application();
        var window = new MainWindow(ProfileStore.Default, launcher, profileId);
        return app.Run(window);
    }
}
