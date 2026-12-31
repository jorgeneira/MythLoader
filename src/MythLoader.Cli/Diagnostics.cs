using System.Text.Json;
using MythLoader.Core;

namespace MythLoader.Cli;

internal static class Diagnostics
{
    internal static async Task<int> RunAsync(ProfileStore store, Guid id, LaunchMode mode, IGameLauncher launcher,
        TextWriter output, CancellationToken token, string? log = null, TimeSpan? timeout = null)
    {
        var profile = store.Load(id);
        if (profile.Target == LaunchTarget.Manual)
            throw new InvalidDataException("Diagnostics require an Xbox PC or Steam profile. Use launch-profile for Manual.");
        var root = store.GetLocation(id);
        var checksums = profile.Mods.Select(mod => InstalledMod.Inspect(root, mod, token).InstallCrc).ToArray();
        log ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games",
            "Age of Mythology Retold", "temp", "Logs", "MythLog.txt");
        var previous = StartupEvidence.Read(log, DateTime.UnixEpoch, null);
        var started = DateTimeOffset.Now;
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        var limit = timeout ?? TimeSpan.FromMinutes(2);
        var result = await new GameLaunch(launcher, profile.Target).RunAsync(root, profile.Mods, mode, profile.HoldSeconds, token: token);
        StartupEvidence evidence;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            evidence = StartupEvidence.Read(log, started.LocalDateTime, previous.Opening);
            var remaining = limit - (DateTimeOffset.Now - started);
            if (evidence.Outcome != "inconclusive" || remaining <= TimeSpan.Zero)
                break;
            await Task.Delay(TimeSpan.FromSeconds(1), token);
        }

        var seen = evidence.Mods.Where(m => m.Crc == m.InstalledCrc).Select(m => m.Crc).ToList();
        bool matched = checksums.All(crc => crc.HasValue && seen.Remove(crc.Value));
        if (!matched && evidence.Outcome == "menu_observed")
            evidence = evidence with { Outcome = "inconclusive" };
        output.WriteLine(JsonSerializer.Serialize(new
        {
            profile.Target,
            Mode = mode.ToString().ToLowerInvariant(),
            Started = started,
            UptimeSeconds = (long)uptime.TotalSeconds,
            BootEstimate = started - uptime,
            CacheState = "unknown",
            SelectedCrcsMatch = matched,
            Preload = result,
            Evidence = evidence
        }, new JsonSerializerOptions { WriteIndented = true }));
        return evidence.Outcome switch { "menu_observed" => 0, "failed" => 1, _ => 3 };
    }
}
