using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using MythLoader.Core;
using MythLoader.Desktop;

namespace MythLoader.Tests;

public sealed class DesktopTests
{
    private sealed class SimulatedLauncher : IGameLauncher
    {
        public bool IsRunning => false;
        public int Calls { get; private set; }
        public TaskCompletionSource Accepted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task LaunchAsync(CancellationToken token)
        {
            Calls++;
            return Accepted.Task.WaitAsync(token);
        }
    }

    [Fact]
    public async Task ReportsRealTotalsAndCancelsBeforeActivation()
    {
        using var mod = new SyntheticMod();
        using var cancel = new CancellationTokenSource();
        var updates = new List<PreloadProgress>();
        var launcher = new SimulatedLauncher();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new GameLaunch(launcher).StartAsync(
            mod.Mods, ["local/Example Mod"], 0, token: cancel.Token, progress: value =>
            {
                updates.Add(value);
                if (value.CompletedFiles == value.TotalFiles)
                    cancel.Cancel();
            }));
        Assert.Equal(new PreloadProgress(0, 2, 0, SyntheticMod.TotalBytes), updates.First());
        Assert.Equal(new PreloadProgress(2, 2, SyntheticMod.TotalBytes, SyntheticMod.TotalBytes), updates.Last());
        Assert.Equal(0, launcher.Calls);
        mod.AssertReleased();
    }

    [Fact]
    public void PreferencesUseTheWindowsLanguageUntilExplicitlyChanged()
    {
        using var mod = new SyntheticMod();
        var store = new ProfileStore(mod.Mods);
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("es-CO");
            Assert.True(UiText.Load(store).Spanish);
            new UiText(false).SavePreference(store);
            Assert.False(UiText.Load(store).Spanish);
            CultureInfo.CurrentUICulture = new CultureInfo("fr-FR");
            File.WriteAllText(Path.Combine(mod.Mods, "language.txt"), "invalid");
            Assert.False(UiText.Load(store).Spanish);
            Assert.Empty(store.ListIds());
        }
        finally { CultureInfo.CurrentUICulture = culture; }
    }

    [Fact]
    public Task SwitchLanguageTestPreloadAndReleaseDuringSimulatedLaunch() => OnDesktop(async () =>
    {
        using var files = new SyntheticMod();
        var store = CreateDemo(files.Mods);
        var launcher = new SimulatedLauncher();
        var window = new MainWindow(store, launcher, null)
        {
            Height = 774,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0
        };
        window.Show();
        await Until(() => window.Test.IsEnabled && window.Editor.IsEnabled && window.ModsList.Items.Count == 4);
        Assert.Equal("v" + DesktopApp.Version, window.VersionLabel.Text);
        Assert.Equal("Save profile", window.Save.Content);
        Assert.Equal("42", window.FileCount.Text);
        Assert.NotNull(window.Icon);
        // Only show an example path in documentation, never the OS temporary directory.
        window.Folder.Text = @"Games\Age of Mythology Retold\Example\mods";
        Capture(window, "profiles");
        window.LanguagePicker.SelectedValue = "es";
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.True(UiText.Load(store).Spanish);
        Assert.Equal("Guardar perfil", window.Save.Content);
        Assert.Equal("Mythic creatures", window.ProfileName.Text);
        Assert.Equal("42", window.FileCount.Text);
        Assert.True(window.Shortcut.IsEnabled);
        Capture(window, "profiles-es");
        Click(window.Test);
        await Until(() => window.Progress == null && window.Test.IsVisible && window.IsEnabled);
        Assert.Contains("42 archivos", window.Status.Text);
        Assert.Equal(0, launcher.Calls);
        window.LanguagePicker.SelectedValue = "en";
        Click(window.Play);
        await Until(() => window.Progress?.Stage == PreloadStage.Requesting);
        var progress = window.Progress!;
        Assert.Equal("42 of 42 files", progress.Files.Text);
        Assert.Equal(1, progress.Bar.Value);
        launcher.Accepted.SetResult();
        await Until(() => progress.Stage == PreloadStage.Holding);
        Assert.Equal("Release files", progress.Stop.Content);
        Assert.Contains("remaining", progress.Metric.Text);
        await Until(() => progress.Bar.Value < 0.99);
        Capture(progress, "progress");
        Click(progress.Stop);
        await Until(() => window.Progress == null && window.IsEnabled);
        Assert.Equal(1, launcher.Calls);
        Assert.Contains("Files released", window.Status.Text);
        Assert.False(progress.IsVisible);
        foreach (string file in Directory.GetFiles(files.Mods, "*.tmm", SearchOption.AllDirectories))
        {
            using var check = SyntheticMod.Exclusive(file);
        }
        window.Close();
    });

    private static ProfileStore CreateDemo(string directory)
    {
        var mods = Directory.CreateDirectory(Path.Combine(directory, "demo")).FullName;
        string[] ids = ["subscribed/123456_windward griffin", "local/Sunstone Guardian",
            "subscribed/123457_moonlit stag", "local/Forest Colossus"];
        int[] counts = [18, 14, 10, 6];
        for (int i = 0; i < ids.Length; i++)
        {
            var cache = Directory.CreateDirectory(Path.Combine(mods, ids[i], "intermediate", "modelcache"));
            var manifest = new XElement("modelCache");
            for (int j = 0; j < counts[i]; j++)
            {
                string name = $"unit{i}_{j}.tmm";
                using var stream = File.Create(Path.Combine(cache.FullName, name));
                stream.SetLength(103_000 + i * 32_000);
                manifest.Add(new XElement("file", new XAttribute("mergeMode", "add"), name));
            }
            manifest.Save(Path.Combine(cache.FullName, "modelManifest_mods.xml"));
        }
        File.WriteAllText(Path.Combine(mods, "myth-mod-status.json"),
            JsonSerializer.Serialize(ids.Select((id, i) => new { Path = id, Enabled = i < 3, Priority = i + 1 })));
        var store = new ProfileStore(Path.Combine(directory, "preferences"));
        store.Save(PreloadProfile.Create("Mythic creatures", 90, ids[..3]), mods);
        new UiText(false).SavePreference(store);
        return store;
    }

    private static void Capture(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("MYTHLOADER_SCREENSHOTS") is not { Length: > 0 } output)
            return;
        window.UpdateLayout();
        var visual = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)visual.ActualWidth, (int)visual.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var canvas = new DrawingVisual();
        using (var drawing = canvas.RenderOpen())
        {
            var bounds = new Rect(visual.RenderSize);
            drawing.DrawRectangle(window.Background, null, bounds);
            drawing.DrawRectangle(new VisualBrush(visual), null, bounds);
        }
        bitmap.Render(canvas);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(output, name + ".png"));
        encoder.Save(stream);
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static async Task Until(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        while (!ready())
            await Task.Delay(20, timeout.Token);
    }

    private static async Task OnDesktop(Func<Task> action)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var dispatcher = Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async () =>
            {
                try { await action(); result.SetResult(); }
                catch (Exception ex) { result.TrySetException(ex); }
                finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
            });
            Dispatcher.Run();
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
