using System.Globalization;
using System.Xml;
using MythLoader.Core;

namespace MythLoader.Cli;

internal static class Program
{
    private const string Usage = """
        MythLoader | Retold model preload
          MythLoader dry-run <mod-folder>
          MythLoader preload-only <mod-folder> [--hold-seconds 0-180]
          MythLoader list-mods <mods-directory>
          MythLoader check-mod <mods-directory> <identifier>
          MythLoader launch <mods-directory> <identifier> [<identifier> ...] [--hold-seconds 0-180]

        Offline commands take a mod folder containing intermediate/modelcache.
        Choose identifiers from list-mods, e.g. local/MyMod or subscribed/123_MyMod.
        Only launch requests Xbox PC activation. No command changes mod settings.
        Default hold is 90 seconds. Zero still reads all files. Ctrl+C cancels.
        """;

    private static async Task<int> Main(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            return await RunAsync(args, Console.Out, Console.Error, cancellation.Token);
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
    }

    internal static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, CancellationToken token,
        IGameLauncher? launcher = null)
    {
        try
        {
            if (args is ["--help"] or ["-h"])
            {
                output.WriteLine(Usage);
                return 0;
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
                foreach (string id in InstalledMod.ListFolders(root, token))
                    output.WriteLine(id);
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
                        output.WriteLine("Windows accepted the Retold request. Complete Xbox sign-in if prompted. Menu arrival is unverified.");
                    output.Flush();
                }

                if (launch)
                    await new GameLaunch(launcher ?? new XboxPcLauncher()).StartAsync(args[1], args[2..end], hold, Report, token);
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
            error.WriteLine(args is ["launch", ..] ? "Cancelled. A pending Xbox request may still open Retold." : "Cancelled.");
            return 130;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or XmlException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            error.WriteLine($"MythLoader: {ex.Message}");
            return 1;
        }
    }
}
