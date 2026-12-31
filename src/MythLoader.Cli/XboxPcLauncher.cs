using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MythLoader.Cli;

internal static class XboxPcLauncher
{
    internal const string Family = "Microsoft.AthensStandardEdition_8wekyb3d8bbwe";
    private const string AppId = Family + "!Game";

    // Run the Windows activation request independently of the UI and hold timer.
    // Once dispatched, Windows may finish it even if the caller stops waiting.
    public static Task LaunchAsync(CancellationToken token) => Task.Run(() =>
    {
        try
        {
            var manager = (IApplicationActivationManager)new ApplicationActivationManager();
            try
            {
                token.ThrowIfCancellationRequested();
                const uint NoErrorUI = 2;
                int hr = manager.ActivateApplication(AppId, null, NoErrorUI, out _);
                if (hr != 0)
                    throw new COMException("Windows rejected the Retold activation request.", hr);
            }
            finally
            {
                Marshal.ReleaseComObject(manager);
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Win32Exception or UnauthorizedAccessException)
        {
            throw new IOException($"Xbox PC activation failed (0x{ex.HResult:X8}). Check the Retold installation and Xbox sign-in.", ex);
        }
    }, token);

    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
    private class ApplicationActivationManager { }

    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            [MarshalAs(UnmanagedType.LPWStr)] string? arguments, uint options, out uint processId);
    }
}
