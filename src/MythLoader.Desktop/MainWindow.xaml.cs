using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MythLoader.Core;

namespace MythLoader.Desktop;

public partial class MainWindow : Window
{
    private readonly ProfileStore store;
    private UiText text;
    internal ProgressWindow? Progress { get; private set; }
    private readonly IGameLauncher launcher;
    private readonly Guid? startup;
    private PreloadProfile? current;
    private string root = "";
    private List<ModRow> rows = [];
    // Keep the intended selection across refreshes, even while a mod is uninstalled.
    private string[]? requested;
    private string[] missing = [];
    private CancellationTokenSource? operation;
    private bool updating = true;
    private bool closeAfterCancel;
    private bool dirty;
    private string Target => (string)PlatformPicker.SelectedValue;
    private bool Manual => Target == LaunchTarget.Manual;

    internal MainWindow(ProfileStore store, IGameLauncher launcher, Guid? startup)
    {
        this.store = store;
        this.launcher = launcher;
        this.startup = startup;
        text = UiText.Load(store);
        InitializeComponent();
        DataContext = text;
        PlatformPicker.SelectedValue = LaunchTarget.Manual;
        LanguagePicker.SelectedValue = text.Code;
        Loaded += Initialize;
        Closing += OnClosing;
    }

    private void LanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating || LanguagePicker.SelectedValue is not string code || code == text.Code)
            return;
        bool defaultName = current == null && !dirty && ProfileName.Text == text.MyMods;
        text = new UiText(code == "es");
        DataContext = text;
        if (defaultName)
        {
            updating = true;
            ProfileName.Text = text.MyMods;
            updating = false;
        }
        if (root.Length == 0)
            Folder.Text = text.Folder;
        if (rows.Count == 0)
            Empty.Text = root.Length == 0 ? text.Choose : text.Empty;
        foreach (var row in rows)
            row.Text = text;
        ModsList.Items.Refresh();
        UpdateSummary();
        try { text.SavePreference(store); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Notice(text.PreferenceError, true);
        }
    }

    private async void Initialize(object sender, RoutedEventArgs e)
    {
        Loaded -= Initialize;
        try
        {
            var invalid = PopulateProfiles();
            if (startup is Guid id)
            {
                await LoadProfile(store.Load(id));
                if (!closeAfterCancel && missing.Length == 0)
                    await RunPreload(true, true);
            }
            else if (Profiles.Items.Count == 1)
                await LoadProfile((PreloadProfile)Profiles.Items[0]);
            else
            {
                root = SuggestFolder();
                await LoadProfile(null);
            }
            if (startup == null && invalid > 0)
                Notice(text.Skipped(invalid), true);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private static string SuggestFolder()
    {
        var game = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Games", "Age of Mythology Retold");
        if (!Directory.Exists(game))
            return "";
        var candidates = Directory.EnumerateDirectories(game).Select(p => Path.Combine(p, "mods"))
            .Where(p => File.Exists(Path.Combine(p, "myth-mod-status.json"))).Take(2).ToArray();
        return candidates.Length == 1 ? candidates[0] : "";
    }

    private int PopulateProfiles()
    {
        int invalid = 0;
        var saved = new List<PreloadProfile>();
        foreach (var id in store.ListIds())
        {
            try { saved.Add(store.Load(id)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                invalid++;
            }
        }
        updating = true;
        Profiles.ItemsSource = saved.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        Profiles.SelectedItem = Profiles.Items.Cast<PreloadProfile>().FirstOrDefault(p => p.Id == current?.Id);
        updating = false;
        return invalid;
    }

    private async Task LoadProfile(PreloadProfile? profile, bool keepTarget = false)
    {
        updating = true;
        current = profile;
        requested = profile?.Mods;
        missing = [];
        if (!keepTarget)
            PlatformPicker.SelectedValue = profile?.Target ?? launcher.SuggestedTarget;
        ProfileName.Text = profile?.Name ?? (Profiles.Items.Count == 0 ? text.MyMods : "");
        Hold.Text = (profile?.HoldSeconds ?? Preloader.DefaultHoldSeconds).ToString(CultureInfo.InvariantCulture);
        Profiles.SelectedItem = Profiles.Items.Cast<PreloadProfile>().FirstOrDefault(p => p.Id == profile?.Id);
        Profiles.IsEnabled = Profiles.Items.Count > 0;
        dirty = false;
        updating = false;
        if (profile != null)
        {
            root = "";
            root = store.GetLocation(profile.Id);
        }
        await Scan();
    }

    private async Task Scan()
    {
        Folder.Text = root.Length == 0 ? text.Folder :
            Path.GetRelativePath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), root);
        Folder.ToolTip = root;
        rows = [];
        ModsList.ItemsSource = null;
        Empty.Text = text.Choose;
        UpdateSummary();
        if (root.Length == 0)
            return;
        var token = BeginOperation(text.Scanning);
        try
        {
            rows = await Task.Run(() => Discover(root, requested, token), token);
            requested ??= Selection();
            missing = current == null ? [] : requested.Select(id => id.Replace('\\', '/'))
                .Intersect(current.Mods.Select(id => id.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase)
                .Except(rows.Select(row => row.Id), StringComparer.OrdinalIgnoreCase).ToArray();
            ModsList.ItemsSource = rows;
            Empty.Text = rows.Count > 0 ? "" : text.Empty;
            UpdateSummary();
        }
        finally { FinishOperation(); }
    }

    private List<ModRow> Discover(string directory, string[]? selection, CancellationToken token)
    {
        var result = new List<ModRow>();
        var ordered = selection?.Select(id => id.Replace('\\', '/')).ToArray() ?? [];
        var selected = new HashSet<string>(ordered, StringComparer.OrdinalIgnoreCase);
        foreach (var id in InstalledMod.ListFolders(directory, token))
        {
            string folder = Path.Combine(directory, id);
            if (!ModSelection.HasManifest(folder))
                continue;
            var mod = InstalledMod.Inspect(directory, id, token);
            try
            {
                var files = Preloader.DryRun(folder, token);
                result.Add(new ModRow(text, id, mod, files.Count, files.Sum(f => f.Length), null));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
            {
                result.Add(new ModRow(text, id, mod, 0, 0, ex.Message));
            }
        }
        foreach (var row in result)
            row.Selected = selection == null ? row.Available : selected.Contains(row.Id);
        int Position(ModRow row)
        {
            int index = Array.FindIndex(ordered, id => id.Equals(row.Id, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? int.MaxValue : index;
        }
        return result.OrderBy(Position).ThenBy(row => row.Mod.Priority ?? int.MaxValue).ThenBy(row => row.Id).ToList();
    }

    private string[] Selection() => rows.Where(m => m.Selected).Select(m => m.Id).ToArray();

    private void UpdateSummary()
    {
        if (updating)
            return;
        LaunchLabel.Text = Manual ? text.ManualStart : text.Launch;
        SecondsHint.Text = Manual ? text.ManualSeconds : text.Seconds;
        var chosen = rows.Where(m => m.Selected).ToList();
        SelectedCount.Text = chosen.Count.ToString();
        FileCount.Text = chosen.Sum(m => m.Count).ToString();
        TotalSize.Text = FormatSize(chosen.Sum(m => m.Bytes));
        All.IsChecked = chosen.Count > 0 && rows.All(m => m.Selected == m.Available);
        All.IsEnabled = rows.Count != 0;
        var stale = chosen.FirstOrDefault(m => !m.Available);
        bool valid = chosen.Count > 0 && stale == null && root.Length > 0 && ReadHold(out _);
        bool complete = missing.Length == 0;
        Test.IsEnabled = Play.IsEnabled = valid && complete;
        // Editor is disabled during scans and saves, so child IsEnabled values
        // may still be coerced to false when the operation finishes.
        bool canSave = valid && !string.IsNullOrWhiteSpace(ProfileName.Text);
        Save.IsEnabled = canSave;
        Shortcut.IsEnabled = canSave && complete && current != null && !dirty;
        if (stale != null)
            Notice($"{text.Review} {stale.Title}. {stale.Detail}", true);
        else if (!ReadHold(out _))
            Notice(Manual ? text.ManualHold : text.BadHold, true);
        else if (!complete)
        {
            Notice(text.MissingMods(missing.Length, canSave), true);
            Status.ToolTip = string.Join(Environment.NewLine, missing);
        }
        else if (chosen.Count == 0)
            Notice(rows.Count > 0 ? text.Select : root.Length == 0 ? text.Choose : text.Empty);
        else
        {
            var omitted = rows.Where(m => !m.Selected && m.Mod.State == Activation.Active).Select(m => m.Title).ToArray();
            if (omitted.Length > 0)
                Notice(text.Omitted + " — " + string.Join(", ", omitted), true);
            else
                Notice(Manual ? text.ManualReady : text.Ready);
        }
    }

    private bool ReadHold(out int seconds) => int.TryParse(Hold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out seconds)
        && seconds <= Preloader.MaxHoldSeconds && (!Manual || seconds > 0);

    private void Notice(string message, bool warning = false)
    {
        Status.Text = message;
        Status.ToolTip = message;
        Status.Foreground = warning ? Brushes.SaddleBrown : (Brush)FindResource("Muted");
    }

    private void ShowError(Exception ex)
    {
        updating = false;
        if (root.Length == 0)
        {
            rows = [];
            ModsList.ItemsSource = null;
            Folder.Text = text.Folder;
        }
        UpdateSummary();
        Notice(text.Describe(ex), true);
        if (ex is not OperationCanceledException)
            Status.ToolTip = ex.Message;
    }

    private CancellationToken BeginOperation(string text)
    {
        operation = new CancellationTokenSource();
        Editor.IsEnabled = PlatformPicker.IsEnabled = LanguagePicker.IsEnabled = false;
        Play.Visibility = Test.Visibility = Visibility.Collapsed;
        Cancel.Visibility = Visibility.Visible;
        Notice(text);
        return operation.Token;
    }

    private void FinishOperation()
    {
        operation?.Dispose();
        operation = null;
        Editor.IsEnabled = PlatformPicker.IsEnabled = LanguagePicker.IsEnabled = true;
        Play.Visibility = Test.Visibility = Visibility.Visible;
        Cancel.Visibility = Visibility.Collapsed;
        if (closeAfterCancel)
            Close();
    }

    private async Task RunPreload(bool launch, bool fromShortcut = false)
    {
        if (!ReadHold(out int hold))
            throw new InvalidDataException(Manual ? text.ManualHold : text.BadHold);
        var target = fromShortcut ? current!.Target : Target;
        bool manual = target == LaunchTarget.Manual;
        var ids = fromShortcut ? current!.Mods : Selection();
        var selection = new ModSelection(root, ids);
        var token = BeginOperation(text.Checking);
        bool hidden = false, completed = false;
        try
        {
            if (launch)
            {
                var omitted = await Task.Run(() => selection.OtherActiveModels(token).ToArray(), token);
                token.ThrowIfCancellationRequested();
                if (omitted.Length != 0 && MessageBox.Show(this, text.ConfirmLaunch(omitted), "MythLoader",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    Notice(text.StopLaunch);
                    return;
                }
            }

            var progress = new ProgressWindow(text, ProfileName.Text.Trim(), launch, operation!.Cancel, target)
            {
                Opacity = Opacity,
                ShowActivated = ShowActivated,
                ShowInTaskbar = ShowInTaskbar
            };
            Progress = progress;
            Cancel.Visibility = Visibility.Collapsed;
            if (fromShortcut)
            {
                Hide();
                hidden = true;
            }
            else
            {
                progress.Owner = this;
                progress.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                IsEnabled = false;
            }
            progress.Show();
            void Report(PreloadProgress value) => Dispatcher.Invoke(() => progress.Reading(value));
            if (launch)
            {
                await Task.Run(() => new GameLaunch(launcher, target).StartAsync(root, ids, hold,
                    result => Dispatcher.Invoke(() => progress.Accepted(result)), token, Report), token);
                Notice(manual ? text.ManualDone : text.Accepted);
            }
            else
            {
                var result = await Task.Run(() => selection.TestAsync(token, Report), token);
                Notice(text.Tested(result.FileCount, FormatSize(result.BytesRead)));
            }
            completed = true;
        }
        catch (OperationCanceledException) when (Progress?.Stage == PreloadStage.Holding)
        {
            Notice(manual ? text.ManualDone : text.Accepted);
            completed = true;
        }
        catch (OperationCanceledException) when (Progress?.Stage == PreloadStage.Requesting)
        {
            Notice(text.CancelPending, true);
        }
        finally
        {
            IsEnabled = true;
            Progress?.Finish();
            Progress = null;
            if (hidden && !completed && !closeAfterCancel)
                Show();
            FinishOperation();
        }
        if (fromShortcut && completed && !closeAfterCancel)
            Close();
    }

    private async void SaveClick(object sender, RoutedEventArgs e)
    {
        if (!ReadHold(out int hold))
            return;
        if (current != null && missing.Length > 0 && MessageBox.Show(this, text.ConfirmRemoval(missing),
            "MythLoader", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        var profile = PreloadProfile.Create(ProfileName.Text, hold, Selection(), Target);
        if (current != null)
            profile = profile with { Id = current.Id };
        BeginOperation(text.Saving);
        Cancel.Visibility = Visibility.Collapsed;
        try
        {
            await Task.Run(() => store.Save(profile, root, current != null));
            current = profile;
            requested = profile.Mods;
            missing = [];
            dirty = false;
            PopulateProfiles();
            Profiles.IsEnabled = true;
            UpdateSummary();
            Notice(text.SavedProfile(profile.Name));
        }
        catch (Exception ex) { ShowError(ex); }
        finally { FinishOperation(); }
    }

    private void ShortcutClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (current == null || dirty)
                return;
            var profile = store.Load(current.Id);
            new ModSelection(store.GetLocation(profile.Id), profile.Mods).Preview();
            string link = DesktopShortcut.Create(profile, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.ProcessPath!, text);
            Notice($"{text.Created} — {Path.GetFileName(link)}");
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void BrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = text.Folder, InitialDirectory = root };
        if (dialog.ShowDialog(this) != true || !DiscardEdits())
            return;
        root = dialog.FolderName;
        try { await LoadProfile(null, keepTarget: true); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void ProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating || Profiles.SelectedItem is not PreloadProfile selected)
            return;
        if (!DiscardEdits())
        {
            updating = true;
            Profiles.SelectedItem = Profiles.Items.Cast<PreloadProfile>().FirstOrDefault(p => p.Id == current?.Id);
            updating = false;
            return;
        }
        try { await LoadProfile(store.Load(selected.Id)); }
        catch (Exception ex) { ShowError(ex); }
    }

    private bool DiscardEdits() => !dirty || MessageBox.Show(this, text.Discard, "MythLoader",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private async void NewClick(object sender, RoutedEventArgs e)
    {
        if (!DiscardEdits())
            return;
        try { await LoadProfile(null); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void RefreshClick(object sender, RoutedEventArgs e)
    {
        try { await Scan(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void TestClick(object sender, RoutedEventArgs e)
    {
        try { await RunPreload(false); }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void PlayClick(object sender, RoutedEventArgs e)
    {
        try { await RunPreload(true); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void AllClick(object sender, RoutedEventArgs e)
    {
        foreach (var row in rows)
            row.Selected = All.IsChecked == true && row.Available;
        ModsList.Items.Refresh();
        SelectionEdited();
    }

    private void Changed()
    {
        if (updating)
            return;
        dirty = true;
        UpdateSummary();
    }

    private void PlatformChanged(object sender, SelectionChangedEventArgs e) => Changed();
    private void FieldChanged(object sender, TextChangedEventArgs e) => Changed();
    private void ModClick(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: ModRow { Available: false } })
            ModsList.Items.Refresh();
        SelectionEdited();
    }

    private void SelectionEdited()
    {
        requested = [.. Selection(), .. missing];
        Changed();
    }

    private void CancelClick(object sender, RoutedEventArgs e) => operation?.Cancel();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (operation != null)
        {
            e.Cancel = true;
            closeAfterCancel = true;
            operation.Cancel();
        }
        else if (!closeAfterCancel && !DiscardEdits())
            e.Cancel = true;
    }

    internal static string FormatSize(long bytes) => bytes >= 1_000_000 ? $"{bytes / 1_000_000d:N2} MB" : $"{bytes / 1000d:N1} KB";

    private sealed record ModRow(UiText InitialText, string Id, InstalledMod Mod, int Count, long Bytes, string? Error)
    {
        public UiText Text { get; set; } = InitialText;
        public bool Available => Mod.State == Activation.Active && Error == null;
        public bool Selected { get; set; }
        public bool CanToggle => Available || Selected;
        public string Detail => Error switch
        {
            not null => Error,
            _ when Mod.State == Activation.Unknown => Mod.Message,
            _ => $"{Title} · {State}"
        };
        public string State => Error != null ? Text.Review : Mod.State switch
        {
            Activation.Active => Text.Active,
            Activation.Inactive => Text.Inactive,
            _ => Text.Unknown
        };
        public string Badge => Available ? "#E1F4ED" : "#FFF1DA";
        public string Ink => Available ? "#006453" : "#8E5100";
        public string Size => FormatSize(Bytes);
        private string Name => Id.Split('/')[1];
        private int Separator => Id.StartsWith("subscribed/", StringComparison.OrdinalIgnoreCase) &&
            Name.IndexOf('_') is int i && i > 0 && Name[..i].All(char.IsAsciiDigit) ? i : -1;
        public string Title => Separator < 0 ? Name : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(Name[(Separator + 1)..])
            .Replace(" Of ", " of ").Replace(" The ", " the ").Replace(", the ", ", The ");
        public override string ToString() => Id;
        public string Source => Id.StartsWith("local/", StringComparison.OrdinalIgnoreCase)
            ? "Local" : Separator < 0 ? Text.Subscribed : $"{Text.Subscribed}  ·  {Name[..Separator]}";
    }
}
