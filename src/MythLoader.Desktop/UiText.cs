using System.Globalization;
using MythLoader.Core;

namespace MythLoader.Desktop;

internal sealed record UiText(bool Spanish)
{
    private string Pick(string english, string spanish) => Spanish ? spanish : english;
    public string Code => Pick("en", "es");
    public string Version => $"v{DesktopApp.Version}";

    public static UiText Load(ProfileStore store)
    {
        try
        {
            string path = Path.Combine(store.SettingsDirectory, "language.txt");
            if (File.Exists(path) && new FileInfo(path).Length <= 16 &&
                File.ReadAllText(path).Trim() is var code && code is "es" or "en")
                return new(code == "es");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return new(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es");
    }

    public void SavePreference(ProfileStore store)
    {
        Directory.CreateDirectory(store.SettingsDirectory);
        File.WriteAllText(Path.Combine(store.SettingsDirectory, "language.txt"), Code);
    }

    public string Refresh => Pick("Refresh", "Actualizar");
    public string Installed => Pick("Installed mods", "Mods instalados");
    public string Browse => Pick("Choose folder", "Elegir carpeta");
    public string Files => Pick("Files", "Archivos");
    public string SelectActive => Pick(" Select active mods", " Seleccionar activos");
    public string Selected => Pick("Selected mods", "Mods seleccionados");
    public string Size => Pick("Total size", "Tamaño total");
    public string Save => Pick("Save profile", "Guardar perfil");
    public string CreateLink => Pick("Create desktop shortcut", "Crear acceso en el escritorio");
    public string New => Pick("+ New", "+ Nuevo");
    public string LaunchProfile => Pick("Launch profile", "Perfil de inicio");
    public string Saved => Pick("Saved profiles", "Perfiles guardados");
    public string Name => Pick("Profile name", "Nombre del perfil");
    public string Hold => Pick("Keep files open", "Mantener archivos abiertos");
    public string Seconds => Pick("seconds  ·  0 to 180", "segundos  ·  0 a 180");
    public string Hint => Pick("Your selection only controls preloading. Retold still loads all enabled mods.", "La selección solo controla la precarga. Retold conserva todos los mods habilitados.");
    public string Cancel => Pick("Cancel", "Cancelar");
    public string Test => Pick("Test preload", "Probar precarga");
    public string TestHint => Pick("Read the selected files and release them without starting Retold.", "Lee la selección y libera los archivos sin iniciar Retold.");
    public string Launch => Pick("Start Retold", "Iniciar Retold");
    public string MyMods => Pick("My mods", "Mis mods");
    public string Folder => Pick("Select the Retold mods folder", "Selecciona la carpeta mods de Retold");
    public string Choose => Pick("Choose the player’s mods folder to get started.", "Elige la carpeta mods del jugador para comenzar.");
    public string Empty => Pick("No mods with model manifests found.", "No se encontraron mods con manifiestos de modelos.");
    public string Scanning => Pick("Checking installations and manifests…", "Revisando instalaciones y manifiestos…");
    public string BadHold => Pick("Enter a value from 0 to 180 seconds.", "Indica de 0 a 180 segundos.");
    public string Select => Pick("Select at least one active mod to preload.", "Selecciona al menos un mod activo para la precarga.");
    public string Omitted => Pick("Active mods outside this preload", "Activos fuera de la precarga");
    public string Ready => Pick("You can test the preload without opening the game.", "Puedes probar la lectura sin abrir el juego.");
    public string Cancelled => Pick("Operation canceled.", "Operación cancelada.");
    public string Checking => Pick("Checking selection…", "Comprobando la selección…");
    public string StopLaunch => Pick("Launch canceled. You can adjust the selection.", "Inicio cancelado. Puedes ajustar la selección.");
    public string Accepted => Pick("Files released. Windows accepted the launch request.", "Archivos liberados. Windows aceptó la solicitud de inicio.");
    public string Saving => Pick("Saving profile…", "Guardando perfil…");
    public string Created => Pick("Desktop shortcut created", "Acceso creado en el escritorio");
    public string Discard => Pick("Discard unsaved changes?", "¿Descartar los cambios sin guardar?");
    public string Review => Pick("Review", "Revisar");
    public string Active => Pick("Active", "Activo");
    public string Inactive => Pick("Inactive", "Inactivo");
    public string Unknown => Pick("Unverified", "Sin verificar");
    public string Subscribed => Pick("Subscription", "Suscripción");
    public string Missing => Pick("Saved folder missing.", "Falta la carpeta guardada.");
    public string Language => Pick("Language", "Idioma");
    public string Reading => Pick("Preloading files", "Precargando archivos");
    public string Requesting => Pick("Requesting launch", "Solicitando inicio");
    public string Holding => Pick("Keeping files open", "Manteniendo archivos abiertos");
    public string Waiting => Pick("Waiting for Windows to accept the request. Retold may still open if you cancel.", "Esperando la respuesta de Windows. Retold puede abrirse aunque canceles.");
    public string HeldHint => Pick("Windows accepted the request. Releasing the files will leave Retold running.", "Windows aceptó la solicitud. Liberar los archivos no cerrará Retold.");
    public string Release => Pick("Release files", "Liberar archivos");
    public string TestOnly => Pick("Test only. Retold will stay closed.", "Solo prueba. Retold seguirá cerrado.");
    public string ReadHint => Pick("Retold will start once every file has been read.", "Retold se iniciará cuando termine la lectura.");
    public string PreferenceError => Pick("Language changed for this session only. Could not save your preference.", "El idioma cambió solo para esta sesión. No se pudo guardar la preferencia.");
    public string CancelPending => Pick("Stopped waiting for Windows. Retold may still open.", "Se canceló la espera. Retold aún puede abrirse.");
    public string Overwrite => Pick("This shortcut already exists and uses the latest saved profile.", "Este acceso ya existe y utiliza el último perfil guardado.");
    public string DesktopMissing => Pick("The desktop folder is unavailable.", "La carpeta del escritorio no está disponible.");
    public string Published => Pick("Open the published MythLoader.exe to create shortcuts.", "Abre el MythLoader.exe empaquetado para crear accesos.");
    public string Duplicate => Pick("A profile with that name already exists.", "Ya existe un perfil con ese nombre.");
    public string InvalidName => Pick("Use 1–64 characters and a valid Windows file name.", "Usa entre 1 y 64 caracteres y un nombre de archivo válido en Windows.");
    public string Running => Pick("Close Retold before starting it again.", "Cierra Retold antes de volver a iniciarlo.");
    public string InvalidSelection => Pick("Check the profile, active mods and file paths.", "Revisa el perfil, los mods activos y las rutas de los archivos.");
    public string Access => Pick("Check the folder and file permissions.", "Comprueba la carpeta y los permisos de los archivos.");
    public string Failed => Pick("The operation failed. See details for more information.", "No se pudo completar la operación. Consulta los detalles.");

    public string Skipped(int count) => Pick($"Skipped unreadable profiles ({count}). Check the profile files.",
        $"Se omitieron {count} perfiles ilegibles. Revisa los archivos de perfil.");
    public string ConfirmLaunch(string[] omitted) =>
        Pick("Retold will also load these active mods without preloading them.", "Retold también cargará estos mods activos sin precarga.") +
        "\n\n" + string.Join("\n", omitted) + "\n\n" + Pick("Start anyway?", "¿Iniciar de todos modos?");
    public string Tested(int count, string size) => Pick($"Test complete. Read and released {count} files ({size}).",
        $"Prueba completada. Se leyeron y liberaron {count} archivos ({size}).");
    public string SavedProfile(string name) => Pick($"Saved profile “{name}”.", $"Perfil «{name}» guardado.");
    public string StartLink(string name) => Pick($"Start Retold with the {name} preload profile",
        $"Iniciar Retold con el perfil de precarga {name}");
    public string FileProgress(int done, int count) => Pick($"{done} of {count} files", $"{done} de {count} archivos");
    public string Countdown(int seconds) => Pick($"{seconds} s remaining", $"Quedan {seconds} s");

    public string Describe(Exception ex) => ex switch
    {
        OperationCanceledException => Cancelled,
        { Message: "Open the published MythLoader.exe to create shortcuts." } => Published,
        { Message: "The desktop folder is unavailable." } => DesktopMissing,
        { Message: "That shortcut already exists. Existing shortcuts use the latest saved profile." } => Overwrite,
        { Message: "A profile with that name already exists." } => Duplicate,
        { Message: "Retold is already running. Close it before launching again." } => Running,
        _ when ex.Message.StartsWith("Enter a profile name", StringComparison.Ordinal) => InvalidName,
        TimeoutException => Pick("Timed out. Check whether Retold opened before trying again.",
            "Se agotó el tiempo. Comprueba si Retold se abrió antes de reintentar."),
        UnauthorizedAccessException => Access,
        _ when ex.Message.StartsWith("Xbox PC activation failed", StringComparison.Ordinal) =>
            Pick("Check your Xbox sign-in and Retold installation.", "Comprueba tu sesión de Xbox y la instalación de Retold."),
        _ when ex.Message.StartsWith("Conflicting path ", StringComparison.Ordinal) =>
            Pick("Selected mods share an asset path. Check the details.", "Hay mods con la misma ruta de recursos. Revisa los detalles."),
        InvalidDataException => InvalidSelection,
        IOException => Access,
        _ => Failed
    };
}
