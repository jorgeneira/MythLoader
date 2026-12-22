using System.Globalization;
using System.Text.RegularExpressions;

namespace MythLoader.Core;

public sealed record ModChecksum(int Priority, uint Crc, uint InstalledCrc);

public sealed record StartupEvidence(string Outcome, string? Opening, string? Build,
    int? MenuMilliseconds, IReadOnlyList<ModChecksum> Mods, bool ModelFailure,
    bool AnimationFailure, bool Assertion)
{
    private const int MaxBytes = 8 * 1024 * 1024;
    private const RegexOptions Safe = RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
    private static readonly Regex Header = new(@"^File 'MythLog\.txt' opened at (.{1,64})$", Safe);
    private static readonly Regex Version = new(@"^PreGame\s+\d+:\s+Version:\s+(\d+\.\d+\.\d+\.\d+)\b", Safe);
    private static readonly Regex Mod = new(@"^PreGame\s+\d+:\s+(\d+)\s+"".*""\s+Crc:\s+(\d+)\s+CrcFromInstall:\s+(\d+)", Safe);
    private static readonly Regex Menu = new(@"^PreGame\s+(\d+):\s+APregame : EnterMode : End\s*$", Safe);
    private static readonly Regex Model = new(@"Failed to load TMModel|TMModelSystem\.cpp\D{0,32}373\b", Safe | RegexOptions.IgnoreCase);
    private static readonly Regex Animation = new(@"Failed to load TMAnimation|TMModelSystem\.cpp\D{0,32}428\b", Safe | RegexOptions.IgnoreCase);

    // Keep raw lines, account identifiers, titles and machine paths out of reports.
    public static StartupEvidence Read(string path, DateTime startedLocal, string? previousOpening)
    {
        var unknown = new StartupEvidence("inconclusive", null, null, null, [], false, false, false);
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length is 0 or > MaxBytes)
                return unknown;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            using var reader = new StreamReader(new MemoryStream(bytes));
            return Parse(reader, startedLocal, previousOpening);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return unknown;
        }
    }

    internal static StartupEvidence Parse(TextReader reader, DateTime startedLocal, string? previousOpening)
    {
        string? stamp = null, build = null;
        int? menu = null;
        bool model = false, animation = false, assertion = false;
        var mods = new List<ModChecksum>();
        while (reader.ReadLine() is { } line)
        {
            if (Header.Match(line) is { Success: true } header)
            {
                stamp = string.Join(' ', header.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                if (!DateTime.TryParseExact(stamp, "ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var opened) || opened < startedLocal.AddSeconds(-1) ||
                    opened > DateTime.Now.AddSeconds(1) || stamp == previousOpening)
                    return new("inconclusive", null, null, null, [], false, false, false);
            }
            if (stamp == null)
                continue;
            if (Version.Match(line) is { Success: true } version)
                build = version.Groups[1].Value;
            if (Mod.Match(line) is { Success: true } entry && mods.Count < 1024 &&
                int.TryParse(entry.Groups[1].Value, out int priority) &&
                uint.TryParse(entry.Groups[2].Value, out uint crc) &&
                uint.TryParse(entry.Groups[3].Value, out uint installed))
                mods.Add(new(priority, crc, installed));
            if (Menu.Match(line) is { Success: true } marker && int.TryParse(marker.Groups[1].Value, out int time))
                menu ??= time;
            model |= Model.IsMatch(line);
            animation |= Animation.IsMatch(line);
            assertion |= line.Contains("Assertion failed", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("Assertion Error", StringComparison.OrdinalIgnoreCase);
        }

        string outcome = model || animation || assertion ? "failed" :
            menu != null && build != null && mods.Count > 0 ? "menu_observed" : "inconclusive";
        return new(outcome, stamp, build, menu, mods, model, animation, assertion);
    }
}
