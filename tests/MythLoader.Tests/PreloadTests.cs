using MythLoader.Core;

namespace MythLoader.Tests;

public sealed class PreloadTests : IDisposable
{
    private readonly SyntheticMod mod = new();

    [Fact]
    public async Task FakeLauncherRunsOnceBeforeReleaseEvenWithZeroHold()
    {
        var calls = 0;
        void FakeLaunch(PreloadResult ready)
        {
            calls++;
            Assert.Equal(new PreloadResult(2, SyntheticMod.TotalBytes, 0), ready);
            foreach (string path in new[] { mod.Animation, mod.Model })
            {
                Assert.Throws<IOException>(() => SyntheticMod.Exclusive(path));
                using var writer = File.Open(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                File.Move(path, path + ".moved");
                File.Move(path + ".moved", path);
            }
            using var companion = SyntheticMod.Exclusive(mod.Model + ".data");
        }

        await new Preloader().PreloadAsync(mod.Root, 0, FakeLaunch);
        Assert.Equal(1, calls);
        mod.AssertReleased();
    }

    [Fact]
    public async Task LockedSecondFileReleasesFirstWithoutLaunching()
    {
        var launched = false;
        using (SyntheticMod.Exclusive(mod.Model))
            await Assert.ThrowsAsync<IOException>(() =>
                new Preloader().PreloadAsync(mod.Root, 0, _ => launched = true));
        Assert.False(launched);
        mod.AssertReleased();
    }

    [Fact]
    public async Task FailureAtReadinessReleasesEverything()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Preloader().PreloadAsync(mod.Root, 90, _ => throw new InvalidOperationException()));
        mod.AssertReleased();
    }

    [Fact]
    public async Task CancellationDuringDefaultHoldReleasesEverything()
    {
        using var cancel = new CancellationTokenSource();
        var ready = new TaskCompletionSource<PreloadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = new Preloader().PreloadAsync(mod.Root, onReady: ready.SetResult, token: cancel.Token);
        try
        {
            var result = await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(90, result.HoldSeconds);
            Assert.False(run.IsCompleted);
            Assert.Throws<IOException>(() => SyntheticMod.Exclusive(mod.Animation));
            Assert.Throws<IOException>(() => SyntheticMod.Exclusive(mod.Model));
        }
        finally
        {
            cancel.Cancel();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(5)));
        mod.AssertReleased();
    }

    [Fact]
    public async Task StreamsAreRewoundAndOpenedInOrder()
    {
        var opened = new List<(string Path, Stream Stream)>();
        var loader = new Preloader(file =>
        {
            var stream = File.OpenRead(file.FullPath);
            opened.Add((file.FullPath, stream));
            return stream;
        }, TimeSpan.FromSeconds(10));
        await loader.PreloadAsync(mod.Root, 0, _ =>
        {
            Assert.Equal([mod.Animation, mod.Model], opened.Select(entry => entry.Path));
            Assert.All(opened, entry => Assert.Equal(0, entry.Stream.Position));
        });
        mod.AssertReleased();
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("cancel")]
    [InlineData("timeout")]
    [InlineData("truncated")]
    public async Task InterruptedReadsNeverLaunchAndReleaseEveryStream(string mode)
    {
        using var cancel = new CancellationTokenSource();
        var launched = false;
        var second = new InterruptedStream(mode, cancel);
        var loader = new Preloader(file => file.FullPath == mod.Animation ? File.OpenRead(file.FullPath) : second,
            TimeSpan.FromSeconds(mode == "timeout" ? 1 : 10));

        var run = loader.PreloadAsync(mod.Root, 0, _ => launched = true, cancel.Token);
        if (mode == "timeout")
            await Assert.ThrowsAsync<TimeoutException>(() => run);
        else if (mode == "cancel")
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        else
            await Assert.ThrowsAsync<IOException>(() => run);

        Assert.False(launched);
        Assert.False(second.CanRead);
        mod.AssertReleased();
    }

    private sealed class InterruptedStream(string mode, CancellationTokenSource cancel) : MemoryStream([1, 2, 3])
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (Position == 0)
                return await base.ReadAsync(buffer[..1], token);
            if (mode == "truncated")
                return 0;
            if (mode == "cancel")
                cancel.Cancel();
            if (mode == "timeout" || mode == "cancel")
                await Task.Delay(Timeout.Infinite, token);
            throw new IOException("Synthetic read failure.");
        }
    }

    public void Dispose() => mod.Dispose();
}
