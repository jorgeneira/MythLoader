# MythLoader

MythLoader preloads the models and animations declared by selected Age of Mythology: Retold mods. A single Windows executable provides a WPF profile editor, desktop shortcut launcher and command line. It supports installed local and subscribed copies and the Xbox PC launch entry. The effect of preloading on startup reliability remains unverified.

MythLoader never changes activation, priorities, subscriptions, manifests, game files or cloud choices. Selecting a mod controls which files are read. Retold still loads all mods enabled in the game.

## Desktop profiles

1. Keep `MythLoader.exe` in a stable location and open it without arguments. The editor uses Spanish labels. If exactly one Retold player directory with a mod status file is found under your Windows Games folder, the editor suggests it. Check the displayed folder or use **Elegir carpeta** to choose the intended player's `mods` directory.
2. Use **+ Nuevo** for a new profile. Review the active model mods, initially selected in priority order, and their file counts and sizes. Unchecking a mod excludes it from preloading only. The editor warns about omitted active model mods.
3. Use **Probar precarga** to recheck the selection, read all declared models and animations, then release them immediately without starting Retold.
4. Enter a unique profile name and hold duration (0–180 seconds). Click **Guardar perfil**, then **Crear acceso en el escritorio**. **Iniciar Retold** launches the current selection directly.
5. Open the named shortcut to launch. If additional active model mods are present, review the prompt before proceeding. After Windows accepts the request the shortcut window hides while MythLoader holds the files, then exits. Complete Xbox sign-in as needed.

Select a saved profile in **Perfiles guardados** to edit it. Saving a change keeps the same ID, so existing shortcuts use the updated selection. A name change does not rename existing links. Create a new profile for a different player folder. An unavailable selected mod blocks startup. Restore it in Retold or explicitly remove it from the selection and save again. If you move the executable, recreate the shortcuts. Existing links are never overwritten.

### Profile storage and commands

Version 1 JSON profiles in `%LOCALAPPDATA%\MythLoader\profiles` contain an ID, name, fixed `xbox-pc` target, hold time and ordered, source-qualified identifiers. Machine-specific folders are stored separately in `%LOCALAPPDATA%\MythLoader\locations` under the same ID. A shortcut passes only `--profile <id>`. Profiles cannot specify executables, command lines or launch scripts.

~~~powershell
$loader = '.\artifacts\win-x64\MythLoader.exe'
& $loader profiles
$id = 'REPLACE-WITH-PRINTED-PROFILE-GUID'
& $loader test-profile $id
& $loader launch-profile $id
~~~

`test-profile` reads and releases the current files without launching. `launch-profile` uses the same saved selection and duration as the desktop shortcut, printing warnings to the console without an interactive prompt. All launches recheck activation. Assisted launches rediscover the selected manifests and files. Missing files, duplicate selections and conflicting paths stop preparation.

## Startup diagnostics

Use a saved profile with the game closed. Choose one mode per attempt. A diagnostic can reproduce a startup assertion. Keep the same installed versions, enabled mods, priority order and Xbox PC entry throughout a comparison.

~~~powershell
& $loader profiles
$id = 'REPLACE-WITH-PRINTED-PROFILE-GUID'
$mode = 'baseline' # baseline, release or held
& $loader diagnose $id $mode
~~~

| Mode | Files read by MythLoader before activation | When files close |
| --- | --- | --- |
| `baseline` | Activation metadata and previous log only | No mod payloads opened |
| `release` | All selected manifest entries | Before the Windows request |
| `held` | Same as release | After the request and the profile hold |

Even a zero-second held launch keeps files open through activation. For an unassisted comparison, avoid previewing or testing the payloads beforehand. Record whether Windows was restarted between attempts. Uptime and estimated boot time help identify restarts. File cache state remains unknown. Separate cold starts, repeated starts and inconclusive results.

The command prints a JSON summary to standard output. It checks the current player's Windows user log at `%USERPROFILE%\Games\Age of Mythology Retold\temp\Logs\MythLog.txt` after the hold, polling until two minutes from the start of the attempt if needed. Only a fresh opening timestamp is accepted. Menu milliseconds use the game's clock.

- `menu_observed` (exit 0) requires the menu marker, a game version and matching installed and logged CRCs for every selection. Verify the menu visually and check the models in the editor separately.
- `failed` (exit 1) indicates a logged model, animation or assertion failure. Record any dialog separately, including TMModelSystem.cpp line 373 (model) or 428 (animation). A dialog can appear without a logged assertion.
- `inconclusive` (exit 3) covers insufficient evidence, including a stale or missing log, a log over 8 MiB or a menu with unverifiable selected CRCs.

Preserve any needed logs privately before the next attempt. Do not ignore assertions to count a menu arrival. Close the game fully before changing mode. The command never retries or closes the game.

## Launch with installed mods on Xbox PC

Run from the repository root after building the executable. Choose the intended profile's own `mods` directory, which contains `myth-mod-status.json`. Replace the example profile and identifier below. MythLoader does not choose a profile or switch Xbox accounts.

~~~powershell
$loader = '.\artifacts\win-x64\MythLoader.exe'
$mods = Join-Path $HOME 'Games\Age of Mythology Retold\YOUR_PROFILE\mods'
& $loader list-mods $mods
$id = 'subscribed/123456_Example Mod'  # or 'local/Example Mod'
& $loader check-mod $mods $id
if ($LASTEXITCODE -eq 0) {
    & $loader launch $mods $id --hold-seconds 90
}
~~~

- `list-mods` lists folder identifiers, including mods without model assets. Copy the complete identifier including its source and any workshop ID. Both slash styles work.
- `check-mod` checks activation only. An active result requires a matching folder and one enabled status entry. An inactive mod is disabled. Unknown means the folder or status is missing, unreadable, unsupported or ambiguous. Both inactive and unknown stop launch. Review the selected profile and in-game mod manager if the result is unexpected.
- `launch` checks all selected activations and the AoMRT process before preparation and again after reading. It sends one Windows activation request for the registered Xbox PC entry while all files are open. The hold runs during startup. The command refuses an already running game and never launches a different copy or retries.
- Complete Xbox sign-in if prompted. A successful command means Windows accepted the request and the hold completed. It does not verify sign-in or arrival at the menu. If the activation request itself takes longer than 30 seconds, MythLoader releases its files and reports a timeout. Windows may still open the game after a timeout or cancellation. Check before launching again.

Activation is read from an array or a `Mods` array in a JSON object, with a limit of 8 MiB and 10,000 records. Each row needs a boolean `Enabled` or `IsEnabled`. A qualified `Path` takes precedence over titles. Without a qualified path, only an unambiguous exact folder name is accepted. Matching ignores case. Use the offline commands below for a manifest preview or a read without starting the game.

### Multiple selections

Pass all desired identifiers in read order. Other enabled mods remain active even if omitted from the preload. Use the full identifiers reported by `list-mods` for the chosen profile.

~~~powershell
$ids = @('subscribed/123456_Example Mod', 'local/Another Mod')
& $loader launch $mods @ids --hold-seconds 90
~~~

MythLoader accepts up to 64 installations and preserves declaration order within each one. It checks for duplicate installations and conflicting relative paths across all selected manifests before reading any payload. A conflict stops the launch. The 4,096-file and 16 GiB limits apply to the combined selection. No manifests are merged or written.

## Offline commands

Use the folder containing the mod's own `intermediate` directory. These commands do not require activation.

~~~powershell
$mod = 'C:\Mods\Example Mod'
$loader = '.\artifacts\win-x64\MythLoader.exe'
& $loader dry-run $mod
& $loader preload-only $mod --hold-seconds 0
& $loader preload-only $mod --hold-seconds 90
~~~

- `dry-run` reads the additive XML and lists file sizes and paths in declaration order. It never reads payloads.
- `preload-only` reads every planned file through EOF using one 128 KiB buffer, rewinds each stream and keeps it open with read, write and delete sharing. The ready message includes the file count, bytes read and requested hold time.
- The hold defaults to 90 seconds. Use a whole number from 0 through 180. Zero still performs an assisted read and immediately releases the files. Press Ctrl+C to cancel.
- Commands use exit code 0 for success, 1 for a failed check or operation, 2 for invalid usage and 130 for cancellation. Diagnostics also use 3 for inconclusive evidence.

## Supported input and limits

The only manifest read is `intermediate/modelcache/modelManifest_mods.xml`. It must contain a nonempty `<modelCache>` with simple `<file mergeMode="add">` entries. Each path is relative to that cache. Both slash styles are accepted. Only declared .tmm and .tma files participate. Companion .tmm.data files, game/art mirrors, undeclared files and the base index are excluded.

Discovery stops at the first error. DTDs, absolute paths, traversal, device names, duplicate entries, missing files and ambiguous case matches are rejected. Use a local drive and ordinary directories and files. Reparse points, including junctions and symbolic links within the mod, are rejected even when the target is inside the cache. The reader verifies the final path of each opened handle before reading.

The current limits are 8 MiB of XML, 4,096 entries, 16 GiB of payloads, 100,000 directory entries scanned and 32 path components per entry. The mod root and each relative path are limited to 1,024 characters each. Preload preparation has a two-minute cancellation deadline, checked between synchronous filesystem operations and during asynchronous reads. The hold starts after preparation. Avoid editing a mod during a run. Readiness confirms completed reads only and cannot establish game compatibility or detect every concurrent edit.

## Build and test

Use Windows and the .NET 10 SDK. The first restore needs NuGet access for the test runner and test dependencies. Tests use temporary synthetic mods and a fake game launcher. Junction tests use Windows PowerShell. Shortcut tests create temporary Windows Shell links and exercise the WPF startup flow with a fake launcher. No game installation, player profile, toolkit, converter or private data is required.

~~~powershell
$dotnet = if (Test-Path .\.tools\dotnet\dotnet.exe) { '.\.tools\dotnet\dotnet.exe' } else { 'dotnet' }
& $dotnet test -c Release
& $dotnet run --project src/MythLoader.Cli -- --help
& $dotnet publish src/MythLoader.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o artifacts/win-x64
~~~

The last command creates a local executable with the runtime included. It does not upload anything.

For integration, call `Preloader.DryRun` for a preview and `Preloader.PreloadAsync` for offline reads. For installed mods, pass a platform-specific `IGameLauncher` to `GameLaunch` and call `StartAsync`. The adapter should return when the launch request is accepted. The preloader retains streams through that request and the subsequent hold interval.

## Local Windows package

Run `pwsh -NoProfile -File ./scripts/package.ps1` on Windows with PowerShell 7 and the .NET 10 SDK (tested with 10.0.405). It runs the Release tests, publishes a self-contained executable in isolation, verifies the reviewed runtime versions and source revision, checks the ZIP entries and hashes, then runs the extracted executable with `--help`. A runtime change requires reviewing the license inventory and updating the script.

The unsigned preview and its checksum are written to `artifacts/MythLoader-win-x64.zip` and `artifacts/MythLoader-win-x64.zip.sha256`. See the [setup guide](release/START-HERE.md), [synthetic profile](release/sample-profile.json) and [license review](release/LICENSE-REVIEW.md). Keep the preview private pending a project license decision and distribution review.
