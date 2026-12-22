using System.Text.Json;

namespace MythLoader.Core;

public enum Activation { Unknown, Inactive, Active }

public sealed record InstalledMod(Activation State, string Message, string? Folder = null, int? Priority = null,
    uint? InstallCrc = null)
{
    private const string StatusFile = "myth-mod-status.json";
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    private static readonly string[] Sources = ["local", "subscribed"];

    public static IEnumerable<string> ListFolders(string modsFolder, CancellationToken token = default)
    {
        var paths = new LocalFiles(modsFolder, token);
        foreach (var source in Sources)
        {
            if (!paths.Names(paths.Root).Contains(source, Names))
                continue;
            var container = paths.Resolve(paths.Root, source, true);
            foreach (var name in paths.Names(container).Order(Names))
            {
                token.ThrowIfCancellationRequested();
                if (Directory.Exists(Path.Combine(container, name)))
                {
                    paths.Resolve(container, name, true);
                    yield return $"{source}/{name}";
                }
            }
        }
    }

    public static InstalledMod Inspect(string modsFolder, string identifier, CancellationToken token = default)
    {
        if (!IsIdentifier(identifier))
            return new(Activation.Unknown, "Choose local/<folder> or subscribed/<folder> from list-mods.");
        var parts = identifier.Replace('\\', '/').Split('/');

        try
        {
            var paths = new LocalFiles(modsFolder, token);
            string container = paths.Resolve(paths.Root, parts[0], true);
            string folder = paths.Resolve(container, parts[1], true);
            string status = paths.Resolve(paths.Root, StatusFile, false);
            using var stream = LocalFiles.OpenVerified(status, FileShare.Read);
            if (stream.Length > 8 * 1024 * 1024)
                return new(Activation.Unknown, $"{StatusFile} exceeds 8 MiB.");
            using var json = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 32 });
            var rows = json.RootElement;
            if (rows.ValueKind == JsonValueKind.Object)
                rows = Fields(rows).GetValueOrDefault("Mods");
            if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 10_000)
                return new(Activation.Unknown, $"Expected up to 10000 mod records in {StatusFile}.");

            bool? active = null;
            int? priority = null;
            uint? crc = null;
            foreach (var row in rows.EnumerateArray())
            {
                token.ThrowIfCancellationRequested();
                var fields = Fields(row);
                bool enabled = Enabled(fields);
                if (!Matches(fields, paths, folder, parts[0], parts[1]))
                    continue;
                if (active.HasValue)
                    return new(Activation.Unknown, $"Multiple records for {identifier} in {StatusFile}.");
                active = enabled;
                if (fields.TryGetValue("InstallCRC", out var checksum) && checksum.ValueKind == JsonValueKind.Number &&
                    checksum.TryGetUInt32(out uint installedCrc))
                    crc = installedCrc;
                if (fields.TryGetValue("Priority", out var rank) && rank.ValueKind == JsonValueKind.Number &&
                    rank.TryGetInt32(out int value))
                    priority = value;
            }

            return active switch
            {
                true => new(Activation.Active, $"{identifier} is enabled.", folder, priority, crc),
                false => new(Activation.Inactive, $"{identifier} is disabled in {StatusFile}.", folder, priority),
                null => new(Activation.Unknown, $"No matching record for {identifier} in {StatusFile}. Check the profile and folder name.")
            };
        }
        catch (JsonException)
        {
            return new(Activation.Unknown, $"Invalid JSON in {StatusFile}.");
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new(Activation.Unknown, ex.Message);
        }
    }

    internal static bool IsIdentifier(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            return false;
        var parts = identifier.Replace('\\', '/').Split('/');
        return parts.Length == 2 && Sources.Contains(parts[0], Names) && !string.IsNullOrWhiteSpace(parts[1]) &&
            parts[1].Length <= 255 && parts[1].IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
            !parts[1].EndsWith('.') && !parts[1].EndsWith(' ');
    }

    private static Dictionary<string, JsonElement> Fields(JsonElement record)
    {
        if (record.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"Expected an object in {StatusFile}.");
        var fields = new Dictionary<string, JsonElement>(Names);
        foreach (var field in record.EnumerateObject())
            if (!fields.TryAdd(field.Name, field.Value))
                throw new InvalidDataException($"Duplicate property in {StatusFile}.");
        return fields;
    }

    private static bool Enabled(Dictionary<string, JsonElement> fields)
    {
        bool hasEnabled = fields.TryGetValue("Enabled", out var enabled);
        bool hasAlias = fields.TryGetValue("IsEnabled", out var alias);
        if (hasEnabled == hasAlias || (hasEnabled ? enabled : alias).ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException($"Expected a single boolean Enabled or IsEnabled in {StatusFile}.");
        return (hasEnabled ? enabled : alias).GetBoolean();
    }

    private static bool Matches(Dictionary<string, JsonElement> fields, LocalFiles paths, string folder, string source, string target)
    {
        // A qualified Path identifies a specific installation, even if its Title differs.
        if (fields.TryGetValue("Path", out var path))
        {
            if (path.ValueKind != JsonValueKind.String)
                throw new InvalidDataException($"Invalid Path in {StatusFile}.");
            var location = path.GetString()!.Replace('/', '\\').TrimEnd('\\');
            if (location.StartsWith(@".\", StringComparison.Ordinal))
                location = location[2..];
            if (Path.IsPathFullyQualified(location))
                return Names.Equals(location, folder);
            var parts = location.Split('\\');
            if (parts.Length == 2 && Sources.Contains(parts[0], Names))
                return Names.Equals(parts[0], source) && Names.Equals(parts[1], target);
            if (parts.Length != 1 || string.IsNullOrWhiteSpace(location))
                throw new InvalidDataException($"Unrecognized Path in {StatusFile}.");
            if (!Names.Equals(location, target))
                return false;
        }
        else
        {
            var name = fields.GetValueOrDefault("Name", fields.GetValueOrDefault("ModName", fields.GetValueOrDefault("Title")));
            if (name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString()))
                throw new InvalidDataException($"Missing mod identifier in {StatusFile}.");
            if (!Names.Equals(name.GetString(), target))
                return false;
        }

        // A workshop ID can hide a name collision. Use aliases only to reject
        // ambiguous records, never to select a different installation.
        foreach (var kind in Sources)
        {
            if (!paths.Names(paths.Root).Contains(kind, Names))
                continue;
            var root = paths.Resolve(paths.Root, kind, true);
            if (paths.Names(root).Any(n => !(Names.Equals(kind, source) && Names.Equals(n, target))
                && Names.Equals(WithoutId(n), WithoutId(target))))
                throw new InvalidDataException($"Ambiguous copies of {target}. A qualified Path is required.");
        }
        return true;
    }

    private static string WithoutId(string name)
    {
        int i = 0;
        while (i < name.Length && char.IsAsciiDigit(name[i]))
            i++;
        return i > 0 && i < name.Length && name[i] is '_' or '-' or ' ' ? name[i..].TrimStart('_', '-', ' ') : name;
    }
}
