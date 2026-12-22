namespace MythLoader.Core;

public sealed record PreloadResult(int FileCount, long BytesRead, int HoldSeconds);

public sealed class Preloader
{
    public const int DefaultHoldSeconds = 90;
    public const int MaxHoldSeconds = 180;
    private readonly Func<CacheFile, Stream> open;
    private readonly TimeSpan preparationTimeout;

    public Preloader() : this(
        file => ModCache.OpenVerified(file.FullPath, FileShare.ReadWrite | FileShare.Delete),
        TimeSpan.FromMinutes(2))
    { }

    internal Preloader(Func<CacheFile, Stream> open, TimeSpan preparationTimeout)
    {
        this.open = open;
        this.preparationTimeout = preparationTimeout;
    }

    public static IReadOnlyList<CacheFile> DryRun(string modFolder, CancellationToken token = default)
        => new ModCache().Discover(modFolder, token);

    // The callback runs once with every stream rewound and still open, even for a zero hold.
    public async Task<PreloadResult> PreloadAsync(string modFolder, int holdSeconds = DefaultHoldSeconds,
        Action<PreloadResult>? onReady = null, CancellationToken token = default)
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
                    var files = DryRun(modFolder, preparation.Token);
                    var buffer = new byte[128 * 1024];
                    long total = 0;
                    foreach (var file in files)
                    {
                        preparation.Token.ThrowIfCancellationRequested();
                        var stream = open(file);
                        held.Add(stream);
                        await ReadAndRewindAsync(file, stream, buffer, preparation.Token).ConfigureAwait(false);
                        total += file.Length;
                    }
                    preparation.Token.ThrowIfCancellationRequested();
                    result = new(files.Count, total, holdSeconds);
                }
                catch (OperationCanceledException ex) when (!token.IsCancellationRequested && preparation.IsCancellationRequested)
                {
                    throw new TimeoutException("Preload preparation timed out.", ex);
                }
            }

            token.ThrowIfCancellationRequested();
            onReady?.Invoke(result);
            await Task.Delay(TimeSpan.FromSeconds(holdSeconds), token).ConfigureAwait(false);
            return result;
        }
        finally
        {
            foreach (var stream in held)
                stream.Dispose();
        }
    }

    private static async Task ReadAndRewindAsync(CacheFile file, Stream stream, byte[] buffer, CancellationToken token)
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
        }
        if (bytes != file.Length || stream.Length != file.Length)
            throw new IOException($"File size changed while preloading: {file.RelativePath}");
        stream.Position = 0;
    }
}
