using System.Xml;

namespace MythLoader.Core;

internal static class AdditiveManifest
{
    internal const int MaxBytes = 8 * 1024 * 1024;
    internal const int MaxFiles = 4096;

    internal static List<string> Read(Stream stream, CancellationToken token)
    {
        if (stream.Length > MaxBytes)
            throw new InvalidDataException("Manifest exceeds 8 MiB.");

        using var xml = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxBytes
        });

        if (!xml.IsStartElement("modelCache", "") || xml.IsEmptyElement)
            throw new InvalidDataException("Expected a nonempty <modelCache>.");

        xml.ReadStartElement();
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (xml.MoveToContent() != XmlNodeType.EndElement)
        {
            token.ThrowIfCancellationRequested();
            if (files.Count >= MaxFiles)
                throw new InvalidDataException($"Manifest exceeds {MaxFiles} entries.");
            if (!xml.IsStartElement("file", "") || xml.GetAttribute("mergeMode") != "add")
                throw new InvalidDataException("Expected an additive <file mergeMode=\"add\"> entry.");

            var name = xml.ReadElementContentAsString().Replace('\\', '/');
            ValidatePath(name);
            if (!seen.Add(name))
                throw new InvalidDataException($"Duplicate manifest entry: {name}");
            files.Add(name);
        }

        xml.ReadEndElement();
        if (xml.MoveToContent() != XmlNodeType.None || files.Count == 0)
            throw new InvalidDataException("Expected a single nonempty model cache.");
        return files;
    }

    private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

    private static void ValidatePath(string name)
    {
        if (name.Length > 1024 || name.Trim() != name ||
            !(name.EndsWith(".tmm", StringComparison.OrdinalIgnoreCase) ||
              name.EndsWith(".tma", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Expected a relative .tmm or .tma path of at most 1024 characters.");

        var parts = name.Split('/');
        if (parts.Length > 32 || parts.Any(part =>
            part.Length is 0 or > 255 || part.EndsWith('.') || part.EndsWith(' ') ||
            part.IndexOfAny(InvalidChars) >= 0 || IsDevice(part)))
            throw new InvalidDataException($"Unsafe cache path: {name}");
    }

    private static bool IsDevice(string part)
    {
        var stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
               (stem.Length == 4 && stem[..3] is "COM" or "LPT" && "0123456789¹²³".Contains(stem[3]));
    }
}
