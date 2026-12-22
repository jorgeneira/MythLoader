using MythLoader.Cli;

namespace MythLoader.Tests;

public class CliTests
{
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    [Fact]
    public async Task ReportsTheDesktopVersion()
    {
        Assert.Equal(0, await Program.RunAsync(["--version"], output, error, default));
        Assert.Equal(Desktop.DesktopApp.Version, output.ToString().Trim());
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task ListsPlannedFilesInOrderWithoutOpeningThem()
    {
        using var mod = new SyntheticMod();
        using var locked = SyntheticMod.Exclusive(mod.Model);
        Assert.Equal(0, await Program.RunAsync(["dry-run", mod.Root], output, error, default));
        string[] lines = output.ToString().Split(Environment.NewLine);
        Assert.Contains("units/walk.TMA", lines[0]);
        Assert.Contains("Units/Body.tmm", lines[1]);
        Assert.Contains("2 files, 300003 bytes planned", lines[2]);
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task ZeroHoldIsAssisted()
    {
        using var mod = new SyntheticMod();
        Assert.Equal(0, await Program.RunAsync(["preload-only", mod.Root, "--hold-seconds", "0"], output, error, default));
        Assert.Contains("Ready (assisted): 2 files, 300003 bytes read, hold 0 s", output.ToString());
        Assert.Empty(error.ToString());
        mod.AssertReleased();
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("181")]
    [InlineData("1.5")]
    [InlineData("invalid")]
    public async Task InvalidHoldIsAUsageError(string value)
    {
        Assert.Equal(2, await Program.RunAsync(["preload-only", "unused", "--hold-seconds", value], output, error, default));
        Assert.Empty(output.ToString());
        Assert.Contains("0-180", error.ToString());
    }

    [Fact]
    public async Task ErrorsAndCancellationDoNotReportReadiness()
    {
        using var mod = new SyntheticMod();
        File.Delete(mod.Animation);
        string[] args = ["preload-only", mod.Root, "--hold-seconds", "0"];
        Assert.Equal(1, await Program.RunAsync(args, output, error, default));
        Assert.Contains("walk.TMA", error.ToString());
        Assert.Equal(130, await Program.RunAsync(args, output, error, new CancellationToken(true)));
        Assert.Empty(output.ToString());
    }
}
