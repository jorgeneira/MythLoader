namespace MythLoader.Core;

public interface IGameLauncher
{
    bool IsRunning { get; }
    Task LaunchAsync(CancellationToken token);
}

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
        CancellationToken token = default)
    {
        if (identifiers.Count is < 1 or > 64)
            throw new InvalidDataException("Select between 1 and 64 installed mods.");
        var selection = identifiers.ToArray();
        var folders = RequireActive();
        return Loader.RunAsync(folders, holdSeconds, async result =>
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
        }, token);

        List<string> RequireActive()
        {
            var resolved = new List<string>();
            foreach (var id in selection)
            {
                var mod = InstalledMod.Inspect(modsFolder, id, token);
                if (mod.State != Activation.Active)
                    throw new InvalidDataException($"{mod.State}: {mod.Message} Launch stopped.");
                if (resolved.Contains(mod.Folder!, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Duplicate selection: {id}.");
                resolved.Add(mod.Folder!);
            }
            if (launcher.IsRunning)
                throw new IOException("Retold is already running. Close it before launching again.");
            return resolved;
        }
    }
}
