using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using MythLoader.Core;

namespace MythLoader.Desktop;

internal enum PreloadStage { Reading, Requesting, Holding }

public partial class ProgressWindow : Window
{
    private readonly UiText text;
    private readonly Action cancel;
    private readonly bool launch;
    private readonly string target;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly Stopwatch elapsed = new();
    private bool finished;
    internal PreloadStage Stage { get; private set; }

    internal ProgressWindow(UiText text, string profile, bool launch, Action cancel, string target = LaunchTarget.Xbox)
    {
        this.text = text;
        this.launch = launch;
        this.target = target;
        this.cancel = cancel;
        InitializeComponent();
        DataContext = text;
        Profile.Text = profile;
        Phase.Text = text.Checking;
        Hint.Text = !launch ? text.TestOnly : target == LaunchTarget.Manual ? text.ManualRead : text.ReadHint;
        Closing += (_, e) =>
        {
            if (finished)
                return;
            e.Cancel = true;
            RequestStop();
        };
    }

    internal void Reading(PreloadProgress value)
    {
        Files.Text = text.FileProgress(value.CompletedFiles, value.TotalFiles);
        Metric.Text = $"{MainWindow.FormatSize(value.BytesRead)} / {MainWindow.FormatSize(value.TotalBytes)}";
        Bar.Value = value.TotalBytes > 0 ? (double)value.BytesRead / value.TotalBytes : 0;
        Bar.IsIndeterminate = false;
        Phase.Text = text.Reading;
        if (launch && target != LaunchTarget.Manual && value.CompletedFiles == value.TotalFiles)
        {
            Stage = PreloadStage.Requesting;
            Phase.Text = text.Requesting;
            Hint.Text = text.Waiting;
        }
    }

    internal void Accepted(PreloadResult result)
    {
        Stage = PreloadStage.Holding;
        Phase.Text = target == LaunchTarget.Manual ? text.ManualNow : text.Holding;
        Hint.Text = target switch
        {
            LaunchTarget.Manual => text.ManualHint,
            LaunchTarget.Steam => text.SteamHint,
            _ => text.HeldHint
        };
        Stop.Content = text.Release;
        Files.Text = $"{result.FileCount} {text.Files.ToLowerInvariant()}  ·  {MainWindow.FormatSize(result.BytesRead)}";
        Bar.IsIndeterminate = false;
        elapsed.Start();
        timer.Tick += (_, _) => Tick();
        Tick();
        if (result.HoldSeconds > 0)
            timer.Start();

        void Tick()
        {
            double seconds = Math.Max(0, result.HoldSeconds - elapsed.Elapsed.TotalSeconds);
            Metric.Text = text.Countdown((int)Math.Ceiling(seconds));
            Bar.Value = result.HoldSeconds == 0 ? 0 : seconds / result.HoldSeconds;
        }
    }

    private void StopClick(object sender, RoutedEventArgs e) => RequestStop();

    private void RequestStop()
    {
        Stop.IsEnabled = false;
        cancel();
    }

    internal void Finish()
    {
        timer.Stop();
        finished = true;
        Close();
    }
}
