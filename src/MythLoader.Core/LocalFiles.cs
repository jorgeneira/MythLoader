using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MythLoader.Core;

internal sealed class LocalFiles
{
    private const int MaxDirectoryEntries = 100_000;

    private readonly Dictionary<string, Dictionary<string, string?>> directories = new();
    private int entriesScanned;
    private readonly CancellationToken token;
    internal string Root { get; }

    internal LocalFiles(string folder, CancellationToken token)
    {
        this.token = token;
        token.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Root = Path.GetFullPath(folder);
        if (Root.StartsWith(@"\\", StringComparison.Ordinal) || Root.Length > 1024)
            throw new InvalidDataException("Select a local folder on a drive.");
        CheckAttributes(Root, directory: true);
    }

    // Index only directories on declared paths. Preserve actual spelling and reject
    // case collisions even on a Windows directory with case sensitivity enabled.
    private Dictionary<string, string?> Index(string parent)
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

        return index;
    }

    internal IEnumerable<string> Names(string parent) => Index(parent).Keys;

    internal string Resolve(string parent, string name, bool directory)
    {
        if (!Index(parent).TryGetValue(name, out var actual))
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
