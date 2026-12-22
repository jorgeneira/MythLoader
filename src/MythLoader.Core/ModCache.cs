using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MythLoader.Core;

public sealed record CacheFile(string RelativePath, string FullPath, long Length);

internal sealed class ModCache
{
    private const int MaxDirectoryEntries = 100_000;
    private const long MaxTotalBytes = 16L * 1024 * 1024 * 1024;
    private readonly Dictionary<string, Dictionary<string, string?>> directories = new();
    private int entriesScanned;

    internal List<CacheFile> Discover(string modFolder, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(modFolder);
        var root = Path.GetFullPath(modFolder);
        if (root.StartsWith(@"\\", StringComparison.Ordinal) || root.Length > 1024)
            throw new InvalidDataException("Select a local mod folder on a drive.");
        CheckAttributes(root, directory: true);
        var intermediate = Resolve(root, "intermediate", true, token);
        var cache = Resolve(intermediate, "modelcache", true, token);
        var manifest = Resolve(cache, "modelManifest_mods.xml", false, token);

        List<string> names;
        using (var stream = OpenVerified(manifest, FileShare.Read))
            names = AdditiveManifest.Read(stream, token);

        var files = new List<CacheFile>(names.Count);
        long total = 0;
        foreach (var name in names)
        {
            token.ThrowIfCancellationRequested();
            var path = cache;
            var parts = name.Split('/');
            for (int i = 0; i < parts.Length; i++)
                path = Resolve(path, parts[i], i < parts.Length - 1, token);

            long length = new FileInfo(path).Length;
            if (length > MaxTotalBytes - total)
                throw new InvalidDataException($"Preload exceeds 16 GiB at {name}.");
            total += length;
            files.Add(new CacheFile(name, path, length));
        }
        return files;
    }

    // Index only directories on declared paths. Preserve actual spelling and reject
    // case collisions even on a Windows directory with case sensitivity enabled.
    private string Resolve(string parent, string name, bool directory, CancellationToken token)
    {
        if (!directories.TryGetValue(parent, out var index))
        {
            index = new(StringComparer.OrdinalIgnoreCase);
            foreach (var path in Directory.EnumerateFileSystemEntries(parent))
            {
                token.ThrowIfCancellationRequested();
                if (++entriesScanned > MaxDirectoryEntries)
                    throw new InvalidDataException($"Discovery exceeds {MaxDirectoryEntries} directory entries.");
                string entry = Path.GetFileName(path);
                if (!index.TryAdd(entry, entry))
                    index[entry] = null;
            }
            directories.Add(parent, index);
        }

        if (!index.TryGetValue(name, out var actual))
            throw new FileNotFoundException($"Missing: {Path.Combine(parent, name)}");
        if (actual is null)
            throw new InvalidDataException($"Ambiguous name: {Path.Combine(parent, name)}");
        var fullPath = Path.Combine(parent, actual);
        CheckAttributes(fullPath, directory);
        return fullPath;
    }

    private static void CheckAttributes(string path, bool directory)
    {
        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException($"Links and junctions are unsupported: {path}");
        if (attributes.HasFlag(FileAttributes.Directory) != directory)
            throw new InvalidDataException($"Unexpected file type: {path}");
    }

    // Check the opened handle before reading. A directory could have been
    // replaced by a junction between discovery and opening the file.
    internal static FileStream OpenVerified(string path, FileShare share)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, share,
            bufferSize: 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        try
        {
            var resolved = new StringBuilder(path.Length + 5);
            uint length = GetFinalPathNameByHandleW(stream.SafeFileHandle, resolved, (uint)resolved.Capacity, 0);
            if (length == 0)
                throw new IOException($"Could not verify path: {path}", new Win32Exception(Marshal.GetLastWin32Error()));
            if (length >= resolved.Capacity ||
                !string.Equals(resolved.ToString(), @"\\?\" + path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unexpected file location: {path}");
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder path, uint size, uint flags);
}
