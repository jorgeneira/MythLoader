using MythLoader.Cli;
using MythLoader.Core;

namespace MythLoader.Tests;

public sealed class GameLaunchTests : IDisposable
{
    private readonly SyntheticMod mod = new();
    private readonly FakeLauncher fake = new();
    private const string Name = "local/Example Mod";

    [Fact]
    public async Task LaunchesExactlyOnceWithEveryFileRewoundBeforeHold()
    {
        var streams = new List<TrackedFile>();
        var loader = new Preloader(file =>
        {
            var stream = new TrackedFile(file.FullPath);
            streams.Add(stream);
            return stream;
        }, TimeSpan.FromSeconds(5));
        fake.Request = _ =>
        {
            Assert.Equal(2, streams.Count);
            Assert.All(streams, stream =>
            {
                Assert.True(stream.ReadToEnd);
                Assert.Equal(0, stream.Position);
            });
            return Task.CompletedTask;
        };
        using var cancel = new CancellationTokenSource();
        var accepted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var launch = new GameLaunch(fake) { Loader = loader };
        var task = launch.StartAsync(mod.Mods, Name, 180, _ => accepted.SetResult(), cancel.Token);
        try
        {
            await accepted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, fake.Calls);
            Assert.False(task.IsCompleted);
            Assert.All(streams, stream => Assert.True(stream.CanRead));
        }
        finally
        {
            cancel.Cancel();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        mod.AssertReleased();
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("unknown")]
    [InlineData("running")]
    [InlineData("started during read")]
    [InlineData("disabled during read")]
    [InlineData("missing")]
    [InlineData("locked")]
    [InlineData("cancelled")]
    public async Task FailedChecksNeverLaunch(string mode)
    {
        if (mode == "inactive")
            Disable();
        if (mode == "unknown")
            File.Delete(mod.Status);
        if (mode == "missing")
            File.Delete(mod.Manifest);
        fake.Running = mode == "running";
        using var locked = mode == "locked" ? SyntheticMod.Exclusive(mod.Model) : null;
        var loader = new Preloader(file =>
        {
            if (mode == "disabled during read")
                Disable();
            if (mode == "started during read")
                fake.Running = true;
            return File.OpenRead(file.FullPath);
        }, TimeSpan.FromSeconds(5));
        var launch = new GameLaunch(fake) { Loader = loader };
        var error = await Record.ExceptionAsync(() =>
            launch.StartAsync(mod.Mods, Name, 0, token: new CancellationToken(mode == "cancelled")));
        Assert.True(error is IOException or InvalidDataException or OperationCanceledException);
        Assert.Equal(0, fake.Calls);
        using var animation = SyntheticMod.Exclusive(mod.Animation);
    }

    [Fact]
    public async Task LaunchFailureReleasesFilesWithoutRetryOrHold()
    {
        fake.Request = _ => throw new IOException("Synthetic launcher error.");
        var launch = new GameLaunch(fake);
        await Assert.ThrowsAsync<IOException>(() => launch.StartAsync(mod.Mods, Name).WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(1, fake.Calls);
        mod.AssertReleased();
    }

    [Fact]
    public async Task PendingActivationTimesOutWithoutRetry()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fake.Request = _ => pending.Task;
        var launch = new GameLaunch(fake) { RequestTimeout = TimeSpan.FromMilliseconds(150) };
        await Assert.ThrowsAsync<TimeoutException>(() => launch.StartAsync(mod.Mods, Name));
        pending.SetResult();
        Assert.Equal(1, fake.Calls);
        mod.AssertReleased();
    }

    [Fact]
    public async Task CliChecksOnlyAndLaunchesWithExplicitZeroHold()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        Assert.Equal(0, await Program.RunAsync(["check-mod", mod.Mods, Name], output, error, default, fake));
        Assert.Contains("Active:", output.ToString());
        Assert.Equal(0, fake.Calls);
        string[] args = ["launch", mod.Mods, Name, "--hold-seconds", "0"];
        Assert.Equal(0, await Program.RunAsync(args, output, error, default, fake));
        Assert.Contains("Windows accepted", output.ToString());
        Assert.Contains("hold 0 s", output.ToString());
        Disable();
        Assert.Equal(1, await Program.RunAsync(args, output, error, default, fake));
        Assert.Contains("Inactive:", error.ToString());
        Assert.Equal(1, fake.Calls);
        mod.AssertReleased();
    }

    [Fact]
    public async Task SubscribedLaunchUsesOnlyTheExplicitCopy()
    {
        var subscribed = Directory.CreateDirectory(Path.Combine(mod.Mods, "subscribed")).FullName;
        var target = Path.Combine(subscribed, "123_Example Mod");
        Directory.Move(mod.Root, target);
        // An incomplete local copy with the same title must never be used as a fallback.
        Directory.CreateDirectory(mod.Root);
        File.WriteAllText(mod.Status, """
            {"Mods":[{"Path":"local\\Example Mod\\","Enabled":false},
                     {"Path":"subscribed\\123_Example Mod\\","Title":"Example Mod","Enabled":true}]}
            """);
        string id = "subscribed/123_Example Mod";
        Assert.Equal([Name, id], InstalledMod.ListFolders(mod.Mods));
        var launch = new GameLaunch(fake);
        await Assert.ThrowsAsync<InvalidDataException>(() => launch.StartAsync(mod.Mods, Name, 0));
        await Assert.ThrowsAsync<InvalidDataException>(() => launch.StartAsync(mod.Mods, "subscribed/Example Mod", 0));
        Assert.Equal(0, fake.Calls);
        var result = await launch.StartAsync(mod.Mods, id, 0);
        Assert.Equal(SyntheticMod.TotalBytes, result.BytesRead);
        Assert.Equal(1, fake.Calls);
    }

    [Theory]
    [InlineData("ok")]
    [InlineData("collision")]
    [InlineData("inactive")]
    [InlineData("duplicate")]
    public async Task MultipleModsUseOneHoldAndLaunchOnlyAfterAllChecks(string mode)
    {
        const string other = "subscribed/42_Second";
        string second = Path.Combine(mod.Mods, other, "intermediate", "modelcache");
        Directory.CreateDirectory(Path.Combine(second, "units"));
        string asset = mode == "collision" ? "units/body.TMM" : "units/Second.tmm";
        File.WriteAllBytes(Path.Combine(second, asset), [7, 8]);
        File.WriteAllText(Path.Combine(second, "modelManifest_mods.xml"),
            $"""<modelCache><file mergeMode="add">{asset}</file></modelCache>""");
        File.WriteAllText(mod.Status, System.Text.Json.JsonSerializer.Serialize(new[]
        {
            new { Path = Name, Enabled = true }, new { Path = other, Enabled = mode != "inactive" }
        }));
        fake.Request = _ =>
        {
            Assert.Throws<IOException>(() => SyntheticMod.Exclusive(Path.Combine(second, asset)));
            Assert.Throws<IOException>(() => SyntheticMod.Exclusive(mod.Model));
            return Task.CompletedTask;
        };
        var output = new StringWriter();
        var error = new StringWriter();
        var id = mode == "duplicate" ? @"LOCAL\Example Mod" : other;
        var code = await Program.RunAsync(["launch", mod.Mods, Name, id, "--hold-seconds", "0"],
            output, error, default, fake);
        Assert.Equal(mode == "ok" ? 0 : 1, code);
        Assert.Equal(mode == "ok" ? 1 : 0, fake.Calls);
        if (mode == "ok")
            Assert.Contains("3 files, 300005 bytes", output.ToString());
        if (mode == "collision")
            Assert.Contains("Conflicting path", error.ToString());
        mod.AssertReleased();
        using var released = SyntheticMod.Exclusive(Path.Combine(second, asset));
    }

    private void Disable() => File.WriteAllText(mod.Status, """[{"Path":"local/Example Mod","Enabled":false}]""");

    private sealed class FakeLauncher : IGameLauncher
    {
        public int Calls { get; private set; }
        public bool Running { get; set; }
        public bool IsRunning => Running;
        public Func<CancellationToken, Task> Request { get; set; } = _ => Task.CompletedTask;

        public Task LaunchAsync(string target, CancellationToken token)
        {
            Calls++;
            return Request(token);
        }
    }

    private sealed class TrackedFile(string path) : FileStream(path, FileMode.Open, FileAccess.Read)
    {
        public bool ReadToEnd { get; private set; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            int count = await base.ReadAsync(buffer, token);
            ReadToEnd |= count == 0;
            return count;
        }
    }

    public void Dispose() => mod.Dispose();
}
