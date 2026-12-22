using System.Text.Json;
using System.Text.Json.Serialization;

namespace MythLoader.Core;

public sealed record PreloadProfile(int Version, Guid Id, string Name, string Target, int HoldSeconds, string[] Mods)
{
    public static PreloadProfile Create(string name, int holdSeconds, string[] mods) =>
        new(1, Guid.NewGuid(), name.Trim(), "xbox-pc", holdSeconds, mods);

    internal void Validate(Guid expectedId)
    {
        if (Version != 1 || Target != "xbox-pc" || Id == Guid.Empty || Id != expectedId)
            throw new InvalidDataException("Unsupported profile version, launch target or identifier.");
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Trim() != Name ||
            Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Name.EndsWith('.'))
            throw new InvalidDataException("Enter a profile name of 1–64 characters without file name delimiters.");
        if (HoldSeconds is < 0 or > Preloader.MaxHoldSeconds)
            throw new InvalidDataException("Hold time must be 0–180 seconds.");
        ModSelection.Validate(Mods);
    }
}

public sealed class ProfileStore(string directory)
{
    public string SettingsDirectory => directory;

    public static ProfileStore Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MythLoader"));

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    private readonly string profiles = Path.Combine(directory, "profiles");
    private readonly string locations = Path.Combine(directory, "locations");
    private sealed record Location(string ModsDirectory);

    public IEnumerable<Guid> ListIds()
    {
        if (!Directory.Exists(profiles))
            yield break;
        foreach (var path in Directory.EnumerateFiles(profiles, "*.json"))
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "D", out var id))
                yield return id;
    }

    public PreloadProfile Load(Guid id)
    {
        var profile = Read<PreloadProfile>(profiles, id);
        profile.Validate(id);
        return profile;
    }

    public string GetLocation(Guid id)
    {
        var location = Read<Location>(locations, id);
        if (string.IsNullOrWhiteSpace(location.ModsDirectory) ||
            !Path.IsPathFullyQualified(location.ModsDirectory) || location.ModsDirectory.StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidDataException("Select a local mods folder for this profile.");
        return location.ModsDirectory;
    }

    public void Save(PreloadProfile profile, string modsFolder, bool update = false)
    {
        profile.Validate(profile.Id);
        var selection = new ModSelection(modsFolder, profile.Mods);
        selection.Preview();
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(modsFolder));
        foreach (var existingId in ListIds())
        {
            if (existingId == profile.Id)
                continue;
            PreloadProfile existing;
            try { existing = Load(existingId); }
            catch (InvalidDataException) { continue; }
            if (string.Equals(profile.Name, existing.Name, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A profile with that name already exists.");
        }

        if (update)
        {
            Load(profile.Id);
            if (!string.Equals(root, GetLocation(profile.Id), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Create a new profile to use a different mods folder.");
        }
        else
        {
            if (File.Exists(Path.Combine(profiles, $"{profile.Id:D}.json")))
                throw new InvalidDataException("The profile already exists.");
            Write(locations, profile.Id, new Location(root), false);
        }
        Write(profiles, profile.Id, profile, update);
    }

    private static T Read<T>(string folder, Guid id)
    {
        try
        {
            var files = new LocalFiles(folder, default);
            var path = files.Resolve(files.Root, $"{id:D}.json", false);
            using var stream = LocalFiles.OpenVerified(path, FileShare.Read);
            if (stream.Length > 128 * 1024)
                throw new InvalidDataException("Profile exceeds 128 KiB.");
            return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new InvalidDataException("Empty profile.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid JSON for profile {id:D}.", ex);
        }
    }

    private static void Write<T>(string folder, Guid id, T value, bool overwrite)
    {
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, value, Json);
            File.Move(temp, Path.Combine(folder, $"{id:D}.json"), overwrite);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
