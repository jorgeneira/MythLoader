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
    private readonly IGameLauncher launcher;
    private readonly Guid? startup;
    private PreloadProfile? current;
    private string root = "";
    private List<ModRow> rows = [];
    private CancellationTokenSource? operation;
    private bool updating = true;
    private bool closeAfterCancel;
    private bool dirty;

    internal MainWindow(ProfileStore store, IGameLauncher launcher, Guid? startup)
    {
        this.store = store;
        this.launcher = launcher;
        this.startup = startup;
        InitializeComponent();
        Loaded += Initialize;
        Closing += OnClosing;
    }

    private async void Initialize(object sender, RoutedEventArgs e)
    {
        try
        {
            var invalid = PopulateProfiles();
            if (startup is Guid id)
            {
                await LoadProfile(store.Load(id));
                if (!closeAfterCancel)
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
                Notice($"Se omitieron {invalid} perfiles ilegibles. Revisa los archivos de perfil.", true);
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

    private async Task LoadProfile(PreloadProfile? profile)
    {
        updating = true;
        current = profile;
        ProfileName.Text = profile?.Name ?? (Profiles.Items.Count == 0 ? "Mis mods" : "");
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
        await Scan(profile?.Mods);
    }

    private async Task Scan(string[]? selection)
    {
        Folder.Text = root.Length == 0 ? "Selecciona la carpeta mods de Retold" :
            Path.GetRelativePath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), root);
        Folder.ToolTip = root;
        rows = [];
        ModsList.ItemsSource = null;
        Empty.Text = "Elige la carpeta mods del jugador para comenzar.";
        UpdateSummary();
        if (root.Length == 0)
            return;
        var token = BeginOperation("Revisando instalaciones y manifiestos…");
        try
        {
            rows = await Task.Run(() => Discover(root, selection, token), token);
            ModsList.ItemsSource = rows;
            Empty.Text = rows.Count > 0 ? "" : "No se encontraron mods con manifiestos de modelos.";
            UpdateSummary();
        }
        finally { FinishOperation(); }
    }

    private static List<ModRow> Discover(string directory, string[]? selection, CancellationToken token)
    {
        var result = new List<ModRow>();
        var ordered = selection?.Select(id => id.Replace('\\', '/')).ToArray() ?? [];
        var selected = new HashSet<string>(ordered, StringComparer.OrdinalIgnoreCase);
        foreach (var id in InstalledMod.ListFolders(directory, token))
        {
            string folder = Path.Combine(directory, id);
            if (!ModSelection.HasManifest(folder) && !selected.Contains(id))
                continue;
            var mod = InstalledMod.Inspect(directory, id, token);
            try
            {
                var files = Preloader.DryRun(folder, token);
                result.Add(new ModRow(id, mod, files.Count, files.Sum(f => f.Length), null));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
            {
                result.Add(new ModRow(id, mod, 0, 0, ex.Message));
            }
        }
        foreach (var missing in selected.Except(result.Select(m => m.Id), StringComparer.OrdinalIgnoreCase))
            result.Add(new ModRow(missing, new InstalledMod(Activation.Unknown, "No instalado"), 0, 0, "Falta la carpeta guardada."));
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
        var chosen = rows.Where(m => m.Selected).ToList();
        SelectedCount.Text = chosen.Count.ToString();
        FileCount.Text = chosen.Sum(m => m.Count).ToString();
        TotalSize.Text = FormatSize(chosen.Sum(m => m.Bytes));
        All.IsChecked = chosen.Count > 0 && rows.All(m => m.Selected == m.Available);
        All.IsEnabled = rows.Count != 0;
        var stale = chosen.FirstOrDefault(m => !m.Available);
        bool valid = chosen.Count > 0 && stale == null && root.Length > 0 && ReadHold(out _);
        Test.IsEnabled = Play.IsEnabled = valid;
        // Editor is disabled during scans and saves, so child IsEnabled values
        // may still be coerced to false when the operation finishes.
        bool canSave = valid && !string.IsNullOrWhiteSpace(ProfileName.Text);
        Save.IsEnabled = canSave;
        Shortcut.IsEnabled = canSave && current != null && !dirty;
        if (stale != null)
            Notice($"Revisa {stale.Title}. {stale.Detail}", true);
        else if (!ReadHold(out _))
            Notice("Indica de 0 a 180 segundos.", true);
        else if (chosen.Count == 0)
            Notice("Selecciona al menos un mod activo para la precarga.");
        else
        {
            var omitted = rows.Where(m => !m.Selected && m.Mod.State == Activation.Active).Select(m => m.Title).ToArray();
            if (omitted.Length > 0)
                Notice("Activos fuera de la precarga — " + string.Join(", ", omitted), true);
            else
                Notice("Puedes probar la lectura sin abrir el juego.");
        }
    }

    private bool ReadHold(out int seconds) => int.TryParse(Hold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out seconds)
        && seconds <= Preloader.MaxHoldSeconds;

    private void Notice(string message, bool warning = false)
    {
        Status.Text = message;
        Status.Foreground = warning ? Brushes.SaddleBrown : (Brush)FindResource("Muted");
    }

    private void ShowError(Exception ex)
    {
        updating = false;
        if (root.Length == 0)
        {
            rows = [];
            ModsList.ItemsSource = null;
            Folder.Text = "Selecciona la carpeta mods de Retold";
        }
        UpdateSummary();
        Notice(ex is OperationCanceledException ? "Operación cancelada." : ex.Message, true);
    }

    private CancellationToken BeginOperation(string text)
    {
        operation = new CancellationTokenSource();
        Editor.IsEnabled = false;
        Play.Visibility = Test.Visibility = Visibility.Collapsed;
        Cancel.Visibility = Visibility.Visible;
        Notice(text);
        return operation.Token;
    }

    private void FinishOperation()
    {
        operation?.Dispose();
        operation = null;
        Editor.IsEnabled = true;
        Play.Visibility = Test.Visibility = Visibility.Visible;
        Cancel.Visibility = Visibility.Collapsed;
        if (closeAfterCancel)
            Close();
    }

    private async Task RunPreload(bool launch, bool fromShortcut = false)
    {
        if (!ReadHold(out int hold))
            throw new InvalidDataException("Indica de 0 a 180 segundos.");
        var ids = fromShortcut ? current!.Mods : Selection();
        var selection = new ModSelection(root, ids);
        var token = BeginOperation("Comprobando la selección…");
        try
        {
            if (launch)
            {
                var omitted = await Task.Run(() => selection.OtherActiveModels(token).ToArray(), token);
                if (omitted.Length != 0 && MessageBox.Show(this,
                    "Retold también cargará estos mods activos sin precarga:\n\n" + string.Join("\n", omitted) +
                    "\n\n¿Iniciar de todos modos?", "MythLoader", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    Notice("Inicio cancelado. Puedes ajustar la selección.");
                    return;
                }
                Notice("Precargando modelos para Retold…");
                await Task.Run(() => new GameLaunch(launcher).StartAsync(root, ids, hold, result =>
                    Dispatcher.Invoke(() =>
                    {
                        Notice($"Inicio solicitado. Manteniendo {result.FileCount} archivos abiertos durante {hold} s.");
                        if (fromShortcut)
                            Hide();
                    }), token), token);
                Notice("Archivos liberados. La solicitud de inicio fue aceptada por Windows.");
            }
            else
            {
                var result = await Task.Run(() => selection.TestAsync(token), token);
                Notice($"Prueba completada. Se leyeron y liberaron {result.FileCount} archivos ({FormatSize(result.BytesRead)}).");
            }
        }
        finally { FinishOperation(); }
        if (fromShortcut && !closeAfterCancel)
            Close();
    }

    private async void SaveClick(object sender, RoutedEventArgs e)
    {
        if (!ReadHold(out int hold))
            return;
        var profile = PreloadProfile.Create(ProfileName.Text, hold, Selection());
        if (current != null)
            profile = profile with { Id = current.Id };
        BeginOperation("Guardando perfil…");
        Cancel.Visibility = Visibility.Collapsed;
        try
        {
            await Task.Run(() => store.Save(profile, root, current != null));
            current = profile;
            dirty = false;
            PopulateProfiles();
            Profiles.IsEnabled = true;
            UpdateSummary();
            Notice($"Perfil «{profile.Name}» guardado.");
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
                Environment.ProcessPath!);
            Notice($"Acceso creado en el escritorio — {Path.GetFileName(link)}");
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void BrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Selecciona la carpeta mods de Retold", InitialDirectory = root };
        if (dialog.ShowDialog(this) != true || !DiscardEdits())
            return;
        root = dialog.FolderName;
        try { await LoadProfile(null); }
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

    private bool DiscardEdits() => !dirty || MessageBox.Show(this, "¿Descartar los cambios sin guardar?", "MythLoader",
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
        try { await Scan(Selection()); }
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
        Changed();
    }

    private void Changed()
    {
        if (updating)
            return;
        dirty = true;
        UpdateSummary();
    }

    private void FieldChanged(object sender, TextChangedEventArgs e) => Changed();
    private void ModClick(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: ModRow { Available: false } })
            ModsList.Items.Refresh();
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

    private static string FormatSize(long bytes) => bytes >= 1_000_000 ? $"{bytes / 1_000_000d:N2} MB" : $"{bytes / 1000d:N1} KB";

    private sealed record ModRow(string Id, InstalledMod Mod, int Count, long Bytes, string? Error)
    {
        public bool Available => Mod.State == Activation.Active && Error == null;
        public bool Selected { get; set; }
        public bool CanToggle => Available || Selected;
        public string Detail => Error ?? Mod.Message;
        public string State => Error != null ? "Revisar" : Mod.State switch
        {
            Activation.Active => "Activo",
            Activation.Inactive => "Inactivo",
            _ => "Sin verificar"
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
            ? "Local" : Separator < 0 ? "Suscripción" : $"Suscripción  ·  {Name[..Separator]}";
    }
}
