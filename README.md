# MythLoader

MythLoader preloads the models and animations declared by selected Age of Mythology: Retold mods. The Windows CLI can inspect installed local and subscribed copies and request an Xbox PC launch. The reusable .NET library also supports offline testing. The effect of preloading on startup reliability remains unverified.

MythLoader never changes activation, priorities, subscriptions, manifests, game files or cloud choices. Selecting a mod controls which files are read. Retold still loads all mods enabled in the game.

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
- All commands use exit code 0 for success, 1 for a failed check or operation, 2 for invalid usage and 130 for cancellation.

## Supported input and limits

The only manifest read is `intermediate/modelcache/modelManifest_mods.xml`. It must contain a nonempty `<modelCache>` with simple `<file mergeMode="add">` entries. Each path is relative to that cache. Both slash styles are accepted. Only declared .tmm and .tma files participate. Companion .tmm.data files, game/art mirrors, undeclared files and the base index are excluded.

Discovery stops at the first error. DTDs, absolute paths, traversal, device names, duplicate entries, missing files and ambiguous case matches are rejected. Use a local drive and ordinary directories and files. Reparse points, including junctions and symbolic links within the mod, are rejected even when the target is inside the cache. The reader verifies the final path of each opened handle before reading.

The current limits are 8 MiB of XML, 4,096 entries, 16 GiB of payloads, 100,000 directory entries scanned and 32 path components per entry. The mod root and each relative path are limited to 1,024 characters each. Preload preparation has a two-minute cancellation deadline, checked between synchronous filesystem operations and during asynchronous reads. The hold starts after preparation. Avoid editing a mod during a run. Readiness confirms completed reads only and cannot establish game compatibility or detect every concurrent edit.

## Build and test

Use Windows and the .NET 10 SDK. The first restore needs NuGet access for the test runner and test dependencies. Tests create temporary synthetic mods and a fake launch callback. The junction test uses Windows PowerShell. No game installation, player profile, toolkit, converter or private data is required.

~~~powershell
$dotnet = if (Test-Path .\.tools\dotnet\dotnet.exe) { '.\.tools\dotnet\dotnet.exe' } else { 'dotnet' }
& $dotnet test -c Release
& $dotnet run --project src/MythLoader.Cli -- --help
& $dotnet publish src/MythLoader.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o artifacts/win-x64
~~~

The last command creates a local executable with the runtime included. It does not upload anything.

For integration, call `Preloader.DryRun` for a preview and `Preloader.PreloadAsync` for offline reads. For installed mods, pass a platform-specific `IGameLauncher` to `GameLaunch` and call `StartAsync`. The adapter should return when the launch request is accepted. The preloader retains streams through that request and the subsequent hold interval.
