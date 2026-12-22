namespace MythLoader.Core;

public sealed record CacheFile(string RelativePath, string FullPath, long Length);

internal static class ModCache
{
    private const long MaxTotalBytes = 16L * 1024 * 1024 * 1024;

    internal static List<CacheFile> Discover(IReadOnlyList<string> folders, CancellationToken token)
    {
        var files = new List<CacheFile>();
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var folder in folders)
        {
            foreach (var file in ReadFolder(folder, token))
            {
                if (files.Count >= AdditiveManifest.MaxFiles)
                    throw new InvalidDataException($"Selection exceeds {AdditiveManifest.MaxFiles} files.");
                if (file.Length > MaxTotalBytes - total)
                    throw new InvalidDataException($"Preload exceeds 16 GiB at {file.RelativePath}.");
                if (!owners.TryAdd(file.RelativePath, folder))
                    throw new InvalidDataException($"Conflicting path {file.RelativePath} in {owners[file.RelativePath]} and {folder}.");
                total += file.Length;
                files.Add(file);
            }
        }
        return files;
    }

    private static IEnumerable<CacheFile> ReadFolder(string modFolder, CancellationToken token)
    {
        var paths = new LocalFiles(modFolder, token);
        var intermediate = paths.Resolve(paths.Root, "intermediate", true);
        var cache = paths.Resolve(intermediate, "modelcache", true);
        var manifest = paths.Resolve(cache, "modelManifest_mods.xml", false);

        List<string> names;
        using (var stream = LocalFiles.OpenVerified(manifest, FileShare.Read))
            names = AdditiveManifest.Read(stream, token);

        foreach (var name in names)
        {
            token.ThrowIfCancellationRequested();
            var path = cache;
            var parts = name.Split('/');
            for (int i = 0; i < parts.Length; i++)
                path = paths.Resolve(path, parts[i], i < parts.Length - 1);

            yield return new CacheFile(name, path, new FileInfo(path).Length);
        }
    }
}
