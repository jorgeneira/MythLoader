using System.Globalization;
using System.Xml;
using MythLoader.Core;

namespace MythLoader.Cli;

internal static class Program
{
    private const string Usage = """
        MythLoader | Offline model preload
          MythLoader dry-run <mod-folder>
          MythLoader preload-only <mod-folder> [--hold-seconds 0-180]

        Provide the mod folder containing intermediate/modelcache.
        Default hold is 90 seconds. Zero still reads all files. Ctrl+C cancels.
        Neither command starts Retold or changes mod settings.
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

    internal static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, CancellationToken token)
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

            int hold = Preloader.DefaultHoldSeconds;
            if (args is ["preload-only", _] ||
                (args is ["preload-only", _, "--hold-seconds", var value] &&
                 int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out hold) &&
                 hold <= Preloader.MaxHoldSeconds))
            {
                await new Preloader().PreloadAsync(args[1], hold, result =>
                {
                    output.WriteLine($"Ready (assisted): {result.FileCount} files, {result.BytesRead} bytes read, hold {result.HoldSeconds} s.");
                    output.Flush();
                }, token);
                output.WriteLine("Released all files.");
                return 0;
            }

            error.WriteLine(Usage);
            return 2;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            error.WriteLine("Cancelled.");
            return 130;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or XmlException or TimeoutException)
        {
            error.WriteLine($"MythLoader: {ex.Message}");
            return 1;
        }
    }
}
