using System.Diagnostics;

namespace MythLoader.Core;

public sealed record PreloadResult(int FileCount, long BytesRead, int HoldSeconds);
public readonly record struct PreloadProgress(int CompletedFiles, int TotalFiles, long BytesRead, long TotalBytes);

public sealed class Preloader
{
    public const int DefaultHoldSeconds = 90;
    public const int MaxHoldSeconds = 180;
    private readonly Func<CacheFile, Stream> open;
    private readonly TimeSpan preparationTimeout;

    public Preloader() : this(
        file => LocalFiles.OpenVerified(file.FullPath, FileShare.ReadWrite | FileShare.Delete),
        TimeSpan.FromMinutes(2))
    { }

    internal Preloader(Func<CacheFile, Stream> open, TimeSpan preparationTimeout)
    {
        this.open = open;
        this.preparationTimeout = preparationTimeout;
    }

    public static IReadOnlyList<CacheFile> DryRun(string modFolder, CancellationToken token = default)
        => ModCache.Discover([modFolder], token);

    // The callback runs once with every stream rewound and still open, even for a zero hold.
    public Task<PreloadResult> PreloadAsync(string modFolder, int holdSeconds = DefaultHoldSeconds,
        Action<PreloadResult>? onReady = null, CancellationToken token = default) =>
        RunAsync([modFolder], holdSeconds, result =>
        {
            onReady?.Invoke(result);
            return Task.CompletedTask;
        }, token);

    internal async Task<PreloadResult> RunAsync(IReadOnlyList<string> folders, int holdSeconds,
        Func<PreloadResult, Task> onReady, CancellationToken token, Action<PreloadProgress>? progress = null)
    {
        if (holdSeconds is < 0 or > MaxHoldSeconds)
            throw new ArgumentOutOfRangeException(nameof(holdSeconds));

        var held = new List<Stream>();
        try
        {
            PreloadResult result;
            using (var preparation = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                preparation.CancelAfter(preparationTimeout);
                try
                {
                    var files = ModCache.Discover(folders, preparation.Token);
                    long planned = files.Sum(file => file.Length);
                    int completed = 0;
                    var timer = Stopwatch.StartNew();
                    var buffer = new byte[128 * 1024];
                    long total = 0;
                    progress?.Invoke(new(0, files.Count, 0, planned));
                    void Report(long current)
                    {
                        if (timer.ElapsedMilliseconds < 80)
                            return;
                        progress?.Invoke(new(completed, files.Count, total + current, planned));
                        timer.Restart();
                    }
                    foreach (var file in files)
                    {
                        preparation.Token.ThrowIfCancellationRequested();
                        var stream = open(file);
                        held.Add(stream);
                        await ReadAndRewindAsync(file, stream, buffer, preparation.Token,
                            progress == null ? null : Report).ConfigureAwait(false);
                        total += file.Length;
                        completed++;
                    }
                    preparation.Token.ThrowIfCancellationRequested();
                    progress?.Invoke(new(completed, files.Count, total, planned));
                    result = new(files.Count, total, holdSeconds);
                }
                catch (OperationCanceledException ex) when (!token.IsCancellationRequested && preparation.IsCancellationRequested)
                {
                    throw new TimeoutException("Preload preparation timed out.", ex);
                }
            }

            token.ThrowIfCancellationRequested();
            await onReady(result).ConfigureAwait(false);
            await Task.Delay(TimeSpan.FromSeconds(holdSeconds), token).ConfigureAwait(false);
            return result;
        }
        finally
        {
            foreach (var stream in held)
                stream.Dispose();
        }
    }

    private static async Task ReadAndRewindAsync(CacheFile file, Stream stream, byte[] buffer, CancellationToken token,
        Action<long>? report)
    {
        long bytes = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            int count = await stream.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
            if (count == 0)
                break;
            bytes += count;
            if (bytes > file.Length)
                throw new IOException($"File grew while preloading: {file.RelativePath}");
            report?.Invoke(bytes);
        }
        if (bytes != file.Length || stream.Length != file.Length)
            throw new IOException($"File size changed while preloading: {file.RelativePath}");
        stream.Position = 0;
    }
}
