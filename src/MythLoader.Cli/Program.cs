using System.Globalization;
using System.Xml;
using MythLoader.Core;
using MythLoader.Desktop;

namespace MythLoader.Cli;

internal static class Program
{
    private const string Usage = """
        MythLoader | Retold model preload
          MythLoader                                    Open the profile editor
          MythLoader --version                          Show the application version
          MythLoader --profile <id>                     Start a saved profile
          MythLoader profiles
          MythLoader test-profile <id>
          MythLoader launch-profile <id>
          MythLoader diagnose <id> <baseline|release|held>
          MythLoader dry-run <mod-folder>
          MythLoader preload-only <mod-folder> [--hold-seconds 0-180]
          MythLoader list-mods <mods-directory>
          MythLoader check-mod <mods-directory> <identifier>
          MythLoader launch <mods-directory> <identifier> [<identifier> ...] [--target xbox-pc|steam|manual] [--hold-seconds 0-180]

        Offline commands take a mod folder containing intermediate/modelcache.
        Choose identifiers from list-mods, e.g. local/MyMod or subscribed/123_MyMod.
        Test commands never start Retold. No command changes mod settings.
        Standalone launch defaults to xbox-pc. Saved profiles use their selected target. Manual requires a positive hold.
        Default hold is 90 seconds. Zero still reads all files. Ctrl+C cancels.
        """;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0)
            return DesktopApp.Run(new WindowsGameLauncher(), null);
        if (args is ["--profile", var value] && Guid.TryParseExact(value, "D", out var id))
            return DesktopApp.Run(new WindowsGameLauncher(), id);

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            return RunAsync(args, Console.Out, Console.Error, cancellation.Token).GetAwaiter().GetResult();
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
    }

    internal static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, CancellationToken token,
        IGameLauncher? launcher = null, ProfileStore? store = null)
    {
        string target = LaunchTarget.Xbox;
        try
        {
            if (args is ["--version"])
            {
                output.WriteLine(DesktopApp.Version);
                return 0;
            }
            if (args is ["--help"] or ["-h"])
            {
                output.WriteLine(Usage);
                return 0;
            }
            if (args is ["profiles"])
            {
                store ??= ProfileStore.Default;
                foreach (var key in store.ListIds())
                    output.WriteLine($"{key:D}\t{store.Load(key).Name}");
                return 0;
            }
            if (args is ["diagnose", var keyId, "baseline" or "release" or "held"] &&
                Guid.TryParseExact(keyId, "D", out var diagnosticId))
            {
                return await Diagnostics.RunAsync(store ?? ProfileStore.Default, diagnosticId,
                    Enum.Parse<LaunchMode>(args[2], ignoreCase: true), launcher ?? new WindowsGameLauncher(), output, token);
            }
            if (args is ["test-profile" or "launch-profile", var valueId] && Guid.TryParseExact(valueId, "D", out var id))
            {
                store ??= ProfileStore.Default;
                var profile = store.Load(id);
                var location = store.GetLocation(id);
                output.WriteLine($"Profile: {profile.Name}");
                if (args[0] == "test-profile")
                {
                    var selection = new ModSelection(location, profile.Mods);
                    WarnAboutOthers(selection, output, token);
                    var test = await selection.TestAsync(token);
                    output.WriteLine($"Test passed: {test.FileCount} files, {test.BytesRead} bytes read. Released all files.");
                    return 0;
                }
                target = profile.Target;
                args = ["launch", location, .. profile.Mods, "--hold-seconds", profile.HoldSeconds.ToString(CultureInfo.InvariantCulture)];
            }
            if (args is ["dry-run", var modFolder])
            {
                var files = Preloader.DryRun(modFolder, token);
                foreach (var file in files)
                {
                    token.ThrowIfCancellationRequested();
                    output.WriteLine($"{file.Length} bytes\t{file.RelativePath}");
                }
                output.WriteLine($"Dry run: {files.Count} files, {files.Sum(f => f.Length)} bytes planned.");
                return 0;
            }

            if (args is ["list-mods", var root])
            {
                foreach (string folderId in InstalledMod.ListFolders(root, token))
                    output.WriteLine(folderId);
                return 0;
            }
            if (args is ["check-mod", var mods, var name])
            {
                var mod = InstalledMod.Inspect(mods, name, token);
                output.WriteLine($"{mod.State}: {mod.Message}");
                return mod.State == Activation.Active ? 0 : 1;
            }

            if (args is ["preload-only", _, ..] or ["launch", _, _, ..])
            {
                bool launch = args[0] == "launch";
                int hold = Preloader.DefaultHoldSeconds;
                int end = launch ? Array.FindIndex(args, 2, arg => arg.StartsWith("--", StringComparison.Ordinal)) : 2;
                if (end < 0)
                    end = args.Length;
                var options = args[end..];
                if (launch && options is ["--target", var requested, ..] && LaunchTarget.IsSupported(requested))
                {
                    target = requested;
                    options = options[2..];
                }
                if (options.Length != 0 && (options is not ["--hold-seconds", var value] ||
                    !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out hold) ||
                    hold > Preloader.MaxHoldSeconds))
                {
                    error.WriteLine(Usage);
                    return 2;
                }

                void Report(PreloadResult result)
                {
                    output.WriteLine($"Ready (assisted): {result.FileCount} files, {result.BytesRead} bytes read, hold {result.HoldSeconds} s.");
                    if (launch)
                        output.WriteLine(target switch
                        {
                            LaunchTarget.Manual => "Start Retold now. Keep this window open until the main menu.",
                            LaunchTarget.Steam => "Steam launch requested. Menu arrival is unverified.",
                            _ => "Windows accepted the Retold request. Complete Xbox sign-in if prompted. Menu arrival is unverified."
                        });
                    output.Flush();
                }

                if (launch)
                {
                    WarnAboutOthers(new ModSelection(args[1], args[2..end]), output, token);
                    await new GameLaunch(launcher ?? new WindowsGameLauncher(), target).StartAsync(args[1], args[2..end], hold, Report, token);
                }
                else
                    await new Preloader().PreloadAsync(args[1], hold, Report, token);
                output.WriteLine("Released all files.");
                return 0;
            }

            error.WriteLine(Usage);
            return 2;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            error.WriteLine(args is ["launch", ..] && target != LaunchTarget.Manual ? "Cancelled. A pending request may still open Retold." : "Cancelled.");
            return 130;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or XmlException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            error.WriteLine($"MythLoader: {ex.Message}");
            return 1;
        }
    }

    private static void WarnAboutOthers(ModSelection selection, TextWriter output, CancellationToken token)
    {
        foreach (var id in selection.OtherActiveModels(token))
            output.WriteLine($"Warning: active model mod outside this preload: {id}");
    }
}
