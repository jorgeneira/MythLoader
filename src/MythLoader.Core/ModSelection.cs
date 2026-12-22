namespace MythLoader.Core;

public sealed class ModSelection
{
    private readonly string root;
    private readonly string[] ids;

    public ModSelection(string modsFolder, IReadOnlyList<string> identifiers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modsFolder);
        root = Path.GetFullPath(modsFolder);
        Validate(identifiers);
        ids = identifiers.Select(id => id.Replace('\\', '/')).ToArray();
    }

    internal static void Validate(IReadOnlyList<string>? identifiers)
    {
        if (identifiers is null || identifiers.Count is < 1 or > 64)
            throw new InvalidDataException("Select between 1 and 64 installed mods.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in identifiers)
        {
            if (!InstalledMod.IsIdentifier(id))
                throw new InvalidDataException("Expected local/<folder> or subscribed/<folder>.");
            if (!seen.Add(id.Replace('\\', '/')))
                throw new InvalidDataException($"Duplicate selection: {id}.");
        }
    }

    internal string[] Resolve(CancellationToken token)
    {
        return ids.Select(id =>
        {
            var mod = InstalledMod.Inspect(root, id, token);
            if (mod.State != Activation.Active)
                throw new InvalidDataException($"{mod.State}: {mod.Message} Launch stopped.");
            return mod.Folder!;
        }).ToArray();
    }

    public IReadOnlyList<CacheFile> Preview(CancellationToken token = default) =>
        ModCache.Discover(Resolve(token), token);

    public Task<PreloadResult> TestAsync(CancellationToken token = default, Action<PreloadProgress>? progress = null) =>
        new Preloader().RunAsync(Resolve(token), 0, _ => Task.CompletedTask, token, progress);

    public IEnumerable<string> OtherActiveModels(CancellationToken token = default)
    {
        foreach (var id in InstalledMod.ListFolders(root, token))
        {
            if (ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                continue;
            var mod = InstalledMod.Inspect(root, id, token);
            if (mod.State == Activation.Active && HasManifest(mod.Folder!))
                yield return id;
        }
    }

    public static bool HasManifest(string folder)
    {
        var cache = Path.Combine(folder, "intermediate", "modelcache");
        return File.Exists(Path.Combine(cache, "modelManifest_mods.xml")) ||
            File.Exists(Path.Combine(cache, "modelManifest.xml")) ||
            File.Exists(Path.Combine(cache, "modelManifest.xml.xmb"));
    }
}
