using MythLoader.Cli;
using MythLoader.Core;
using System.Globalization;
using System.Text.Json;

namespace MythLoader.Tests;

public sealed class DiagnosticTests
{
    private const string Header = "File 'MythLog.txt' opened at Mon Jan  1 12:30:00 2024";
    private const string Lines = """
        PreGame  1000:  Version: 100.19.18883.0 (608707)
        PreGame  2000:    1 "Private title" Crc: 4294945062 CrcFromInstall: 4294945062 SafeForMultiplayer: 0
        PreGame  3000:  APregame : EnterMode : End
        """;

    private sealed class Probe(Action check) : IGameLauncher
    {
        public string? LastTarget { get; private set; }
        public int Requests { get; private set; }
        public bool IsRunning => false;
        public Task LaunchAsync(string target, CancellationToken token)
        {
            LastTarget = target;
            Requests++;
            check();
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(LaunchMode.Baseline, 0)]
    [InlineData(LaunchMode.Release, 2)]
    [InlineData(LaunchMode.Held, 2)]
    public async Task ControlsExactlyWhenPayloadsAreOpen(LaunchMode mode, int expectedReads)
    {
        using var mod = new SyntheticMod();
        var streams = new List<Stream>();
        var loader = new Preloader(file =>
        {
            var stream = File.OpenRead(file.FullPath);
            streams.Add(stream);
            return stream;
        }, TimeSpan.FromSeconds(5));
        var fake = new Probe(() =>
        {
            Assert.Equal(expectedReads, streams.Count);
            Assert.All(streams, s => Assert.Equal(mode == LaunchMode.Held, s.CanRead));
            if (mode == LaunchMode.Release)
                mod.AssertReleased();
        });
        using var locked = mode == LaunchMode.Baseline ? SyntheticMod.Exclusive(mod.Manifest) : null;
        var launch = new GameLaunch(fake) { Loader = loader };
        var result = await launch.RunAsync(mod.Mods, ["local/Example Mod"], mode, 0);
        Assert.Equal(expectedReads, result.FileCount);
        Assert.Equal(expectedReads == 0 ? 0 : SyntheticMod.TotalBytes, result.BytesRead);
        Assert.Equal(1, fake.Requests);
        Assert.All(streams, s => Assert.False(s.CanRead));
    }

    [Fact]
    public void StaleOrUndatedMenuIsInconclusive()
    {
        var fresh = StartupEvidence.Parse(new StringReader(Header + "\n" + Lines), DateTime.UnixEpoch, null);
        Assert.Equal("menu_observed", fresh.Outcome);
        Assert.Equal(3000, fresh.MenuMilliseconds);
        Assert.Equal(4294945062u, Assert.Single(fresh.Mods).Crc);
        Assert.Equal("inconclusive", StartupEvidence.Parse(new StringReader(Header + "\n" + Lines),
            DateTime.UnixEpoch, fresh.Opening).Outcome);
        Assert.Equal("inconclusive", StartupEvidence.Parse(new StringReader(Header + "\n" + Lines),
            DateTime.Now, null).Outcome);
        Assert.Equal("inconclusive", StartupEvidence.Parse(new StringReader(Lines), DateTime.UnixEpoch, null).Outcome);
    }

    [Theory]
    [InlineData("Failed to load TMModel: private", true, false)]
    [InlineData("Failed to load TMAnimation: private", false, true)]
    [InlineData("TMModelSystem.cpp:373", true, false)]
    [InlineData("TMModelSystem.cpp line 428", false, true)]
    [InlineData("Assertion failed", false, false)]
    public void FailureOverridesMenu(string signal, bool model, bool animation)
    {
        var result = StartupEvidence.Parse(new StringReader($"{Header}\n{signal}\n{Lines}"), DateTime.UnixEpoch, null);
        Assert.Equal("failed", result.Outcome);
        Assert.Equal(model, result.ModelFailure);
        Assert.Equal(animation, result.AnimationFailure);
    }

    [Theory]
    [InlineData(4294945062u, 0)]
    [InlineData(123u, 3)]
    public async Task RequiresMatchingCrcAndOmitsPrivateData(uint installed, int expectedCode)
    {
        using var mod = new SyntheticMod();
        File.WriteAllText(mod.Status, $$"""[{"Path":"local/Example Mod","Enabled":true,"InstallCRC":{{installed}}}]""");
        var store = new ProfileStore(Path.Combine(mod.Mods, "settings"));
        var profile = PreloadProfile.Create("Secret name", 90, ["local/Example Mod"], LaunchTarget.Steam);
        store.Save(profile, mod.Mods);
        var log = Path.Combine(mod.Mods, "synthetic.txt");
        var fake = new Probe(() => File.WriteAllText(log, "File 'MythLog.txt' opened at " +
            DateTime.Now.ToString("ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture) + "\n" + Lines));
        var output = new StringWriter();
        var code = await Diagnostics.RunAsync(store, profile.Id, LaunchMode.Release, fake, output, default, log, TimeSpan.Zero);
        Assert.Equal(expectedCode, code);
        var json = output.ToString();
        Assert.DoesNotContain(profile.Name, json);
        Assert.DoesNotContain("Private title", json);
        Assert.DoesNotContain("Example Mod", json);
        using var report = JsonDocument.Parse(json);
        Assert.Equal(LaunchTarget.Steam, fake.LastTarget);
        Assert.Equal(LaunchTarget.Steam, report.RootElement.GetProperty("Target").GetString());
        Assert.Equal(0, report.RootElement.GetProperty("Preload").GetProperty("HoldSeconds").GetInt32());
    }
}
