using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using MythLoader.Core;

namespace MythLoader.Cli;

internal sealed class WindowsGameLauncher : IGameLauncher
{
    public bool IsRunning => Running("AoMRT") || Running("AoMRT_s");

    private static bool Running(string name)
    {
        var processes = Process.GetProcessesByName(name);
        foreach (var process in processes)
            process.Dispose();
        return processes.Length > 0;
    }

    public string SuggestedTarget => Suggest(HasXboxPackage(), SteamLauncher.Installed());

    internal static string Suggest(bool xbox, bool steam) => (xbox, steam) switch
    {
        (true, false) => LaunchTarget.Xbox,
        (false, true) => LaunchTarget.Steam,
        _ => LaunchTarget.Manual
    };

    // A size query is enough to check whether this user's package family is registered.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names,
        ref uint bufferLength, IntPtr buffer);

    private static bool HasXboxPackage()
    {
        uint count = 0, length = 0;
        const int insufficientBuffer = 122;
        int result = GetPackagesByPackageFamily(XboxPcLauncher.Family, ref count, IntPtr.Zero, ref length, IntPtr.Zero);
        return (result is 0 or insufficientBuffer) && count > 0;
    }

    public Task LaunchAsync(string target, CancellationToken token) => target switch
    {
        LaunchTarget.Xbox => XboxPcLauncher.LaunchAsync(token),
        LaunchTarget.Steam => Task.Run(() => SteamLauncher.Request(SteamLauncher.HasProtocol(),
            info => Process.Start(info)?.Dispose(), token), token),
        _ => throw new InvalidDataException("Unsupported automatic launch target.")
    };
}

internal static class SteamLauncher
{
    private const string AppId = "1934680";

    // Registry entries are suggestions only. Never execute a path taken from a profile or uninstall entry.
    internal static bool Installed() =>
        Read(@"HKEY_CURRENT_USER\Software\Valve\Steam\Apps\" + AppId, "Installed") is 1 ||
        Read(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + AppId, "DisplayName") is string ||
        Read(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + AppId, "DisplayName") is string;

    internal static bool HasProtocol() =>
        Read(@"HKEY_CLASSES_ROOT\steam", "URL Protocol") is string &&
        Read(@"HKEY_CLASSES_ROOT\steam\shell\open\command", "") is string command && !string.IsNullOrWhiteSpace(command);

    private static object? Read(string key, string name)
    {
        try { return Registry.GetValue(key, name, null); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    internal static void Request(bool registered, Action<ProcessStartInfo> open, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const string error = "Steam activation failed. Open Steam and check your Retold installation or choose Manual.";
        if (!registered)
            throw new IOException(error);
        try
        {
            open(new ProcessStartInfo("steam://run/" + AppId) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        {
            throw new IOException(error, ex);
        }
    }
}
