namespace MythLoader.Core;

public interface IGameLauncher
{
    bool IsRunning { get; }
    Task LaunchAsync(CancellationToken token);
}

public enum LaunchMode { Baseline, Release, Held }

public sealed class GameLaunch(IGameLauncher launcher)
{
    internal Preloader Loader { get; init; } = new();
    internal TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public Task<PreloadResult> StartAsync(string modsFolder, string identifier,
        int holdSeconds = Preloader.DefaultHoldSeconds, Action<PreloadResult>? onAccepted = null,
        CancellationToken token = default) =>
        StartAsync(modsFolder, [identifier], holdSeconds, onAccepted, token);

    public Task<PreloadResult> StartAsync(string modsFolder, IReadOnlyList<string> identifiers,
        int holdSeconds = Preloader.DefaultHoldSeconds, Action<PreloadResult>? onAccepted = null,
        CancellationToken token = default, Action<PreloadProgress>? progress = null) =>
        RunAsync(modsFolder, identifiers, LaunchMode.Held, holdSeconds, onAccepted, token, progress);

    public async Task<PreloadResult> RunAsync(string modsFolder, IReadOnlyList<string> identifiers,
        LaunchMode mode, int holdSeconds, Action<PreloadResult>? onAccepted = null,
        CancellationToken token = default, Action<PreloadProgress>? progress = null)
    {
        var selection = new ModSelection(modsFolder, identifiers);
        var folders = RequireActive();
        switch (mode)
        {
            case LaunchMode.Baseline:
                // Only activation metadata was checked. Never open manifests or assets here.
                var baseline = new PreloadResult(0, 0, 0);
                await Activate(baseline).ConfigureAwait(false);
                return baseline;
            case LaunchMode.Release:
                // Await disposal before issuing the request, unlike a zero-second held run.
                var released = await Loader.RunAsync(folders, 0, _ => Task.CompletedTask, token, progress).ConfigureAwait(false);
                await Activate(released).ConfigureAwait(false);
                return released;
            case LaunchMode.Held:
                return await Loader.RunAsync(folders, holdSeconds, Activate, token, progress).ConfigureAwait(false);
            default:
                throw new ArgumentOutOfRangeException(nameof(mode));
        }

        async Task Activate(PreloadResult result)
        {
            // Activation or the game process may have changed during a long preload.
            if (!RequireActive().SequenceEqual(folders, StringComparer.Ordinal))
                throw new InvalidDataException("The selected mod folder changed during preparation.");

            using var request = CancellationTokenSource.CreateLinkedTokenSource(token);
            request.CancelAfter(RequestTimeout);
            try
            {
                request.Token.ThrowIfCancellationRequested();
                await launcher.LaunchAsync(request.Token).WaitAsync(request.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!token.IsCancellationRequested && request.IsCancellationRequested)
            {
                throw new TimeoutException("Windows activation timed out. Retold may still open. Check Xbox sign-in before trying again.", ex);
            }

            onAccepted?.Invoke(result);
        }

        string[] RequireActive()
        {
            var resolved = selection.Resolve(token);
            if (launcher.IsRunning)
                throw new IOException("Retold is already running. Close it before launching again.");
            return resolved;
        }
    }
}
