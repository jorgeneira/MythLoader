using System.ComponentModel;
using System.Diagnostics;
using MythLoader.Cli;
using MythLoader.Core;
using MythLoader.Desktop;

namespace MythLoader.Tests;

public sealed class LaunchTargetTests
{
    private const string Id = "local/Example Mod";

    private sealed class Probe : IGameLauncher
    {
        public List<string> Requests { get; } = [];
        public bool IsRunning { get; set; }
        public Task LaunchAsync(string target, CancellationToken token)
        {
            Requests.Add(target);
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(true, false, LaunchTarget.Xbox)]
    [InlineData(false, true, LaunchTarget.Steam)]
    [InlineData(true, true, LaunchTarget.Manual)]
    [InlineData(false, false, LaunchTarget.Manual)]
    public void SuggestOnlyUnambiguousInstallations(bool xbox, bool steam, string expected) =>
        Assert.Equal(expected, WindowsGameLauncher.Suggest(xbox, steam));

    [Fact]
    public void WindowsProbeRunsWithoutLaunchingAnything() =>
        Assert.True(LaunchTarget.IsSupported(new WindowsGameLauncher().SuggestedTarget));

    [Fact]
    public void DispatchesOnlyTheFixedSteamUri()
    {
        var requests = new List<ProcessStartInfo>();
        SteamLauncher.Request(true, requests.Add, default);
        var start = Assert.Single(requests);
        Assert.True(start.UseShellExecute);
        Assert.Equal("steam://run/1934680", start.FileName);
        Assert.Empty(start.Arguments);
        Assert.Throws<OperationCanceledException>(() => SteamLauncher.Request(true, requests.Add, new CancellationToken(true)));
        Assert.Throws<IOException>(() => SteamLauncher.Request(false, requests.Add, default));
        Assert.Single(requests);
        var error = Assert.Throws<IOException>(() => SteamLauncher.Request(true, _ => throw new Win32Exception(2), default));
        foreach (bool spanish in new[] { false, true })
        {
            string message = new UiText(spanish).Describe(error);
            Assert.Contains("Steam", message);
            Assert.Contains("Manual", message);
            Assert.DoesNotContain("Xbox", message);
        }
    }

    [Theory]
    [InlineData(LaunchTarget.Manual)]
    [InlineData(LaunchTarget.Steam)]
    public async Task RejectsGameStartedDuringPreload(string target)
    {
        using var mod = new SyntheticMod();
        var launcher = new Probe();
        await Assert.ThrowsAsync<IOException>(() => new GameLaunch(launcher, target).StartAsync(mod.Mods, [Id], 1,
            progress: value => launcher.IsRunning = value.CompletedFiles == value.TotalFiles));
        Assert.Empty(launcher.Requests);
        mod.AssertReleased();
    }

    [Fact]
    public async Task ManualSignalsReadinessWithFilesHeldAndReleasesOnCancellation()
    {
        using var mod = new SyntheticMod();
        using var cancel = new CancellationTokenSource();
        var launcher = new Probe();
        var game = new GameLaunch(launcher, LaunchTarget.Manual);
        bool ready = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => game.StartAsync(mod.Mods, Id, 180, result =>
        {
            Assert.Equal(2, result.FileCount);
            Assert.Throws<IOException>(() => SyntheticMod.Exclusive(mod.Model));
            Assert.Throws<IOException>(() => SyntheticMod.Exclusive(mod.Animation));
            ready = true;
            cancel.Cancel();
        }, cancel.Token));
        Assert.True(ready);
        Assert.Empty(launcher.Requests);
        mod.AssertReleased();
    }

    [Fact]
    public async Task ManualRequiresAPositiveHoldAndDoesNotRunDiagnostics()
    {
        using var mod = new SyntheticMod();
        var launcher = new Probe();
        var game = new GameLaunch(launcher, LaunchTarget.Manual);
        await Assert.ThrowsAsync<InvalidDataException>(() => game.StartAsync(mod.Mods, Id, 0));
        await Assert.ThrowsAsync<InvalidDataException>(() => game.RunAsync(mod.Mods, [Id], LaunchMode.Release, 1));
        var store = new ProfileStore(Path.Combine(mod.Mods, "settings"));
        var profile = PreloadProfile.Create("Example", 1, [Id], LaunchTarget.Manual);
        store.Save(profile, mod.Mods);
        var output = new StringWriter();
        Assert.Equal(1, await Program.RunAsync(["diagnose", profile.Id.ToString("D"), "held"],
            output, output, default, launcher, store));
        Assert.Contains("Manual", output.ToString());
        Assert.Empty(launcher.Requests);
    }

    [Fact]
    public async Task CliDispatchesSavedAndExplicitTargetsAndKeepsXboxDefault()
    {
        using var mod = new SyntheticMod();
        var launcher = new Probe();
        var store = new ProfileStore(Path.Combine(mod.Mods, "settings"));
        var profile = PreloadProfile.Create("Example", 0, [Id], LaunchTarget.Steam);
        store.Save(profile, mod.Mods);
        var output = new StringWriter();
        Task<int> Run(params string[] args) => Program.RunAsync(args, output, output, default, launcher, store);
        Assert.Equal(0, await Run("launch-profile", profile.Id.ToString("D")));
        Assert.Contains("Steam launch requested", output.ToString());
        Assert.Equal(0, await Run("launch", mod.Mods, Id, "--hold-seconds", "0"));
        Assert.Equal(0, await Run("launch", mod.Mods, Id, "--target", "steam", "--hold-seconds", "0"));
        Assert.Equal(2, await Run("launch", mod.Mods, Id, "--target", "steam://run/1"));
        Assert.Equal(1, await Run("launch", mod.Mods, Id, "--target", "manual", "--hold-seconds", "0"));
        Assert.Equal(0, await Run("launch", mod.Mods, Id, "--target", "manual", "--hold-seconds", "1"));
        Assert.Contains("Start Retold now", output.ToString());
        Assert.Equal([LaunchTarget.Steam, LaunchTarget.Xbox, LaunchTarget.Steam], launcher.Requests);
        mod.AssertReleased();
    }
}
