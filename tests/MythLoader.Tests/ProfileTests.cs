using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using MythLoader.Cli;
using MythLoader.Core;
using MythLoader.Desktop;

namespace MythLoader.Tests;

public sealed class ProfileTests : IDisposable
{
    private const string Id = "local/Example Mod";
    private readonly SyntheticMod mod = new();
    private readonly PreloadProfile profile = PreloadProfile.Create("Test one", 0, [Id]);
    private readonly ProfileStore store;
    private readonly string directory;
    private readonly FakeLauncher launcher = new();

    public ProfileTests()
    {
        directory = Path.Combine(mod.Mods, "settings");
        store = new ProfileStore(directory);
        store.Save(profile, mod.Mods);
    }

    private string ProfileFile => Path.Combine(directory, "profiles", $"{profile.Id:D}.json");

    [Fact]
    public void BundledExampleIsSyntheticAndLoadsWithoutMachineSettings()
    {
        var id = Guid.Parse("1b3349c9-e39c-40a4-baf6-b3dbad8a7e21");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "sample-profile.json"),
            Path.Combine(directory, "profiles", $"{id:D}.json"));
        var sample = store.Load(id);
        Assert.Equal(["local/Example Unit", "subscribed/123456_sample creature"], sample.Mods);
        Assert.Throws<FileNotFoundException>(() => store.GetLocation(id));
    }
    private Task<int> Run(string verb, StringWriter output) =>
        Program.RunAsync([verb, profile.Id.ToString("D")], output, output, default, launcher, store);

    [Fact]
    public async Task JsonContainsNoMachinePathAndUpdatesKeepTheOriginalId()
    {
        Assert.DoesNotContain(mod.Mods, File.ReadAllText(ProfileFile).Replace(@"\\", @"\"));
        Assert.Equal(mod.Mods, store.GetLocation(profile.Id));
        Assert.Equal(profile.Mods, store.Load(profile.Id).Mods);
        store.Save(profile with { Name = "Updated" }, mod.Mods, update: true);
        Assert.Equal(profile.Id, Assert.Single(store.ListIds()));
        Assert.Equal("Updated", store.Load(profile.Id).Name);
        Assert.Throws<InvalidDataException>(() => store.Save(PreloadProfile.Create("updated", 0, [Id]), mod.Mods));
        Assert.Equal(0, await Run("test-profile", new StringWriter()));
        Assert.Equal(0, launcher.Calls);
    }

    [Theory]
    [InlineData("version", "2")]
    [InlineData("target", "\"cmd.exe\"")]
    [InlineData("command", "\"not-allowed\"")]
    [InlineData("mods", "[\"local/../Other\"]")]
    [InlineData("mods", "[\"local/Example Mod\",\"LOCAL/example mod\"]")]
    [InlineData("mods", "[null]")]
    [InlineData("mods", "[]")]
    [InlineData("mods", "null")]
    [InlineData("holdSeconds", "181")]
    [InlineData("holdSeconds", "-1")]
    [InlineData("name", "\"../unsafe\"")]
    [InlineData("id", "\"00000000-0000-0000-0000-000000000000\"")]
    public async Task RejectsInvalidProfileBeforeLaunch(string key, string json)
    {
        var data = JsonNode.Parse(File.ReadAllText(ProfileFile))!;
        data[key] = JsonNode.Parse(json);
        File.WriteAllText(ProfileFile, data.ToJsonString());
        Assert.Equal(1, await Run("launch-profile", new StringWriter()));
        Assert.Equal(0, launcher.Calls);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("renamed")]
    [InlineData("missing file")]
    [InlineData("different mod")]
    [InlineData("missing settings")]
    [InlineData("malformed")]
    public async Task StaleProfilesNeverLaunch(string reason)
    {
        switch (reason)
        {
            case "inactive": File.WriteAllText(mod.Status, """[{"Path":"local/Example Mod","Enabled":false}]"""); break;
            case "renamed": Directory.Move(mod.Root, mod.Root + " renamed"); break;
            case "missing file": File.Delete(mod.Model); break;
            case "different mod": mod.Declare("other.tmm"); break;
            case "missing settings": File.Delete(Path.Combine(directory, "locations", $"{profile.Id:D}.json")); break;
            case "malformed": File.WriteAllText(ProfileFile, "{"); break;
        }
        Assert.Equal(1, await Run("launch-profile", new StringWriter()));
        Assert.Equal(0, launcher.Calls);
    }

    [Fact]
    public async Task LaunchRediscoversCurrentManifestAndSizes()
    {
        mod.Declare("Units/Body.tmm");
        File.WriteAllBytes(mod.Model, new byte[766]);
        var output = new StringWriter();
        Assert.Equal(0, await Run("launch-profile", output));
        Assert.Contains("1 files, 766 bytes", output.ToString());
        Assert.Equal(1, launcher.Calls);
        mod.AssertReleased();
    }

    [Fact]
    public async Task WarnsAboutOmittedActiveModelModsAndBlocksConflicts()
    {
        var duplicate = Path.Combine(mod.Mods, "local", "Other", "intermediate", "modelcache");
        Directory.CreateDirectory(Path.Combine(duplicate, "units"));
        File.WriteAllBytes(Path.Combine(duplicate, "units", "body.tmm"), [2]);
        File.WriteAllText(Path.Combine(duplicate, "modelManifest_mods.xml"),
            """<modelCache><file mergeMode="add">units/body.tmm</file></modelCache>""");
        File.WriteAllText(mod.Status, """[{"Path":"local/Example Mod","Enabled":true},{"Path":"local/Other","Enabled":true}]""");
        var output = new StringWriter();
        Assert.Equal(0, await Run("test-profile", output));
        Assert.Contains("outside this preload: local/Other", output.ToString());
        Assert.Throws<InvalidDataException>(() => store.Save(profile with { Mods = [Id, "local/Other"] }, mod.Mods, true));
        Assert.Equal(profile.Mods, store.Load(profile.Id).Mods);
        Assert.Equal(0, launcher.Calls);
    }

    [Fact]
    public async Task WindowsShortcutsResolveDifferentProfilesThroughOneExecutable()
    {
        // Exercise Windows shell links and the actual WPF startup flow. Keep store
        // activation replaced by a fake so that the test never starts a game.
        using var other = new SyntheticMod();
        other.Declare("Units/Body.tmm");
        var second = PreloadProfile.Create("Second profile", 0, [Id], LaunchTarget.Steam);
        var manual = PreloadProfile.Create("Manual profile", 1, [Id], LaunchTarget.Manual);
        store.Save(manual, other.Mods);
        store.Save(second, other.Mods);
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                string executable = Path.Combine(AppContext.BaseDirectory, "MythLoader.exe");
                Assert.True(File.Exists(executable));
                foreach (var pick in new[] { profile, second, manual })
                {
                    var path = DesktopShortcut.Create(pick, directory, executable);
                    Assert.Throws<IOException>(() => DesktopShortcut.Create(pick, directory, executable));
                    var (target, args, icon) = ReadLink(path);
                    Assert.Equal(executable, target, ignoreCase: true);
                    Assert.Equal($"{executable},0", icon.Replace(", ", ","), ignoreCase: true);
                    Assert.Equal($"--profile {pick.Id:D}", args);
                    var id = Guid.ParseExact(args.Split(' ')[1], "D");
                    var window = new MainWindow(store, launcher, id)
                    {
                        ShowInTaskbar = false,
                        ShowActivated = false,
                        Opacity = 0
                    };
                    var frame = new DispatcherFrame();
                    window.Closed += (_, _) => frame.Continue = false;
                    var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                    timeout.Tick += (_, _) => frame.Continue = false;
                    timeout.Start();
                    launcher.OnLaunch = () =>
                    {
                        var expected = pick == profile ? mod : other;
                        Assert.Throws<IOException>(() => SyntheticMod.Exclusive(expected.Model));
                        if (pick == second)
                        {
                            using var animation = SyntheticMod.Exclusive(other.Animation);
                        }
                    };
                    window.Show();
                    Dispatcher.PushFrame(frame);
                    timeout.Stop();
                    Assert.False(window.IsVisible, window.Status.Text);
                    Assert.True(window.Shortcut.IsEnabled);
                    Assert.Equal(pick == profile ? 1 : 2, launcher.Calls);
                    Assert.Equal(pick == profile ? LaunchTarget.Xbox : LaunchTarget.Steam, launcher.LastTarget);
                    Assert.Equal(pick.Target, window.PlatformPicker.SelectedValue);
                    mod.AssertReleased();
                    other.AssertReleased();
                }
                result.SetResult();
            }
            catch (Exception ex) { result.TrySetException(ex); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task.WaitAsync(TimeSpan.FromSeconds(25));
    }

    private static (string Target, string Arguments, string Icon) ReadLink(string path)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        dynamic link = shell.CreateShortcut(path);
        try { return ((string)link.TargetPath, (string)link.Arguments, (string)link.IconLocation); }
        finally
        {
            Marshal.ReleaseComObject(link);
            Marshal.ReleaseComObject(shell);
        }
    }

    private sealed class FakeLauncher : IGameLauncher
    {
        public int Calls { get; private set; }
        public string? LastTarget { get; private set; }
        public Action? OnLaunch { get; set; }
        public bool IsRunning => false;
        public Task LaunchAsync(string target, CancellationToken token)
        {
            LastTarget = target;
            OnLaunch?.Invoke();
            Calls++;
            return Task.CompletedTask;
        }
    }

    public void Dispose() => mod.Dispose();
}
