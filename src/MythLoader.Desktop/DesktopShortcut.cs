using System.Runtime.InteropServices;
using MythLoader.Core;

namespace MythLoader.Desktop;

internal static class DesktopShortcut
{
    public static string Create(PreloadProfile profile, string folder, string executable, UiText? language = null)
    {
        var text = language ?? new UiText(false);
        if (!File.Exists(executable) || Path.GetFileName(executable).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Open the published MythLoader.exe to create shortcuts.");
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException("The desktop folder is unavailable.");
        var destination = Path.Combine(folder, $"MythLoader - {profile.Name}.lnk");
        if (File.Exists(destination))
            throw new IOException("That shortcut already exists. Existing shortcuts use the latest saved profile.");

        var temp = Path.Combine(folder, $"{Guid.NewGuid():N}.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        try
        {
            dynamic link = shell.CreateShortcut(temp);
            try
            {
                link.TargetPath = executable;
                link.Arguments = $"--profile {profile.Id:D}";
                link.WorkingDirectory = Path.GetDirectoryName(executable);
                link.IconLocation = $"{executable},0";
                link.Description = text.StartLink(profile.Name);
                link.Save();
            }
            finally { Marshal.ReleaseComObject(link); }
            File.Move(temp, destination, overwrite: false);
            return destination;
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
            File.Delete(temp);
        }
    }
}
